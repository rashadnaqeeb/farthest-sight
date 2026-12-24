using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.UI.Controls;
using UnityEngine;

namespace FarthestSight.Combat {
	/// <summary>
	/// Orders to the selected units, on the cursor's cell.
	///
	/// - Right bracket is the game's right-click: an enemy on the cell is attacked; otherwise
	///   civilians are put to work on what is there (chop, gather, build, repair, bury, fetch, carry
	///   the wounded, shelter in the town centre) and everyone else moves there.
	/// - Left bracket is the same click with the game's attack-move key held.
	///
	/// The click is the game's own (<c>Input_Default.ProcessMouseOverCommand</c>), with its ray aimed
	/// down onto the cell (<see cref="GamePointer"/>). The game says almost nothing back, so the mod
	/// reads back who took the order (each unit's last order changed) and says it.
	/// </summary>
	internal static class Orders {
		/// <summary>Right bracket.</summary>
		internal static void Act() {
			if (!Ready(out var units)) return;
			var cell = SettlementMap.Cursor.Position;
			var enemy = EnemyOn(cell, units);
			if (enemy != null) Attack(enemy, units);
			else Click(cell, units, attackMove: false);
		}

		/// <summary>Left bracket.</summary>
		internal static void AttackMove() {
			if (!Ready(out var units)) return;
			Click(SettlementMap.Cursor.Position, units, attackMove: true);
		}

		// The game takes orders while nothing else has its input: its plain state, or a villager's
		// window (which leaves right-clicks to the plain state below it).
		private static bool Ready(out List<ISelectable> units) {
			units = null;
			if (!SettlementMap.Loaded) return false;
			var state = FfState.InputState;
			if (!(state is Input_Default) && !(state is Input_SelectVillager)) return false;
			units = Units.Selected();
			if (units.Count > 0) return true;
			Audio.InterfaceSounds.ActionRefused();
			Say(Loc.T("combat.selection.none"));
			return false;
		}

		// ---- the click ----

		private static void Click(Vector2Int cell, List<ISelectable> units, bool attackMove) {
			var game = FfState.Manager;
			var machine = game?.inputManager?.inputStateMachine;
			if (machine == null) return;
			var point = AimAt(cell);
			// Where the game will really send them: the nearest walkable point to the cell, from the
			// first unit, as GroupMoveSelectedUnits works it out. Only for saying so.
			var start = units[0].gameObject.transform.position;
			var sent = CommandUtility.GetClosestNavMeshSampledPointFromDestToStart(start, point, PathfindingManager.GetAllPathableAreas());
			var before = LastOrders(units);
			GamePointer.Aim(point);
			try {
				System.Action push = () => GamePointer.Clicking(() => {
					// Pressed first: it turns a tree of the terrain under the pointer into one that can be clicked.
					machine.PushGlobalSignal(new Mouse1PressedSignal());
					machine.PushGlobalSignal(new Mouse1ReleasedSignal());
				});
				var hotkeys = HotkeyManager.HotkeyManager.Instance;
				var key = hotkeys != null ? hotkeys.hotkeys.attackMove.key : KeyCode.None;
				if (attackMove && key != KeyCode.None) Press.Holding(key, push);
				else push();
			} finally {
				GamePointer.Release();
			}
			int moving = 0, working = 0;
			foreach (var unit in units) {
				if (!Took(unit, before)) continue;
				if (unit.taskReceiverComponent.lastManuallyCommandedTask.type == WorkTaskType.CombatCommand) moving++;
				else working++;
			}
			var parts = new List<string>();
			if (moving > 0) {
				parts.Add(Loc.T(attackMove ? "combat.order.attack_moving" : "combat.order.moving", new { count = moving }));
				var landed = sent != null ? MapGrid.CellOf(sent.Value) : null;
				if (landed != null && landed.Value != cell) parts.Add(Loc.T("combat.order.shifted", new { place = MapGrid.Coordinates(landed.Value) }));
			}
			if (working > 0) parts.Add(Loc.T("combat.order.sent", new { count = working }));
			int skipped = units.Count - moving - working;
			Sound(moving + working, skipped);
			if (moving + working == 0) parts.Add(Loc.T(sent == null ? "combat.order.unreachable" : "combat.order.none"));
			else if (skipped > 0) parts.Add(Loc.T("combat.order.skipped", new { count = skipped }));
			Say(Spoken.Join(parts));
		}

