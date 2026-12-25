using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		// A copied node named root and its parts named under the row's name; what points at them follows, as in a box put into a view
		// (ViewStates.FollowNames): the part a node is drawn by, and a text's runs (a badge's dot, the # cell's grip), which the layout finds by name
		private static void NameUnder(ElementData copy, string root, string row)
		{
			Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (ElementData node in copy.Descendants())
			{
				string name = node == copy ? root : row + "/" + node.Name;
				renamed[node.Name] = name;
				node.Name = name;
				node.Id = null;
				node.Group = node.Group == null ? null : row + "/" + node.Group;
			}

			ViewStates.FollowNames(copy, renamed);
		}

		// A name a row's cell holds in its own box (a text node of the class tx: 03's Character cell, 04's Members name) is as wide as the sample name
		// the record draws, the layout never growing a sample text that cuts with "…"; a longer name takes the room up to the end of the box it stands in
		// (the cell's name box, the Online badge beside it) before it is cut, as the table's own column would show it. A tag after the name (03's
		// "App": AddsTags) keeps its gap and moves to the name's new end; a box that holds another part after the name (04's "also in" tag) shares its
		// room as FitTag gives it. The wizard's Steps 2 and 3 draw that box as wide as its name, the row's free room after it: it takes that room first
		// (TakeFreeRoom)
		private void WidenNames()
		{
			foreach (Made made in this._made.Values)
			{
				TableRows.FitTag(made);
				foreach ((LabelElement label, float inset) in made.Names)
				{
					Element parent = label.Parent;
					if (!made.Row.Visible || !label.Visible || parent == null)
					{
						continue;
					}

					// whether the name is cut or not: the box clips a tag put after the name too (AddTag's "App" on an offline row)
					TableRows.TakeFreeRoom(made, label, parent);
					if (!label.IsCut)
					{
						continue;
					}

					RectangleF bounds = label.Bounds;
					List<Element> after = parent.Children.Where(other => !ReferenceEquals(other, label) && other.Visible && other.Bounds.Left >= bounds.Right - 0.5f
						&& other.Bounds.Top < bounds.Bottom && other.Bounds.Bottom > bounds.Top).ToList();
					if (after.Count > 0 && !this.AddsTags)
					{
						continue;
					}

					float behind = after.Count == 0 ? 0f : after.Max(other => other.Bounds.Right) - bounds.Right;
					float room = parent.Bounds.Right - inset - behind - bounds.X;
					if (room <= bounds.Width)
					{
						continue;
					}

					label.Bounds = new RectangleF(bounds.X, bounds.Y, room, bounds.Height);
					foreach (Element follower in after)
					{
						RectangleF at = follower.Bounds;
						at.Offset(room - bounds.Width, 0f);
						follower.MoveTo(at);
					}
				}
			}
		}

		// The box a name stands in, drawn as wide as the name with the row's free room after it (space-between, the box itself not growing), ends at
		// the gap before the next part the row shows: the room the page's own box, which grows, has
		private static void TakeFreeRoom(Made made, LabelElement label, Element box)
		{
			string ElementNode(Element element) => made.Parts.FirstOrDefault(p => ReferenceEquals(p.Element, element)).Node;
			string node = ElementNode(box);
			ElementData line = node == null ? null : made.Copy.Descendants().FirstOrDefault(d => d.Children.Any(c => c.Name == node));
			ElementData own = line?.Children.First(c => c.Name == node);
			if (own == null || own.Grow > 0f || line.Justify != "space-between" || own.Children.All(c => c.Name != ElementNode(label)))
			{
				return;
			}

			List<Element> next = line.Children.SkipWhile(c => c != own).Skip(1)
				.Select(c => made.Parts.FirstOrDefault(p => p.Node == c.Name).Element).Where(e => e != null && e.Visible).ToList();
			if (next.Count > 0)
			{
				TableRows.EndAt(box, Math.Max(box.Bounds.Right, next.Min(e => e.Bounds.Left) - (line.Gap?[1] ?? 0f)));
			}
		}
	}
}
