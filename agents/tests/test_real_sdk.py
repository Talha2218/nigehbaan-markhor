"""Runs Google's real SDK against a fake local server, to catch changes in the SDK."""
import json
import threading
import unittest
from http.server import BaseHTTPRequestHandler, HTTPServer

from google import genai
from google.genai import types

from nigehbaan_agents.llm import GeminiClient, LLMError


class Handler(BaseHTTPRequestHandler):
    status, seen = 200, None

    def do_POST(self):
        Handler.seen = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        ok = {"id": "i1", "object": "interaction", "model": "m", "status": "completed",
              "created": "2026-12-24T00:00:00Z", "updated": "2026-12-24T00:00:00Z",
              "steps": [{"type": "model_output", "content": [{"type": "text", "text": "It works."}]}]}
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

    def test_wrong_key_is_explained(self):
        Handler.status = 401
        with self.assertRaisesRegex(LLMError, "API key"):
            self.client.ask("sys", "hi")


if __name__ == "__main__":
    unittest.main()
