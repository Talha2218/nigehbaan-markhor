"""Local web page for the agent team: python -m nigehbaan_agents.web

It listens on this computer only and always uses the newest saved mission report.
"""
import json
import sys
import threading
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from . import report as reports
from .analyst import REPORTS_FOLDER
from .llm import GeminiClient, LLMError
from .search import GuideSearch
from .team import AgentTeam

PORT = 8765
MAX_BODY = 4000
PAGE = Path(__file__).with_name("page.html")


class Handler(BaseHTTPRequestHandler):
    team = None          # set by make_server
    find_report = None

    def do_GET(self):
        if not self._local():
            return self._send(403, {"error": "Not allowed."})
        if self.path == "/":
            return self._send(200, PAGE.read_bytes(), "text/html; charset=utf-8")
        if self.path == "/mission":
            try:
                return self._send(200, {"text": self._report().as_text()})
            except (reports.ReportError, OSError):
                return self._send(200, {"text": ""})
        self._send(404, {"error": "Not found."})

    def do_POST(self):
        size = self.headers.get("Content-Length", "")
        size = int(size) if size.isdecimal() else 0
        # Read the body before any refusal. Closing with unread data can drop the connection on Windows.
        body = self.rfile.read(min(size, 1_000_000))
        # The JSON type and the Origin check stop other web sites from using the student's API key.
        if not self._local() or self.headers.get("Origin") not in (None, *self._addresses("http://")):
            return self._send(403, {"error": "Not allowed."})
        if self.path != "/ask":
            return self._send(404, {"error": "Not found."})
        if self.headers.get_content_type() != "application/json":
            return self._send(415, {"error": "Send JSON."})
        try:
            if not 0 < size <= MAX_BODY:
                raise ValueError
            question = json.loads(body)["question"]
            if not isinstance(question, str):
                raise ValueError
        except (ValueError, KeyError, TypeError):
            return self._send(400, {"error": "Send a question."})
        try:
            report = self._report()
        except (reports.ReportError, OSError):
            report = None
        try:
            r = self.team.answer(question, report)
        except ValueError as e:
            return self._send(400, {"error": str(e)})
        except LLMError as e:
            return self._send(503, {"error": str(e)})
        self._send(200, {"agent": r.agent, "answer": r.answer.text, "sources": r.answer.sources,
                         "note": r.answer.note, "reviewed": r.reviewed})

    def _report(self):
        return type(self).find_report()

    def _addresses(self, prefix=""):
        port = self.server.server_address[1]
        return [f"{prefix}127.0.0.1:{port}", f"{prefix}localhost:{port}"]

    def _local(self):
        return self.headers.get("Host") in self._addresses()

    def _send(self, status, body, kind="application/json"):
        data = body if isinstance(body, bytes) else json.dumps(body).encode()
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, *args):
        pass


def make_server(team, find_report, port=PORT):
    handler = type("TeamHandler", (Handler,), {"team": team, "find_report": staticmethod(find_report)})
    return ThreadingHTTPServer(("127.0.0.1", port), handler)


def newest_report():
    return reports.load(reports.newest(REPORTS_FOLDER))


def main():
    try:
        team = AgentTeam(GeminiClient(), GuideSearch())
    except LLMError as e:
        sys.exit(str(e))
    try:
        server = make_server(team, newest_report)
    except OSError:
        sys.exit(f"Port {PORT} is already in use. The agents may already be running.")
    address = f"http://127.0.0.1:{PORT}/"
    print(f"Mission agents are ready: {address}  (Ctrl+C stops them)")
    threading.Timer(0.5, webbrowser.open, [address]).start()
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
