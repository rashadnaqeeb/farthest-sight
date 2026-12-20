using System.Collections.Generic;
using FarthestSight.UI.Graph;
using Xunit;

namespace FarthestSight.Tests {
	/// <summary>A group's state is said before its description, which may be long; the position
	/// stays last.</summary>
	public class ReadoutOrderTests {
		private static GraphNode Node(params NodeAnnouncement[] parts) => new GraphNode {
			Id = ControlId.Structural("n"),
			Vtable = new NodeVtable { Announcements = new List<NodeAnnouncement>(parts) },
		};

		private static NodeAnnouncement Part(string text, string kind) => new NodeAnnouncement(() => text, kind: kind);

		[Fact]
		public void TheStateComesBeforeTheDescriptionAndThePositionLast() {
			var oldState = GraphAnnouncer.ExpandedStateText;
			var oldPos = GraphAnnouncer.PositionText;
			try {
				GraphAnnouncer.ExpandedStateText = open => open ? "expanded" : "collapsed";
				GraphAnnouncer.PositionText = (i, n) => i + " of " + n;
				var node = Node(Part("Notifications", AnnouncementKinds.Label), Part("Customize which notifications are shown.", AnnouncementKinds.Tooltip));
				node.Expandable = true;
				node.PositionIndex = 2;
				node.PositionCount = 3;
				Assert.Equal("Notifications, collapsed, Customize which notifications are shown., 2 of 3", GraphAnnouncer.LeafText(node));
			} finally {
				GraphAnnouncer.ExpandedStateText = oldState;
				GraphAnnouncer.PositionText = oldPos;
			}
		}

		[Fact]
		public void WithoutADescriptionTheStateEndsTheLine() {
			var oldState = GraphAnnouncer.ExpandedStateText;
			try {
				GraphAnnouncer.ExpandedStateText = open => open ? "expanded" : "collapsed";
				var node = Node(Part("Hints", AnnouncementKinds.Label));
				node.Expandable = true;
				node.Expanded = true;
				Assert.Equal("Hints, expanded", GraphAnnouncer.LeafText(node));
			} finally {
				GraphAnnouncer.ExpandedStateText = oldState;
			}
		}
	}
}
