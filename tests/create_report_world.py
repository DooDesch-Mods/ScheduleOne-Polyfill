"""Pause menu half of create_report_check.py, which says how to run both. Runs after the menu half."""
import os
import re
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from create_report_check import FAULTED, Run, check  # noqa: E402


def part(body, title):
    found = re.search(r"^## " + re.escape(title) + r"$(.*?)(?=^## |\Z)", body, re.M | re.S)
    return found.group(1) if found else ""


def main():
    r = Run()
    time.sleep(3)
    r.shot("world, not paused")
    r.expect("button shows when paused", "polyfillcard pause", r"button shown \(pause menu\)")
    r.shot("pause menu with the button")
    lines = r.expect("fault is logged", "polyfillcard fault " + FAULTED, r"fault names player")
    named = re.search(r"fault names player '(.*)'", lines[0]) if lines else None
    player = named.group(1) if named else ""
    check("the game names a player", len(player) >= 3, player)

    r.expect("button opens the list", "polyfillcard entry", r"list open: .* [1-9]\d* with errors")
    r.shot("list in the pause menu")
    r.expect("single report", "polyfillcard report " + FAULTED, r"list says: Report copied", 3)
    name = next((f for f in os.listdir(r.folder) if f.lower().startswith("polyfill-report-")), "missing")
    single = r.delivered(name, "single")
    r.shot("list after the single report")
    check("single report is named for the mod", single.startswith("Polyfill report for "), single[:80])
    owners = re.findall(r"^--- (.+?)   x\d+", single, re.M)
    check("single report holds that mod's errors only", owners and all(FAULTED.lower() in o.lower() for o in owners), owners)
    check("single report holds the whole mod list", len(part(single, "Mods").strip().splitlines()) >= 2, part(single, "Mods"))
    r.clean(single, "single", player)

    r.expect("Create report", "polyfillcard report", r"list says: Report copied", 3)
    body = r.delivered("polyfill-report.txt", "all")
    check("last session's error survived the restart", "test fault reading" in part(body, "Errors last session"),
          part(body, "Errors last session")[:200])
    r.clean(body, "all", player)

    share = r.send("polyfillshare", 2)
    text = "\n".join(r.log()[-400:])
    check("the shared document holds no message", not re.search(r"\bE\|.*test fault", text), share[-1:] or "")

    lines = r.expect("escape closes the list only", "polyfillcard escape", r"list closed \(escape\)")
    screens = [m for m in (re.search(r"screen before (.+), after (.+)\.$", l) for l in lines) if m]
    check("the pause menu stays", screens and screens[-1].group(1) == screens[-1].group(2), screens[-1].group(0) if screens else "")
    check("the button stays", not any("button hidden" in l for l in lines))
    r.shot("pause menu after Escape")
    r.expect("button goes with the pause menu", "polyfillcard resume", r"button hidden")
    return r.finish()


if __name__ == "__main__":
    sys.exit(main())
