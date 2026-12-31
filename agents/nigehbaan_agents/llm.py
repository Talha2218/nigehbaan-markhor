"""Connection to the Google Gemini API. The only module that talks to Google."""
import os

DEFAULT_MODEL = "gemini-helium"


class LLMError(Exception):
    """A problem the user can act on, in plain words."""


class GeminiClient:
    def __init__(self, sdk_client=None, model=None):
        self.model = model or os.environ.get("GEMINI_MODEL", DEFAULT_MODEL)
        if sdk_client is None:
            if not os.environ.get("GEMINI_API_KEY"):
                raise LLMError("No Gemini key found. Set GEMINI_API_KEY on this computer (see agents/README.md).")
            from google import genai
            sdk_client = genai.Client(api_key=os.environ["GEMINI_API_KEY"])
        self._sdk = sdk_client

    def ask(self, system, question, schema=None):
        """Send one question and return the reply text. With a schema, the text is JSON."""
        extra = {}
        if schema:
            extra["response_format"] = {"type": "text", "mime_type": "application/json", "schema": schema}
        try:
            reply = self._sdk.interactions.create(
                model=self.model, system_instruction=system, input=question,
                store=False, timeout=30.0, **extra)
        except Exception as e:  # turned into a clear message; the key is never included
            raise LLMError(self._explain(e)) from e
        text = getattr(reply, "output_text", None)
        if not text or not text.strip():
            raise LLMError("Gemini returned an empty reply. Try again.")
        return text.strip()

    @staticmethod
    def _explain(e):
        code = getattr(e, "code", None) or getattr(e, "status_code", None)
        if code in (400, 401, 403):
            return f"Gemini refused the request ({code}). Check the API key and model name."
        if code == 404:
            return "Gemini does not know this model. Check GEMINI_MODEL."
        if code == 429:
            return "The Gemini usage limit was reached. Wait and try again."
        return f"Could not get a reply from Gemini ({type(e).__name__})."
