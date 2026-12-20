#!/usr/bin/env python3
"""Grow the rig's loaded settlement into a busy town, to test the mod's speed against.

It drives the mod's own placing through the dev server, with the game's free-building switch on,
so every building, field and tree goes in the way a player's would. Run it on the rig only, with
a settlement loaded whose save has free buildings switched on:

    python3 tools/rig/busytown.py setup buildings save fruit fields villagers=500 save

Steps, each optional and in the order given:
  setup          pause, no starvation, buildings finish at once, the whole map explored
  buildings[=N]  N by N lots (26 by default) round the town centre, two homes in three
  fruit          rows of apple trees south of the town
  fields         crop fields west and east of the town
  roads[=N]      dirt roads in the gaps between the middle N by N lots (18 by default)
  villagers=N    N more villagers at the town centre
  save           the game's autosave, which Continue on the main menu then loads

The game stays paused throughout: a settlement left running on the rig starves.
"""
import sys, time, urllib.request, urllib.parse

PORT = 8781
G = "FarthestSight.Game.FfState.Manager"
HOME = 165  # the town centre's cell on the rig's medium map, both ways
PITCH = 7

WORK = ["Storehouse", "StorageDepot", "RootCellar", "Granary", "SmokeHouse", "Well", "MarketBuilding", "HealersHouse",
        "School", "Pub", "Shrine", "Theater", "Bakery", "BasketShop", "BlacksmithForge", "Brewery", "Brickyard",
        "CandleShop", "CobblerShop", "CooperBuilding", "FletcherBuilding", "Foundry", "FurnitureWorkshop", "Glassmaker",
        "PotterBuilding", "PreservistBuilding", "SoapShop", "Tannery", "WeaverBuilding", "Windmill", "SawPit",
        "WoodCutterBuilding", "CharcoalKiln", "Barn", "ChickenCoop", "GoatBarn", "Stockyard", "CompostYard", "Apiary",
        "ArboristBuilding", "HunterBuilding", "ForagerShack", "WorkCamp", "RatCatcherBuilding", "Library", "Temple",
        "TradingPost", "Armory", "Barracks", "TowerLookout", "Cheesemaker", "PaperMill", "BookBinder", "ApothecaryShop",
        "GuildHall", "Treasury", "WagonShop", "Stable", "SmallPark", "MediumPlaza", "LargeStatue", "Deco_GazeboPlaza"]


def post(path, body, **q):
    url = f"http://127.0.0.1:{PORT}{path}"
    if q:
        url += "?" + urllib.parse.urlencode(q)
    req = urllib.request.Request(url, data=body.encode(), method="POST")
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read().decode("utf-8", errors="replace")


def ev(code):
    out = post("/eval", code, settle=0)
    if "[compile]" in out or "[timeout]" in out or "[exception]" in out:
        sys.exit("eval failed: " + out.strip()[:400])
    return out.split("\nspoken")[0].replace("=> ", "", 1).strip()


def jump(x, y):
    ev(f"FarthestSight.Map.SettlementMap.Cursor.JumpTo(new UnityEngine.Vector2Int({x},{y}), false)")
    time.sleep(0.15)


def key(keys):
    out = post("/key", keys, settle=0)
    if out.startswith("["):
        sys.exit("key failed: " + out.strip()[:400])
    time.sleep(0.1)


def act(action):
    post("/input", action, settle=0)
    time.sleep(0.1)


def stat():
    return ev(f'var r = {G}.resourceManager; "buildings " + r.allBuildingsRO.Count + ", fields " + r.cropFieldsRO.Count'
              f' + ", fruit trees " + r.fruitTreeResourceInstancesRO.Count + ", villagers " + r.villagersRO.Count')


def setup():
    if ev("SettingsManager.cstmEnableFreeBuildings") != "True":
        sys.exit("the loaded settlement does not have free buildings switched on")
    ev(f"var g = {G}; g.villagerManager.starvationAndExposureEnabled = false; CheatManager.waiveMinWorkForFreeBuildings = true;"
       " FOWSystem.instance.revealCompletely = true; g.SetPaused(false);")
    time.sleep(6)  # the fog clears over a few running frames
    ev(f"{G}.SetPaused(true)")


