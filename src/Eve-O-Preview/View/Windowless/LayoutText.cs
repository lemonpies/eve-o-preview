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
		/// regular, or regular where it drew it bold): each line's runs together, centred where the laid-out runs were, the room between two
		/// runs kept (it kept the drawn run's left, off centre; batch 1 note N24: each run centred alone overlapped its neighbour)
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
				List<LayoutRun> runs = line.Runs.Where(r => r.Text != null).ToList();
				if (runs.Count == 0)
				{
					continue;
				}

				float[] widths = runs.Select(r => MockupText.Width(r.Text, context.RunFont(r.Text, role)) / scale).ToArray();
				float gaps = runs.Skip(1).Select((r, i) => r.TextLeft - runs[i].TextRight).Sum();
				float left = ((runs[0].TextLeft + runs[runs.Count - 1].TextRight) / 2f) - ((widths.Sum() + gaps) / 2f);
				for (int i = 0; i < runs.Count; i++)
				{
					MockupText.DrawLine(context.Graphics, runs[i].Text, context.RunFont(runs[i].Text, role), ink, left * scale, line.Top * scale, line.Height * scale, 0f, LayoutText.FlooredLeading(role));
					left += widths[i] + (i + 1 < runs.Count ? runs[i + 1].TextLeft - runs[i].TextRight : 0f);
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
					Color ink = inkOf(run);
					Font font = context.RunFont(run.Text, run.Role);
					MockupText.DrawLine(context.Graphics, run.Text, font, ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, 0f, LayoutText.FlooredLeading(run.Role));
					if (run.Underline)
					{
						LayoutText.DrawUnderline(context, line, run, run.Text, font, ink, 0f, 0f);
					}
				}
			}
		}

		/// <summary>
		/// Draws the lines with each run in its own colour, and the run of the element cutRun (a title's name, runEllipsis) cut with "…" where the
		/// words after it still fit before the right edge: the words after it follow the cut name
		/// </summary>
		public static void DrawCutRun(PaintContext context, IReadOnlyList<LayoutLine> lines, Func<LayoutRun, Color> inkOf, string cutRun, float right)
		{
			if (lines == null)
			{
				return;
			}

			float scale = context.Scale;
			foreach (LayoutLine line in lines)
			{
				List<LayoutRun> runs = line.Runs.Where(r => r.Text != null).ToList();
				LayoutRun name = runs.FirstOrDefault(r => r.Element == cutRun);
				float shift = 0f;
				foreach (LayoutRun run in runs)
				{
					Color ink = inkOf(run);
					Font font = context.RunFont(run.Text, run.Role);
					string text = run.Text;
					float left = run.TextLeft + (run == name ? 0f : shift);
					if (run == name)
					{
						float maxWidth = LayoutText.NameMaxWidth(runs, name, right, scale);
						if (MockupText.IsCut(text, font, maxWidth))
						{
							text = MockupText.Cut(text, font, maxWidth);
							shift = (MockupText.Width(text, font) / scale) - (run.TextRight - run.TextLeft);
						}
					}

					MockupText.DrawLine(context.Graphics, text, font, ink, left * scale, line.Top * scale, line.Height * scale, 0f, LayoutText.FlooredLeading(run.Role));
					if (run.Underline)
					{
						LayoutText.DrawUnderline(context, line, run, text, font, ink, 0f, 0f);
					}
				}
			}
		}

		// The width the name run may take at the scale: what is left of the line's right edge after the words behind it, as far as the layout lets
		// a text pass its room (LayoutPass: 0.5 px)
		private static float NameMaxWidth(List<LayoutRun> runs, LayoutRun name, float right, float scale)
		{
			float after = runs.Where(r => r.TextLeft >= name.TextRight - 0.01f && r != name).Select(r => r.TextRight).DefaultIfEmpty(name.TextRight).Max() - name.TextRight;
			return (Math.Max(0f, right - after - name.TextLeft) + 0.5f) * scale;
		}

		/// <summary>The whole text of the run of cutRun when it is cut with "…" at right (its tooltip's text), else null.</summary>
		public static string CutRunName(IReadOnlyList<LayoutLine> lines, string cutRun, float right, Func<FontRole, Font> font, float scale)
		{
			foreach (LayoutLine line in lines ?? new LayoutLine[0])
			{
				List<LayoutRun> runs = line.Runs.Where(r => r.Text != null).ToList();
				LayoutRun name = runs.FirstOrDefault(r => r.Element == cutRun);
				if (name != null && MockupText.IsCut(name.Text, font(name.Role), LayoutText.NameMaxWidth(runs, name, right, scale)))
				{
					return name.Text;
				}
			}

			return null;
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
					Font font = context.RunFont(text, role ?? run.Role, style.Italic);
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
						// Cut where it passes cutAt as a text without spacing is (the)
						text = maxWidth > 0f ? MockupText.Cut(text, font, maxWidth, style.Spacing * scale) : text;
						MockupText.DrawSpaced(context.Graphics, text, font, ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, style.Spacing * scale);
					}
					else
					{
						MockupText.DrawLine(context.Graphics, text, font, ink, run.TextLeft * scale, line.Top * scale, line.Height * scale, maxWidth, LayoutText.FlooredLeading(role ?? run.Role));
					}

					if (style.Strike)
					{
						// Across the run's text as drawn, to the cut where it is cut
						(float y, float thickness) = MockupText.Strike(context.Graphics, font, line.Top * scale, line.Height * scale);
						float right = Math.Min(run.TextLeft * scale + MockupText.Width(text, font, style.Spacing * scale), maxWidth > 0f ? (run.TextLeft * scale) + maxWidth : float.MaxValue);
						using (SolidBrush brush = new SolidBrush(ink))
						{
							PaintTarget.FillRectangle(context.Graphics, brush, (float)Math.Round(run.TextLeft * scale), y, (float)Math.Round(right - (run.TextLeft * scale)), thickness);
						}
					}

					if (run.Underline)
					{
						LayoutText.DrawUnderline(context, line, run, text, font, ink, style.Spacing * scale, maxWidth);
					}

					if (value != null)
					{
						return;
					}
				}
			}
		}

		/// <summary>
		/// Draws a value (a drop-down's chosen item) over two or more lines the layout wrapped its text onto: the layout's lines where the value
		/// is the text it laid out, else the value wrapped (MockupText.Wrap) in the room from the first run to right, each line in the layout's
		/// line box and a line more under the last where it needs one. Draw puts a value on the first line whole, past right
		/// </summary>
		public static void DrawWrapped(PaintContext context, IReadOnlyList<LayoutLine> lines, Color ink, string value, float right)
		{
			List<LayoutLine> laid = lines.Where(l => l.Runs.Any(r => r.Text != null)).ToList();
			if (LayoutText.Bare(string.Concat(laid.SelectMany(l => l.Runs).Select(r => r.Text))) == LayoutText.Bare(value))
			{
				LayoutText.Draw(context, lines, ink);
				return;
			}

			float scale = context.Scale;
			LayoutRun first = laid[0].Runs.First(r => r.Text != null);
			Font font = context.RunFont(value, first.Role);
			IReadOnlyList<string> wrapped = MockupText.Wrap(value, font, (right - first.TextLeft) * scale);
			float top = laid[0].Top;
			for (int i = 0; i < wrapped.Count; i++)
			{
				LayoutLine line = laid[Math.Min(i, laid.Count - 1)];
				top = i < laid.Count ? line.Top : top + line.Height;
				MockupText.DrawLine(context.Graphics, wrapped[i], font, ink, first.TextLeft * scale, top * scale, line.Height * scale, 0f, LayoutText.FlooredLeading(first.Role));
			}
		}

		// A text without its white space, so one laid out on two lines compares with itself on one
		private static string Bare(string text)
		{
			return string.Concat((text ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
		}

		/// <summary>
		/// Whether a role's lines stand on Blink's baseline, the half-leading floored (MockupText.FallbackBaseline): the caption's 10.3 px at
		/// its 1.22 line, whose 0.78 px half-leading the centred baseline rounds up a row (a monitor's caption)
		/// </summary>
		public static bool FlooredLeading(FontRole role)
		{
			return role == FontRole.Caption;
		}

		// A run's underline, as the strike: under the run's text as drawn, in its ink, to the cut where it is cut (spacing and maxWidth in
		// device px, 0: none)
		private static void DrawUnderline(PaintContext context, LayoutLine line, LayoutRun run, string text, Font font, Color ink, float spacing, float maxWidth)
		{
			float scale = context.Scale;
			(float y, float thickness) = MockupText.Underline(context.Graphics, font, line.Top * scale, line.Height * scale);
			float left = run.TextLeft * scale;
			float right = Math.Min(left + MockupText.Width(text, font, spacing), maxWidth > 0f ? left + maxWidth : float.MaxValue);
			using (SolidBrush brush = new SolidBrush(ink))
			{
				PaintTarget.FillRectangle(context.Graphics, brush, (float)Math.Round(left), y, (float)Math.Round(right - left), thickness);
			}
		}
	}

	/// <summary>
	/// A text's style beside its role, as the record gives it (text.italic, text.letterSpacing, text.strike; step 3). Its underline is each
	/// run's (LayoutRun.Underline: text.underline or the run's own)
	/// </summary>
	public readonly record struct TextStyle(bool Italic, float Spacing, bool Strike);
}
