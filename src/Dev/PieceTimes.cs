#if DEBUG
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FarthestSight.Dev {
	/// <summary>
	/// How long each key's action and each screen's build took, since <see cref="Reset"/>: the
	/// count, the mean and the worst, slowest first. For timing the mod on a busy settlement from
	/// the dev client: <c>ff.py eval 'FarthestSight.Dev.PieceTimes.Report()'</c>.
	/// </summary>
	public static class PieceTimes {
		private sealed class Row { public int Count; public double Total, Worst; }

		private static readonly Dictionary<string, Row> _rows = new Dictionary<string, Row>();

		public static void Reset() => _rows.Clear();

		internal static void Add(string kind, string name, double ms) {
			string key = kind + " " + name;
			if (!_rows.TryGetValue(key, out Row row)) _rows[key] = row = new Row();
			row.Count++;
			row.Total += ms;
			if (ms > row.Worst) row.Worst = ms;
		}

		/// <summary>Every piece timed, the slowest worst time first; only those whose worst is at
		/// least <paramref name="over"/> milliseconds.</summary>
		public static string Report(double over = 0) {
			var b = new StringBuilder();
			foreach (var kv in _rows.OrderByDescending(kv => kv.Value.Worst)) {
				if (kv.Value.Worst < over) continue;
				b.AppendFormat("{0}: worst {1:0.0} ms, mean {2:0.0} ms, {3} time(s)\n", kv.Key, kv.Value.Worst, kv.Value.Total / kv.Value.Count, kv.Value.Count);
			}
			return b.Length > 0 ? b.ToString() : "nothing timed\n";
		}
	}
}
#endif
