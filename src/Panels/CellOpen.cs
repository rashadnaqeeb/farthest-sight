using System;
using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Screens;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// Enter on the map: open the panel of what is on the cursor's cell, as a click on it would.
	/// One thing opens straight away; more than one gives a list to pick from, in the order the
	/// cell readout says them (buildings, their ruins, build sites, a field or graveyard, a den, a tree, things,
	/// ore deposits and fish, animals, raiders, villagers, wagons). Selecting goes through the game's own
	/// signals, so the game's sounds, camera and panel come along.
	///
	/// Only what opens a window is listed. The game lets more be selected (the drinking water along a
	/// shore, a body on its way to the graveyard), but a click there shows nothing.
	///
	/// The list holds each thing's instance id, not the thing: picking reads the cell again, and
	/// finds a villager, an animal or a raider who has walked on since wherever they are now.
	/// </summary>
	internal static class CellOpen {
		private sealed class Candidate {
			internal string Id;
			internal string Name;
			internal Action Open;
		}

		private static GameManager Game => FfState.Manager;

		internal static void Open() {
			// Until the first town centre stands, the game has nothing to select: Enter takes it up.
			if (Placement.TakeTownCentre()) return;
			var cell = SettlementMap.Cursor.Cell;
			if (cell == null) return;
			var found = Candidates(cell);
			if (found.Count == 0) {
				Audio.InterfaceSounds.NothingChanged();
				Tts.Speak(Loc.T("panels.open.nothing"), interrupt: true);
				return;
			}
			if (found.Count == 1) {
				found[0].Open();
				return;
			}
			var position = cell.Position;
			var ids = new List<string>();
			var names = new List<string>();
			foreach (var c in found) {
				ids.Add(c.Id);
				names.Add(c.Name);
			}
			ChoiceSubmenuScreen.Open(Loc.T("panels.open.title"), names, -1, index => {
				// Read the cell again: the list may have stood open while the world moved.
				foreach (var c in Candidates(Cell.At(position)))
					if (c.Id == ids[index]) {
						c.Open();
						return;
					}
				foreach (var c in Moved())
					if (c.Id == ids[index]) {
						c.Open();
						return;
					}
				Gone();
			});
		}

		// Everything that moves and that the player can see, wherever it is.
		private static IEnumerable<Candidate> Moved() {
			var villagers = Game?.resourceManager?.villagersRO;
			if (villagers != null)
				foreach (var villager in villagers)
					if (villager != null) yield return OfVillager(villager);
			var one = new List<Candidate>();
			foreach (var mover in Map.Scanner.SettlementScan.Movers(_ => true)) {
				if (mover.Moves && Fog.Hides(mover.Thing as Component)) continue;
				one.Clear();
				AddMover(one, mover);
				foreach (var c in one) yield return c;
			}
		}

		private static List<Candidate> Candidates(Cell cell) {
			var list = new List<Candidate>();
			var input = Game?.inputManager;
			if (input == null) return list;
			if (!cell.Explored) {
				// Under fog the game lets only the player's own flags be clicked.
				foreach (var flag in cell.Flags) AddObject(list, flag, GameNames.OfThing(flag));
				return list;
			}
			foreach (var building in cell.Buildings) AddObject(list, building, GameNames.Of(building) ?? building.displayName);
			foreach (var ruins in cell.Ruins) AddObject(list, ruins, GameNames.OfRuins(ruins));
			foreach (var site in cell.Sites) AddObject(list, site, GameNames.Of(site.widgetBlackboard));
			if (cell.Field != null) AddObject(list, cell.Field, GameText.Get("BuildersData_DisplayName_CropField"));
			if (cell.Graveyard != null) AddObject(list, cell.Graveyard, GameText.Get("BuildersData_DisplayName_Graveyard"));
			if (cell.Den != null) AddObject(list, cell.Den, CellReadout.DenName(cell.Den));
			foreach (var herd in cell.WildHerds) AddObject(list, herd, Herds.Name(herd));
			var tree = cell.Tree;
			if (tree != null) {
				if (tree is FruitTreeResource) AddObject(list, tree, GameNames.Of(tree.widgetBlackboard));
				else {
					// A wild tree is part of the terrain until something asks for it: the game then turns
					// it, and the trees beside it, into objects of their own. Its click only knows the
					// trees it has just turned (GetClickedTerrainTree), and an earlier one is clicked as an
					// object. So the click's call makes the object, and the cell's own tree is opened: a
					// moment later when it was only made now (Tick).
					var centre = cell.Center;
					var at = cell.Position;
					list.Add(new Candidate {
						Id = "tree:" + cell.Position,
						Name = GameNames.OfTree(tree),
						Open = () => {
							if (Game?.inputManager == null) return;
							if (Cell.At(at)?.TreeObject != null) {
								OpenTree(at);
								return;
							}
							Game.inputManager.GetClickedTerrainTree(centre);
							_newTree = at;
							_newTreeFrame = Time.frameCount;
						},
					});
				}
			}
			// A graveyard's plots open nothing of their own: the graveyard stands for them.
			foreach (var thing in cell.Things)
				if (!(thing is GravePlot)) AddObject(list, thing, GameNames.OfThing(thing));
			// An ore deposit opens the game's resource window, as a click on its painted ground does.
			foreach (var site in cell.OreSites) {
				var deposit = cell.DepositOf(site);
				if (deposit != null) AddObject(list, deposit, GameNames.Of(deposit) ?? GameNames.OfOre(site.type));
			}
			foreach (var school in cell.FishSchools) AddObject(list, school, GameText.Get("ResourceInfo_Title_FishSchool"));
			foreach (var mover in cell.Movers) AddMover(list, mover);
			foreach (var villager in cell.Villagers) list.Add(OfVillager(villager));
			return list;
		}

		private static void AddMover(List<Candidate> list, Map.Scanner.Found mover) {
			// The game keeps raiders apart from what it selects by its object: they have a call of their own.
			if (mover.Thing is Raider raider)
				list.Add(new Candidate {
					Id = "raider:" + raider.GetInstanceID(),
					Name = mover.Item,
					Open = () => { if (raider != null) Game?.inputManager?.SelectRaider(raider, shouldFocus: false, shouldFollow: false); },
				});
			else AddObject(list, mover.Thing as Component, mover.Item);
		}

		private static Candidate OfVillager(Villager villager) => new Candidate {
			Id = "villager:" + villager.GetInstanceID(),
			Name = villager.villagerName,
			Open = () => { if (villager != null) Game?.inputManager?.SelectVillager(villager, shouldFocus: false, shouldFollow: false); },
		};

		// Whether selecting the thing shows anything: a selection panel, an older window of its own (a
		// trading post, a flag, a transport wagon), or the town center's page.
		private static bool Opens(GameObject target) =>
			target.GetComponent<DisplayInfoWhenSelected>() != null || target.GetComponent<UIInfoWindow>() != null
				|| target.GetComponent<TownCenter>() != null;

		private static void OpenTree(Vector2Int at) {
			var tree = Cell.At(at)?.TreeObject;
			if (tree != null) Game?.inputManager?.SelectGameObject(tree, shouldFocus: false);
			else Gone();
		}

		private static void Gone() {
			Audio.InterfaceSounds.ActionRefused();
			Tts.Speak(Loc.T("panels.open.gone"), interrupt: true);
		}

		// The cell of a wild tree whose object was made in that frame. The part that opens its panel
		// first starts with the next frame: selected before that, the tree opens nothing. The mouse
		// makes the object as it presses, and selects as it lets go.
		private static Vector2Int? _newTree;
		private static int _newTreeFrame;

		internal static void Tick() {
			if (_newTree == null || Time.frameCount < _newTreeFrame + 2) return;
			var at = _newTree.Value;
			_newTree = null;
			OpenTree(at);
		}

		// A thing the game selects by its object: the one carrying its selectable part, if the
		// game lets it be selected now and shows something for it.
		private static void AddObject(List<Candidate> list, Component thing, string name) {
			if (thing == null) return;
			var selectable = thing.GetComponentInParent<SelectableComponent>() ?? thing.GetComponentInChildren<SelectableComponent>();
			if (selectable == null || !selectable.enabled || !selectable.canBeSelected || !Opens(selectable.gameObject)) return;
			string id = "obj:" + selectable.gameObject.GetInstanceID();
			foreach (var c in list) if (c.Id == id) return;
			var target = selectable.gameObject;
			list.Add(new Candidate {
				Id = id,
				Name = string.IsNullOrEmpty(name) ? SelectionNames.Of(target) : name,
				Open = () => { if (target != null) Game?.inputManager?.SelectGameObject(target, shouldFocus: false); },
			});
		}
	}
}
