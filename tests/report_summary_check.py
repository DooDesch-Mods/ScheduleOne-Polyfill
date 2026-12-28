"""Check what the report says at the top and how it groups errors, in one game start.

    pwsh -File Workspace/tools/session/session.ps1 -Build <Polyfill> -Save 5 -NoApp -Check <this file>

Needs a Debug Polyfill, ScheduleMCP and Sideload. `polyfillexport` writes the report, so the clipboard is left alone.
"""
import os
import re
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from create_report_check import Run, check  # noqa: E402

MUCH, ONCE = "ScheduleMCP", "Sideload"


def part(body, title):
    found = re.search(r"^## " + re.escape(title) + r"$(.*?)(?=^## |\Z)", body, re.M | re.S)
    return found.group(1) if found else ""


def main():
    r = Run()
    r.clip = ""
    time.sleep(3)
    lines = r.send("polyfillcard fault " + MUCH)
    named = re.search(r"fault names player '(.*)'", lines[0]) if lines else None
    for _ in range(2):
        r.send("polyfillcard fault " + MUCH)
    r.send("polyfillcard fault " + ONCE)
    r.send("polyfillexport", 2)
    body = r.file("polyfill-report.txt")

    summary = part(body, "Summary")
    print(summary.strip())
    check("count of mods that threw", re.search(r"^- 2 of \d+ mods threw errors this session", summary, re.M))
    check("the mod with most errors comes first, with type, count and frame",
          re.search(r"threw errors this session\s*\n- %s [\d.]+[^:]*: InvalidOperationException 3x, first in [\w.]+\.Machine\.Refresh\s*$" % MUCH, summary, re.M))
    check("the second mod has its own line", re.search(r"^- %s [^:]+: InvalidOperationException 1x" % ONCE, summary, re.M))
    check("last session line", re.search(r"^- Last session: ", summary, re.M))

    errors = part(body, "Errors this session")
    heads = re.findall(r"^### (.+?)\s*$", errors, re.M)
    check("errors grouped, most first, with author", len(heads) >= 2 and heads[0].startswith(MUCH) and " by " in heads[0]
          and heads[1].startswith(ONCE), heads)
    rest = [i for i, h in enumerate(heads) if h in ("game", "MelonLoader")]
    check("game and MelonLoader last", not rest or rest == list(range(len(heads) - len(rest), len(heads))), heads)

    check("mode line", re.search(r"^Mode +(solo|co-op, (host|guest), \d+ players)\s*$", part(body, "Game"), re.M), part(body, "Game"))
    table = part(body, "Mods")
    check("mod table", "| name | version | author | type | file | Polyfill |" in table
          and re.search(r"^\| %s \| [^|]+ \| [^|]+ \| mod \| %s\.dll \| \w+ \|" % (ONCE, ONCE), table, re.M), table)
    # Mod authors and namespaces are public and can equal this PC's name.
    text = re.sub(r"^(###| +at ).*$|, first in \S+", "", body, flags=re.M)
    r.clean(text, "report", named.group(1) if named else "")
    return r.finish()


if __name__ == "__main__":
    sys.exit(main())
