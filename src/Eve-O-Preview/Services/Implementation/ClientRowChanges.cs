using System.Collections.Generic;

namespace EveOPreview.Services
{
	// What the settings window's client rows (Active Clients, the Hotkeys tab) are told after an update of the previews: the
	// net change of the names that have a row, from the names before and after the update. A name held before and after
	// keeps its row, even when one window let it go and another took it in the same update (an entry handed from a
	// window that closed to the next matching one): published as a removal and an addition, the handler added the new
	// row and then removed it. Pure, so unit tests can cover it (tests/unit/WindowIdentity.Tests).
	//
	// The login title ("EVE") has no row of its own by name; it keeps the handling it had: its additions and removals
	// (a log-off adds it, a log-in removes it) pass through as they come.
	public static class ClientRowChanges
	{
		// before, after: the names with a row (every preview's name but the login title). added, removed: what the update
		// reported, in its order, which the rows keep
		public static (List<string> Added, List<string> Removed) Net(ISet<string> before, ISet<string> after, IEnumerable<string> added, IEnumerable<string> removed, string loginTitle)
		{
			List<string> netAdded = new List<string>();
			List<string> netRemoved = new List<string>();
			HashSet<string> seenAdded = new HashSet<string>(System.StringComparer.Ordinal);
			HashSet<string> seenRemoved = new HashSet<string>(System.StringComparer.Ordinal);

			foreach (string key in added ?? new List<string>())
			{
				if (key == loginTitle)
				{
					netAdded.Add(key);
				}
				else if ((key != null) && !before.Contains(key) && after.Contains(key) && seenAdded.Add(key))
				{
					netAdded.Add(key);
				}
			}

			foreach (string key in removed ?? new List<string>())
			{
				if (key == loginTitle)
				{
					netRemoved.Add(key);
				}
				else if ((key != null) && before.Contains(key) && !after.Contains(key) && seenRemoved.Add(key))
				{
					netRemoved.Add(key);
				}
			}

			// Any other change the update didn't report
			foreach (string key in after)
			{
				if ((key != loginTitle) && !before.Contains(key) && seenAdded.Add(key))
				{
					netAdded.Add(key);
				}
			}

			foreach (string key in before)
			{
				if ((key != loginTitle) && !after.Contains(key) && seenRemoved.Add(key))
				{
					netRemoved.Add(key);
				}
			}

			return (netAdded, netRemoved);
		}
	}
}
