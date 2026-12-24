import os
import unittest
from types import SimpleNamespace
from unittest.mock import patch

from nigehbaan_agents.llm import GeminiClient, LLMError


class FakeSdk:
    """Stands in for Google's SDK, so tests need no key and no network."""
    def __init__(self, text=None, error=None):
        self.text, self.error, self.sent = text, error, None
        self.interactions = self

    def create(self, **request):
        self.sent = request
        if self.error:
            raise self.error
        return SimpleNamespace(output_text=self.text)


def http_error(code):
    e = RuntimeError("secret-key-in-message")
    e.code = code
    return e


class GeminiClientTest(unittest.TestCase):
    def test_returns_reply_and_does_not_store_it_at_google(self):
        sdk = FakeSdk(" Works. ")
        self.assertEqual(GeminiClient(sdk, "m").ask("sys", "hi"), "Works.")
        self.assertEqual((sdk.sent["model"], sdk.sent["system_instruction"], sdk.sent["input"], sdk.sent["store"]),
                         ("m", "sys", "hi", False))

    def test_missing_key_gives_clear_message(self):
        with patch.dict(os.environ, {}, clear=True), self.assertRaisesRegex(LLMError, "GEMINI_API_KEY"):
            GeminiClient()

    def test_errors_are_explained_without_leaking_details(self):
        for code, words in [(401, "API key"), (404, "GEMINI_MODEL"), (429, "limit"), (500, "Could not")]:
            with self.subTest(code=code), self.assertRaisesRegex(LLMError, words) as c:
                GeminiClient(FakeSdk(error=http_error(code)), "m").ask("s", "q")
            self.assertNotIn("secret", str(c.exception))

    def test_empty_reply_is_an_error(self):
        with self.assertRaisesRegex(LLMError, "empty"):
            GeminiClient(FakeSdk("  "), "m").ask("s", "q")


if __name__ == "__main__":
    unittest.main()
