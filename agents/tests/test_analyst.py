import json
import tempfile
import unittest
from pathlib import Path

from nigehbaan_agents import report as reports
from nigehbaan_agents.analyst import NOT_FOUND, UNVERIFIED, MissionAnalyst

TEXT = """NIGEHBAAN - MISSION REPORT
Generated: 2026-12-23 11:46:07
------------------------------
Mission time            : 1 min 15 s
Soldiers safe           : 6 / 6
------------------------------
EVENT LOG
02:40:32  Convoy halted - under fire
02:41:16  AREA SECURED - casualty extraction clear
"""


def reply(answer, sources, found=True):
    return json.dumps({"found": found, "answer": answer, "sources": sources})


class FakeClient:
    """Gives prepared replies in order and records the prompts."""
    def __init__(self, *replies):
        self.replies, self.prompts = list(replies), []

    def ask(self, system, prompt, schema=None):
        self.prompts.append(prompt)
        return self.replies.pop(0)


def ask(*replies, question="When was the area secured?", text=TEXT):
    client = FakeClient(*replies)
    return MissionAnalyst(client).answer(reports.parse(text), question), client


GOOD = reply("The area was secured at 02:41:16.", ["E2"])


class ReportTest(unittest.TestCase):
    def test_lines_get_ids(self):
        self.assertEqual(reports.parse(TEXT).lines, {
            "S1": "Mission time : 1 min 15 s", "S2": "Soldiers safe : 6 / 6",
            "E1": "02:40:32 Convoy halted - under fire",
            "E2": "02:41:16 AREA SECURED - casualty extraction clear"})

    def test_wrong_file_is_refused(self):
        for bad in ("hello", "MISSION REPORT\nEVENT LOG\n"):
            with self.subTest(bad=bad), self.assertRaises(reports.ReportError):
                reports.parse(bad)

    def test_newest_report_and_game_file_format(self):
        with tempfile.TemporaryDirectory() as d:
            with self.assertRaises(reports.ReportError):
                reports.newest(d)
            for name in ("NIGEHBAAN_Report_20261223_1.txt", "NIGEHBAAN_Report_20261224_1.txt"):
                Path(d, name).write_bytes(TEXT.replace("\n", "\r\n").encode("utf-8-sig"))
            path = reports.newest(d)
            self.assertIn("20261224", path.name)
            self.assertEqual(reports.load(path), reports.parse(TEXT))


class AnalystTest(unittest.TestCase):
    def test_answer_comes_with_its_report_line(self):
        a, client = ask(GOOD)
        self.assertEqual(a.text, "The area was secured at 02:41:16.")
        self.assertEqual(a.sources, ("[E2] 02:41:16 AREA SECURED - casualty extraction clear",))
        self.assertIn("[S2] Soldiers safe : 6 / 6", client.prompts[0])

    def test_unknown_facts_are_not_answered(self):
        a, _ = ask(reply("Probably rain.", [], found=False), question="What was the weather?")
        self.assertEqual((a.text, a.sources), (NOT_FOUND, ()))

    def test_bad_answers_are_retried_then_refused(self):
        bad = {
            "made-up time": reply("It was secured at 02:45:00.", ["E2"]),
            "made-up source": reply("It was secured.", ["E99"]),
            "no source": reply("It was secured.", []),
            "number from a line not named": reply("6 soldiers were safe.", ["E2"]),
            "not JSON": "It was secured.",
            "missing fields": "{}",
            "wrong source type": reply("It was secured.", [["E2"]]),
        }
        for name, r in bad.items():
            with self.subTest(name):
                a, client = ask(r, GOOD)
                self.assertIn("02:41:16", a.text)
                self.assertIn("rejected", client.prompts[1])
                a, client = ask(r, r)
                self.assertEqual((a.text, a.sources, len(client.prompts)), (UNVERIFIED, (), 2))

    def test_warns_when_the_log_start_is_missing(self):
        self.assertIn("missing", ask(GOOD)[0].note)
        whole = TEXT.replace("EVENT LOG\n", "EVENT LOG\n02:40:01  Convoy departed - route scan active\n")
        self.assertEqual(ask(reply("Yes.", ["E3"]), text=whole)[0].note, "")

    def test_empty_and_long_questions_are_refused(self):
        for q in ("  ", "x" * 501):
            with self.subTest(len(q)), self.assertRaises(ValueError):
                ask(GOOD, question=q)


if __name__ == "__main__":
    unittest.main()
