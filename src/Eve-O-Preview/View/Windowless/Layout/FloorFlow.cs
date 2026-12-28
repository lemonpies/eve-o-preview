using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// The English floor (the boxes LayoutPass grows) of a view with boxes taken out of its flow or put into it: as the browser lays the same
	/// document out with an element display: none, or with an element of another view in it. A box taken out gives up its room: its parent's
	/// children close up (a column's following children move up by its height, its margins and the gap before the next; a row's by its width, its
	/// margins and the gap) and every box above it that its content sizes is laid out again, a row as tall as its tallest child (a stretched
	/// child counts at the height its own content needs) and at least its CSS min-height, a column as tall as its children stacked, the window's
	/// root as tall as its content. A box of fixed CSS height keeps it. Boxes a row stretches, a column's growing child and its auto margins take
	/// the room their box gives them; a row's children stay where their CSS alignment puts them in its new height (a centred child moves by half
	/// the change). A box put in is placed where its parent's flow puts it and makes room the same way. Only flex rows and columns are laid out
	/// again, and a table a whole row is taken out of: a box taken out of or put into any other kind (a grid, a wrap, a table's cells) is refused,
	/// as is a CSS layout the flow here doesn't follow (a column spaced by justify-content)
	/// </summary>
	internal static class FloorFlow
	{
		// Less than this is no change: the record's precision is a hundredth of a px
		private const float Step = 0.005f;

		/// <summary>The view without the nodes named and everything under them: its own copy, laid out again (the recorded view stays as it was read).</summary>
		internal static ViewData Without(ViewData view, IReadOnlyCollection<string> hidden)
		{
			ViewData copy = ViewStates.Copy(view);
			HashSet<string> names = new HashSet<string>(hidden, StringComparer.Ordinal);
			List<ElementData> taken = copy.Elements.Where(e => e.Parent != null && names.Contains(e.Name) && !FloorFlow.Above(e).Any(a => names.Contains(a.Name))).ToList();
			foreach (ElementData node in taken)
			{
				FloorFlow.Take(node);
			}

			copy.Root.Link(null);
			return copy;
		}

		/// <summary>Takes a node out of its parent: out of the flow, its room given up and the boxes above it laid out again.</summary>
		internal static void Take(ElementData node)
		{
			ElementData parent = node.Parent ?? throw new ArgumentException(node.Name + ": the root is never taken out", nameof(node));
			if (node.Layout == "trow")
			{
				FloorFlow.TakeRow(node);
				return;
			}

			parent.Children.Remove(node);
			if (!node.IsAbsolute)
			{
				FloorFlow.Up(parent);
			}
		}

		// Takes a row out of its table (02's and 07's Wormhole class row while System name is off): the rows and row groups below it move up by
		// its height, its group and the table lose that height, their columns stay, and the boxes above the table are laid out again
		private static void TakeRow(ElementData row)
		{
			ElementData group = row.Parent;
			ElementData table = group.Layout == "table" ? group : group.Parent;
			float height = row.Box.Height;
			List<ElementData> below = group.Children.Skip(group.Children.IndexOf(row) + 1).ToList();
			if (group != table)
			{
				below.AddRange(table.Children.Skip(table.Children.IndexOf(group) + 1));
				group.BoxValues[3] -= height;
			}

			foreach (ElementData box in below)
			{
				FloorFlow.Move(box, 0f, -height);
			}

			group.Children.Remove(row);
			table.BoxValues[3] -= height;
			FloorFlow.Up(table.Parent);
		}

		/// <summary>
		/// Puts a node under a parent at a place among its children: placed where the parent's flow puts it (across a column as its alignment
		/// places it, down a row at its alignment in the row), and the boxes above it laid out again
		/// </summary>
		internal static void Put(ElementData parent, ElementData node, int index)
		{
			parent.Children.Insert(index, node);
			node.Link(parent);
			if (node.IsAbsolute)
			{
				throw new NotSupportedException(node.Name + ": a box placed out of the flow is never put in");
			}

			if (FloorFlow.IsColumn(parent))
			{
				(float start, float size) = FloorFlow.Content(parent, true);
				float x = FloorFlow.StretchesAcross(parent, node) ? start + node.MarginAt(3) : FloorFlow.Aligned(parent, node, start, size, true);
				FloorFlow.Move(node, x - node.Box.X, 0f);
				if (FloorFlow.StretchesAcross(parent, node))
				{
					FloorFlow.SetWidth(node, size - node.MarginAt(3) - node.MarginAt(1));
				}
			}
			else if (FloorFlow.IsRow(parent))
			{
				(float start, float size) = FloorFlow.Content(parent, false);
				float y = FloorFlow.StretchesDown(parent, node) ? start + node.MarginAt(0) : FloorFlow.Aligned(parent, node, start, size, false);
				FloorFlow.Move(node, 0f, y - node.Box.Y);
			}

			FloorFlow.FollowProbe(parent, node, index);
			FloorFlow.Up(parent);
		}

		// A box put in moves with the box before it as the window grows (first in its parent: with the parent). Its own probe is its own view's:
		// kept, extra height would open as a gap round the box, and a growing table before it would get only a part of it (FlexNode.ExtraWeights)
		private static void FollowProbe(ElementData parent, ElementData node, int index)
		{
			bool column = FloorFlow.IsColumn(parent);
			if (!column && !FloorFlow.IsRow(parent))
			{
				return;
			}

			int at = column ? 1 : 0;
			float[] Probe(ElementData box) => (column ? box.ProbeH : box.ProbeW) ?? new float[4];
			ElementData before = parent.Children.Take(index).LastOrDefault(c => !c.IsAbsolute);
			float follow = (before == null ? Probe(parent)[at] : Probe(before)[at] + Probe(before)[at + 2]) - Probe(node)[at];
			foreach (ElementData box in node.Descendants())
			{
				float[] moved = Probe(box).ToArray();
				moved[at] += follow;
				if (column)
				{
					box.ProbeH = moved;
				}
				else
				{
					box.ProbeW = moved;
				}
			}
		}

		// The boxes from a changed one up to the root laid out again, as far as their sizes change
		private static void Up(ElementData box)
		{
			for (ElementData walk = box; walk != null; walk = walk.Parent)
			{
				float width = walk.Box.Width;
				float height = walk.Box.Height;
				if (FloorFlow.IsColumn(walk))
				{
					FloorFlow.Stack(walk, null);
				}
				else if (FloorFlow.IsRow(walk))
				{
					FloorFlow.Line(walk);
				}
				else
				{
					throw new NotSupportedException(walk.Name + ": its children change, but a " + walk.Layout + " box is never laid out again (only flex rows and columns are)");
				}

				if ((Math.Abs(walk.Box.Width - width) <= Step && Math.Abs(walk.Box.Height - height) <= Step) || walk.IsAbsolute)
				{
					return;
				}

				if (walk.Parent == null && ElementData.Px(walk.SpecH) != null)
				{
					// The window's root is as tall as its content (as a combined state's, ViewStates.Compose)
					walk.SpecH = FloorFlow.PxOf(walk.Box.Height);
				}
			}
		}

		// ------------------------------------------------------------------ a column

		// A column's children one below the other (CSS flex: the first after the padding, the border and its own top margin, each other after
		// the gap and the margins between), the column as tall as they are (its growing children at the height their own content needs) and its
		// min-height, or the height given (a row stretching it, a column growing it); a fixed height kept. Room left goes to its growing
		// children, else to its auto margins
		private static void Stack(ElementData column, float? given)
		{
			List<ElementData> flow = column.Children.Where(c => !c.IsAbsolute).ToList();
			float gap = column.Gap?[0] ?? 0f;
			float insets = FloorFlow.Insets(column, false);
			float spacing = insets + flow.Select((c, i) => FloorFlow.MarginsOf(c, false) + (i > 0 ? gap : 0f)).Sum();
			float content = spacing + flow.Sum(c => c.Grow > 0f ? FloorFlow.Intrinsic(c) : c.Box.Height);
			float height = given ?? FloorFlow.FixedHeight(column) ?? FloorFlow.Capped(column, Math.Max(content, ElementData.Px(column.MinH) ?? 0f));
			float free = height - content;
			List<ElementData> growing = flow.Where(c => c.Grow > 0f).ToList();
			float growth = growing.Sum(c => c.Grow);
			foreach (ElementData child in growing)
			{
				FloorFlow.SetHeight(child, FloorFlow.Intrinsic(child) + (free > Step ? free * child.Grow / growth : 0f));
			}

			int autos = growing.Count > 0 || free <= Step ? 0 : flow.Sum(c => (c.AutoMargin(0) ? 1 : 0) + (c.AutoMargin(2) ? 1 : 0));
			if (free > Step && growing.Count == 0 && autos == 0 && !FloorFlow.Packed(column.Justify))
			{
				throw new NotSupportedException(column.Name + ": a column spaced by justify-content " + column.Justify + " is never laid out again");
			}

			float y = column.Box.Y + FloorFlow.Start(column, false);
			for (int i = 0; i < flow.Count; i++)
			{
				ElementData child = flow[i];
				y += (i > 0 ? gap : 0f) + (child.AutoMargin(0) && autos > 0 ? free / autos : child.AutoMargin(0) ? 0f : child.MarginAt(0));
				FloorFlow.Move(child, 0f, y - child.Box.Y);
				y += child.Box.Height + (child.AutoMargin(2) && autos > 0 ? free / autos : child.AutoMargin(2) ? 0f : child.MarginAt(2));
			}

			column.BoxValues[3] = height;
			FloorFlow.Anchor(column, false);
		}

		// ------------------------------------------------------------------ a row

		// A row's children side by side: placed again from its start as its justify-content and auto margins place them, its growing children
		// taking the room left; as wide as they are where its content sizes it; as tall as its tallest child (a stretched one at the height its
		// own content needs) and its min-height, or its fixed height; its stretched children as tall as it is inside, every other one where its
		// alignment puts it
		private static void Line(ElementData row)
		{
			FloorFlow.Across(row);
			List<ElementData> flow = row.Children.Where(c => !c.IsAbsolute).ToList();
			float inner = flow.Select(c => (FloorFlow.StretchesDown(row, c) ? FloorFlow.Intrinsic(c) : c.Box.Height) + FloorFlow.MarginsOf(c, false)).DefaultIfEmpty(0f).Max();
			float insets = FloorFlow.Insets(row, false);
			float height = FloorFlow.FixedHeight(row) ?? FloorFlow.Capped(row, Math.Max(inner + insets, ElementData.Px(row.MinH) ?? 0f));
			FloorFlow.Down(row, height);
		}

		// The row's children across: from its start, as its justify-content, auto margins and growing children place them; its width its
		// children's where its content sizes it
		private static void Across(ElementData row)
		{
			List<ElementData> flow = row.Children.Where(c => !c.IsAbsolute).ToList();
			float gap = row.Gap?[1] ?? 0f;
			float used = flow.Select((c, i) => c.Box.Width + FloorFlow.MarginsOf(c, true) + (i > 0 ? gap : 0f)).Sum();
			if (FloorFlow.SizedByContentAcross(row))
			{
				row.BoxValues[2] = used + FloorFlow.Insets(row, true);
			}

			float free = row.Box.Width - FloorFlow.Insets(row, true) - used;
			List<ElementData> growing = flow.Where(c => c.Grow > 0f).ToList();
			if (free > Step && growing.Count > 0)
			{
				float growth = growing.Sum(c => c.Grow);
				foreach (ElementData child in growing)
				{
					FloorFlow.SetWidth(child, child.Box.Width + (free * child.Grow / growth));
				}

				free = 0f;
			}

			int autos = free > Step ? flow.Sum(c => (c.AutoMargin(3) ? 1 : 0) + (c.AutoMargin(1) ? 1 : 0)) : 0;
			float lead = 0f;
			float between = 0f;
			if (free > Step && autos == 0)
			{
				switch (row.Justify)
				{
					case "center":
						lead = free / 2f;
						break;
					case "end":
					case "flex-end":
					case "right":
						lead = free;
						break;
					case "space-between":
						between = flow.Count > 1 ? free / (flow.Count - 1) : 0f;
						break;
					default:
						if (!FloorFlow.Packed(row.Justify))
						{
							throw new NotSupportedException(row.Name + ": a row spaced by justify-content " + row.Justify + " is never laid out again");
						}

						break;
				}
			}

			float x = row.Box.X + FloorFlow.Start(row, true) + lead;
			for (int i = 0; i < flow.Count; i++)
			{
				ElementData child = flow[i];
				x += (i > 0 ? gap + between : 0f) + (child.AutoMargin(3) && autos > 0 ? free / autos : child.AutoMargin(3) ? 0f : child.MarginAt(3));
				FloorFlow.Move(child, x - child.Box.X, 0f);
				x += child.Box.Width + (child.AutoMargin(1) && autos > 0 ? free / autos : child.AutoMargin(1) ? 0f : child.MarginAt(1));
			}

			FloorFlow.Anchor(row, true);
		}

		// The row at a height: its stretched children as tall as it is inside, every other one placed where its alignment puts it in the new
		// height (centred or at the end, as tall as it is now: a child laid out again may have changed its own height), one at the start or
		// a baseline staying where it is
		private static void Down(ElementData row, float height)
		{
			float inner = height - FloorFlow.Insets(row, false);
			float top = row.Box.Y + FloorFlow.Start(row, false);
			row.BoxValues[3] = height;
			foreach (ElementData child in row.Children.Where(c => !c.IsAbsolute))
			{
				if (FloorFlow.StretchesDown(row, child))
				{
					FloorFlow.Move(child, 0f, top + child.MarginAt(0) - child.Box.Y);
					FloorFlow.SetHeight(child, inner - FloorFlow.MarginsOf(child, false));
					continue;
				}

				string align = FloorFlow.AlignOf(row, child);
				if (align == "center" || align == "end")
				{
					FloorFlow.Move(child, 0f, FloorFlow.Aligned(row, child, top, inner, false) - child.Box.Y);
				}
			}

			FloorFlow.Anchor(row, false);
		}

		// ------------------------------------------------------------------ sizes given from above

		// A box given a height by its parent (a row stretching it, a column growing it): its children laid out in it
		private static void SetHeight(ElementData box, float height)
		{
			if (Math.Abs(box.Box.Height - height) <= Step)
			{
				return;
			}

			if (FloorFlow.IsColumn(box))
			{
				FloorFlow.Stack(box, height);
			}
			else if (FloorFlow.IsRow(box))
			{
				FloorFlow.Down(box, height);
			}
			else if (box.Children.Count == 0 && box.Text == null)
			{
				box.BoxValues[3] = height;
			}
			else
			{
				throw new NotSupportedException(box.Name + ": a " + box.Layout + " box is given another height, which is never laid out again");
			}
		}

		// A box given a width by its parent (a row growing it, a column stretching it): its children laid out in it
		private static void SetWidth(ElementData box, float width)
		{
			if (Math.Abs(box.Box.Width - width) <= Step)
			{
				return;
			}

			if (box.Children.Count == 0 && box.Text == null)
			{
				box.BoxValues[2] = width;
				return;
			}

			box.BoxValues[2] = width;
			if (FloorFlow.IsRow(box))
			{
				FloorFlow.Across(box);
			}
			else if (FloorFlow.IsColumn(box))
			{
				(float start, float size) = FloorFlow.Content(box, true);
				foreach (ElementData child in box.Children.Where(c => !c.IsAbsolute))
				{
					if (FloorFlow.StretchesAcross(box, child))
					{
						FloorFlow.SetWidth(child, size - FloorFlow.MarginsOf(child, true));
					}
					else
					{
						FloorFlow.Move(child, FloorFlow.Aligned(box, child, start, size, true) - child.Box.X, 0f);
					}
				}

				FloorFlow.Anchor(box, true);
			}
			else
			{
				throw new NotSupportedException(box.Name + ": a " + box.Layout + " box is given another width, which is never laid out again");
			}
		}

		// The border-box height a box's own content needs: a fixed height; a column's children stacked (its growing ones at theirs); a row's
		// tallest child (a stretched one at its own), either no taller than its box where it is a framed list's scroll body (Capped); an empty
		// box its padding and border; any other box (a text, an icon, a wrap) as drawn, unless a row stretches it, which is never worked out here
		private static float Intrinsic(ElementData box)
		{
			float? fixedHeight = FloorFlow.FixedHeight(box);
			if (fixedHeight != null)
			{
				return fixedHeight.Value;
			}

			float min = ElementData.Px(box.MinH) ?? 0f;
			List<ElementData> flow = box.Children.Where(c => !c.IsAbsolute).ToList();
			if (FloorFlow.IsColumn(box))
			{
				float gap = box.Gap?[0] ?? 0f;
				float stacked = FloorFlow.Insets(box, false) + flow.Select((c, i) => (c.Grow > 0f ? FloorFlow.Intrinsic(c) : c.Box.Height) + FloorFlow.MarginsOf(c, false) + (i > 0 ? gap : 0f)).Sum();
				return FloorFlow.Capped(box, Math.Max(stacked, min));
			}

			if (FloorFlow.IsRow(box))
			{
				float tallest = flow.Select(c => (FloorFlow.StretchesDown(box, c) ? FloorFlow.Intrinsic(c) : c.Box.Height) + FloorFlow.MarginsOf(c, false)).DefaultIfEmpty(0f).Max();
				return FloorFlow.Capped(box, Math.Max(tallest + FloorFlow.Insets(box, false), min));
			}

			if (box.Children.Count == 0 && box.Text == null && box.Icon == null)
			{
				return Math.Max(FloorFlow.Insets(box, false), min);
			}

			if (box.Parent != null && FloorFlow.IsRow(box.Parent) && FloorFlow.StretchesDown(box.Parent, box))
			{
				throw new NotSupportedException(box.Name + ": a " + box.Layout + " box stretched by its row, whose own height is never worked out here");
			}

			return box.Box.Height;
		}

		// ------------------------------------------------------------------ CSS

		private static bool IsColumn(ElementData box) => box.Layout == "column";

		private static bool IsRow(ElementData box) => box.Layout == "row";

		// justify-content that packs the children at the start (the browser's normal)
		private static bool Packed(string justify) => justify == null || justify == "normal" || justify == "flex-start" || justify == "start" || justify == "left" || justify == "stretch";

		private static string AlignOf(ElementData parent, ElementData child)
		{
			string align = child.AlignSelf == null || child.AlignSelf == "auto" ? parent.Align : child.AlignSelf;
			switch (align)
			{
				case "center":
					return "center";
				case "flex-end":
				case "end":
				case "self-end":
					return "end";
				case null:
				case "normal":
				case "stretch":
					return "stretch";
				default:
					return "start";
			}
		}

		// A row's child as tall as the row inside: aligned stretch (the normal) with no height of its own and no auto margin down
		private static bool StretchesDown(ElementData row, ElementData child)
		{
			return FloorFlow.AlignOf(row, child) == "stretch" && ElementData.Px(child.SpecH) == null && child.SpecH?.Contains('%') != true
				&& !child.AutoMargin(0) && !child.AutoMargin(2);
		}

		// A column's child as wide as the column inside: aligned stretch with no width of its own, not an inline-level box
		private static bool StretchesAcross(ElementData column, ElementData child)
		{
			return FloorFlow.AlignOf(column, child) == "stretch" && (child.SpecW == null || child.SpecW == "auto" || child.SpecW == "100%") && !child.Inline
				&& !child.AutoMargin(1) && !child.AutoMargin(3);
		}

		// Whether a row's width is its children's: a row's child that doesn't grow, an inline-level box, a column's child aligned off the
		// stretch, or a box out of the flow not held at both sides, none with a width of its own
		private static bool SizedByContentAcross(ElementData row)
		{
			ElementData parent = row.Parent;
			if (parent == null || ElementData.Px(row.SpecW) != null || row.SpecW?.Contains('%') == true)
			{
				return false;
			}

			if (row.IsAbsolute)
			{
				// A box out of the flow is as wide as its content (CSS shrink-to-fit) unless it is held at both its left and its right: 02's
				// Dummy status markers block, which holds the symbols of the chips on
				return row.Abs.Length != 4 || row.Abs[1] == "auto" || row.Abs[3] == "auto";
			}

			if (FloorFlow.IsRow(parent))
			{
				return row.Grow <= 0f;
			}

			return row.Inline || (FloorFlow.IsColumn(parent) && FloorFlow.AlignOf(parent, row) != "stretch");
		}

		// A box's place across (horizontal) or down a box's content as its alignment puts it
		private static float Aligned(ElementData parent, ElementData child, float start, float size, bool horizontal)
		{
			float outer = (horizontal ? child.Box.Width : child.Box.Height) + FloorFlow.MarginsOf(child, horizontal);
			float lead = child.MarginAt(horizontal ? 3 : 0);
			switch (FloorFlow.AlignOf(parent, child))
			{
				case "center":
					return start + ((size - outer) / 2f) + lead;
				case "end":
					return start + size - outer + lead;
				default:
					return start + lead;
			}
		}

		private static float? FixedHeight(ElementData box) => box.Parent == null ? null : ElementData.Px(box.SpecH);

		// A height a box's content needs, no taller than the box where it is a framed list's clipping body (PageFromData.ScrollsInFrame: 03's,
		// 04's and 07's .tscroll, a ScrollBoxElement), which scrolls its table inside it: as tall as its rows it had nothing left to scroll while
		// a box of the window was taken out or put in (1256 B1). Rows that fit keep their own height, as before; its parent's flow still gives it
		// a height (SetHeight)
		private static float Capped(ElementData box, float height) => PageFromData.ScrollsInFrame(box) ? Math.Min(height, box.Box.Height) : height;

		private static float MarginsOf(ElementData box, bool horizontal)
		{
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			return (box.AutoMargin(lead) ? 0f : box.MarginAt(lead)) + (box.AutoMargin(trail) ? 0f : box.MarginAt(trail));
		}

		private static float Start(ElementData box, bool horizontal) => horizontal ? box.PadAt(3) + box.BorderAt(3) : box.PadAt(0) + box.BorderAt(0);

		private static float Insets(ElementData box, bool horizontal) => horizontal
			? box.PadAt(1) + box.BorderAt(1) + box.PadAt(3) + box.BorderAt(3)
			: box.PadAt(0) + box.BorderAt(0) + box.PadAt(2) + box.BorderAt(2);

		private static (float Start, float Size) Content(ElementData box, bool horizontal)
		{
			float start = (horizontal ? box.Box.X : box.Box.Y) + FloorFlow.Start(box, horizontal);
			return (start, (horizontal ? box.Box.Width : box.Box.Height) - FloorFlow.Insets(box, horizontal));
		}

		// A box's children placed out of the flow against its sides: one anchored to its right or bottom follows that side, one set on both
		// sides with no size of its own stretches between them (as ViewStates.Compose anchors them)
		private static void Anchor(ElementData box, bool horizontal)
		{
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			foreach (ElementData child in box.Children.Where(c => c.IsAbsolute && c.Abs.Length == 4))
			{
				float? near = ElementData.Px(child.Abs[lead]);
				float? far = ElementData.Px(child.Abs[trail]);
				float boxStart = horizontal ? box.Box.X : box.Box.Y;
				float boxSize = horizontal ? box.Box.Width : box.Box.Height;
				float childStart = horizontal ? child.Box.X : child.Box.Y;
				float childSize = horizontal ? child.Box.Width : child.Box.Height;
				string spec = horizontal ? child.SpecW : child.SpecH;
				if (near != null && far != null && ElementData.Px(spec) == null)
				{
					FloorFlow.Move(child, horizontal ? boxStart + near.Value - childStart : 0f, horizontal ? 0f : boxStart + near.Value - childStart);
					child.BoxValues[horizontal ? 2 : 3] = boxSize - near.Value - far.Value;
				}
				else if (near == null && far != null)
				{
					float to = boxStart + boxSize - far.Value - childSize;
					FloorFlow.Move(child, horizontal ? to - childStart : 0f, horizontal ? 0f : to - childStart);
				}
			}
		}

		// A box moved with everything in it (its text lines too)
		private static void Move(ElementData box, float dx, float dy)
		{
			if (Math.Abs(dx) <= 0f && Math.Abs(dy) <= 0f)
			{
				return;
			}

			foreach (ElementData node in box.Descendants())
			{
				TableRows.Move(node, dx, dy);
			}
		}

		private static IEnumerable<ElementData> Above(ElementData node)
		{
			for (ElementData walk = node.Parent; walk != null; walk = walk.Parent)
			{
				yield return walk;
			}
		}

		private static string PxOf(float value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture) + "px";
	}
}
