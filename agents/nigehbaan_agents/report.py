"""Reads a mission report saved by the game and gives every line an id."""
import re
from dataclasses import dataclass
from pathlib import Path

GAME_LOG_LIMIT = 80  # the game keeps only this many events, so a full log has lost its start


class ReportError(Exception):
    pass


@dataclass(frozen=True)
class MissionReport:
    lines: dict  # "S1" -> summary line, "E1" -> event line

    @property
    def log_may_be_cut(self):
        return sum(k.startswith("E") for k in self.lines) >= GAME_LOG_LIMIT

    def as_text(self):
        return "\n".join(f"[{k}] {v}" for k, v in self.lines.items())


def parse(text):
    if "MISSION REPORT" not in text or "EVENT LOG" not in text:
        raise ReportError("This is not a NIGEHBAAN mission report.")
    head, log = text.split("EVENT LOG", 1)
    lines, unit = {}, 0
    for raw in head.splitlines():
        if ":" in raw and not raw.startswith("Generated"):
            unit += 1
            lines[f"S{unit}"] = re.sub(r"\s+", " ", raw).strip()
    events = [e.strip() for e in log.splitlines() if re.match(r"\s*\d\d:\d\d:\d\d\s", e)]
    if not events:
        raise ReportError("The report has no events.")
    lines.update({f"E{i}": re.sub(r"\s+", " ", e) for i, e in enumerate(events, 1)})
    return MissionReport(lines)


def load(path):
    try:
        return parse(Path(path).read_text(encoding="utf-8-sig"))
    except (OSError, UnicodeDecodeError) as e:
        raise ReportError(f"Could not read the report: {path}") from e


def newest(folder):
    found = sorted(Path(folder).glob("NIGEHBAAN_Report_*.txt"))
    if not found:
        raise ReportError(f"No mission report in {folder}. Finish a mission first.")
    return found[-1]