def buildings(side):
    lots = [(HOME + i * PITCH, HOME + j * PITCH) for i in range(-side // 2, side // 2) for j in range(-side // 2, side // 2)]
    lots.sort(key=lambda p: abs(p[0] - HOME) + abs(p[1] - HOME))
    current, work = None, 0
    for n, (x, y) in enumerate(lots):
        ident = "Shelter"
        if n % 3 == 2:
            ident = WORK[work % len(WORK)]
            work += 1
        if ident != current:
            ev(f"{G}.inputManager.ExitBuildingPlacement()")
            time.sleep(0.1)
            ev(f'{G}.inputManager.BeginBuildingPlacement("{ident}", true, 1)')
            time.sleep(0.15)
            current = ident
        jump(x, y)
        act("map.place.place")
        if n % 100 == 99:
            print(" ", n + 1, "lots tried,", stat(), flush=True)
    ev(f"{G}.inputManager.ExitBuildingPlacement()")


def fruit():
    ev(f'{G}.inputManager.BeginBuildingPlacement("FruitTreeApple", true, 1)')
    time.sleep(0.3)
    for y in range(40, 58, 3):
        for x in range(80, 250, 3):
            jump(x, y)
            act("map.place.place")
    ev(f"{G}.inputManager.ExitBuildingPlacement()")


def fields():
    ev(f'{G}.inputManager.BeginResizeablePlacement(ConstructionType.CONSTRUCT, "CropField", true, null)')
    time.sleep(0.3)
    placing = "var s = FarthestSight.Game.FfState.FindInputState<Input_PlaceResizeable>(); s != null && s.isPlacing"
    for x in (30, 42, 54, 262, 274, 286):
        for y in range(40, 290, 11):
            jump(x, y)
            act("map.place.place")
            jump(x + 8, y + 8)
            act("map.place.place")
            # A refused field keeps its corner, and the next would stretch from it across the map.
            if ev(placing) == "True":
                act("ui.back")
    act("ui.back")


def roads(side):
    # A road is laid as a player lays one, by keys: placing it by jumps alone leaves the ghost a step behind.
    # Pieces two lots long, so a lot whose building spills into the gap costs only its own piece.
    gaps = [HOME + i * PITCH + PITCH // 2 for i in range(-side // 2, side // 2)]
    span = 2 * PITCH
    pieces = [((a, g), "RightArrow") for g in gaps for a in range(gaps[0], gaps[-1], span)]
    pieces += [((g, a), "UpArrow") for g in gaps for a in range(gaps[0], gaps[-1], span)]
    for n, ((x, y), arrow) in enumerate(pieces):
        ev(f"{G}.inputManager.ExitBuildingPlacement()")
        time.sleep(0.1)
        jump(x, y)
        ev(f'{G}.inputManager.BeginSplineSegmentPlacement(ConstructionType.CONSTRUCT, "DirtSplineRoad", true)')
        time.sleep(0.2)
        key("LeftArrow RightArrow")
        key("Space")
        key(" ".join([arrow] * span))
        key("Enter")
        if n % 50 == 49:
            print(" ", n + 1, "pieces tried", flush=True)
    ev(f"{G}.inputManager.ExitBuildingPlacement()")


def villagers(n):
    for _ in range(max(1, n // 50)):
        ev(f"var g = {G}; var at = FarthestSight.Map.MapGrid.Center(FarthestSight.Map.MapGrid.Home());"
           " for (int i = 0; i < 50; i++) g.villagerPopulationManager.SpawnVillagerImmigration(at, false);")
        time.sleep(0.5)


def save():
    ev(f"{G}.saveManager.AutoSave()")
    time.sleep(20)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    print("start:", stat(), flush=True)
    for step in sys.argv[1:]:
        name, _, arg = step.partition("=")
        if name == "setup": setup()
        elif name == "buildings": buildings(int(arg or 26))
        elif name == "fruit": fruit()
        elif name == "fields": fields()
        elif name == "roads": roads(int(arg or 18))
        elif name == "villagers": villagers(int(arg or 500))
        elif name == "save": save()
        else: sys.exit("unknown step: " + step)
        print(step + ":", stat(), flush=True)


main()
