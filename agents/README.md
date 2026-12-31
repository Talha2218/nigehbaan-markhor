# NIGEHBAAN agents

Python code that connects the project to Google Gemini.

## Set up

1. Install: `python -m venv .venv`, then `.venv\Scripts\python -m pip install -r agents\requirements.txt`
2. Create a key in Google AI Studio.
3. Save it on your own computer as the user environment variable `GEMINI_API_KEY`, then open a new terminal. Never put it in a file in this repository.

On the free tier Google may use what you send to improve its products, so send only simulated mission data.

## Use (from the `agents` folder)

- Check the connection: `..\.venv\Scripts\python -m nigehbaan_agents.check`
- Run the tests, no key needed: `..\.venv\Scripts\python -m unittest discover -s tests -t .`
