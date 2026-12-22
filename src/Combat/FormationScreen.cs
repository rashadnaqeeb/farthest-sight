using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Screens;
using FarthestSight.Screens.Mod;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Combat {
	/// <summary>
	/// A company's formation: how wide it stands, how far apart, and which way it faces, then the
	/// soldiers as they will stand, a row of the grid per rank, front rank first.
	///
	/// The game sets these with a Ctrl right drag and the mouse wheel, which also sends the
	/// selection there. Here they are set apart from any order, through the members that drag sets
	/// (<c>Input_FormationDrag</c>): a direct call, since the game's way is a mouse drag. The game
	/// keeps them on the formation its units share (<see cref="Formation.AssignFormation"/>), so they
	/// hold for the company's moves for as long as it is ordered as a whole, and are saved with the
	/// game.
	/// </summary>
	internal sealed class FormationScreen : ModScreen {
		// The game's limits for the spacing, and its step for one turn of the wheel (Input_FormationDrag).
		private const float LeastSpacing = 3f, MostSpacing = 10f, SpacingStep = 0.5f;
		private static readonly string[] Points = { "n", "ne", "e", "se", "s", "sw", "w", "nw" };

		private readonly string _company; // the company's identifier: held, not the company

		private FormationScreen(string company) { _company = company; }

		internal static void Open(MilitaryCompany company) {
			if (company == null) return;
			ScreenManager.Current?.PushChild(new FormationScreen(company.identifier));
		}

		public override string Key => "combat.formation";
		public override string ScreenName => Loc.T("combat.formation.title", new { company = Company()?.name });

		public override void Build(GraphBuilder b) {
			var soldiers = Soldiers(Company());
			if (soldiers.Count == 0) {
				b.AddItem(ControlId.Structural("formation:none"), GraphNodes.Text(() => Loc.T("combat.formation.none")));
				return;
			}
			b.AddItem(ControlId.Structural("formation:width"), GraphNodes.Slider(
				() => Loc.T("combat.formation.width"),
				() => Localization.Plurals.Text("combat.formation.columns", Columns(Soldiers(Company())), new { count = Columns(Soldiers(Company())) }),
				(sign, large) => Change(f => {
					var now = Soldiers(Company());
					int columns = Mathf.Clamp(Columns(now) + sign, 1, now.Count);
					f.columnModifier += columns - Columns(now);
				})));
			b.AddItem(ControlId.Structural("formation:spacing"), GraphNodes.Slider(
				() => Loc.T("combat.formation.spacing"),
				() => Loc.T("combat.formation.metres", new { metres = Spacing().ToString("0.#") }),
				(sign, large) => Change(f => f.formationSpacing = Mathf.Clamp(f.formationSpacing + sign * SpacingStep * (large ? 2 : 1), LeastSpacing, MostSpacing))));
			b.AddItem(ControlId.Structural("formation:facing"), GraphNodes.Slider(
				() => Loc.T("combat.formation.facing"),
				() => Loc.T("map.dir.long." + Points[Facing()]),
				(sign, large) => Change(f => f.SetGroupDirection(Quaternion.Euler(0f, ((Facing() + sign + 8) % 8) * 45f - 180f, 0f)))));
			b.AddItem(ControlId.Structural("formation:note"), GraphNodes.Text(() => Loc.T("combat.formation.note")));
			b.PushSection(() => Loc.T("combat.formation.layout"), "formation:layout");
			var rows = Layout(soldiers, Columns(soldiers));
			for (int r = 0; r < rows.Count; r++) {
				int number = r + 1;
				b.StartRow("formation");
				if (rows[r].Count == 0) {
					b.AddItem(ControlId.Structural("formation:gap:" + r), GraphNodes.Text(() => Loc.T("combat.formation.gap", new { row = number })));
				}
				for (int i = 0; i < rows[r].Count; i++) {
					var villager = rows[r][i];
					int id = villager.GetInstanceID();
					bool first = i == 0;
					b.AddItem(ControlId.Structural("formation:" + id), GraphNodes.Text(() => Spoken.Join(
						first ? Loc.T("combat.formation.row", new { row = number }) : null,
						villager != null ? villager.villagerName : null,
						villager != null ? Units.TypeName(Units.SoldierType(villager), 1) : null)));
				}
				b.EndRow();
			}
			b.PopContext();
		}

		private MilitaryCompany Company() {
			var companies = FfState.Manager?.combatManager?.activeMilitaryCompaniesRO;
			if (companies == null) return null;
			foreach (var company in companies)
				if (company != null && company.identifier == _company) return company;
			return null;
		}

		private static List<Villager> Soldiers(MilitaryCompany company) {
			var list = new List<Villager>();
			if (company == null) return list;
			foreach (var division in company.divisions)
				foreach (var soldier in division.soldiers)
					if (soldier != null && soldier.villager != null && !soldier.villager.isDead) list.Add(soldier.villager);
			return list;
		}

		// The formation the company's next move will take, as Formation.AssignFormation picks it:
		// the largest one the company holds all of, else none (a new one, of the default shape).
		private Formation Shared() {
			var soldiers = Soldiers(Company());
			var counts = new Dictionary<Formation, int>();
			foreach (var villager in soldiers) {
				var formation = villager.assignedFormation;
				if (formation == null) continue;
				counts.TryGetValue(formation, out int count);
				counts[formation] = count + 1;
			}
			Formation picked = null;
			foreach (var pair in counts)
				if (pair.Key.entriesRO.Count == pair.Value && (picked == null || picked.entriesRO.Count < pair.Value)) picked = pair.Key;
			return picked;
		}

		private void Change(System.Action<Formation> change) {
			var soldiers = Soldiers(Company());
			if (soldiers.Count == 0) return;
			var entries = new List<IFormationEntry>(soldiers.Count);
			foreach (var villager in soldiers) entries.Add(villager);
			change(Formation.AssignFormation(entries));
		}

		private float Spacing() => Shared()?.formationSpacing ?? 4f;

		// The compass point the front rank faces: the game turns its units to the formation's
		// direction plus a half turn; with none set, south.
		private int Facing() {
			var formation = Shared();
			float yaw = formation != null ? formation.groupDirection.eulerAngles.y + 180f : 180f;
			return Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 45f) % 8;
		}

		// How many stand abreast, as CommandUtility.GetFormationLocations works it out: the square
		// root of the count rounded up, one more when the company mixes ranks, then the modifier.
		private int Columns(List<Villager> soldiers) {
			int columns = CommandUtility.GetDefaultColumnCount(soldiers.Count);
			if (Groups(soldiers) > 1) columns++;
			int modifier = Shared()?.columnModifier ?? 0;
			if (modifier != 0) columns = Mathf.Max(1, columns + modifier);
			return columns;
		}

		private static int Groups(List<Villager> soldiers) {
			var seen = new HashSet<FormationGroupID>();
			foreach (var villager in soldiers) seen.Add(villager.GetFormationGroup());
			return seen.Count;
		}

		// The soldiers by rank, front first, as CommandUtility.GetFormationLocations lays them out
		// (it gives places on the ground, not ranks): the front line, then the middle, then the back,
		// each by the game's order within it, filling the rank before the next, with an empty rank
		// between them. A short rank stands centred.
		private static List<List<Villager>> Layout(List<Villager> soldiers, int columns) {
			var rows = new List<List<Villager>>();
			for (int group = (int)FormationGroupID.Frontline; group >= 0; group--) {
				var members = new List<Villager>();
				foreach (var villager in soldiers)
					if ((int)villager.GetFormationGroup() == group) members.Add(villager);
				if (members.Count == 0) continue;
				// Stable, highest priority first, as the game's insertion sort.
				var ordered = new List<Villager>();
				foreach (var villager in members) {
					int at = ordered.Count;
					while (at > 0 && ordered[at - 1].GetFormationGroupSortPriority() < villager.GetFormationGroupSortPriority()) at--;
					ordered.Insert(at, villager);
				}
				if (rows.Count > 0) rows.Add(new List<Villager>());
				for (int i = 0; i < ordered.Count; i += columns)
					rows.Add(ordered.GetRange(i, Mathf.Min(columns, ordered.Count - i)));
			}
			return rows;
		}
	}
}
