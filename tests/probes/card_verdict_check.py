"""Which mods the main menu card calls "not fully fixed", for a slot running at the main menu.

    session.ps1 -Slot <slot> -KeepSlot -Save 0 -NoApp -Check tests/probes/card_verdict_check.py

PASS when the card counts no mod as not fully fixed. The slot is meant to hold mods that only clone a piece
of the game's interface (Mod Manager & Phone App) or guard a removed type themselves (RVRepairVan).
"""

import os
import re
import sys
import time
from pathlib import Path

ROOT = next(p for p in Path(__file__).resolve().parents if (p / "Workspace").is_dir())
slot = os.environ["S1_SLOT"]
game = ROOT / ("_MPTest" + slot.replace("mptest", "")) / "Schedule I"
log = game / "MelonLoader" / "Latest.log"
line = None
for _ in range(60):
    found = re.findall(r"\[card\] shown: .*", log.read_text(encoding="utf-8", errors="replace"))
    if found:
        line = found[-1]
        break
    time.sleep(2)

report = game / "UserData" / "Polyfill" / "last-run.txt"
for row in report.read_text(encoding="utf-8", errors="replace").splitlines():
    if row.startswith("M|"):
        cells = row.split("|")
        print(f"report: {cells[3]} {cells[4]} -> {cells[6]}")

if line is None:
    print("FAIL: no [card] shown line in", log)
    sys.exit(1)
print(line)
ok = " 0 not fully fixed" in line
print("PASS" if ok else "FAIL", "- card counts no mod as not fully fixed")
sys.exit(0 if ok else 1)
