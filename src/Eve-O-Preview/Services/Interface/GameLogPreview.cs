using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	// What the game log needs of a client's preview (game-log design 6): its window and title, and the calls that put the log's
	// system name, markers, ISK text and damage texts on it. ThumbnailView is the one production implementation; GameLogViews holds the rest of the wiring, so
	// it is tested with a fake in GameLog.Tests without the thumbnail manager or a form.
	public interface IGameLogPreview
	{
		IntPtr Id { get; }

		int ProcessId { get; }

		string WindowTitle { get; }

		// The label the pipe's system name uses (design 5)
		void ShowSystem(string systemName);

		// The name on that label now, empty when none: the system the Dotlan button opens, read only
		string ShownSystem { get; }

		// The hub's list, most urgent first; an empty list takes everything off (design 4)
		void ShowMarkers(IReadOnlyList<GameLogMarker> markers);

		// The markers that wait for their client to be looked at: is it now? Asked at each refresh of the manager's, as a hidden preview is
		// refreshed no other way, and at each switch, for the client being left and the new one; what changed is painted at once
		void KeepFocusMarkers();

		// The ISK counter's text (bottom left, moved if a label is there); empty takes it off
		void ShowIsk(string text);

		// The damage meter's two texts; an empty one takes its text off
		void ShowDamage(string incoming, string outgoing);
	}
}
