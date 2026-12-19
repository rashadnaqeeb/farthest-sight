using System;
using System.Collections.Generic;

namespace FarthestSight.Map {
	/// <summary>Where a readout piece speaks.</summary>
	public enum PieceVisibility {
		/// <summary>Only where the player can see the map (the default).</summary>
		Explored,
		/// <summary>Only under fog.</summary>
		Unexplored,
		/// <summary>Everywhere.</summary>
		Both,
	}

	/// <summary>
	/// An ordered list of readout pieces over a cell. Each piece answers one short phrase in the
	/// player's language, or nothing; the phrases are joined with commas. A piece that throws loses
	/// its own phrase and is logged once.
	/// </summary>
	public sealed class ReadoutPieces<T> where T : class {
		private sealed class Piece {
			public string Key;
			public int Order;
			public Func<T, string> Text;
			public Func<T, string> Kind;
			public PieceVisibility Visibility;
			public bool Transient;
		}

		private readonly string _what;
		private readonly Func<T, bool> _hidden;
		private readonly List<Piece> _pieces = new List<Piece>();
		private readonly List<string> _parts = new List<string>();

		/// <param name="what">Names the readout in the log.</param>
		/// <param name="hidden">Whether a place is under fog.</param>
		public ReadoutPieces(string what, Func<T, bool> hidden) {
			_what = what;
			_hidden = hidden;
		}

		/// <summary>Register a piece. Pieces speak in ascending <paramref name="order"/>; equal
		/// orders keep registration order. <paramref name="transient"/> marks a piece that changes
		/// without the place changing (villagers walking by, the coordinates): comparisons between
		/// places leave it out. <paramref name="kind"/> is what a comparison between places looks
		/// at instead of the text (a tree, whatever its species); null compares the text. A key
		/// registered twice throws, so it fails the load visibly.</summary>
		public void Add(string key, int order, Func<T, string> text, PieceVisibility visibility = PieceVisibility.Explored,
			bool transient = false, Func<T, string> kind = null) {
			if (text == null) throw new ArgumentNullException(nameof(text));
			foreach (var p in _pieces)
				if (p.Key == key) throw new InvalidOperationException(_what + " readout piece registered twice: " + key);
			int at = _pieces.Count;
			while (at > 0 && _pieces[at - 1].Order > order) at--;
			_pieces.Insert(at, new Piece { Key = key, Order = order, Text = text, Kind = kind, Visibility = visibility, Transient = transient });
		}

		/// <summary>The readout of a place, or null for none.</summary>
		public string Describe(T place) {
			if (place == null) return null;
			bool hidden = _hidden(place);
			_parts.Clear();
			foreach (var piece in _pieces) {
				if (!Shows(piece, hidden)) continue;
				string text = Run(piece, piece.Text, place);
				if (!string.IsNullOrEmpty(text)) _parts.Add(text);
			}
			return string.Join(", ", _parts);
		}

		/// <summary>What kind of place this is, for finding where the kind changes: every piece
		/// that is not transient, each by its kind or else its text.</summary>
		public string Kind(T place) {
			if (place == null) return null;
			bool hidden = _hidden(place);
			_parts.Clear();
			foreach (var piece in _pieces) {
				if (piece.Transient || !Shows(piece, hidden)) continue;
				string kind = Run(piece, piece.Kind ?? piece.Text, place);
				if (!string.IsNullOrEmpty(kind)) _parts.Add(piece.Key + "=" + kind);
			}
			return string.Join("|", _parts);
		}

		private static bool Shows(Piece piece, bool hidden) =>
			piece.Visibility == PieceVisibility.Both || (piece.Visibility == PieceVisibility.Unexplored) == hidden;

		private string Run(Piece piece, Func<T, string> f, T place) {
			try {
				return f(place);
			} catch (Exception e) {
				LogOnce.Error("[map] " + _what + " readout piece '" + piece.Key + "' threw", e);
				return null;
			}
		}

		internal void Clear() => _pieces.Clear();
	}
}
