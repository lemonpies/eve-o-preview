using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A key (a cycle key, a client's own hotkey), before EVE-O works out where it goes (see
	// ThumbnailManager.FollowForegroundAtKey): the foreground on another client than the one EVE-O has in front, from a
	// switch EVE-O didn't start (a click into it, Alt+Tab, Windows handing the focus on), is followed first, as the
	// thumbnail refresh follows it at its next round. Only the foreground changes EVE-O didn't cause itself: after EVE-O's
	// own SetForegroundWindow the foreground is its client, or none while that activation is on its way, so another client
	// in front is the user's (or Windows refused EVE-O's), except for the cases left out here
	static class ForegroundFollow
	{
		// Why the foreground is not followed at a key; null if it is. Left as before: no foreground window (a switch's
		// activation on its way: keys faster than a switch completes chain as the player means them); the client in front
		// already; not a client (another application's window, EVE-O's own); a minimized client (the client just left can be
		// activated by Windows for a moment as it carries out its minimize, and a client that takes a queued activation
		// before its restore is minimized then too); the client of a switch EVE-O started and hasn't carried out
		// (switchPending: a pick activated on the pool thread first, which this key supersedes); a client the steal guard
		// has armed (a late activation or restore of an earlier switch's client, or a client restored ahead: judged at the
		// next look, which knows this key's activation, so the key's own modifier doesn't count as the user's input for it)
		public static string AtKeyRejected(IntPtr foreground, IntPtr active, bool isClient, bool isMinimized, IntPtr switchPending, bool armed)
		{
			if (foreground == IntPtr.Zero)
			{
				return "no_foreground";
			}
			if (foreground == active)
			{
				return "front";
			}
			if (!isClient)
			{
				return "not_client";
			}
			if (isMinimized)
			{
				return "minimized";
			}
			if (foreground == switchPending)
			{
				return "switch_pending";
			}
			if (armed)
			{
				return "armed";
			}
			return null;
		}
	}
}