		// Where on the cell the player would point: at the tree or the thing lying there, which the
		// game finds by its own small shape under the pointer, else the cell's middle (a building
		// covers it).
		private static Vector3 AimAt(Vector2Int position) {
			var cell = Cell.At(position);
			if (cell == null) return MapGrid.Center(position);
			if (cell.Tree != null && !(cell.Tree is FruitTreeResource)) {
				var tree = cell.TreeObject ?? TreeOf(cell);
				if (tree != null) return tree.transform.position;
			}
			foreach (var thing in cell.Things)
				if (thing != null) return thing.transform.position;
			return cell.Center;
		}

		// A wild tree is part of the terrain until it is clicked: the game's right-click press turns
		// the trees under the pointer into objects (InputManager.GetClickedTerrainTree), but it finds
		// them by stepping along a slanted ray, and the mod's ray is straight down, so it finds none.
		// The same call the press makes, on the cell's square.
		private static GameObject TreeOf(Cell cell) {
			var terrain = FfState.Manager?.terrainManager;
			if (terrain == null) return null;
			var trees = new List<GameObject>();
			terrain.SelectTreesInRect(cell.Rect, Rect.zero, TerrainManagerBase.SelectTreesMode.ConvertTerrainTrees, trees);
			GameObject best = null;
			float bestDistance = float.MaxValue;
			foreach (var tree in trees) {
				if (tree == null) continue;
				float distance = (tree.transform.position - cell.Center).sqrMagnitude;
				if (distance < bestDistance) {
					best = tree;
					bestDistance = distance;
				}
			}
			return best;
		}

		// ---- attacking a target ----

		private static void Attack(IDamageable target, List<ISelectable> units) {
			var input = Units.Input;
			if (input == null) return;
			var machine = input.inputStateMachine;
			if (machine == null) return;
			var before = LastOrders(units);
			// The game's own click, pointed at the target's body: the game takes it with a thin cast
			// down the pointer's ray and gives the order with its own checks.
			GamePointer.Aim(BodyOf(target, units));
			IDamageable picked = null;
			try {
				GamePointer.Clicking(() => {
					machine.PushGlobalSignal(new Mouse1PressedSignal());
					machine.PushGlobalSignal(new Mouse1ReleasedSignal());
					// Named by what the game took: another raider in front of this one takes the click.
					picked = input.enemyMouseOverObject;
				});
			} finally {
				GamePointer.Release();
			}
			int took = 0, attacking = 0;
			foreach (var unit in units) {
				if (!Took(unit, before)) continue;
				took++;
				if (unit.taskReceiverComponent.lastManuallyCommandedTask.type == WorkTaskType.AttackTarget) attacking++;
			}
			string name = TargetName(!picked.IsNull() && attacking > 0 ? picked : target);
			Sound(took, units.Count - took);
			if (took == 0) {
				Say(Loc.T("combat.order.cannot_attack", new { target = name }));
				return;
			}
			// Said as it went: if the game's click missed the target, it gave a move instead.
			int moving = took - attacking;
			int skipped = units.Count - took;
			Say(Spoken.Join(
				attacking > 0 ? Loc.T("combat.order.attacking", new { count = attacking, target = name }) : null,
				moving > 0 ? Loc.T("combat.order.moving", new { count = moving }) : null,
				skipped > 0 ? Loc.T("combat.order.skipped", new { count = skipped }) : null));
		}

		// Where the player would point at a target: a point of its body the game's thin cast takes
		// for it. A body is not solid all through its box (a catapult's frame has gaps), and
		// something nearer the sky can stand over part of it, so the points are tried with the
		// game's own look under the pointer: the cell's middle first, then the body's middle, then
		// across the body. None found: its middle, and the game decides.
		private static Vector3 BodyOf(IDamageable target, List<ISelectable> units) {
			var thing = target.gameObject;
			var colliders = thing.GetComponents<Collider>();
			var cell = MapGrid.CellOf(thing.transform.position);
			var points = new List<Vector3>();
			if (cell != null) points.Add(MapGrid.Center(cell.Value));
			foreach (var collider in colliders) {
				if (collider == null || !collider.enabled) continue;
				var bounds = collider.bounds;
				points.Add(bounds.center);
				for (int x = 1; x <= 3; x++)
					for (int z = 1; z <= 3; z++)
						points.Add(new Vector3(
							Mathf.Lerp(bounds.min.x, bounds.max.x, x / 4f), bounds.center.y,
							Mathf.Lerp(bounds.min.z, bounds.max.z, z / 4f)));
			}
			var input = Units.Input;
			if (input != null) {
				var ignored = Ignored(units);
				foreach (var point in points) {
					GamePointer.Aim(point);
					try {
						if (ReferenceEquals(input.GetEnemyObjectUnderMouse(ignored, true), target)) return point;
					} finally {
						GamePointer.Release();
					}
				}
			}
			return colliders.Length > 0 && colliders[0] != null ? colliders[0].bounds.center : thing.transform.position;
		}

