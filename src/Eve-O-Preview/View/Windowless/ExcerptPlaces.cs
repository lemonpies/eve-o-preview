using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// An excerpt's elements on its page (Cause 2): an excerpt view that shows a page's element (shows: "card#0") draws that element's box
	/// cut out as a callout, with ids of its own ("card", "frow#1", "btn@d4c2792a72" where the page has "card#0", "frow#1",
	/// "btn@a0756961de#0"). Each excerpt element is the page's element at the same relative place in that box: matched child by child from
	/// the shown element down, first by its key without the record's number (ViewStates.Stem) and how many siblings before it share it,
	/// then, for one left over, by its kind and its class (the key before its ':' or '@') among the page's children left over. A page box
	/// the excerpt doesn't draw (05's .card-split, which the cut-out card leaves out) is passed through to its children
	/// </summary>
	internal static class ExcerptPlaces
	{
		/// <summary>
		/// The page's element of each excerpt element, by relative place under the element the excerpt shows; empty where the excerpt shows
		/// none of the page's elements, or its root is another kind of box than the one it shows (06's part views: a .dd-wrap that shows a
		/// .cmb)
		/// </summary>
		internal static Dictionary<ElementData, ElementData> Match(ViewData page, ViewData excerpt)
		{
			Dictionary<ElementData, ElementData> matched = new Dictionary<ElementData, ElementData>();
			ElementData target = ExcerptPlaces.Target(page, excerpt);
			if (target != null)
			{
				ExcerptPlaces.Pair(excerpt.Root, target, matched);
			}

			return matched;
		}

		/// <summary>
		/// The page's element of each element of a companion record: an excerpt that shows one of the page's elements as Match pairs them; any
		/// other (a whole page drawn in other states, 02's greyed-states page beside 02's page; an excerpt that shows a whole page, the shared
		/// sheet's panel of 04) by relative place from its first box, in document order, whose children are, by their keys without the record's
		/// number, the children of exactly one box of the page (02's frame; the sheet's cg04-wrap, 04's host-inner); else none
		/// </summary>
		internal static Dictionary<ElementData, ElementData> MatchCompanion(ViewData page, ViewData companion)
		{
			if (ExcerptPlaces.Target(page, companion) != null)
			{
				return ExcerptPlaces.Match(page, companion);
			}

			Dictionary<ElementData, ElementData> matched = new Dictionary<ElementData, ElementData>();
			foreach (ElementData node in companion.Root.Descendants().Where(d => d.Children.Count > 0))
			{
				List<string> stems = node.Children.Select(ViewStates.Stem).ToList();
				List<ElementData> same = page.Elements.Where(e => e.Children.Select(ViewStates.Stem).SequenceEqual(stems, StringComparer.Ordinal)).Take(2).ToList();
				if (same.Count == 1)
				{
					ExcerptPlaces.Pair(node, same[0], matched);
					break;
				}
			}

			return matched;
		}

		/// <summary>The page's element an excerpt shows, where its root is the same kind of box (its key without the record's number), or null.</summary>
		internal static ElementData Target(ViewData page, ViewData excerpt)
		{
			if (excerpt.Kind != "excerpt" || excerpt.Shows == null)
			{
				return null;
			}

			ElementData target = page.Elements.FirstOrDefault(e => e.Key == excerpt.Shows) ?? page.Elements.FirstOrDefault(e => e.Name == excerpt.Shows);
			return target != null && ViewStates.Stem(target) == ViewStates.Stem(excerpt.Root) ? target : null;
		}

		private static void Pair(ElementData drawn, ElementData on, Dictionary<ElementData, ElementData> matched)
		{
			matched[drawn] = on;
			List<ElementData> wanted = drawn.Children;
			HashSet<string> stems = new HashSet<string>(wanted.Select(ViewStates.Stem), StringComparer.Ordinal);
			List<ElementData> offered = ExcerptPlaces.Offered(on, stems, wanted.Select(ExcerptPlaces.Class).ToList());
			Dictionary<ElementData, ElementData> pairs = new Dictionary<ElementData, ElementData>();

			// By stem and how many before share it
			foreach (IGrouping<string, ElementData> same in wanted.GroupBy(ViewStates.Stem))
			{
				List<ElementData> there = offered.Where(o => ViewStates.Stem(o) == same.Key).ToList();
				int k = 0;
				foreach (ElementData child in same)
				{
					if (k < there.Count)
					{
						pairs[child] = there[k];
					}

					k++;
				}
			}

			// Left over: by kind and class among the page's children left over, in their order
			List<ElementData> left = offered.Where(o => !pairs.ContainsValue(o)).ToList();
			foreach (ElementData child in wanted.Where(w => !pairs.ContainsKey(w)))
			{
				ElementData same = left.FirstOrDefault(o => o.Kind == child.Kind && ExcerptPlaces.Class(o) == ExcerptPlaces.Class(child));
				if (same != null)
				{
					pairs[child] = same;
					left.Remove(same);
				}
			}

			foreach (KeyValuePair<ElementData, ElementData> pair in pairs)
			{
				ExcerptPlaces.Pair(pair.Key, pair.Value, matched);
			}
		}

		// The page's children an excerpt's children are matched among: a child the excerpt draws no box of its stem or class for, that holds
		// boxes, gives its children in its place (a box the cut-out leaves out)
		private static List<ElementData> Offered(ElementData on, HashSet<string> stems, List<string> classes)
		{
			List<ElementData> offered = new List<ElementData>();
			foreach (ElementData child in on.Children)
			{
				if (!stems.Contains(ViewStates.Stem(child)) && !classes.Contains(ExcerptPlaces.Class(child)) && child.Children.Count > 0)
				{
					offered.AddRange(ExcerptPlaces.Offered(child, stems, classes));
				}
				else
				{
					offered.Add(child);
				}
			}

			return offered;
		}

		// A record's class part of its key: before its text's ':' or its control's '@', without the record's number ("btn" of "btn@a0756961de#0")
		private static string Class(ElementData data)
		{
			string stem = ViewStates.Stem(data);
			int end = stem.IndexOfAny(new[] { ':', '@' });
			return end < 0 ? stem : stem.Substring(0, end);
		}
	}
}
