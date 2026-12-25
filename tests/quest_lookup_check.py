"""A quest without a title must not break the game's quest lookup. Debug build of Polyfill, a save loaded.
Run through session.ps1 -Check: python -I tests/quest_lookup_check.py"""
import os
import pathlib
import subprocess
import sys

S1 = pathlib.Path(__file__).resolve().parents[2] / "Workspace" / "tools" / "bridge" / "s1.py"
SLOT = os.environ["S1_SLOT"]


def s1(*args):
    p = subprocess.run([sys.executable, "-I", str(S1), "--slot", SLOT, *args], capture_output=True, text=True, encoding="utf8", errors="replace")
    return p.stdout + p.stderr


# The Debug table's command; the game's own lookup runs inside it with the broken quest first in the list.
print(s1("run", "polyfillquest"))
print(s1("run", "setqueststate zzz_probe active"))
log = s1("log", "-n", "4000")
checks = {
    "the lookup finds a quest behind the untitled one": "-> found" in log,
    "the untitled quest is named once": log.count("has no localized title") == 1,
    "no quest lookup threw": "quest-lookup check" in log and " threw " not in log,
}
for name, ok in checks.items():
    print("PASS" if ok else "FAIL", name)
print("\n".join(l[:220] for l in log.splitlines() if "quest-lookup" in l))
sys.exit(0 if all(checks.values()) else 1)
