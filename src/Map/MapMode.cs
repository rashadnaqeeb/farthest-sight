using System;

namespace FarthestSight.Map {
	/// <summary>
	/// A temporary state of a map that takes over some of its keys: building placement, moving a
	/// building, drawing roads, marking trees. One mode is active at a time (<see cref="MapModes"/>).
	///
	/// While a mode is active and the map has the keyboard:
	/// - every map key is offered to <see cref="OnKey"/> first, by its action key
	///   (<see cref="MapKeys"/>); answer true to take it, false to let the map do its usual thing.
	///   So a mode can leave the arrows alone and follow the cursor, or take them over entirely.
	/// - the mode keys (<see cref="MapKeys.RegisterModeKey"/>) are live and go to OnKey the same way;
	///   one the mode does not take does what the map or menu key on its chord does.
	/// - Escape goes to <see cref="OnCancel"/>, then ends the mode.
	///
	/// A mode never outlives its settlement: the map screen ends it when the map goes away.
	/// </summary>
	public abstract class MapMode {
		/// <summary>Whether it is a tool the player takes up and puts away, and sounds as one.</summary>
		internal virtual bool IsTool => false;

		/// <summary>The mode started. Speak what the player needs to know ("Placing Woodcutters'
		/// Camp") and arm whatever the game needs.</summary>
		public virtual void OnEnter() { }

		/// <summary>The mode ended, whoever ended it. Undo everything OnEnter armed.
		/// <paramref name="end"/> says who: speech here may interrupt only when the player's own key
		/// ended the mode (every case but <see cref="MapModeEnd.Dropped"/>, which queues).</summary>
		public virtual void OnLeave(MapModeEnd end) { }

		/// <summary>A map key or mode key was pressed. True = handled here.</summary>
		public virtual bool OnKey(string actionKey) => false;

		/// <summary>Whether the mode has a use for a mode key, for the key help; one it has none for
		/// does what the map's key on its chord does.</summary>
		public virtual bool Takes(string modeKey) => true;

		/// <summary>The cursor moved and is about to speak what <paramref name="speech"/> composes
		/// (the cell, or a skip's count and cell). Return true to speak it yourself, later
		/// (placement waits a frame or two for the game to check the new spot, then calls it).</summary>
		public virtual bool OnCursorSpeech(Func<string> speech) => false;

		/// <summary>Escape. Return true to stay in the mode (the mode used Escape for a step back of
		/// its own); false, the default, ends the mode.</summary>
		public virtual bool OnCancel() => false;
	}

	/// <summary>How a <see cref="MapMode"/> ended.</summary>
	public enum MapModeEnd {
		/// <summary>The mode ended itself with <see cref="MapModes.Leave"/>: the job is done.</summary>
		Finished,
		/// <summary>The player pressed Escape.</summary>
		Cancelled,
		/// <summary>The player started another mode.</summary>
		Replaced,
		/// <summary>Not the player's doing: the game dropped the state the mode stood for, the mode
		/// failed, or the map went away.</summary>
		Dropped,
	}

	/// <summary>The one active <see cref="MapMode"/> of a map, and how a mode starts and ends.</summary>
	public sealed class MapModes {
		/// <summary>The active mode, or null.</summary>
		public MapMode Current { get; private set; }

		/// <summary>Whether a mode is active.</summary>
		public bool Active => Current != null;

		/// <summary>The frame the last mode started: it says where the cursor is as it starts.</summary>
		public int EnteredFrame { get; private set; } = -1;

		/// <summary>Start a mode. A mode already active is cancelled first.</summary>
		public void Enter(MapMode mode) {
			if (mode == null) throw new ArgumentNullException(nameof(mode));
			// A mode whose OnLeave starts another is ended in turn: the new mode is the one asked for.
			for (int i = 0; Current != null && i < 4; i++) End(MapModeEnd.Replaced);
			Current = mode;
			EnteredFrame = UnityEngine.Time.frameCount;
			try {
				mode.OnEnter();
			} catch {
				// A mode that could not start is not left half-armed with the keys.
				End(MapModeEnd.Dropped);
				throw;
			}
			if (mode.IsTool && ReferenceEquals(mode, Current)) Audio.InterfaceSounds.TakeUpTool();
		}

		/// <summary>End the active mode because the map went away or the module is reloading.</summary>
		internal void Drop() => End(MapModeEnd.Dropped);

		/// <summary>End <paramref name="mode"/> as finished if it is the active one (a mode ending itself from a
		/// callback that may arrive after another mode replaced it).</summary>
		public void Leave(MapMode mode) {
			if (mode != null && ReferenceEquals(mode, Current)) End(MapModeEnd.Finished);
		}

		private void End(MapModeEnd end) {
			var mode = Current;
			if (mode == null) return;
			Current = null; // first: OnLeave may start another mode
			if (mode.IsTool && end != MapModeEnd.Dropped) Audio.InterfaceSounds.PutAwayTool();
			try {
				mode.OnLeave(end);
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnLeave threw: " + e);
			}
		}

		// Escape while the map has the keyboard.
		internal void HandleCancel() {
			var mode = Current;
			if (mode == null) return;
			bool stay = false;
			try {
				stay = mode.OnCancel();
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnCancel threw: " + e);
			}
			if (!stay && ReferenceEquals(mode, Current)) End(MapModeEnd.Cancelled);
		}

		// Offer the cursor's speech to the active mode. True when it took it.
		internal bool OfferSpeech(Func<string> speech) {
			var mode = Current;
			if (mode == null) return false;
			try {
				return mode.OnCursorSpeech(speech);
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnCursorSpeech threw: " + e);
				return false;
			}
		}

		// Offer a key to the active mode. True when it took the key.
		internal bool Offer(string actionKey) {
			var mode = Current;
			if (mode == null) return false;
			try {
				return mode.OnKey(actionKey);
			} catch (Exception e) {
				Main.Log?.Error("[map] mode " + mode.GetType().Name + " OnKey(" + actionKey + ") threw: " + e);
				return true; // the key was the mode's; do not also run the map's handler on it
			}
		}
	}
}
