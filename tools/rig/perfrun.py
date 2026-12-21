#!/usr/bin/env python3
"""Time the mod on the rig's loaded settlement: press its keys across the map, the scanner, the
HUD and the windows, and print how long each key's action and each screen's build took.

    python3 tools/rig/perfrun.py            the whole run
    python3 tools/rig/perfrun.py map hud    only those parts
    python3 tools/rig/perfrun.py --over 5   only what took 5 ms or more at its worst

Parts: map, big, scanner, hud, windows, panels, idle. Best on a busy town (tools/rig/busytown.py).
The game is left paused. Needs a debug build with the dev server.
"""
import sys, time, urllib.request, urllib.parse

PORT = 8781
G = "FarthestSight.Game.FfState.Manager"
HOME = 165


def post(path, body, **q):
    url = f"http://127.0.0.1:{PORT}{path}"
    if q:
        url += "?" + urllib.parse.urlencode(q)
    req = urllib.request.Request(url, data=body.encode(), method="POST")
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read().decode("utf-8", errors="replace")


def ev(code):
    out = post("/eval", code, settle=0)
    for _ in range(3):
        # The game's evaluator now and then fails on code it compiled a minute before.
        if "Internal compiler error" not in out:
            break
        time.sleep(1)
        out = post("/eval", code, settle=0)
    if "[compile]" in out or "[timeout]" in out or "[exception]" in out:
        sys.exit("eval failed: " + out.strip()[:400])
    return out.split("\nspoken")[0].replace("=> ", "", 1).strip()


def keys(*actions, pause=0.12):
    for action in actions:
        out = post("/input", action, settle=0)
        if "unknown action" in out:
            sys.exit(out.split("\n")[0])
        time.sleep(pause)


def jump(x, y):
    ev(f"FarthestSight.Map.SettlementMap.Cursor.JumpTo(new UnityEngine.Vector2Int({x},{y}), false)")
    time.sleep(0.1)


CURRENT = 'FarthestSight.Screens.ScreenManager.Current != null ? FarthestSight.Screens.ScreenManager.Current.Key : "none"'


def to_map():
    for _ in range(12):
        screen = ev(CURRENT)
        if screen == "settlement.map" and ev("FarthestSight.Map.SettlementMap.Screen.MapHasKeyboard") == "True":
            return
        keys("ui.back", pause=0.3)
        if ev(CURRENT) == screen and screen != "settlement.map":
            # A window that leaves Escape to the game (the knowledge tree) closes on the real key.
            post("/key", "Escape", settle=0)
            time.sleep(0.4)
    sys.exit("could not get back to the map: " + ev(CURRENT))


def part_map():
    for x, y in ((HOME, HOME), (HOME + 20, HOME - 14), (HOME - 40, HOME + 30), (100, 46), (40, 60)):
        jump(x, y)
        keys("map.cursor.right", "map.cursor.right", "map.cursor.up", "map.cursor.left", "map.cursor.down")
        keys("map.cursor.skipRight", "map.cursor.skipUp", "map.cursor.skipLeft", "map.cursor.skipDown", pause=0.3)
    keys("map.cursor.coordinates", "map.cell.fertility", "map.cell.groundwater", "map.cell.desirability", "map.cell.fruitTrees", "map.cell.grazing", "map.cell.goatGrazing", "map.cell.height", "hud.time", "hud.villagers", "hud.weather", "hud.resources")


def part_big():
    jump(HOME, HOME)
    for _ in range(4):
        keys("map.cursor.grow", pause=0.2)
        keys("map.cursor.right", "map.cursor.up", "map.cursor.left", "map.cursor.down", pause=0.3)
    keys("map.cursor.reset")


def part_scanner():
    jump(HOME, HOME)
    for _ in range(9):
        keys("map.scanner.category.next", pause=0.3)
        keys("map.scanner.subcategory.next", "map.scanner.item.next", "map.scanner.item.next", "map.scanner.instance.next",
             "map.scanner.instance.next", "map.scanner.distance", pause=0.2)
    keys("map.scanner.jump", "map.scanner.return", pause=0.3)


def part_hud():
    to_map()
    for _ in range(4):
        keys("ui.next", pause=0.7)  # past the idle rebuild
        keys("ui.down", "ui.down", "ui.up")
    to_map()


WINDOWS = ["town", "happiness", "policies", "professions", "items", "crops", "knowledge", "military", "report", "achievements", "tutorials"]


def part_windows():
    for name in WINDOWS:
        to_map()
        keys("window." + name, pause=1.2)  # the window opens, is read, and idles through a rebuild
        keys("ui.down", "ui.down", "ui.down", "ui.next", "ui.down", "ui.down", "ui.next", "ui.down", "ui.up", pause=0.15)
        time.sleep(0.7)
        keys("ui.back", pause=0.4)
    to_map()


def part_panels():
    # One building of each kind, by the game's list; Enter on its cell opens its panel.
    cells = ev(
        "var seen = new System.Collections.Generic.HashSet<string>(); var sb = new System.Text.StringBuilder();"
        f" foreach (var b in {G}.resourceManager.allBuildingsRO) {{ if (b != null && seen.Add(b.buildingDataRecordName)) {{"
        " var c = FarthestSight.Map.MapGrid.CellOf(b.transform.position);"
        " if (c.HasValue) { var v = c.Value; sb.Append(v.x).Append(\",\").Append(v.y).Append(\" \"); } } } sb.ToString()")
    for cell in cells.split():
        x, y = cell.split(",")
        to_map()
        jump(int(x), int(y))
        keys("panels.open", pause=1.2)
        keys("ui.activate", pause=0.6)  # a list of what is on the cell: the first of them
        keys("ui.down", "ui.down", "ui.next", "ui.down", "ui.next", "ui.down", "ui.next", "ui.down", pause=0.15)
        time.sleep(0.6)
    to_map()


def part_idle():
    # The tick's stages with the game running at its fastest, then paused again.
    to_map()
    ev(f"{G}.SetPaused(false); {G}.timeManager.SetTimeScale(3u); FarthestSight.Dev.AllocMeter.Start()")
    time.sleep(20)
    print(ev(f"FarthestSight.Dev.AllocMeter.Stop(); {G}.SetPaused(true); FarthestSight.Dev.AllocMeter.Report()"))


PARTS = {"map": part_map, "big": part_big, "scanner": part_scanner, "hud": part_hud, "windows": part_windows,
         "panels": part_panels, "idle": part_idle}


def main():
    args = sys.argv[1:]
    over = 0.0
    if "--over" in args:
        at = args.index("--over")
        over = float(args[at + 1])
        del args[at:at + 2]
    parts = args or list(PARTS)
    for name in parts:
        if name not in PARTS:
            sys.exit(__doc__)
    ev(f"{G}.SetPaused(true)")
    ev("FarthestSight.Dev.PieceTimes.Reset()")
    for name in parts:
        PARTS[name]()
        print("ran", name, flush=True)
    print(ev(f"FarthestSight.Dev.PieceTimes.Report({over})"))


main()
