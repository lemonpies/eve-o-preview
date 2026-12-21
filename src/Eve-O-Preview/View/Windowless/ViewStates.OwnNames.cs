using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	// A box put into a view (a donor put on a page, PageFromData.Donors; an open section put into a dialog's frame,
	// CharactersMoreSettingsWindowWindow.Full) made its own, and the names that point at its nodes made to follow them
	public sealed partial class ViewStates
	{
		// Each node of the put box whose name is taken takes "~n" (as Compose takes a drawn box), whose key is taken takes "#n" on its stem,
		// so the page finds it by its own key; DrawnBy (and Text.Runs when followRuns is set) follow a renamed node (FollowNames)
		internal static void OwnNames(ElementData put, IEnumerable<string> takenNames, IEnumerable<string> takenKeys, bool followRuns = true)
		{
			HashSet<string> names = new HashSet<string>(takenNames, StringComparer.Ordinal);
			HashSet<string> keys = new HashSet<string>(takenKeys, StringComparer.Ordinal);
			Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (ElementData node in put.Descendants().ToList())
			{
				string name = node.Name;
				for (int i = 1; names.Contains(name); i++)
				{
					name = node.Name + "~" + i.ToString(CultureInfo.InvariantCulture);
				}

				names.Add(name);
				renamed[node.Name] = name;
				node.Name = name;
				if (keys.Contains(node.Key))
				{
					string stem = ViewStates.Stem(node);
					string key = stem;
					for (int i = 1; keys.Contains(key); i++)
					{
						key = stem + "#" + i.ToString(CultureInfo.InvariantCulture);
					}

					node.Id = key;
				}

				keys.Add(node.Key);
			}

			ViewStates.FollowNames(put, renamed, followRuns);
		}

		// The part a node is drawn by (DrawnBy) and, when followRuns is set, the inline elements of its text (Text.Runs) take the new names of the nodes renamed
		internal static void FollowNames(ElementData put, IReadOnlyDictionary<string, string> renamed, bool followRuns = true)
		{
			foreach (ElementData node in put.Descendants())
			{
				node.DrawnBy = node.DrawnBy != null && renamed.TryGetValue(node.DrawnBy, out string by) ? by : node.DrawnBy;
				if (followRuns && node.Text?.Runs != null)
				{
					node.Text.Runs = node.Text.Runs.Select(r => renamed.TryGetValue(r, out string run) ? run : r).ToList();
				}
			}
		}
	}
}
