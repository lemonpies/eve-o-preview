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

		/// <summary>
		/// Draws centred lines in a font they weren't laid out in (a segmented option chosen after the layout: bold where the mock-up drew it
		/// regular, or regular where it drew it bold): each run centred where the laid-out run was centred (it kept the drawn run's left, off
		/// centre)
		/// </summary>
		public static void DrawCentred(PaintContext context, IReadOnlyList<LayoutLine> lines, Ink color, FontRole role)
		{
			if (lines == null)
			{
				return;
			}

			float scale = context.Scale;
			Color ink = context.Palette[color];
			foreach (LayoutLine line in lines)
			{
				foreach (LayoutRun run in line.Runs.Where(r => r.Text != null))
				{
					float centre = (run.TextLeft + run.TextRight) / 2f;
					float width = MockupText.Width(run.Text, context.Font(role)) / scale;
					MockupText.DrawLine(context.Graphics, run.Text, context.Font(role), ink, (centre - (width / 2f)) * scale, line.Top * scale, line.Height * scale);
				}
			}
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
			LayoutText.Draw(context, lines, ink, role, value, cutAt, default);
		}

		/// <summary>
		/// Draws the lines in a style beside the role: italic, letter-spaced, struck through (step 3); namePart: the user data inside a fixed
		/// text, which alone is cut where the text passes cutAt
		/// </summary>
		public static void Draw(PaintContext context, IReadOnlyList<LayoutLine> lines, Color ink, FontRole? role, string value, float cutAt, TextStyle style, string namePart = null)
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
					Font font = context.Font(role ?? run.Role, style.Italic);
					// R-35: a slot's user data is cut in its own part, so the fixed words before and after it stay whole
					int at = string.IsNullOrEmpty(namePart) || style.Spacing != 0f || !MockupText.IsCut(text, font, maxWidth) ? -1 : text.IndexOf(namePart, StringComparison.Ordinal);
					if (at >= 0)
					{
						string before = text.Substring(0, at);
						string after = text.Substring(at + namePart.Length);
						text = before + MockupText.Cut(namePart, font, maxWidth - MockupText.Width(before, font) - MockupText.Width(after, font)) + after;
						maxWidth = MockupText.IsCut(text, font, maxWidth) ? maxWidth : 0f;
					}

					if (style.Spacing != 0f)
					{
						MockupText.DrawSpaced(context.Graphics, text, font, ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, style.Spacing * scale);
					}
					else
					{
						MockupText.DrawLine(context.Graphics, text, font, ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, maxWidth);
					}

					if (style.Strike)
					{
						// Across the run's text as drawn, to the cut where it is cut
						(float y, float thickness) = MockupText.Strike(context.Graphics, font, line.Top * scale, line.Height * scale);
						float right = Math.Min(run.TextLeft * scale + MockupText.Width(text, font, style.Spacing * scale), maxWidth > 0f ? (run.TextLeft * scale) + maxWidth : float.MaxValue);
						using (SolidBrush brush = new SolidBrush(ink))
						{
							context.Graphics.FillRectangle(brush, (float)Math.Round(run.TextLeft * scale), y, (float)Math.Round(right - (run.TextLeft * scale)), thickness);
						}
					}

					if (value != null)
					{
						return;
					}
				}
			}
		}
	}

	/// <summary>A text's style beside its role, as the record gives it (text.italic, text.letterSpacing, text.strike; step 3).</summary>
	public readonly record struct TextStyle(bool Italic, float Spacing, bool Strike);
}
