# NIGEHBAAN + MARKHOR: Jira sprint plan

Course: EC-301 Computer Graphics
Period: 23 Dec 2026 to 1 Jan 2027, one sprint per day
Check-ins: 09:00, 12:00 and 22:00

## Status

- Jira site: private, open to team members
- Jira project: `NIGEHBAAN`, key `NGB`, created 23 Dec 2026
- Board: `NGB board`, id 34
- Sprint ids: 36 (23 Dec), 37 (24 Dec), 38 (25 Dec), 39 (26 Dec), 40 (27 Dec), 41 (28 Dec), 42 (29 Dec), 43 (30 Dec), 44 (31 Dec), 45 (1 Jan)
- Epics NGB-1 to NGB-6; earlier work NGB-7 to NGB-15 (label `done-before-jira`); sprint tasks NGB-16 to NGB-43
- Do not use the existing `QM` project (QuickCart). It belongs to the EC360 assignment.
- Board: Scrum

## Rules for updates

1. A task becomes Done only when there is evidence: a changed file, a build, a test log, a screenshot, or the student's confirmation.
2. Work finished before 23 Dec is recorded with its real dates. It is not spread over later sprints.
3. If nothing changed since the last check-in, log "No change".
4. Unfinished tasks move to the next day's sprint. They are not closed.
5. Start the day's sprint at the first check-in of that day, using the real start time. Only one sprint is active at a time, so close the previous one first and move its unfinished tasks.

6. Sprints whose name starts with `EC360` (ids 35, 46, 47, 48) belong to the EC-360 plan in `docs/SCRUM_PLAN.md`. They last two weeks. The daily check-in must not start, close or change them, or move daily tasks into them.

## Already completed (16 to 17 Dec 2026)

Evidence: file timestamps, and the automated run in `Build/Shots/test_log.txt`, which finished with `DONE`.

| Epic | Work | Date | Evidence |
|---|---|---|---|
| Environment | Valley terrain, road, rocks, textures | 17 Dec | `Assets/Terrain`, `Assets/Textures` |
| Convoy | Convoy movement along the road | 16 Dec | `ConvoyController.cs`, `RoadPath.cs` |
| Convoy | IED route scan, hatch, vehicle damage | 16 Dec | `RouteScanner.cs`, `HumveeHatch.cs`, `VehicleDamage.cs` |
| Ambush | RPG, soldiers, terrorists | 17 Dec | `RPGProjectile.cs`, `SoldierAgent.cs`, `TerroristUnit.cs` |
| MARKHOR | Gait, AI states, weapon pods | 17 Dec | `MarkhorGait.cs`, `MarkhorAI.cs`, `WeaponPod.cs` |
| MARKHOR | Threat identification, captain authorisation | 17 Dec | `ThreatIdentifier.cs`, `CaptainAuthorisation.cs` |
| Dashboard | HUD, minimap, camera feeds, thermal view | 17 Dec | `MissionHUD.cs`, `MiniMap.cs`, `CameraFeeds.cs`, `Thermal.shader` |
| Dashboard | Mission report, settings menu | 17 Dec | `MissionReport.cs`, `SettingsMenu.cs` |
| Testing | Full mission automated run, 18 screenshots | 17 Dec | `Build/Shots` |

## Daily sprints (planned)

| Sprint | Date | Goal | Tasks |
|---|---|---|---|
| 1 | Wed 23 Dec | Day/night and vision modes | Day/night switch; night-vision effect; per-camera thermal view; fix the licence error and rebuild; automated day and night runs |
| 2 | Thu 24 Dec | Stable build with the new features | Play the full mission by hand; review the day and night screenshots and log bugs (the original build tasks were finished on 23 Dec) |
| 3 | Fri 25 Dec | Scenario reliability | Repeat the mission several times; test restart; fix bugs found |
| 4 | Sat 26 Dec | MARKHOR polish | Check gait and slope alignment; check pod side selection; tune climb timing |
| 5 | Sun 27 Dec | Visual polish | Lighting, fog, materials; smoke and explosion effects |
| 6 | Mon 28 Dec | Dashboard polish | Readability at 1280x720; minimap and event feed check; subtitles |
| 7 | Tue 29 Dec | Performance | Measure FPS on Very Low and Low; reach 60+ FPS |
| 8 | Wed 30 Dec | Report | Draft the report; collect screenshots; describe the graphics techniques |
| 9 | Thu 31 Dec | Demo | Record the demo video; prepare the presentation; go through the section 14 checklist |
| 10 | Fri 1 Jan | Submission | Final build; final check; package and submit |

## Check-in log

