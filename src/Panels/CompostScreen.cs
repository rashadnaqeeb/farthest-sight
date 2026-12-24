using System.Collections.Generic;
using FarthestSight.Game;
using FarthestSight.Map;
using FarthestSight.Screens;
using FarthestSight.UI;
using FarthestSight.UI.Controls;
using FarthestSight.UI.Graph;
using UnityEngine;

namespace FarthestSight.Panels {
	/// <summary>
	/// Spreading compost: a compost yard's Apply Compost (<c>Input_AddCompostToField</c>) puts an
	/// Add Compost button over every crop field in view, each with the field's fertility, and the
	/// player clicks one. The mod lists every crop field, nearest the yard first: "Crop Field, 12,
	/// minus 4, Fertility 52%, Add Compost". Enter presses the field's own button where the game
	/// shows it; one it greys says why in its own words ("No Compost", "Compost Queued"). The game
	/// then queues the compost and stops. Escape stops, as the game's does.
	/// </summary>
	internal sealed class CompostScreen: ViewScreen<CompostYard> {
		public override string Key => "panel.compost";
		public override int Layer => Layers.Panel + 3;

		private static GameManager Game => FfState.Manager;

		private static Input_AddCompostToField State => FfState.FindInputState<Input_AddCompostToField>();

		protected override CompostYard Locate() => null;

		protected override CompostYard Resolve() {
			if (FfState.Scene != FfState.GameScene) return null;
			var state = State;
			return state != null ? state.compostYard : null;
		}

		protected override bool IsShown(CompostYard view) => State != null;

		protected override string Title(CompostYard view) => GameText.Get("UIWidget_AddCompost");

		protected override void Build(GraphBuilder b, CompostYard view) {
			b.BeginStop("fields");
			var fields = Game?.resourceManager?.cropFieldsRO;
			if (fields == null) return;
			var sorted = new List<Cropfield>();
			foreach (var field in fields)
				if (field != null) sorted.Add(field);
			var from = view.transform.position;
			sorted.Sort((a, c) => (a.transform.position - from).sqrMagnitude.CompareTo((c.transform.position - from).sqrMagnitude));
			foreach (var field in sorted) {
				var target = field;
				var node = GraphNodes.Button(() => Line(view, target), () => Add(view, target))
					.WithRefusal(() => Ready(view, target) ? null : Status(view, target));
				b.AddItem(ControlId.Referenced(target, "compost.field:" + target.GetInstanceID()), node);
			}
		}

		// The game's button over a field, where it shows one: the field holds its widgets, so
		// nothing is searched for.
		private static UIAddCompostWidget Widget(Cropfield field) {
			var handler = field.GetComponent<UIWidgetTargetHandler>();
			if (handler == null) return null;
			foreach (var parent in handler.widgetParents)
				if (parent != null && parent.widgetInstance is UIAddCompostWidget widget && widget.cropField == field) return widget;
			return null;
		}

		// As the game's button decides it can be pressed (UIAddCompostWidget.UpdateButton).
		private static bool Ready(CompostYard yard, Cropfield field) =>
			field.fertility != null && !field.HasAppliedCompost() && yard.HasEnoughCompostForField(field);

		// The button's words, as the game sets them.
		private static string Status(CompostYard yard, Cropfield field) {
			if (Ready(yard, field)) return GameText.Get("UIWidget_AddCompost");
			return GameText.Get(field.HasAppliedCompost() ? "UIWidget_CompostQueuedShort" : "UIWidget_NoCompost");
		}

		private static string Line(CompostYard yard, Cropfield field) {
			if (field == null) return null;
			var cell = MapGrid.CellOf(field.transform.position);
			int fertility = Mathf.Clamp(Mathf.RoundToInt(field.GetFertility() * 100f), 0, 100);
			return Spoken.Join(SelectionNames.Of(field.gameObject),
				cell != null ? MapGrid.Coordinates(cell.Value) : null,
				Loc.T("map.label.fertility") + " " + Loc.T("common.value.percent", new { value = fertility }),
				Status(yard, field));
		}

		// The field's own button where the game shows one. A field out of view has none: the mod
		// raises what that button raises (UIAddCompostWidget.OnAddCompost).
		private void Add(CompostYard yard, Cropfield field) {
			if (!Ready(yard, field)) { ControlNodes.Refuse(); return; }
			var widget = Widget(field);
			if (widget != null && widget.addCompostButton != null && widget.addCompostButton.isActiveAndEnabled) {
				ControlNodes.Click(widget.addCompostButton);
				return;
			}
			Audio.GameActions.During(() => Game?.eventManager?.Raise(new CropFieldSelectedForCompostEvent(field)));
		}

		protected override void Close(CompostYard view) =>
			FfState.Manager?.inputManager?.inputStateMachine?.PushGlobalSignal(new EscapeSignal());
	}
}
