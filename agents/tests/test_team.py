import json
import unittest

from nigehbaan_agents import report as reports
from nigehbaan_agents.analyst import UNVERIFIED
from nigehbaan_agents.search import GuideSearch
from nigehbaan_agents.team import OUT_OF_SCOPE, AgentTeam
from tests.test_analyst import GOOD, TEXT, FakeClient, reply


def route(agent):
    return json.dumps({"agent": agent})


def review(ok):
    return json.dumps({"supported": ok, "reason": "test"})


class TeamClient(FakeClient):
    """Also plays the guide agent: it calls the search tool with a prepared query."""
    query = "pause key"

    def ask_with_tools(self, system, question, tools, functions, schema=None):
        self.found = functions[tools[0]["name"]](query=self.query)
        return self.replies.pop(0)


def ask(*replies, question="A question", report=reports.parse(TEXT)):
    client = TeamClient(*replies)
    return AgentTeam(client, GuideSearch()).answer(question, report), client


class SearchTest(unittest.TestCase):
    def test_finds_the_right_passage(self):
        s = GuideSearch()
        for query, title in [("Which key pauses the mission?", "Mission keys"), ("night vision", "View keys"),
                             ("robots permission captain", "Who decides"), ("where is the report saved", "Mission report"),
                             ("How much battery is left?", "Robot battery"), ("take a screenshot", "Other keys")]:
            with self.subTest(query):
                self.assertTrue(next(iter(s.search(query).values())).startswith(title))

    def test_no_match_returns_nothing(self):
        self.assertEqual(GuideSearch().search("biryani recipe"), {})


class TeamTest(unittest.TestCase):
    def test_mission_question_goes_to_analyst_and_is_reviewed(self):
        r, client = ask(route("analyst"), GOOD, review(True))
        self.assertEqual((r.agent, r.reviewed), ("analyst", True))
        self.assertIn("02:41:16 AREA SECURED", client.prompts[2])

    def test_guide_uses_search_tool(self):
        source = next(iter(GuideSearch().search("pause key")))
        r, _ = ask(route("guide"), reply("Space pauses the mission.", [source]), review(True))
        self.assertEqual((r.agent, r.answer.text), ("guide", "Space pauses the mission."))

    def test_guide_cannot_name_a_passage_it_did_not_find(self):
        class Empty(TeamClient):
            query = "biryani"
        client = Empty(route("guide"), reply("Press P.", ["G1"]))
        self.assertEqual(AgentTeam(client, GuideSearch()).answer("q", None).answer.text, UNVERIFIED)

    def test_reviewer_can_block_an_answer(self):
        for verdict in (review(False), "broken", '{"supported": "yes"}'):
            with self.subTest(verdict):
                r, _ = ask(route("analyst"), GOOD, verdict)
                self.assertEqual((r.answer.text, r.answer.sources, r.reviewed), (UNVERIFIED, (), False))

    def test_other_topics_and_broken_routes_are_refused(self):
        for r in (route("none"), "broken", "[]", route("hacker")):
            with self.subTest(r):
                self.assertEqual(ask(r)[0].answer.text, OUT_OF_SCOPE)

    def test_no_report_yet(self):
        self.assertIn("no mission report", ask(route("analyst"), report=None)[0].answer.text)


if __name__ == "__main__":
    unittest.main()
