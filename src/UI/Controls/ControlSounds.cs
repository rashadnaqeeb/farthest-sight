using System;
using FarthestSight.Audio;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.UI.Controls {
	/// <summary>
	/// The sound of a control the player works, whatever screen it is on, from its kind and from
	/// what the press or the step changed. A window it opens, or what came of it, says more and is
	/// heard instead (<see cref="SoundChoice"/>). A refusal has its own (<see cref="ControlNodes.Refuse()"/>).
	/// </summary>
	internal static class ControlSounds {
		/// <summary>Press a node: Enter, Backspace, or a tab the focus came onto.</summary>
		internal static void Press(GraphNode node, Action press) {
			var v = node.Vtable;
			var type = v.ControlType;
			// Opening and closing a group is moving about.
			if (v.NoSound || type == ControlTypes.Group) {
				press();
				return;
			}
			bool pick = type == ControlTypes.Tab || type == ControlTypes.RadioButton;
			bool? was = pick ? !string.IsNullOrEmpty(Part(v, AnnouncementKinds.Selected)) : On(v);
			press();
			if (ControlNodes.Refused) return;
			if (pick) {
				if (was == true) return; // picked already
				if (type == ControlTypes.Tab) InterfaceSounds.ChangeSection();
				else InterfaceSounds.ButtonPress();
				return;
			}
			bool? now = On(v);
			if (type != ControlTypes.Toggle || now == null || now == was) InterfaceSounds.ButtonPress();
			else if (now.Value) InterfaceSounds.SwitchOn();
			else InterfaceSounds.SwitchOff();
		}

		// A step the game had not carried out by the end of the key: some of its panels write the new
		// number a moment later.
		private static NodeVtable _stepped;
		private static string _before;
		private static int _sign, _since;
		private const int StepFrames = 10;

		/// <summary>Step a value with Left or Right.</summary>
		internal static void Adjust(GraphNode node, int sign, Action step) {
			_stepped = null;
			var v = node.Vtable;
			string was = Reading(v);
			step();
			if (ControlNodes.Refused || v.NoSound) return;
			if (Reading(v) != was) {
				Step(sign);
				return;
			}
			if (AtEnd(v)) {
				InterfaceSounds.LimitReached();
				return;
			}
			_stepped = v;
			_before = was;
			_sign = sign;
			_since = Time.frameCount;
		}

		private static void Step(int sign) {
			if (sign > 0) InterfaceSounds.Increase();
			else InterfaceSounds.Decrease();
		}

		/// <summary>Per frame: a step still waiting for its number. One that never moves it was at the
		/// value's end.</summary>
		internal static void Tick() {
			if (_stepped == null) return;
			if (Reading(_stepped) != _before) Step(_sign);
			else if (Time.frameCount - _since < StepFrames) return;
			else InterfaceSounds.LimitReached();
			_stepped = null;
		}

		internal static void Reset() => _stepped = null;

		private static bool? On(NodeVtable v) {
			try {
				if (v.IsOn != null) return v.IsOn();
			} catch (Exception e) {
				LogOnce.Error("[control sounds] state", e);
				return null;
			}
			string value = Part(v, AnnouncementKinds.Value);
			return value == null ? (bool?)null : value == Loc.T("common.value.on") ? true : value == Loc.T("common.value.off") ? false : (bool?)null;
		}

		// Whether the control has just answered that its value goes no further.
		private static bool AtEnd(NodeVtable v) {
			try {
				string said = v.StateText?.Invoke();
				return said != null && (said == Loc.T("common.value.max") || said == Loc.T("common.value.min"));
			} catch (Exception e) {
				LogOnce.Error("[control sounds] answer", e);
				return false;
			}
		}

		// What a step changes: the value, or the whole line of a control that has none apart.
		private static string Reading(NodeVtable v) {
			string value = Part(v, AnnouncementKinds.Value);
			if (value != null) return value;
			try {
				var line = new System.Text.StringBuilder();
				foreach (var part in v.Announcements) line.Append(part.Text()).Append('\n');
				return line.ToString();
			} catch (Exception) {
				return null;
			}
		}

		// A part of the node's line, read now. Null when there is none, or its control has gone with
		// the press.
		private static string Part(NodeVtable v, string kind) {
			try {
				foreach (var part in v.Announcements)
					if (part.Kind == kind) return part.Text();
			} catch (Exception) {
				// The press took the control away: nothing to compare.
			}
			return null;
		}
	}
}
