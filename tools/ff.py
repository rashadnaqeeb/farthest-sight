#!/usr/bin/env python3
"""Dev-loop client for Farthest Sight. Talks to the mod's dev server on the test rig.
It never takes focus and never touches the owner's own copy of the game.

  ff.py status                      running, hung, crashed or stopped, and why
  ff.py launch [--build]            (build,) deploy, launch the rig and wait for the dev server
  ff.py deploy [--full]             build and deploy; the module alone hot-reloads
  ff.py stop
  ff.py health | game | module | state
  ff.py speech [--since N] [--wait MS]
  ff.py log [--since N] [--grep TEXT]
  ff.py key DownArrow Enter         real key presses, Input System names; Ctrl+M for chords
  ff.py input ui.down [...]         mod actions
  ff.py type "some text"
  ff.py eval 'C# expression'        or - to read the code from stdin
  ff.py wait 'C# bool' [--timeout MS]
  ff.py graph | gui [--path NAME] [--all]
  ff.py shot [out.png]
  ff.py continue                    press Continue on the main menu
  ff.py reload

Every action prints what was spoken after it, so one call both acts and listens.
"""
import argparse
import os
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RIG = os.environ.get("FF_RIG", os.path.expanduser("~/ff-rig"))
PORT = int(os.environ.get("FS_DEV_PORT", "8781"))
GAME_DIR = os.path.join(RIG, "game")
SAVES = os.path.join(RIG, "compatdata/1044720/pfx/drive_c/users/steamuser/AppData/LocalLow/Crate Entertainment/Farthest Frontier")
PLAYER_LOG = os.path.join(SAVES, "Player.log")
MELON_LOG = os.path.join(GAME_DIR, "MelonLoader", "Latest.log")


def request(path, body=None, timeout=30):
    data = body.encode("utf-8") if body is not None else None
    req = urllib.request.Request(f"http://127.0.0.1:{PORT}{path}", data=data, method="POST" if data is not None else "GET")
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read().decode("utf-8", errors="replace")


def call(path, body=None, timeout=30):
    try:
        return request(path, body, timeout)
    except urllib.error.HTTPError as e:
        return e.read().decode("utf-8", errors="replace")
    except OSError as e:
        sys.exit(f"dev server unreachable ({e}); {verdict()[0]}")


def q(**kw):
    kw = {k: v for k, v in kw.items() if v is not None and v is not False}
    return "?" + urllib.parse.urlencode(kw, quote_via=urllib.parse.quote) if kw else ""


def rig_pids():
    out = subprocess.run(["pgrep", "-f", "Farthest Frontier.exe"], capture_output=True, text=True).stdout.split()
    pids = []
    for pid in out:
        cmd = subprocess.run(["ps", "-o", "command=", "-p", pid], capture_output=True, text=True).stdout
        if RIG in cmd:
            pids.append(pid)
    return pids


def tail(path, n=4000):
    try:
        with open(path, "rb") as f:
            f.seek(0, 2)
            size = f.tell()
            f.seek(max(0, size - n))
            return f.read().decode("utf-8", errors="replace")
    except OSError:
        return ""


def crash_sign():
    """The line in the game's logs that says it crashed, or None."""
    for path in (PLAYER_LOG, MELON_LOG):
        text = tail(path, 20000)
        for marker in ("Crash!!!", "Fatal error", "Unhandled exception", "Native Crash Reporting"):
            at = text.rfind(marker)
            if at >= 0:
                return f"{os.path.basename(path)}: " + text[at:at + 200].splitlines()[0]
    return None


def verdict():
    """(one line, code): 0 running, 1 hung, 2 crashed, 3 stopped, 4 starting."""
    pids = rig_pids()
    if not pids:
        sign = crash_sign()
        return (f"crashed: {sign}", 2) if sign else ("stopped", 3)
    try:
        health = request("/health", timeout=5)
        first = health.splitlines()[0] if health else "up"
        return (f"running: {first}", 0)
    except urllib.error.HTTPError:
        return ("running", 0)
    except (TimeoutError, OSError) as e:
        if "refused" in str(e).lower():
            return ("starting: the game is up, the dev server is not yet", 4)
        return (f"hung: the game is running but the dev server did not answer in 5 seconds ({e})", 1)


def sh(*args):
    r = subprocess.call(args, cwd=ROOT)
    if r != 0:
        sys.exit(r)


