"""Checks the Gemini connection:  python -m nigehbaan_agents.check"""
import sys
from .llm import GeminiClient, LLMError


def main():
    try:
        client = GeminiClient()
        print(f"{client.model}: {client.ask('Reply in one short sentence.', 'Say that the connection works.')}")
        return 0
    except LLMError as e:
        print(f"Not connected: {e}")
        return 1


if __name__ == "__main__":
    sys.exit(main())
