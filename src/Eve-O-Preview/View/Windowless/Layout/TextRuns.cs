using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>One run of a laid-out line: a text in its font, or an inline element (an icon, a key chip), with its place.</summary>
	public sealed class LayoutRun
	{
		public string Text { get; set; }

		public FontRole Role { get; set; }

		/// <summary>The inline element this run is (its name in the layout data), or null for the element's own text.</summary>
		public string Element { get; set; }

		/// <summary>The run's left in the view (logical px).</summary>
		public float X { get; set; }

		public float Width { get; set; }

		/// <summary>
		/// An inline element's padding and border before and after its text (a key chip's "Click"): its text stands that far inside the run; 0
		/// for the element's own text
		/// </summary>
		public float TextInset { get; set; }

		public float TextInsetEnd { get; set; }

		/// <summary>The run's text is drawn underlined: its text's underline, or its inline element's own (08's link, ElementData.RunUnderline).</summary>
		public bool Underline { get; set; }

		/// <summary>Where the run's text starts and ends (logical px).</summary>
		public float TextLeft => this.X + this.TextInset;

		public float TextRight => this.X + this.Width - this.TextInsetEnd;
	}

	/// <summary>One line of a laid-out text: its CSS line box and its runs.</summary>
	public sealed class LayoutLine
	{
		public float Top { get; set; }

		public float Height { get; set; }

		public float Width { get; set; }

		public List<LayoutRun> Runs { get; } = new List<LayoutRun>();
	}

	/// <summary>
	/// A text with its markers, measured as the engine draws it (README sections 3 and 9): each run in its font through MockupText at the
	/// real scale; an inline element ({1/}) as its box at its imported size; an inline element with text ({1}...{/1}) as that text in its own
	/// font plus the element's padding, border and margins. In a flex box (an icon beside a text) the items stand apart by the box's gap and
	/// the text wraps beside them. Lines break only where MockupText.BreakPieces allows (UAX #14 subset, zh-CN between characters); a word is
	/// never split. One-line widths are cached per text, role, language and scale, so only wrapping depends on the width
	/// </summary>
	public sealed class TextRuns
	{
		private static readonly Regex Marker = new Regex(@"\{(\d+)\}(.*?)\{/\1\}|\{(\d+)/\}", RegexOptions.Compiled);
		// Any run marker ({1}, {/1}, {1/}): the one pattern every text without its runs is made with (StripMarkers)
		internal static readonly Regex InnerMarker = new Regex(@"\{/?\d+/?\}", RegexOptions.Compiled);
		// The one-line widths in two generations (one cache filled with user data, a search's every keystroke, for the process's life): the
		// newer takes every width; when it holds WidthsCap it becomes the older and a new one starts, and a width found only in the older
		// moves back to the newer. So what is measured now stays, and what nothing measured for a generation goes
		private static ConcurrentDictionary<(string, FontRole, string, float, bool, float), float> _widths = new ConcurrentDictionary<(string, FontRole, string, float, bool, float), float>();
		private static ConcurrentDictionary<(string, FontRole, string, float, bool, float), float> _olderWidths = new ConcurrentDictionary<(string, FontRole, string, float, bool, float), float>();

		/// <summary>How many one-line widths a generation of the cache holds (a sweep of every page in every language stays well inside two).</summary>
		public const int WidthsCap = 500000;

		// A user value's braces while it stands in a text (batch 1 note N13: a profile named "Alts {1/}" lost its "{1/}" as a marker):
		// private-use stand-ins no marker matches, put back where the text is drawn or said (Unescape)
		private const char OpenBrace = '';
		private const char CloseBrace = '';

		/// <summary>A user value as it stands in a text with markers: its braces are no marker's.</summary>
		public static string Escape(string value)
		{
			return value?.Replace('{', OpenBrace).Replace('}', CloseBrace);
		}

		/// <summary>A text's user values with their own braces again (Escape).</summary>
		public static string Unescape(string text)
		{
			return text?.Replace(OpenBrace, '{').Replace(CloseBrace, '}');
		}

		/// <summary>A text with every run marker gone (a text drawn or said whole); null is empty.</summary>
		public static string StripMarkers(string text)
		{
			return TextRuns.InnerMarker.Replace(text ?? string.Empty, string.Empty);
		}

		private sealed class Segment
		{
			public string Text;
			public FontRole Role;
			public ElementData Element;
			// An element's own room beside its text (padding, border, margins), or an element without text's whole box
			public float Extra;
			public List<string> Pieces;
			// A drawn <br>: the line ends here
			public bool Break;
			// Drawn underlined (text.underline, or the run's own)
			public bool Underline;
			// A part of the text before it in another font (AddFontRuns): the same item of a flex box, no gap before it
			public bool Continues;
			// Its last piece ends where a piece of the whole text ends: a line may break after it (AddFontRuns)
			public bool BreakAtEnd;
		}

		private readonly List<Segment> _segments = new List<Segment>();
		private readonly string _language;
		private readonly float _scale;
		private readonly bool _flex;
		private readonly float _gap;
		// The text's style beside its role (text.italic, text.letterSpacing; step 3): it is measured as drawn
		private readonly bool _italic;
		private readonly float _spacing;
		// The text's underline (text.underline): it reaches every run, as CSS's decoration reaches the inline boxes inside it
		private readonly bool _underline;

		public TextRuns(ElementData unit, string text, string language, float scale, Func<string, ElementData> element)
		{
			this._language = language;
			this._scale = scale;
			this._flex = unit.Text.Flex;
			this._gap = unit.Gap?[1] ?? 0f;
			this._italic = unit.Text.Italic;
			this._spacing = unit.Text.LetterSpacing;
			this._underline = unit.Text.Underline;
			FontRole role = TextRuns.RoleOf(unit.Text.Role);
			int last = 0;
			foreach (Match m in TextRuns.Marker.Matches(text ?? string.Empty))
			{
				this.AddText(text.Substring(last, m.Index - last), role, m.Groups[1].Success, this._segments.Count > 0 && this._segments[this._segments.Count - 1].Element?.RunEllipsis == true);
				int index = int.Parse(m.Groups[m.Groups[1].Success ? 1 : 3].Value, System.Globalization.CultureInfo.InvariantCulture);
				// A marker numbered 0, or past the recorded runs, has no element ("{0/}" in a name threw)
				string name = index >= 1 && index - 1 < unit.Text.Runs.Count ? unit.Text.Runs[index - 1] : null;
				if (name == "br" && !m.Groups[1].Success)
				{
					// A drawn <br> (the importer's run "br"): a hard line break in this text, the next line at the text's start
					this._segments.Add(new Segment { Text = string.Empty, Role = role, Break = true, Pieces = new List<string>() });
					last = m.Index + m.Length;
					continue;
				}

				ElementData inline = name != null ? element(name) : null;
				if (inline != null && !inline.IsAbsolute)
				{
					float margins = inline.MarginAt(1) + inline.MarginAt(3);
					if (m.Groups[1].Success)
					{
						string inner = TextRuns.Unescape(TextRuns.InnerMarker.Replace(m.Groups[2].Value, string.Empty));
						float extra = inline.PadAt(1) + inline.PadAt(3) + inline.BorderAt(1) + inline.BorderAt(3) + margins;
						this._segments.Add(new Segment { Text = inner, Role = TextRuns.RoleOf(inline.RunRole ?? unit.Text.Role), Element = inline, Extra = extra, Pieces = new List<string> { inner }, Underline = this._underline || inline.RunUnderline });
					}
					else
					{
						this._segments.Add(new Segment { Text = string.Empty, Role = role, Element = inline, Extra = inline.Box.Width + margins, Pieces = new List<string>() });
					}
				}
				else if (inline == null && m.Groups[1].Success)
				{
					// A marked run whose number has no element keeps its text, in the text's own font ("Debug mode: {2}On…{/2}" drew "Debug mode:
					// " only)
					this.AddText(TextRuns.InnerMarker.Replace(m.Groups[2].Value, string.Empty), role);
				}

				last = m.Index + m.Length;
			}

			this.AddText(text == null ? string.Empty : text.Substring(last), role, false, this._segments.Count > 0 && this._segments[this._segments.Count - 1].Element?.RunEllipsis == true);
		}

		// A flex box trims the text it holds at both ends, as its items do; but a space before a run with text stays: the drawing writes it as a
		// no-break space inside the fixed part (01's title "Login screens in profile&nbsp;" before the name), which the record's text keeps as a space
		// and the space after a name run that cuts itself with an ellipsis stays too (zh-CN's "{0} 中的…"; A)
		private void AddText(string text, FontRole role, bool beforeRun = false, bool afterName = false)
		{
			if (string.IsNullOrEmpty(text) || (this._flex && text.Trim().Length == 0))
			{
				return;
			}

			string trimmed = this._flex ? text.Trim() : text;
			string t = TextRuns.Unescape(this._flex && beforeRun && text.EndsWith(" ", StringComparison.Ordinal) ? trimmed + " " : trimmed);
			if (this._flex && afterName && text.StartsWith(" ", StringComparison.Ordinal))
			{
				t = " " + t;
			}

			this.AddFontRuns(t, role);
		}

		// A text as segments in the fonts the browser draws them in: an up or down triangle ("▲", "▼") inside other characters ("Drag or use
		// ▲/▼") stands in Edge's fallback font for it, Arial (EngineFonts.RunFont of a run of symbols only), beside the rest, measured and drawn on
		// its own, one item of a flex box; a line still breaks only where the whole text's pieces break. Any other text is one segment, as before
		private void AddFontRuns(string t, FontRole role)
		{
			Segment current = null;
			bool currentSymbols = false;
			foreach (string piece in MockupText.BreakPieces(t))
			{
				int start = 0;
				for (int i = 1; i <= piece.Length; i++)
				{
					bool symbols = TextRuns.IsTriangle(piece[start]);
					if (i < piece.Length && TextRuns.IsTriangle(piece[i]) == symbols)
					{
						continue;
					}

					string part = piece.Substring(start, i - start);
					if (current == null || symbols != currentSymbols)
					{
						if (current != null)
						{
							current.BreakAtEnd = start == 0;
						}

						current = new Segment { Text = string.Empty, Role = role, Pieces = new List<string>(), Underline = this._underline, Continues = current != null };
						currentSymbols = symbols;
						this._segments.Add(current);
					}

					current.Text += part;
					current.Pieces.Add(part);
					start = i;
				}
			}
		}

		// The two symbols a text's run is split at for their own font (AddFontRuns)
		private static bool IsTriangle(char c)
		{
			return c == '\u25B2' || c == '\u25BC';
		}

		public static FontRole RoleOf(string role)
		{
			return Enum.TryParse(role, out FontRole parsed) ? parsed : FontRole.Body;
		}

		/// <summary>The width of a text in a role, in logical px (measured at the scale, divided by it).</summary>
		public float Measure(string text, FontRole role)
		{
			if (string.IsNullOrEmpty(text))
			{
				return 0f;
			}

			(string, FontRole, string, float, bool, float) key = (text, role, this._language ?? string.Empty, this._scale, this._italic, this._spacing);
			ConcurrentDictionary<(string, FontRole, string, float, bool, float), float> widths = TextRuns._widths;
			if (widths.TryGetValue(key, out float width))
			{
				return width;
			}

			if (!TextRuns._olderWidths.TryGetValue(key, out width))
			{
				// a run of symbols only in Edge's fallback font, as it is drawn (E2)
				width = MockupText.Width(text, EngineFonts.RunFont(text, role, this._scale, key.Item3, this._italic), this._spacing * this._scale) / this._scale;
			}

			if (widths.Count >= WidthsCap)
			{
				TextRuns._olderWidths = widths;
				widths = new ConcurrentDictionary<(string, FontRole, string, float, bool, float), float>();
				TextRuns._widths = widths;
			}

			widths[key] = width;
			return width;
		}

		/// <summary>Whether a line may break anywhere in the text (a single word or a run without a break point stays whole).</summary>
		public bool CanBreak => this.Atoms().Any(a => a.BreakAfter || a.Forced);

		/// <summary>
		/// The width of the runs that cut their own text with an ellipsis (a title's name, ElementData.RunEllipsis), as they stand whole on the
		/// line; 0 where no run does (A)
		/// </summary>
		public float CuttableRuns => this._segments.Where(s => s.Element != null && s.Element.RunEllipsis).Sum(s => this.Measure(s.Text, s.Role) + s.Extra);

		/// <summary>The narrowest those runs stand: the end mark and their own insets (A).</summary>
		public float CuttableFloor => this._segments.Where(s => s.Element != null && s.Element.RunEllipsis).Sum(s => this.Measure("\u2026", s.Role) + s.Extra);

		/// <summary>The width of the whole text on one line (with a drawn <br>, its widest line).</summary>
		public float OneLine
		{
			get
			{
				float widest = 0f;
				List<Atom> line = new List<Atom>();
				foreach (Atom atom in this.Atoms())
				{
					if (atom.Forced)
					{
						widest = Math.Max(widest, this.LineWidth(line));
						line.Clear();
						continue;
					}

					line.Add(atom);
				}

				return Math.Max(widest, this.LineWidth(line));
			}
		}

		/// <summary>
		/// The narrowest a wrapping text can be: its widest piece that can't be broken, beside the column a flex text's leading element takes
		/// and the room its trailing one takes (02's chip: the dot and its 5 px gap before every line; 'Warp fehlgeschlagen' at the dot's
		/// column plus 'fehlgeschlagen', 10:40Z), as Wrap lays them out
		/// </summary>
		public float WidestPiece
		{
			get
			{
				List<Atom> atoms = this.Atoms();
				(List<Atom> lead, List<Atom> middle, List<Atom> trail) = this.Split(atoms);
				if (middle.Count == 0 || (lead.Count == 0 && trail.Count == 0))
				{
					return this.WidestOf(atoms);
				}

				return (lead.Count > 0 ? this.LineWidth(lead) + this._gap : 0f) + this.WidestOf(middle) + (trail.Count > 0 ? this._gap + this.LineWidth(trail) : 0f);
			}
		}

		// The widest run of atoms between break points
		private float WidestOf(List<Atom> atoms)
		{
			float widest = 0f;
			List<Atom> run = new List<Atom>();
			foreach (Atom atom in atoms)
			{
				if (atom.Forced)
				{
					widest = Math.Max(widest, this.LineWidth(run));
					run.Clear();
					continue;
				}

				run.Add(atom);
				if (atom.BreakAfter)
				{
					widest = Math.Max(widest, this.LineWidth(run));
					run.Clear();
				}
			}

			return Math.Max(widest, this.LineWidth(run));
		}

		// A flex text's atoms as Wrap lays them out: the elements before the text (its own column), the text, and the elements after it
		private (List<Atom> Lead, List<Atom> Middle, List<Atom> Trail) Split(List<Atom> atoms)
		{
			List<Atom> lead = this._flex ? atoms.TakeWhile(a => a.Segment.Element != null).ToList() : new List<Atom>();
			List<Atom> rest = atoms.Skip(lead.Count).ToList();
			int trailCount = this._flex ? Enumerable.Reverse(rest).TakeWhile(a => a.Segment.Element != null).Count() : 0;
			return (lead, rest.Take(rest.Count - trailCount).ToList(), rest.Skip(rest.Count - trailCount).ToList());
		}

		private sealed class Atom
		{
			public Segment Segment;
			public string Piece;
			public bool BreakAfter;
			// A drawn <br>: the line ends before the next atom
			public bool Forced;
		}

		private List<Atom> Atoms()
		{
			List<Atom> atoms = new List<Atom>();
			foreach (Segment segment in this._segments)
			{
				if (segment.Break)
				{
					atoms.Add(new Atom { Segment = segment, Piece = string.Empty, Forced = true });
					continue;
				}

				if (segment.Element != null)
				{
					atoms.Add(new Atom { Segment = segment, Piece = segment.Text });
					continue;
				}

				for (int i = 0; i < segment.Pieces.Count; i++)
				{
					string piece = segment.Pieces[i];
					bool lastPiece = i == segment.Pieces.Count - 1;
					atoms.Add(new Atom { Segment = segment, Piece = piece, BreakAfter = !lastPiece || segment.BreakAtEnd || piece.EndsWith(" ", StringComparison.Ordinal) });
				}
			}

			if (atoms.Count > 0)
			{
				atoms[atoms.Count - 1].BreakAfter = false;
			}

			return atoms;
		}

		// A line's width: the text of each segment on it measured whole (trailing spaces at the line's end left out), plus the elements
		// and, in a flex box, the gaps between its items
		private float LineWidth(List<Atom> atoms)
		{
			float width = 0f;
			int items = 0;
			Segment current = null;
			string text = string.Empty;
			for (int i = 0; i <= atoms.Count; i++)
			{
				Atom atom = i < atoms.Count ? atoms[i] : null;
				if (atom == null || atom.Segment != current)
				{
					if (current != null)
					{
						string measured = atom == null ? text.TrimEnd(' ') : text;
						width += this.Measure(measured, current.Role) + current.Extra;
						items += current.Continues ? 0 : 1;
					}

					current = atom?.Segment;
					text = string.Empty;
				}

				if (atom != null)
				{
					text += atom.Piece;
				}
			}

			return width + (this._flex && items > 1 ? this._gap * (items - 1) : 0f);
		}

		/// <summary>
		/// The lines the text takes at a width (each line's runs placed from 0). In a flex box the elements before the text (a side-menu item's
		/// icon) and after it (a text box's caret, a name chip) are items of their own beside it: the text wraps in its own column, so a second
		/// line starts where the text starts, and an element after it stands right of the column's widest line, on the first line's runs (the
		/// flex box centres it on its height)
		/// </summary>
		public IReadOnlyList<LayoutLine> Wrap(float width)
		{
			List<Atom> atoms = this.Atoms();
			(List<Atom> lead, List<Atom> middle, List<Atom> trail) = this.Split(atoms);
			if (middle.Count == 0 || (lead.Count == 0 && trail.Count == 0))
			{
				return this.Break(atoms, width).Select(this.Place).ToList();
			}

			float column = lead.Count > 0 ? this.LineWidth(lead) + this._gap : 0f;
			float tail = trail.Count > 0 ? this._gap + this.LineWidth(trail) : 0f;
			List<List<Atom>> lines = this.Break(middle, width - column - tail);
			if (lines.Count == 1)
			{
				return new List<LayoutLine> { this.Place(lead.Concat(lines[0]).Concat(trail).ToList()) };
			}

			List<LayoutLine> placed = new List<LayoutLine> { this.Place(lead.Concat(lines[0]).ToList()) };
			float widest = placed[0].Width - column;
			foreach (List<Atom> line in lines.Skip(1))
			{
				LayoutLine next = this.Place(line);
				widest = Math.Max(widest, next.Width);
				foreach (LayoutRun run in next.Runs)
				{
					run.X += column;
				}

				next.Width += column;
				placed.Add(next);
			}

			if (trail.Count > 0)
			{
				LayoutLine after = this.Place(trail);
				foreach (LayoutRun run in after.Runs)
				{
					run.X += column + widest + this._gap;
					placed[0].Runs.Add(run);
				}

				placed[0].Width = column + widest + this._gap + after.Width;
			}

			return placed;
		}

		// The atoms on lines at a width: each line takes atoms up to a break point while they fit; a word never splits
		private List<List<Atom>> Break(List<Atom> atoms, float width)
		{
			List<List<Atom>> lines = new List<List<Atom>>();
			List<Atom> line = new List<Atom>();
			List<Atom> sinceBreak = new List<Atom>();
			foreach (Atom atom in atoms)
			{
				if (atom.Forced)
				{
					// A drawn <br> ends the line: what came since the last break point joins it (or starts a line where it doesn't fit)
					if (sinceBreak.Count > 0)
					{
						List<Atom> joined = line.Concat(sinceBreak).ToList();
						if (line.Count > 0 && this.LineWidth(joined) > width + 0.01f)
						{
							lines.Add(line);
							line = new List<Atom>(sinceBreak);
						}
						else
						{
							line = joined;
						}

						sinceBreak.Clear();
					}

					lines.Add(line);
					line = new List<Atom>();
					continue;
				}

				sinceBreak.Add(atom);
				if (!atom.BreakAfter && atom != atoms[atoms.Count - 1])
				{
					continue;
				}

				List<Atom> candidate = line.Concat(sinceBreak).ToList();
				if (line.Count > 0 && this.LineWidth(candidate) > width + 0.01f)
				{
					lines.Add(line);
					line = new List<Atom>(sinceBreak);
				}
				else
				{
					line = candidate;
				}

				sinceBreak.Clear();
			}

			if (line.Count > 0 || lines.Count == 0)
			{
				lines.Add(line);
			}

			return lines;
		}

		/// <summary>The narrowest width at which the text takes at most a number of lines (the second-line form of a one-line text).</summary>
		public float WidthFor(int lineCount)
		{
			float low = this.WidestPiece;
			float high = this.OneLine;
			if (this.Wrap(low).Count <= lineCount)
			{
				return low;
			}

			for (int i = 0; i < 24 && high - low > 0.05f; i++)
			{
				float mid = (low + high) / 2f;
				if (this.Wrap(mid).Count <= lineCount)
				{
					high = mid;
				}
				else
				{
					low = mid;
				}
			}

			return high;
		}

		private LayoutLine Place(List<Atom> atoms)
		{
			LayoutLine line = new LayoutLine { Width = this.LineWidth(atoms) };
			float x = 0f;
			int items = 0;
			for (int i = 0; i < atoms.Count;)
			{
				Segment segment = atoms[i].Segment;
				string text = string.Empty;
				while (i < atoms.Count && atoms[i].Segment == segment)
				{
					text += atoms[i].Piece;
					i++;
				}

				if (i == atoms.Count)
				{
					text = text.TrimEnd(' ');
				}

				if (this._flex && items > 0 && !segment.Continues)
				{
					x += this._gap;
				}

				float lead = segment.Element != null ? segment.Element.MarginAt(3) : 0f;
				float width = this.Measure(text, segment.Role) + segment.Extra;
				ElementData chip = text.Length > 0 ? segment.Element : null;
				line.Runs.Add(new LayoutRun
				{
					Text = text.Length == 0 ? null : text, Role = segment.Role, Element = segment.Element?.Name, X = x + lead,
					Width = width - (segment.Element != null ? segment.Element.MarginAt(1) + lead : 0f),
					TextInset = chip != null ? chip.PadAt(3) + chip.BorderAt(3) : 0f,
					TextInsetEnd = chip != null ? chip.PadAt(1) + chip.BorderAt(1) : 0f,
					Underline = text.Length > 0 && segment.Underline,
				});
				x += width;
				items += segment.Continues ? 0 : 1;
			}

			return line;
		}
	}
}
