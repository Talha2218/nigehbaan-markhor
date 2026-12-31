"""Connection to the Google Gemini API. The only module that talks to Google."""
import json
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

    def _create(self, system, content, schema=None, tools=None):
        extra = {}
        if schema:
            extra["response_format"] = {"type": "text", "mime_type": "application/json", "schema": schema}
        if tools:
            extra["tools"] = tools
        try:
            return self._sdk.interactions.create(
                model=self.model, system_instruction=system, input=content,
                store=False, timeout=30.0, **extra)
        except Exception as e:  # turned into a clear message; the key is never included
            raise LLMError(self._explain(e)) from e

    @staticmethod
    def _text(reply):
        text = getattr(reply, "output_text", None)
        if not text or not text.strip():
            raise LLMError("Gemini returned an empty reply. Try again.")
        return text.strip()

    def ask(self, system, question, schema=None):
        """Send one question and return the reply text. With a schema, the text is JSON."""
        return self._text(self._create(system, question, schema))

    def ask_with_tools(self, system, question, tools, functions, schema=None, max_rounds=4):
        """Let the model call our functions before it answers.

        Nothing is stored at Google, so each round sends the whole conversation again.
        """
        history = [{"type": "user_input", "content": [{"type": "text", "text": question}]}]
        for _ in range(max_rounds):
            reply = self._create(system, history, schema, tools)
            steps = [s if isinstance(s, dict) else s.model_dump(mode="json", by_alias=True, exclude_none=True)
                     for s in reply.steps or []]
            calls = [s for s in steps if s.get("type") == "function_call"]
            if not calls:
                return self._text(reply)
            history += steps
            for call in calls:
                try:
                    result = json.dumps(functions[call["name"]](**(call.get("arguments") or {})))
                except (KeyError, TypeError, ValueError) as e:
                    result = json.dumps({"error": f"Bad tool call: {type(e).__name__}"})
                history.append({"type": "function_result", "name": call["name"], "call_id": call["id"],
                                "result": [{"type": "text", "text": result}]})
        raise LLMError("The agent used too many steps. Ask a simpler question.")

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
