using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// One block of a state no single view draws: what the view From draws differently from the view Against (a refusal line, a third
	/// footer hint, the Opt-out settings switch, the Source drop-down, another tab), put on a base view by ViewStates.ShowView. A view is
	/// named by its name, or by "page/name" for a view of another record (06's tallest record)
	/// </summary>
	public sealed class ViewBlock
	{
		public ViewBlock(string from, string against)
		{
			this.From = from ?? throw new ArgumentNullException(nameof(from));
			this.Against = against ?? throw new ArgumentNullException(nameof(against));
		}

		public string From { get; }

		public string Against { get; }

		public override string ToString() => this.From + " against " + this.Against;
	}

	// A window's states combined from blocks: a base view and, for each block, what its From view draws differently from its Against
	// view. Where a block's two views differ:
	// - in a column box (the body, the footer's hints, a section), the places one draws and the other doesn't are taken out or put in, and
	//   the places both draw are compared further down;
	// - in a table frame (a scrolling box holding a table), only its header counts: a header of other columns (another tab) takes the whole
	//   frame from From; its rows, the table's height and its scroll bar's thumb are the page's rows (TableRows), never a difference;
	// - in any other box (a row, a wrap of check boxes), a box whose children or whose children's places in it differ is taken whole from From.
	// The base's boxes are then stacked again: each changed column's children one below the other as the flex column places them, the window
	// as tall as the base and each block's growth (From's height less Against's), its one growing child (the body, then the settings table)
	// taking the room left, the table's own children as tall as the table. A state whose places are those of a drawn view is that view, laid
	// out as drawn
	public sealed partial class ViewStates
	{
		// The states shown from blocks, by their base and blocks (a drawn view where the blocks give one)
		private readonly Dictionary<string, ViewData> _combined = new Dictionary<string, ViewData>(StringComparer.Ordinal);

		/// <summary>
		/// Shows a view by its name, or by "page/name" (a view of another record), with blocks put on it: each what one drawn view draws
		/// differently from another. Where the blocks give the places of a drawn view (the base, then the blocks' From views, then the views in
		/// their order), that view is shown as drawn. A block that changes a place another block changes, or that takes out or puts in what the
		/// state can't, is refused
		/// </summary>
		public void ShowView(string view, params ViewBlock[] blocks)
		{
			ViewData shown = blocks == null || blocks.Length == 0 ? this.ViewNamed(view) : this.Combined(view, blocks);
			this.Shown = shown;
			this.LayOut();
		}

		/// <summary>A view of the states by its name (the first of that name) or by "page/name".</summary>
		internal ViewData ViewNamed(string view)
		{
			return this._views.FirstOrDefault(v => v.Page != null && v.Page + "/" + v.Name == view)
				?? this._views.FirstOrDefault(v => v.Name == view)
				?? throw new KeyNotFoundException("no view " + view + " among the states");
		}

		// The state of a base view and blocks: made once; a drawn view where its places are those of one
		private ViewData Combined(string view, ViewBlock[] blocks)
		{
			ViewData basis = this.ViewNamed(view);
			string key = ViewStates.Named(basis) + "|" + string.Join("|", blocks.Select(b => ViewStates.Named(this.ViewNamed(b.From)) + ">" + ViewStates.Named(this.ViewNamed(b.Against))));
			if (this._combined.TryGetValue(key, out ViewData made))
			{
				return made;
			}

			ViewData combined = this.Compose(basis, blocks);
			HashSet<string> places = ViewStates.Structure(ViewStates.Places(combined));
			// Views of the same places differ only in their rows or the focus (view 9 and the empty tab 10, view 19 and the focused source line): the
			// base, then the blocks' own views, then the others
			ViewData drawn = new[] { basis }.Concat(blocks.Select(b => this.ViewNamed(b.From))).Concat(this._views)
				.FirstOrDefault(v => places.SetEquals(ViewStates.Structure(this._places[v])));
			if (drawn == null)
			{
				this._places[combined] = ViewStates.Places(combined);
			}

			this._combined[key] = drawn ?? combined;
			return drawn ?? combined;
		}

		private static string Named(ViewData view) => view.Page + "/" + view.Name;

		// The places that tell states apart: not a table's rows (the page's), nor a table frame's scroll bar thumb (drawn as the rows give it)
		private static HashSet<string> Structure(Dictionary<string, ElementData> places)
		{
			return new HashSet<string>(places.Where(p => !ViewStates.IsContent(p.Value)).Select(p => p.Key), StringComparer.Ordinal);
		}

		private static bool IsContent(ElementData data)
		{
			if (data.IsAbsolute && data.Parent?.Parent != null && ViewStates.IsFrame(data.Parent.Parent))
			{
				return true;
			}

			for (ElementData walk = data; walk != null; walk = walk.Parent)
			{
				if (ViewStates.LeftOut(walk))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// A base view with blocks put on it, its boxes stacked again (the composition alone: ShowView shows a drawn view where the result has
		/// its places). The result is the base's own copy, named as the base (the window's width is the base's)
		/// </summary>
		internal ViewData Compose(ViewData basis, params ViewBlock[] blocks)
		{
			ViewData combined = ViewStates.Copy(basis);
			float height = basis.Root.Box.Height;
			List<(string Place, int Block)> touched = new List<(string Place, int Block)>();
			HashSet<string> inserted = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);
			for (int b = 0; b < blocks.Length; b++)
			{
				ViewData from = this.ViewNamed(blocks[b].From);
				ViewData against = this.ViewNamed(blocks[b].Against);
				height += from.Root.Box.Height - against.Root.Box.Height;
				List<Change> changes = new List<Change>();
				ViewStates.Differ(against.Root, from.Root, string.Empty, changes);
				foreach (Change change in changes)
				{
					(string Place, int Block) other = touched.FirstOrDefault(t => ViewStates.Overlap(t.Place, change.Place));
					if (other.Place != null)
					{
						throw new ArgumentException(blocks[b] + " changes " + change.Place + ", which " + blocks[other.Block] + " changes too", nameof(blocks));
					}

					touched.Add((change.Place, b));
				}

				foreach (Change change in changes)
				{
					this.Apply(combined, from, change, blocks[b], inserted);
					changed.Add(change.Parent);
				}
			}

			combined.Root.Link(null);
			HashSet<ElementData> dirty = new HashSet<ElementData>();
			Dictionary<string, ElementData> places = ViewStates.Places(combined);
			foreach (string place in changed.Where(places.ContainsKey))
			{
				for (ElementData walk = places[place]; walk != null; walk = walk.Parent)
				{
					dirty.Add(walk);
				}
			}

			ViewStates.Lay(combined.Root, height, dirty);
			if (ElementData.Px(combined.Root.SpecH) != null)
			{
				combined.Root.SpecH = ViewStates.PxOf(height);
			}

			combined.SizeValues = new[] { basis.SizeValues[0], height };
			return combined;
		}

		// ------------------------------------------------------------------ what two views draw differently

		private enum ChangeKind
		{
			Remove,
			Insert,
			Replace,
		}

		private sealed class Change
		{
			public ChangeKind Kind;
			public string Place;
			public string Parent;

			// What From draws there (Insert, Replace)
			public ElementData Drawn;
		}

		// Where Against (was) and From (now) differ under a place both draw
		private static void Differ(ElementData was, ElementData now, string place, List<Change> changes)
		{
			if (ViewStates.IsFrame(was) || ViewStates.IsFrame(now))
			{
				if (!ViewStates.IsFrame(was) || !ViewStates.IsFrame(now) || ViewStates.Header(was) != ViewStates.Header(now))
				{
					changes.Add(new Change { Kind = ChangeKind.Replace, Place = place, Parent = ViewStates.ParentOf(place), Drawn = now });
				}

				return;
			}

			List<(string Place, ElementData Data)> before = ViewStates.ChildPlaces(was, place);
			List<(string Place, ElementData Data)> after = ViewStates.ChildPlaces(now, place);
			if (was.Layout == "column" && now.Layout == "column")
			{
				HashSet<string> drawnAfter = new HashSet<string>(after.Select(a => a.Place), StringComparer.Ordinal);
				HashSet<string> drawnBefore = new HashSet<string>(before.Select(a => a.Place), StringComparer.Ordinal);
				foreach ((string child, ElementData _) in before.Where(c => !drawnAfter.Contains(c.Place)))
				{
					changes.Add(new Change { Kind = ChangeKind.Remove, Place = child, Parent = place });
				}

				foreach ((string child, ElementData data) in after.Where(c => !drawnBefore.Contains(c.Place)))
				{
					changes.Add(new Change { Kind = ChangeKind.Insert, Place = child, Parent = place, Drawn = data });
				}

				foreach ((string child, ElementData data) in before.Where(c => drawnAfter.Contains(c.Place)))
				{
					ViewStates.Differ(data, after.First(a => a.Place == child).Data, child, changes);
				}

				return;
			}

			if (ViewStates.Shape(was) != ViewStates.Shape(now))
			{
				changes.Add(new Change { Kind = ChangeKind.Replace, Place = place, Parent = ViewStates.ParentOf(place), Drawn = now });
			}
		}

		// A box's shape: every box under it by its place, with its place and size in the box and its fixed sizes
		private static string Shape(ElementData box)
		{
			List<string> parts = new List<string>();
			void Walk(ElementData data, string place)
			{
				parts.Add(place + "=" + ViewStates.Round(data.Box.X - box.Box.X) + "," + ViewStates.Round(data.Box.Y - box.Box.Y) + ","
					+ ViewStates.Round(data.Box.Width) + "," + ViewStates.Round(data.Box.Height) + "," + data.SpecW + "," + data.SpecH);
				foreach ((string child, ElementData below) in ViewStates.ChildPlaces(data, place))
				{
					Walk(below, child);
				}
			}

			Walk(box, string.Empty);
			return string.Join(";", parts);
		}

		// A table frame's header: its cells by their places, across and down the frame, and their sizes (a tab's columns); empty for a table
		// that draws no header (07's Collect diagnostics file list), the same in every view of it
		private static string Header(ElementData frame)
		{
			ElementData head = frame.Descendants().First(d => d.Layout == "table").Children.FirstOrDefault(c => ViewStates.Stem(c) == "thead");
			if (head == null)
			{
				return string.Empty;
			}

			return ViewStates.Shape(head) + "@" + ViewStates.Round(head.Box.X - frame.Box.X) + "," + ViewStates.Round(head.Box.Y - frame.Box.Y);
		}

		// The record's precision: hundredths of a px
		private static string Round(float value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

		private static string PxOf(float value) => Round(value) + "px";

		// A box that scrolls a table (06's .tbox and .tbox.plist-tbl)
		private static bool IsFrame(ElementData data) => data.Scroll && data.Descendants().Any(d => d.Layout == "table");

		// A box's children by their places, a table's recorded body rows left out (as Places numbers them)
		private static List<(string Place, ElementData Data)> ChildPlaces(ElementData data, string place)
		{
			List<(string Place, ElementData Data)> children = new List<(string Place, ElementData Data)>();
			Dictionary<string, int> seen = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (ElementData child in data.Children)
			{
				string stem = ViewStates.Stem(child);
				seen[stem] = seen.TryGetValue(stem, out int count) ? count + 1 : 0;
				if (!ViewStates.LeftOut(child))
				{
					children.Add((place + "/" + stem + "[" + seen[stem].ToString(CultureInfo.InvariantCulture) + "]", child));
				}
			}

			return children;
		}

		private static string ParentOf(string place) => place.Substring(0, Math.Max(0, place.LastIndexOf('/')));

		// Whether two places are one, or one is under the other
		private static bool Overlap(string one, string two)
		{
			return one == two || two.StartsWith(one + "/", StringComparison.Ordinal) || one.StartsWith(two + "/", StringComparison.Ordinal);
		}

		// ------------------------------------------------------------------ putting a block's changes on the state

		private void Apply(ViewData combined, ViewData from, Change change, ViewBlock block, HashSet<string> inserted)
		{
			combined.Root.Link(null);
			Dictionary<string, ElementData> places = ViewStates.Places(combined);
			places.TryGetValue(change.Place, out ElementData there);
			switch (change.Kind)
			{
				case ChangeKind.Remove:
					if (there == null)
					{
						throw new ArgumentException(block + " takes out " + change.Place + ", which the state doesn't draw", nameof(block));
					}

					there.Parent.Children.Remove(there);
					return;
				case ChangeKind.Replace:
					if (there == null)
					{
						throw new ArgumentException(block + " changes " + change.Place + ", which the state doesn't draw", nameof(block));
					}

					ElementData replacement = ViewStates.Taken(combined, there, change.Drawn, there.Box.X - change.Drawn.Box.X, there.Box.Y - change.Drawn.Box.Y);
					List<ElementData> siblings = there.Parent.Children;
					siblings[siblings.IndexOf(there)] = replacement;
					return;
			}

			if (there != null)
			{
				throw new ArgumentException(block + " puts in " + change.Place + ", which the state draws already", nameof(block));
			}

			if (!places.TryGetValue(change.Parent, out ElementData parent))
			{
				throw new ArgumentException(block + " puts in " + change.Place + " under " + change.Parent + ", which the state doesn't draw", nameof(block));
			}

			ElementData drawnParent = change.Drawn.Parent;
			ElementData put = ViewStates.Taken(combined, null, change.Drawn, parent.Box.X - drawnParent.Box.X, parent.Box.Y - drawnParent.Box.Y);
			parent.Children.Insert(this.Position(places, parent, change, from, inserted), put);
			inserted.Add(change.Place);
			combined.Root.Link(null);
			if (!ViewStates.Places(combined).TryGetValue(change.Place, out ElementData at) || at != put)
			{
				throw new ArgumentException(block + " puts in " + change.Place + ", which the state would number otherwise", nameof(block));
			}
		}

		// From's box, copied into the state and moved by dx, dy; its names kept unless the state names another box so (then made its own)
		private static ElementData Taken(ViewData combined, ElementData replaced, ElementData drawn, float dx, float dy)
		{
			ElementData copy = ViewStates.Copy(drawn);
			List<ElementData> nodes = copy.Descendants().ToList();
			HashSet<string> names = new HashSet<string>(combined.Elements.Where(e => replaced == null || !replaced.Descendants().Contains(e)).Select(e => e.Name), StringComparer.Ordinal);
			if (nodes.Any(n => names.Contains(n.Name)))
			{
				Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (ElementData node in nodes)
				{
					string name = node.Name;
					for (int i = 1; names.Contains(name) || renamed.ContainsValue(name); i++)
					{
						name = node.Name + "~" + i.ToString(CultureInfo.InvariantCulture);
					}

					renamed[node.Name] = name;
				}

				foreach (ElementData node in nodes)
				{
					node.Name = renamed[node.Name];
					node.DrawnBy = node.DrawnBy != null && renamed.TryGetValue(node.DrawnBy, out string by) ? by : node.DrawnBy;
					node.Group = node.Group != null && renamed.TryGetValue(node.Group, out string group) ? group : node.Group;
				}
			}

			foreach (ElementData node in nodes)
			{
				TableRows.Move(node, dx, dy);
			}

			return copy;
		}

		// Where a box From draws goes among the state's children: after the nearest box before it in From that the state draws, past the boxes
		// earlier blocks put there (in the blocks' order), and after every box a drawn view draws before it and none after it
		private int Position(Dictionary<string, ElementData> places, ElementData parent, Change change, ViewData from, HashSet<string> inserted)
		{
			Dictionary<ElementData, string> placeOf = places.ToDictionary(p => p.Value, p => p.Key);
			List<string> here = parent.Children.Select(c => placeOf[c]).ToList();
			List<string> drawn = ViewStates.ChildPlaces(this.At(from, change.Parent), change.Parent).Select(c => c.Place).ToList();
			int at = 0;
			for (int k = drawn.IndexOf(change.Place) - 1; k >= 0; k--)
			{
				if (here.Contains(drawn[k]))
				{
					at = here.IndexOf(drawn[k]) + 1;
					break;
				}
			}

			while (at < here.Count && inserted.Contains(here[at]) && !(this.Order(here[at], change.Place, change.Parent) == (false, true)))
			{
				at++;
			}

			for (int j = 0; j < here.Count; j++)
			{
				if (this.Order(here[j], change.Place, change.Parent) == (true, false))
				{
					at = Math.Max(at, j + 1);
				}
			}

			return at;
		}

		// Whether a drawn view draws one box before another under a parent, and whether one draws it after
		private (bool Before, bool After) Order(string one, string other, string parent)
		{
			bool before = false, after = false;
			foreach (ViewData view in this._views)
			{
				ElementData under = this.At(view, parent);
				if (under == null)
				{
					continue;
				}

				List<string> order = ViewStates.ChildPlaces(under, parent).Select(c => c.Place).ToList();
				int a = order.IndexOf(one), b = order.IndexOf(other);
				if (a >= 0 && b >= 0)
				{
					before |= a < b;
					after |= a > b;
				}
			}

			return (before, after);
		}

		// ------------------------------------------------------------------ stacking the boxes again

		// A column laid out again: its changed columns as tall as their content, its children one below the other (CSS flex: the first after the
		// column's padding and border and its own top margin, each other after the gap and the margins between), and with a height given, its
		// one growing child taking the room left. A box that moves takes everything in it (its text lines too).
		internal static float Lay(ElementData column, float? height, HashSet<ElementData> dirty)
		{
			List<ElementData> flow = column.Children.Where(c => !c.IsAbsolute).ToList();
			foreach (ElementData child in flow.Where(c => dirty.Contains(c) && c.Layout == "column" && (height == null || c.Grow <= 0f)))
			{
				ViewStates.Lay(child, null, dirty);
			}

			float gap = column.Gap?[0] ?? 0f;
			float spacing = column.PadAt(0) + column.BorderAt(0) + column.PadAt(2) + column.BorderAt(2);
			for (int i = 0; i < flow.Count; i++)
			{
				spacing += flow[i].MarginAt(0) + flow[i].MarginAt(2) + (i > 0 ? gap : 0f);
			}

			ElementData grow = null;
			if (height != null)
			{
				List<ElementData> growing = flow.Where(c => c.Grow > 0f).ToList();
				if (growing.Count != 1)
				{
					throw new NotSupportedException(column.Name + ": " + growing.Count.ToString(CultureInfo.InvariantCulture) + " growing children take the room a combined state gives it; one must");
				}

				grow = growing[0];
				grow.BoxValues[3] = height.Value - spacing - flow.Where(c => c != grow).Sum(c => c.Box.Height);
			}

			float y = column.Box.Y + column.PadAt(0) + column.BorderAt(0);
			for (int i = 0; i < flow.Count; i++)
			{
				ElementData child = flow[i];
				y += child.MarginAt(0) + (i > 0 ? gap + flow[i - 1].MarginAt(2) : 0f);
				float dy = y - child.Box.Y;
				foreach (ElementData node in child.Descendants())
				{
					TableRows.Move(node, 0f, dy);
				}

				y += child.Box.Height;
			}

			column.BoxValues[3] = height ?? (spacing + flow.Sum(c => c.Box.Height));
			if (grow != null)
			{
				if (grow.Layout == "column")
				{
					ViewStates.Lay(grow, grow.Box.Height, dirty);
				}
				else
				{
					ViewStates.Stretch(grow);
				}
			}

			ViewStates.Anchor(column);
			return column.Box.Height;
		}

		// A row given a height: its stretched children as tall as it is inside, and what is anchored in them to their top and bottom
		private static void Stretch(ElementData row)
		{
			if (ElementData.Px(row.SpecH) != null)
			{
				row.SpecH = ViewStates.PxOf(row.Box.Height);
			}

			float inside = row.Box.Height - row.PadAt(0) - row.BorderAt(0) - row.PadAt(2) - row.BorderAt(2);
			foreach (ElementData child in row.Children.Where(c => !c.IsAbsolute && ViewStates.Stretched(row, c)))
			{
				child.BoxValues[3] = inside;
				ViewStates.Anchor(child);
			}
		}

		private static bool Stretched(ElementData row, ElementData child)
		{
			string align = child.AlignSelf == null || child.AlignSelf == "auto" ? row.Align : child.AlignSelf;
			return ElementData.Px(child.SpecH) == null && (align == null || align == "normal" || align == "stretch");
		}

		// A box's children placed out of the flow against its top and bottom (a full scroll bar thumb): as tall as the box leaves them
		private static void Anchor(ElementData box)
		{
			foreach (ElementData child in box.Children.Where(c => c.IsAbsolute && c.Abs.Length == 4))
			{
				float? top = ElementData.Px(child.Abs[0]), bottom = ElementData.Px(child.Abs[2]);
				if (top != null && bottom != null && ElementData.Px(child.SpecH) == null)
				{
					float dy = box.Box.Y + top.Value - child.Box.Y;
					foreach (ElementData node in child.Descendants())
					{
						TableRows.Move(node, 0f, dy);
					}

					child.BoxValues[3] = box.Box.Height - top.Value - bottom.Value;
				}
			}
		}
	}
}
