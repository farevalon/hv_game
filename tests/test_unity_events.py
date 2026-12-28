"""The Unity game's list of event names equals the events the C# rules emit (checked without a Unity Editor).

The same check as ``RunPlanTests.EventNamesAreTheOnesTheRulesEmit``, which runs only in Unity's CI job.
"""

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RULES = ROOT / "rules" / "HvGame.Rules" / "Runtime"
HUB = ROOT / "unity" / "Assets" / "Scripts" / "Run" / "GameEventHub.cs"


def test_unity_knows_every_event_of_the_rules() -> None:
    emitted = {"say", "sound"}  # raised by Say() and Sound()
    for file in RULES.glob("Game*.cs"):
        emitted |= set(re.findall(r'Emit\("([a-zA-Z]+)"', file.read_text(encoding="utf-8")))
    hub = HUB.read_text(encoding="utf-8")
    names = dict(re.findall(r'public const string (\w+) = "(\w+)";', hub))
    listed = re.search(r"All = new\[\]\s*\{(.*?)\}", hub, re.DOTALL)
    assert listed is not None
    known = [names[name] for name in re.findall(r"\w+", listed[1])]
    assert sorted(known) == sorted(emitted)
