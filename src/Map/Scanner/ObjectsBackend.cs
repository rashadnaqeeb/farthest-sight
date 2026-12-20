using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarthestSight.Map.Scanner {
	/// <summary>One thing a backend found: the game's object, where it stands, and how it is listed.</summary>
	internal struct Found {
		/// <summary>The game's object. Checked for life each time the scanner lands on it.</summary>
		public UnityEngine.Object Thing;
		/// <summary>Where it stands now, read from the object.</summary>
		public Func<Vector3> Where;
		public string Subcategory;
		public string Item;
		/// <summary>What tells this thing from others of the backend's, when the object does not
		/// (several things that share one object). Null: the object's instance id.</summary>
		public string Id;
		/// <summary>The line as spoken now, read live when the scanner lands on it: the item's name
		/// with what changes ("Rock, 40"). Null: the item's name.</summary>
		public Func<string> Spoken;

		public static Found Of(Component thing, string subcategory, string item) => new Found {
			Thing = thing,
			Where = () => thing.transform.position,
			Subcategory = subcategory,
			Item = item,
		};

		/// <summary>A thing whose line says what it has left after its name (<see cref="Game.GameNames.Amount"/>).
		/// The empty ones of a kind are an item of their own ("Blueberry Bush, Empty"); the rest are
		/// one item whatever they hold.</summary>
		public static Found Counted(Component thing, string subcategory, string item) {
			var found = Of(thing, subcategory, Game.GameNames.IsEmpty(thing) ? Game.GameNames.WithAmount(item, thing) : item);
			found.Spoken = () => Game.GameNames.WithAmount(item, thing);
			return found;
		}
	}

	/// <summary>
	/// A backend over objects the game lists: each object is an entry on the cell under it.
	/// The source reads the game's lists afresh on every scan; things under fog are left out
	/// (unless <see cref="_throughFog"/>), and so are things off the grid.
	///
	/// An entry holds the game's object only to check, on landing, that it still exists and to
	/// read where it is now: a destroyed Unity object answers null.
	/// </summary>
	internal sealed class ObjectsBackend: IScanBackend {
		private readonly string _name;
		private readonly string _category;
		private readonly Func<IEnumerable<Found>> _source;
		private readonly bool _throughFog;

		public ObjectsBackend(string name, string category, Func<IEnumerable<Found>> source, bool throughFog = false) {
			_name = name;
			_category = category;
			_source = source;
			_throughFog = throughFog;
		}

		public string Name => _name;

		public IEnumerable<ScanEntry> Scan() {
			foreach (var found in _source()) {
				if (found.Thing == null || string.IsNullOrEmpty(found.Item)) continue;
				var cell = MapGrid.CellOf(found.Where());
				if (cell == null) continue;
				if (!_throughFog && !SettlementScan.Explored(cell.Value)) continue;
				yield return new ScanEntry {
					Position = new ScanPos(cell.Value.x, cell.Value.y),
					Backend = this,
					Data = found,
					Category = _category,
					Subcategory = found.Subcategory ?? ScanTaxonomy.All,
					ItemName = found.Item,
					Key = _name + ":" + (found.Id ?? found.Thing.GetInstanceID().ToString()),
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			if (!(entry.Data is Found found) || found.Thing == null) return false;
			if (found.Thing is Component component && !component.gameObject.activeInHierarchy) return false;
			var cell = MapGrid.CellOf(found.Where());
			if (cell == null) return false;
			entry.Position = new ScanPos(cell.Value.x, cell.Value.y);
			return true;
		}

		public string FormatName(ScanEntry entry) =>
			entry.Data is Found found && found.Spoken != null && found.Thing != null ? found.Spoken() : entry.ItemName;
	}
}
