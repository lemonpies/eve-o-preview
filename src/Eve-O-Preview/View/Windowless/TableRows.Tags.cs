using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		// A name with the "also in" tag after it and the row's badge at the cell's end (04's Members), once the pass placed them: the record draws
		// them in a cell of its own width (the 1280 px stand-in's), so in a narrower column the pass leaves them past the cell's end. They share
		// the cell as 04's members record says ("Multi-Group .also-tag Overflow"): the badge's room first, whole at the cell's end; then the name;
		// the tag takes the rest and is cut with "…", and isn't seen where not even that fits. The name is cut only where it alone is too long
		private static void FitTag(Made made)
		{
			ElementData tagNode = made.Row.Visible ? made.Copy?.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "also-tag")) : null;
			ElementData left = tagNode?.Parent, line = left?.Parent, cell = line?.Parent;
			ElementData nameNode = left?.Children.FirstOrDefault(d => PageFromData.HasClass(d, "tx"));
			if (nameNode == null || cell == null)
			{
				return;
			}

			Element Of(ElementData node) => made.Parts.FirstOrDefault(p => p.Node == node.Name).Element;
			if (!(Of(nameNode) is LabelElement name) || !(Of(tagNode) is LabelElement tag) || !(Of(left) is Element leftBox) || !(Of(line) is Element lineBox) || !(Of(cell) is Element cellBox))
			{
				return;
			}

			float right = cellBox.Bounds.Right - cell.PadAt(1) - cell.BorderAt(1);
			float leftEnd = right;
			List<Element> badges = line.Children.SkipWhile(c => c != left).Skip(1).Select(Of).Where(e => e != null && e.Visible).ToList();
			if (badges.Count > 0)
			{
				float shift = right - badges.Max(b => b.Bounds.Right);
				foreach (Element badge in badges)
				{
					RectangleF at = badge.Bounds;
					at.Offset(shift, 0f);
					badge.MoveTo(at);
				}

				leftEnd = badges.Min(b => b.Bounds.Left) - (line.Gap?[1] ?? 0f);
			}

			TableRows.EndAt(lineBox, right);
			TableRows.EndAt(leftBox, leftEnd);
			float gap = left.Gap?[1] ?? 0f;
			float room = Math.Max(0f, leftEnd - name.Bounds.X);
			float tagWants = TableRows.WidthOf(tag, tag.Text);
			// the name's box is as wide as its text, or as drawn where the record gives it a least width (its box wider than its text) and the tag
			// still fits beside it
			float least = nameNode.Text != null && nameNode.Box.Width > nameNode.Text.MaxContent + (2f * LayoutPass.RecordedStep) ? nameNode.Box.Width : 0f;
			TableRows.EndAt(name, name.Bounds.X + Math.Min(room, Math.Max(TableRows.WidthOf(name, name.Text), Math.Min(least, room - gap - tagWants))));
			float tagLeft = name.Bounds.Right + gap;
			float tagRoom = Math.Min(tagWants, leftEnd - tagLeft);
			// a tag that isn't seen stands at the cell's end, past the name's box, which clips what it holds
			RectangleF drawn = tag.Bounds;
			bool seen = tagRoom >= Math.Min(tagWants, TableRows.WidthOf(tag, "…"));
			tag.MoveTo(new RectangleF(seen ? tagLeft : right, drawn.Y, seen ? tagRoom : 0f, drawn.Height));
		}

		// A row's "also in" tag takes no room in the pass where its box cuts it with "…": the badge and the name come first and FitTag gives the tag the
		// rest. The groups in it are user data, which never grows such a box (D5; TextNode.OwnNeedW), but the record marks only a tag it draws cut so. A
		// row with a tag drawn whole widened the wizard's Step 3 past its window, and its drawn width pushed a longer badge onto a second line
		private static void LeaveTagToFit(ElementData copy)
		{
			ElementData tag = copy.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "also-tag"));
			if (tag?.Text != null && tag.Text.Ellipsis)
			{
				tag.Text.Sample = true;
				tag.BoxValues[2] = 0f;
			}
		}

		// An element's right end put at an x; its left and what it holds stay
		private static void EndAt(Element element, float right)
		{
			RectangleF bounds = element.Bounds;
			element.Bounds = new RectangleF(bounds.X, bounds.Y, right - bounds.X, bounds.Height);
		}

		// A text's width in a label's font (logical px), measured as the label's cut is (LabelElement.IsCut)
		private static float WidthOf(LabelElement label, string text)
		{
			float scale = label.Canvas?.EngineScale ?? 1f;
			return MockupText.Width(text, EngineFonts.Get(label.Font, scale, label.Canvas?.Language ?? EngineFonts.CurrentLanguage), label.LetterSpacing * scale) / scale;
		}
	}
}
