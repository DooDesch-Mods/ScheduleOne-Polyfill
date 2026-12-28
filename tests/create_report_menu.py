"""Main menu half of create_report_check.py, which says how to run both."""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from create_report_check import FAULTED, Run, check  # noqa: E402


def main():
    r = Run()
    time.sleep(3)
    check("button is in the main menu", any("Polyfill button shown (main menu)" in l for l in r.log()))
    r.shot("main menu with the button")

    r.expect("fault is logged", "polyfillcard fault " + FAULTED, r"fault names player")
    r.expect("button opens the list", "polyfillcard entry", r"list open: .* [1-9]\d* with errors")
    r.shot("list in the main menu")
    r.expect("Create report", "polyfillcard report", r"list says: Report copied\. Paste it in Discord with Ctrl\+V\.", 3)
    body = r.delivered("polyfill-report.txt", "all")
    r.shot("list after Create report")
    for head in ("## Summary", "## Game", "## Errors this session", "## What Polyfill found", "## Errors last session", "## Mods"):
        check("report has " + head, head in body)
    check("the error's message is in it", "test fault reading" in body)
    r.clean(body, "all")

    r.expect("escape closes the list", "polyfillcard escape", r"list closed \(escape\)")

    time.sleep(6)
    check("errors are on disk while the game runs", "test fault reading" in r.file("errors.txt"))
    return r.finish()


if __name__ == "__main__":
    sys.exit(main())