		// The teams the game will not take as a target for this selection
		// (InputManager.UpdateEnemyMouseOverObject): wild game only for hunters.
		private static Team Ignored(List<ISelectable> units) {
			bool hunter = false;
			foreach (var unit in units)
				if (unit is Villager v && v.GetOccupation() == VillagerOccupation.Occupation.Hunter) hunter = true;
			var ignored = Team.Player | Team.LivestockAnimal | Team.Dogs;
			if (!hunter) ignored |= Team.PassiveAnimalToHunt;
			return ignored;
		}

		/// <summary>The enemy on a cell the game would let the selection attack, standing nearest the
		/// cell's middle; null for none. The game's own rules for what can be clicked as a target
		/// (<c>InputManager.UpdateEnemyMouseOverObject</c>, <c>GetEnemyObjectUnderMouse</c>), over the
		/// whole cell instead of a thin ray: a sighted player points at the raider's body.</summary>
		internal static IDamageable EnemyOn(Vector2Int cell, List<ISelectable> units) {
			var input = Units.Input;
			if (input == null) return null;
			var ignored = Ignored(units);
			var rect = MapGrid.Rect(cell);
			var middle = rect.center;
			var box = new Vector3(rect.width / 2f, 1000f, rect.height / 2f);
			var hits = Physics.OverlapBox(new Vector3(middle.x, 0f, middle.y), box, Quaternion.identity, input.enemyClickMask);
			IDamageable best = null;
			float bestDistance = float.MaxValue;
			foreach (var hit in hits) {
				if (hit == null) continue;
				// Only a shape on the target's own object: the game's click takes no other.
				var target = hit.gameObject.GetComponent<IDamageable>();
				if (target.IsNull() || !target.ableToBeATarget || target.combatEntityType == CombatEntityType.Location) continue;
				if (target.teamDef == null || (target.teamDef.team & ignored) != 0) continue;
				var at = target.gameObject.transform.position;
				// The game takes targets on explored ground only, and the mod names nothing out of view.
				if (!Fog.Explored(at) || Fog.Hides(target.gameObject.transform)) continue;
				// By what it stands on: a camp or a tower reaches over many cells.
				var centre = hit.bounds.center;
				float distance = (new Vector2(centre.x, centre.z) - middle).sqrMagnitude;
				if (distance < bestDistance) {
					best = target;
					bestDistance = distance;
				}
			}
			return best;
		}

		private static string TargetName(IDamageable target) {
			var thing = target.gameObject;
			if (thing == null) return null;
			var raider = thing.GetComponent<Raider>();
			if (raider != null) return Map.Scanner.SettlementScan.RaiderName(raider);
			return GameNames.Of(thing.transform) ?? thing.name;
		}

		// ---- who took it ----

		private static Dictionary<ISelectable, Task> LastOrders(List<ISelectable> units) {
			var orders = new Dictionary<ISelectable, Task>();
			foreach (var unit in units) orders[unit] = unit.taskReceiverComponent?.lastManuallyCommandedTask;
			return orders;
		}

		private static bool Took(ISelectable unit, Dictionary<ISelectable, Task> before) {
			var now = unit.taskReceiverComponent?.lastManuallyCommandedTask;
			return now != null && (!before.TryGetValue(unit, out var was) || !ReferenceEquals(was, now));
		}

		// Refused, taken by some, or taken by all: that one only where no voice has answered.
		private static void Sound(int took, int skipped) {
			if (took == 0) Audio.InterfaceSounds.ActionRefused();
			else if (skipped > 0) Audio.InterfaceSounds.PartialResult();
			else Audio.InterfaceSounds.IssueOrder();
		}

		private static void Say(string text) {
			if (!string.IsNullOrEmpty(text)) Tts.Speak(text, interrupt: true);
		}
	}
}
