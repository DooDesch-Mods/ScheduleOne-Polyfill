"""Walk the main menu card and the list behind it through every state, with a screenshot of each.

Checks (PASS/FAIL each):
  card    - the card builds
  hover   - it takes the highlight
  click   - its own click handler opens the list
  escape  - the game's Escape handling closes the list and leaves the menu screen under it as it was
  long    - a list longer than the window opens and scrolls to its end
  fine    - the state without groups opens
  close   - every opened list closes again
  clean   - no [card] line is a warning or an error
What it cannot check: the pointer. Hover, click, wheel, dragging, clicking beside the list and the click sound need a hand.

Needs a Debug Polyfill and a game in the main menu:

    pwsh -File Workspace/tools/session/session.ps1 -Build Polyfill -Save 0 -NoApp
    python -I tests/menu_card_check.py --slot mptest
"""
import argparse
import os
import re
import sys
import time

sys.path.insert(0, os.environ.get("S1_BRIDGE", r"F:\Projects\Mods\Schedule1\Workspace\tools\bridge"))
import s1  # noqa: E402

# Mod log lines carry emoji; the Windows console code page cannot print them.
sys.stdout.reconfigure(encoding="utf-8", errors="replace")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--slot", default=os.environ.get("S1_SLOT"), required=not os.environ.get("S1_SLOT"))
    a = p.parse_args()

    g = s1.Game(a.slot)
    scene = g.health().get("scene")
    if scene != "Menu":
        print("FAIL setup: the game is in %s, this needs the main menu" % scene)
        return 2

    failed = 0
    seen = []

    def send(command, settle=0.6):
        """Run it, let the animation finish, and return the [card] lines it wrote."""
        before = len(g.log("[card]", 100000))
        g.run(command)
        time.sleep(settle)
        lines = g.log("[card]", 100000)[before:]
        seen.extend(lines)
        return lines

    def check(name, lines, pattern):
        nonlocal failed
        ok = any(re.search(pattern, line) for line in lines)
        failed += not ok
        print("%s %s: %s" % ("PASS" if ok else "FAIL", name, lines[-1] if lines else "no [card] line"))

    def shot(name):
        print("  shot %s: %s" % (name, g.shot()))

    check("card", send("polyfillcard", 2.5), r"\[card\] shown:")
    shot("card at rest")
    check("hover", send("polyfillcard hover on"), r"\[card\] hover on")
    shot("card highlighted")
    check("click", send("polyfillcard click"), r"\[card\] list open:")
    shot("list with this machine's mods")

    lines = send("polyfillcard escape")
    check("escape closes", lines, r"\[card\] list closed \(escape\)")
    screens = [m for m in (re.search(r"screen before (.+), after (.+)\.$", line) for line in lines) if m]
    same = bool(screens) and screens[-1].group(1) == screens[-1].group(2)
    failed += not same
    print("%s escape stays in the list: %s" % ("PASS" if same else "FAIL",
                                              screens[-1].group(0) if screens else "no menu screen line"))
    shot("menu after Escape")

    check("long", send("polyfillcard open long"), r"\[card\] list open: 20 repaired, 12 might work")
    shot("long list, top")
    check("long scrolls", send("polyfillcard scroll 100", 1.0), r"\[card\] list scrolls to [1-9]\d* of [1-9]")
    send("polyfillcard hover close")
    shot("long list, end, close button highlighted")
    check("long closes", send("polyfillcard close"), r"\[card\] list closed \(console\)")

    check("fine", send("polyfillcard open fine"), r"\[card\] list open: 0 repaired, 0 might work")
    shot("nothing to repair")
    check("fine closes", send("polyfillcard close"), r"\[card\] list closed \(console\)")

    noisy = [line for line in seen if re.search(r"dropped|could not|no click sound|not found|failed|not take", line)]
    failed += bool(noisy)
    print("%s clean: %s" % ("FAIL" if noisy else "PASS", noisy[0] if noisy else "no warning from the card"))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
