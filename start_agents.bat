@echo off
rem Starts the mission agents and opens their page. Needs GEMINI_API_KEY (see agents\README.md).
cd /d "%~dp0agents"
"..\.venv\Scripts\python.exe" -m nigehbaan_agents.web
pause
