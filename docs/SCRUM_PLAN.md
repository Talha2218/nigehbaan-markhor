# Scrum plan: EC-360 agentic software project

Team: Talha Saeed, Saad Younas
Four sprints of two weeks, 24 December 2026 to 17 February 2027.

The brief asks for four students. We are two, so the instructor must accept this first.

## Roles

With two people, each holds one Scrum role and both are developers. The Scrum role changes after every sprint. The development focus changes too, so each person does every combination once.

| Sprint | Dates | Talha | Saad |
|---|---|---|---|
| 1 | 24 Dec to 6 Jan | Product Owner, developer (agents) | Scrum Master, developer (testing) |
| 2 | 7 to 20 Jan | Scrum Master, developer (testing) | Product Owner, developer (agents) |
| 3 | 21 Jan to 3 Feb | Product Owner, developer (testing) | Scrum Master, developer (agents) |
| 4 | 4 to 17 Feb | Scrum Master, developer (agents) | Product Owner, developer (testing) |

- Product Owner: orders the backlog, accepts or rejects finished work.
- Scrum Master: runs the meetings, removes blockers, keeps the burndown correct.

## Sprints

| Sprint | Goal | Working increment |
|---|---|---|
| 1 Foundation and API | Group, Jira, GitHub, Gemini connection | A check command that gets a reply from Gemini |
| 2 Single agent | One agent with tested prompts and backend logic | The agent answers questions about a finished mission |
| 3 Advanced | Document search (RAG), read-only tools, several agents | Agents work together and name their sources |
| 4 Integration | Agents in the dashboard, tests for wrong answers, release | A game build with the agents, and the final report |

Agents only read data and explain it. They never control the game.

## Meetings

| Meeting | When |
|---|---|
| Planning | First day of the sprint |
| Short check-in | Every working day, written as a Jira comment |
| Review and retrospective | Last day, then the roles change |

## Definition of done

1. The code is on GitHub and the commit names its Jira task.
2. Tests pass.
3. The other student has reviewed it.
4. The Product Owner has seen it run.

Each student commits from their own GitHub account. Burndown charts come from real Jira dates. Nothing is backdated.

## Actual progress

The work was done earlier than planned. These dates come from the Git history.

| Sprint | Finished | Still open |
|---|---|---|
| 1 Foundation and API | 24 Dec 2026 | Test with a real API key |
| 2 Single agent | 24 Dec 2026 | Test with a real API key |
| 3 Advanced | 31 Dec 2026 | Test with a real API key |
| 4 Integration | Code on 31 Dec 2026 | Test with a real API key, game build, day and night missions, release tag |

The review by the other student is open for all four sprints, so none of them meets the full definition of done yet.
