import http.client
import json
import tempfile
import threading
import unittest
from unittest import mock

from nigehbaan_agents import report as reports
from nigehbaan_agents.llm import LLMError
from nigehbaan_agents.search import GuideSearch
from nigehbaan_agents.team import AgentTeam
from nigehbaan_agents.web import make_server, newest_report
from tests.test_analyst import GOOD, TEXT
from tests.test_team import TeamClient, review, route


class Broken:
    def answer(self, question, report):
        raise LLMError("Gemini is busy.")


class WebTest(unittest.TestCase):
    def start(self, team, find_report=lambda: reports.parse(TEXT)):
        server = make_server(team, find_report, port=0)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        self.addCleanup(server.server_close)
        self.addCleanup(server.shutdown)
        self.port = server.server_address[1]

    def call(self, method="POST", path="/ask", body='{"question": "When?"}', **headers):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        self.addCleanup(c.close)
        headers = {k.replace("_", "-"): v for k, v in headers.items()}
        c.request(method, path, body if method == "POST" else None, {"Content-Type": "application/json", **headers})
        r = c.getresponse()
        data = r.read()
        return r.status, json.loads(data) if "json" in r.headers["Content-Type"] else data.decode()

    def test_question_is_answered(self):
        self.start(AgentTeam(TeamClient(route("analyst"), GOOD, review(True)), GuideSearch()))
        status, data = self.call()
        self.assertEqual((status, data["agent"], data["reviewed"]), (200, "analyst", True))
        self.assertTrue(data["sources"])

    def test_page_and_mission(self):
        self.start(Broken())
        self.assertIn("mission agents", self.call("GET", "/")[1])
        self.assertIn("AREA SECURED", self.call("GET", "/mission")[1]["text"])
        self.assertEqual(self.call("GET", "/../llm.py")[0], 404)

    def test_no_report_does_not_crash(self):
        empty = tempfile.TemporaryDirectory()
        self.addCleanup(empty.cleanup)
        with mock.patch("nigehbaan_agents.web.REPORTS_FOLDER", empty.name):
            self.check_no_report()

    def check_no_report(self):
        self.start(AgentTeam(TeamClient(route("analyst")), GuideSearch()), newest_report)
        self.assertEqual(self.call("GET", "/mission"), (200, {"text": ""}))
        self.assertIn("no mission report", self.call()[1]["answer"])

    def test_other_sites_are_blocked(self):
        self.start(Broken())
        self.assertEqual(self.call(Origin="http://evil.example")[0], 403)
        self.assertEqual(self.call(Host="evil.example")[0], 403)
        self.assertEqual(self.call(Content_Type="text/plain")[0], 415)

    def test_bad_requests_get_clear_errors(self):
        self.start(AgentTeam(TeamClient(), GuideSearch()))
        for body in ("", "{", "[]", "{}", '{"question": 5}', '{"question": "  "}', json.dumps({"question": "x" * 501}), "x" * 800_000):
            with self.subTest(body[:20]):
                status, data = self.call(body=body)
                self.assertEqual(status, 400)
                self.assertTrue(data["error"])

    def test_gemini_failure_is_shown(self):
        self.start(Broken())
        self.assertEqual(self.call(), (503, {"error": "Gemini is busy."}))


if __name__ == "__main__":
    unittest.main()
