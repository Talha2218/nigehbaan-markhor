# NIGEHBAAN agents

Python code that connects the project to Google Gemini.

## Set up

1. Install: `python -m venv .venv`, then `.venv\Scripts\python -m pip install -r agents\requirements.txt`
2. Create a key in Google AI Studio.
3. Save it on your own computer as the user environment variable `GEMINI_API_KEY`, then open a new terminal. Never put it in a file in this repository.

On the free tier Google may use what you send to improve its products, so send only simulated mission data.

## Use (from the `agents` folder)

- Check the connection: `..\.venv\Scripts\python -m nigehbaan_agents.check`
- Ask the mission analyst: `..\.venv\Scripts\python -m nigehbaan_agents.analyst "When was the area secured?"`
- Start the agent team and its page: double-click `start_agents.bat`, or `..\.venv\Scripts\python -m nigehbaan_agents.web`
- Run the tests, no key needed: `..\.venv\Scripts\python -m unittest discover -s tests -t .`

## Mission analyst

The analyst answers questions about a finished mission. It reads the newest report in `Build/Reports`, or the file given with `--report`.

It only reads. It cannot control the game. Each answer must name the report lines it uses. The code rejects an answer if a named line does not exist, or if a number in the answer is not in those lines. It asks once more, and then says it has no supported answer.

This check catches invented numbers and sources. It cannot catch every wrong sentence, so read the report lines shown under the answer.
