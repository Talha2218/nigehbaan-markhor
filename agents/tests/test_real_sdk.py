"""Runs Google's real SDK against a fake local server, to catch changes in the SDK."""
import json
import threading
import unittest
from http.server import BaseHTTPRequestHandler, HTTPServer

from google import genai
from google.genai import types

from nigehbaan_agents.llm import GeminiClient, LLMError
from nigehbaan_agents.team import TOOLS


class Handler(BaseHTTPRequestHandler):
    status, seen, call_first = 200, None, False

    def do_POST(self):
        Handler.seen = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        ok = {"id": "i1", "object": "interaction", "model": "m", "status": "completed",
              "created": "2026-12-24T00:00:00Z", "updated": "2026-12-24T00:00:00Z",
              "steps": [{"type": "model_output", "content": [{"type": "text", "text": "It works."}]}]}
        if self.call_first and not any(s.get("type") == "function_result" for s in Handler.seen["input"]):
            ok["steps"] = [{"type": "thought", "signature": "abc"},
                           {"type": "function_call", "id": "c1", "name": "search_guide", "arguments": {"query": "pause"}}]
        body = json.dumps(ok if self.status == 200 else {"error": {"code": self.status, "message": "no", "status": "X"}}).encode()
        self.send_response(self.status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *a):
        pass


class RealSdkTest(unittest.TestCase):
    def setUp(self):
        self.server = HTTPServer(("127.0.0.1", 0), Handler)
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        url = f"http://127.0.0.1:{self.server.server_port}"
        self.client = GeminiClient(genai.Client(api_key="test", http_options=types.HttpOptions(base_url=url)), "m")

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()

    def test_reply_text_is_read(self):
        Handler.status = 200
        self.assertEqual(self.client.ask("sys", "hi"), "It works.")
        self.assertIs(Handler.seen["store"], False)

    def test_answer_format_reaches_google(self):
        Handler.status = 200
        self.client.ask("sys", "hi", {"type": "object"})
        self.assertEqual(Handler.seen["response_format"],
                         {"type": "text", "mime_type": "application/json", "schema": {"type": "object"}})

    def test_tool_call_round_trip(self):
        Handler.status, Handler.call_first, queries = 200, True, []
        self.addCleanup(setattr, Handler, "call_first", False)
        text = self.client.ask_with_tools("sys", "How do I pause?", TOOLS, {"search_guide": lambda query: queries.append(query) or {"G1": "x"}})
        self.assertEqual((text, queries), ("It works.", ["pause"]))
        sent = Handler.seen["input"]
        self.assertEqual([s["type"] for s in sent], ["user_input", "thought", "function_call", "function_result"])
        self.assertEqual((sent[1]["signature"], sent[2]["id"], sent[3]["call_id"]), ("abc", "c1", "c1"))

    def test_wrong_key_is_explained(self):
        Handler.status = 401
        with self.assertRaisesRegex(LLMError, "API key"):
            self.client.ask("sys", "hi")


if __name__ == "__main__":
    unittest.main()
