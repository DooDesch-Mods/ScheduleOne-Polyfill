"""Check the Polyfill button in both menus and the report it writes.

Two runs on the same slot, so the second one reads what the first one left behind:

    pwsh -File Workspace/tools/session/session.ps1 -Build <Polyfill> -Save 0 -NoApp -Check <this folder>/create_report_menu.py
    pwsh -File Workspace/tools/session/session.ps1 -Build <Polyfill> -Slot <same> -NoApp -Check <this folder>/create_report_world.py

Needs a Debug Polyfill. The clipboard's text is put back afterwards; the Explorer windows it opens are closed.
Prints PASS or FAIL per check.
"""
import getpass
import os
import platform
import re
import subprocess
import sys
import time

sys.path.insert(0, os.environ.get("S1_BRIDGE", r"F:\Projects\Mods\Schedule1\Workspace\tools\bridge"))
import s1  # noqa: E402

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

FAULTED = "ScheduleMCP"
results = []


def check(name, ok, detail=""):
    results.append(bool(ok))
    print(("PASS " if ok else "FAIL ") + name + ("  - " + str(detail).strip().replace("\n", " | ")[:300] if detail else ""), flush=True)


def powershell(script, exe="pwsh", stdin=None):
    p = subprocess.run([exe, "-NoProfile", "-STA", "-Command", script] if exe == "powershell.exe" else [exe, "-NoProfile", "-Command", script],
                       capture_output=True, text=True, input=stdin, encoding="utf-8", errors="replace", timeout=30)
    return (p.stdout or "").strip()


class Run:
    def __init__(self):
        self.g = s1.Game(os.environ["S1_SLOT"])
        root = str(self.g.log_path()).split(os.sep + "MelonLoader")[0]
        self.folder = os.path.join(root, "UserData", "Polyfill")
        self.seen = []
        self.clip = powershell("Get-Clipboard -Raw")

    def log(self):
        return self.g.log("[", 100000)

    def send(self, command, settle=1.0):
        before = len(self.log())
        self.g.run(command)
        time.sleep(settle)
        lines = [l for l in self.log()[before:] if re.search(r"\[(card|entry|report)\]", l)]
        self.seen.extend(lines)
        return lines

    def expect(self, name, command, pattern, settle=1.0):
        lines = self.send(command, settle)
        check(name, any(re.search(pattern, l) for l in lines), lines[-1] if lines else "no line")
        return lines

    def shot(self, label):
        print("  shot %s: %s" % (label, self.g.shot()), flush=True)

    def file(self, name):
        path = os.path.join(self.folder, name)
        if not os.path.exists(path):
            return ""
        with open(path, encoding="utf-8-sig", errors="replace") as f:
            return f.read()

    def delivered(self, name, label):
        """The list's sentence, the clipboard, the Explorer window and the file behind one button press."""
        path = os.path.join(self.folder, name)
        check(label + ": file written", os.path.exists(path), path)
        clip = powershell("(Get-Clipboard -Format FileDropList).FullName", "powershell.exe")
        check(label + ": the file is on the clipboard", os.path.normcase(clip) == os.path.normcase(path), clip)
        time.sleep(2)
        closed = powershell("$n = 0; foreach ($w in @((New-Object -ComObject Shell.Application).Windows())) { "
                            "if ($w.Document.Folder.Self.Path -eq '" + self.folder.replace("'", "''") + "') { $n++; $w.Quit() } }; $n")
        check(label + ": the folder was open in Explorer", closed.isdigit() and int(closed) >= 1, "windows closed: " + closed)
        return self.file(name)

    def clean(self, body, label, player=""):
        # The mod list names public authors, who can share their name with this PC.
        body = body.split("## Mods")[0]
        for what, word in (("Windows user", getpass.getuser()), ("PC name", platform.node()), ("player name", player)):
            if len(word) >= 3:
                check(label + ": no " + what, not re.search(r"(?<!\w)" + re.escape(word) + r"(?!\w)", body, re.I))
        hit = re.search(r"(?<![A-Za-z])[A-Za-z]:[\\/]|\\Users\\|7656119\d{10}", body)
        check(label + ": no drive path, user folder or Steam id", not hit, body[max(0, hit.start() - 80):hit.end() + 80] if hit else "")

    def finish(self):
        noisy = [l for l in self.seen if re.search(r"could not|dropped|failed|not take", l)]
        check("no warning from card, button or report", not noisy, noisy[0] if noisy else "")
        if self.clip:
            powershell("$input | Set-Clipboard", stdin=self.clip)
        print("%d of %d passed" % (sum(results), len(results)))
        return 0 if results and all(results) else 1