| Date and time | What changed | Evidence | Jira updated |
|---|---|---|---|
| 23 Dec 11:26 | Sprint 1 in progress: day/night, night vision and per-camera thermal code written, not yet built or tested. The 11:23 build attempt failed: no valid Unity Editor licence found. | `DayNight.cs`, `NightVision.shader`, `VisionModes.cs`, `ThermalView.cs`, `unity_build.log` | No, not connected |
| 23 Dec 12:08 | Licence error cleared; build succeeded at 11:42. Automated mission passed in day mode (11:44) and night mode (11:46). Sprint 1: night vision Done, per-camera thermal Done; day/night In Progress (both modes tested in separate runs, the live N-key switch not tested). Sprint 2 (24 Dec) tasks finished early: licence, compile, rebuild, mission rerun. | `unity_build.log` (Result: Success), `Build/Shots/test_log.txt` and `Build/Shots_Night/test_log.txt` (both DONE), `03b_nightvision_ambush.png`, `11b_thermal_locked.png` | No, connected but the NIGEHBAAN project does not exist yet |
| 23 Dec 12:23 | Jira project set up: 6 epics, 37 tasks, 10 sprints. Sprint 1 started. No new project changes since the last check-in. | Jira project `NGB` | Yes |
| 23 Dec 22:09 | No project files changed since 12:23. Found the project report draft, written on 23 Dec but not logged before. NGB-36 (draft report) and NGB-38 (graphics techniques) Done; NGB-37 (screenshots) In Progress, final visuals still to come; NGB-16 (day/night switch) still In Progress, live N-key switch not tested. | Online document "NIGEHBAAN + MARKHOR project report" (all sections, 5 screenshots); file timestamps | Yes. NGB-16 moved to sprint 37; sprint 36 closed |
| 24 Dec 10:27 | No change. No project files changed since 23 Dec 22:09. Sprint 2 started. Open today: NGB-16 (In Progress, live N-key switch not tested), NGB-21 and NGB-22 (To Do). | File timestamps; newest build and test files are from 23 Dec 11:46 | Yes. Sprint 37 started; no issue status changed |
| 24 Dec 12:21 | No game files changed and no new build. New EC-301 report made in Word and PDF (10:36); earlier online draft exported to PDF (10:46). NGB-27 (weapon pod side selection) Done early after checking the 23 Dec logs: 12 of 12 correct. NGB-37 stays In Progress; NGB-16, NGB-21 and NGB-22 have no new evidence. EC-360 work also appeared (software engineering report, `agents` code on GitHub); its Jira task NGB-44 was not touched. | `Report/NIGEHBAAN_Computer_Graphics_Report.docx` and `.pdf`, `NIGEHBAAN_MARKHOR_Project_Report.pdf`, `test_log.txt` in `Build/Shots` and `Build/Shots_Night`, `MarkhorAI.cs` | Yes. NGB-27 to Done; comments on NGB-27, NGB-36 and NGB-37 |
| 24 Dec 23:15 | Report remade in the course format (14:05). Demo recorder added, game rebuilt, and the automated mission passed again in day and night modes (6 of 6 neutralised in each). Both runs were recorded, but there is no finished video: encoding failed and the work was stopped at the student's request. NGB-39 (demo video) and NGB-23 (repeat runs, 2 day and 2 night so far) In Progress. NGB-16, NGB-21 and NGB-22 not finished. | `NIGEHBAAN_MARKHOR_Project_Report.docx` and `.pdf`, `DemoRecorder.cs`, `unity_build.log` (14:14, Result: Success), `test_log.txt` in `Build/Shots` and `Build/Shots_Night` (both DONE), `Build/Video_Day`, `Build/Video_Night`, `enc_Day.log` (licence error) | Yes. NGB-16, NGB-21 and NGB-22 moved to sprint 38; sprint 37 closed; comments on all five issues |
| 25 Dec 22:20 | No change. No project files changed since 24 Dec 23:15. The 09:00 and 12:00 check-ins left no log row; one late run (21:03) failed with a connection error. Sprint 3 was therefore started only at 22:20 and closed right after, with no work done in it. Still open: NGB-16 and NGB-23 (In Progress), NGB-21, NGB-22, NGB-24 and NGB-25 (To Do). | File timestamps; Jira sprint 38 | Yes. All six issues moved to sprint 39 with a comment each; sprint 38 closed; no status changed |
| 29 Dec 21:55 | No change. No project files changed since 24 Dec. This was the 12:00 check-in, run late. There are no log rows for 26, 27 and 28 Dec, and sprints 39, 40 and 41 were never started; they are now empty and were left unstarted, not backdated. Sprint 7 (id 42) started at 21:54 with 15 open issues: 13 carried over plus NGB-34 and NGB-35. Not closed yet; that is for the 22:00 check-in. | File timestamps; Jira sprint list | Yes. 13 issues moved to sprint 42 with a comment each; sprint 42 started; no status changed |
| 29 Dec 22:09 | No change. No project files changed since 24 Dec. Sprint 7 closed at 22:08 with none of its 15 issues finished; it was open for only about 15 minutes. NGB-16 and NGB-23 stay In Progress, the other 13 stay To Do. | File timestamps; Jira sprint 42 | Yes. 15 issues moved to sprint 43 with a comment each; sprint 42 closed; no status changed |
| 31 Dec 15:44 | This was the 12:00 check-in, run late. There are no log rows for 30 Dec, and sprint 43 was never started. Today the 80-event limit was removed from the event log and an "Ask the mission agents" button was added to the summary panel (EC-360 work). Neither is built or tested: the 15:42 build failed, no valid Unity Editor licence found. NGB-25 (fix bugs) to In Progress. Sprint 44 not started: another session is working on the EC-360 sprints now and only one sprint can be active. | `EventLog.cs` and `MissionHUD.cs` (15:41), `unity_build.log` (15:42, licence error), Jira sprint list | Yes. 16 open issues moved from sprint 43 to sprint 44 with a comment each; NGB-25 to In Progress; no sprint started or closed |
