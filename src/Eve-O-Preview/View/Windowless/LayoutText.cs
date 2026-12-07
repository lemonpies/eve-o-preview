using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The one helper every kind with text draws the layout's lines through (README sections 3 and 9): each line in its CSS line box, each run
	/// in its own font at the place the layout gave it, by MockupText (one line or two, a wrapped text all of its lines). The inline elements of
	/// a text (an icon, a key chip) are drawn by their own elements or by the kind
	/// </summary>
	public static class LayoutText
	{
		/// <summary>
		/// Draws the lines in a colour. role: the font every text run takes instead of its own (a menu item's or an option's bold while
		/// selected); value: a text the kind shows in place of the layout's (a drop-down's chosen item, a key), drawn where the first text run
		/// stands; cutAt: the right edge where user data is cut with "…" (0: never cut, README section 2)
		/// </summary>
		public static void Draw(PaintContext context, IReadOnlyList<LayoutLine> lines, Ink color, FontRole? role = null, string value = null, float cutAt = 0f)
		{
			LayoutText.Draw(context, lines, context.Palette[color], role, value, cutAt);
		}

		/// <summary>Draws the lines with each run in its own colour (a search result's page and separator in the sub colour, E16).</summary>
		public static void Draw(PaintContext context, IReadOnlyList<LayoutLine> lines, Func<LayoutRun, Color> inkOf)
		{
			if (lines == null)
			{
				return;
			}

			float scale = context.Scale;
			foreach (LayoutLine line in lines)
			{
				foreach (LayoutRun run in line.Runs.Where(r => r.Text != null))
				{
					MockupText.DrawLine(context.Graphics, run.Text, context.Font(run.Role), inkOf(run), run.TextLeft * scale, line.Top * scale, line.Height * scale);
				}
			}
		}

		/// <summary>Draws the lines in a colour between two of the palette's (a side-menu item while its press animation runs).</summary>
		public static void Draw(PaintContext context, IReadOnlyList<LayoutLine> lines, Color ink, FontRole? role = null, string value = null, float cutAt = 0f)
		{
			if (lines == null)
			{
				return;
			}

			float scale = context.Scale;
			foreach (LayoutLine line in lines)
			{
				foreach (LayoutRun run in line.Runs)
				{
					if (run.Text == null)
					{
						continue;
					}

					string text = value ?? run.Text;
					float maxWidth = cutAt > 0f ? (cutAt - run.TextLeft) * scale : 0f;
					MockupText.DrawLine(context.Graphics, text, context.Font(role ?? run.Role), ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, maxWidth);
					if (value != null)
					{
						return;
					}
				}
			}
		}
	}
}