def build():
    env = dict(os.environ, DOTNET_ROOT=os.path.expanduser("~/.dotnet"))
    dotnet = os.path.expanduser("~/.dotnet/dotnet")
    for proj in ("host/FarthestSight.csproj", "module/FarthestSight.Module.csproj"):
        r = subprocess.run([dotnet, "build", proj, "-c", "Debug", "-nologo", "-v", "q"], cwd=ROOT, env=env,
                           capture_output=True, text=True)
        if r.returncode != 0:
            print(r.stdout[-4000:])
            sys.exit("build failed")


def cmd_status(a):
    line, code = verdict()
    print(line)
    sys.exit(code)


def cmd_launch(a):
    if a.build:
        build()
        sh("sh", "tools/rig/deploy.sh", RIG)
    sh("sh", "tools/rig/launch.sh", RIG)


def cmd_deploy(a):
    build()
    if a.full or not rig_pids():
        sh("sh", "tools/rig/deploy.sh", RIG)
    else:
        sh("sh", "tools/rig/deploy.sh", RIG, "--module-only")
        print(call("/reload", ""), end="")


def cmd_stop(a):
    sh("sh", "tools/rig/stop.sh", RIG)


def cmd_speech(a):
    print(call("/speech" + q(since=a.since, wait=a.wait), timeout=max(30, (a.wait or 0) / 1000 + 10)), end="")


def cmd_log(a):
    print(call("/log" + q(since=a.since, grep=a.grep)), end="")


def cmd_eval(a):
    code = sys.stdin.read() if a.code == "-" else a.code
    print(call("/eval", code, timeout=60), end="")


def cmd_wait(a):
    print(call("/wait" + q(timeout=a.timeout), a.code, timeout=a.timeout / 1000 + 10), end="")


def cmd_shot(a):
    out = a.out or os.path.join(ROOT, "build", "shot.png")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    try:
        with urllib.request.urlopen(f"http://127.0.0.1:{PORT}/screenshot", timeout=30) as r:
            data = r.read()
    except OSError as e:
        sys.exit(f"dev server unreachable ({e})")
    with open(out, "wb") as f:
        f.write(data)
    print(out)


def simple(path, method="GET"):
    def run(a):
        print(call(path, "" if method == "POST" else None), end="")
    return run


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="command", required=True)
    sub.add_parser("status").set_defaults(run=cmd_status)
    c = sub.add_parser("launch"); c.add_argument("--build", action="store_true"); c.set_defaults(run=cmd_launch)
    c = sub.add_parser("deploy"); c.add_argument("--full", action="store_true"); c.set_defaults(run=cmd_deploy)
    sub.add_parser("stop").set_defaults(run=cmd_stop)
    for name, path in (("health", "/health"), ("game", "/game"), ("module", "/module"), ("state", "/state")):
        sub.add_parser(name).set_defaults(run=simple(path))
    for name, path in (("continue", "/continue"), ("reload", "/reload")):
        sub.add_parser(name).set_defaults(run=simple(path, "POST"))
    c = sub.add_parser("speech"); c.add_argument("--since", type=int); c.add_argument("--wait", type=int); c.set_defaults(run=cmd_speech)
    c = sub.add_parser("log"); c.add_argument("--since", type=int); c.add_argument("--grep"); c.set_defaults(run=cmd_log)
    c = sub.add_parser("key"); c.add_argument("keys", nargs="+")
    c.set_defaults(run=lambda a: print(call("/key", " ".join(a.keys)), end=""))
    c = sub.add_parser("input"); c.add_argument("actions", nargs="+")
    c.set_defaults(run=lambda a: print(call("/input", " ".join(a.actions)), end=""))
    c = sub.add_parser("type"); c.add_argument("text")
    c.set_defaults(run=lambda a: print(call("/type", a.text), end=""))
    c = sub.add_parser("eval"); c.add_argument("code"); c.set_defaults(run=cmd_eval)
    c = sub.add_parser("wait"); c.add_argument("code"); c.add_argument("--timeout", type=int, default=10000); c.set_defaults(run=cmd_wait)
    c = sub.add_parser("graph"); c.set_defaults(run=lambda a: print(call("/graph"), end=""))
    c = sub.add_parser("gui"); c.add_argument("--path"); c.add_argument("--all", action="store_true"); c.add_argument("--depth", type=int)
    c.set_defaults(run=lambda a: print(call("/gui" + q(path=a.path, all="1" if a.all else None, depth=a.depth)), end=""))
    c = sub.add_parser("shot"); c.add_argument("out", nargs="?"); c.set_defaults(run=cmd_shot)
    a = p.parse_args()
    a.run(a)


if __name__ == "__main__":
    main()
