"""Finds the guide passages that best match a question (the retrieval part of RAG).

Uses BM25 keyword ranking, so it needs no key, no network and no extra package.
"""
import math
import re
from collections import Counter
from pathlib import Path

FOLDER = Path(__file__).resolve().parents[1] / "knowledge"
STOP = set("a an and are as at be by can do does for how i in is it me my of on or the to what when which who why with".split())


def words(text):
    # a simple plural rule, so "robots" also finds "robot"
    return [w[:-1] if len(w) > 3 and w.endswith("s") else w
            for w in re.findall(r"[a-z0-9]+", text.lower()) if w not in STOP]


class GuideSearch:
    def __init__(self, folder=FOLDER):
        self.passages = {}
        for path in sorted(Path(folder).glob("*.md")):
            for part in path.read_text(encoding="utf-8").split("\n## ")[1:]:
                title, body = part.split("\n", 1)
                self.passages[f"G{len(self.passages) + 1}"] = f"{title.strip()}: {' '.join(body.split())}"
        self._counts = {k: Counter(words(v)) for k, v in self.passages.items()}
        self._average = sum(map(lambda c: sum(c.values()), self._counts.values())) / max(1, len(self._counts))

    def search(self, query, limit=3):
        """Returns {id: passage}, best first. Empty if nothing matches."""
        n, scores = len(self._counts), {}
        for w in set(words(query)):
            having = [k for k, c in self._counts.items() if w in c]
            rare = math.log(1 + (n - len(having) + 0.5) / (len(having) + 0.5))
            for k in having:
                f, size = self._counts[k][w], sum(self._counts[k].values())
                scores[k] = scores.get(k, 0) + rare * f * 2.5 / (f + 1.5 * (0.25 + 0.75 * size / self._average))
        return {k: self.passages[k] for k in sorted(scores, key=scores.get, reverse=True)[:limit]}
