using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>The form a one-line text takes where it doesn't fit its English box (README section 3; the size solver chooses).</summary>
	public enum TextForm
	{
		OneLine,
		TwoLines,
	}

	/// <summary>
	/// An element that holds a text (README section 3). Its room is its English box less padding and border; English grows only where
	/// MockupText measures the text a little wider than that room (EnglishOver, E19). A one-line text in another language either stays on
	/// one line and grows wider, or takes a second line (where a break is allowed) and grows taller by a line height; a text the mock-up
	/// already wraps reflows in its box and may take more lines. A user-data text in a box drawn with an ellipsis (D5) is the same in every
	/// language and never grows the box
	/// </summary>
	public class TextNode : LayoutNode
	{
		public TextNode(ElementData data) : base(data)
		{
		}

		public TextData Text => this.Data.Text;

		/// <summary>
		/// How far a line stands from the content's left when it has room to spare: by text-align, or in a flex box (a button's text) by
		/// justify-content, as the browser places it
		/// </summary>
		internal float AlignShift(float spare)
		{
			string align = this.Text.Flex && this.Data.Justify != null && this.Data.Justify != "normal" ? this.Data.Justify : this.Text.Align;
			switch (align)
			{
				case "center":
					return spare / 2f;
				case "right":
				case "end":
				case "flex-end":
				case "flow-end":
					return spare;
				default:
					return 0f;
			}
		}

		/// <summary>The lines it was laid out in, placed in the view.</summary>
		public IReadOnlyList<LayoutLine> Lines { get; private set; } = new List<LayoutLine>();

		internal float Insets => this.InsetStart(true) + this.InsetEnd(true);

		/// <summary>The English room for the text: the box less padding and border.</summary>
		public float Room => this.Floor.Width - this.Insets;

		/// <summary>Whether the browser sized the box to its text (a button, a pill), so a longer text makes the box itself wider.</summary>
		public bool ContentSized => Math.Abs(this.Floor.Width - this.Text.MaxContent) <= 0.6f;

		public float LineHeight => this.Text.LineHeight ?? (EngineFonts.SizePx(TextRuns.RoleOf(this.Text.Role)) * 1.15f);

		/// <summary>The English line count the browser drew.</summary>
		public int EnglishLines => Math.Max(1, this.Text.Lines.Count);

		/// <summary>Whether the text may take a second line: not English, not kept on one line (D6), with a break point.</summary>
		internal bool MayTakeSecondLine(LayoutPass pass)
		{
			return !this.AsEnglish(pass) && this.Text.OneLine == null && !this.Text.Reflows && !pass.OneLineNodes.Contains(this.Name) && !this.Data.Children.Any(c => c.RunEllipsis) && !(this.Text.Ellipsis && this.Text.Slots.Any(s => s.HoldsNames)) && !this.BesideCutNames && pass.Runs(this).CanBreak;
		}

		/// <summary>
		/// Whether a label beside it in its box is a cut list of names or a cut text with names in it: the words after the names (an account
		/// row's "+ 3 not seen yet") stay whole on one line, and the names give the room (a and 7)
		/// </summary>
		private bool BesideCutNames
		{
			get
			{
				return this.Data.Kind == nameof(ElementKind.Label) && this.Parent != null && this.Parent.Children.OfType<TextNode>().Any(c => c != this && c.Data.Kind == nameof(ElementKind.Label) && c.Text != null && c.Text.Ellipsis && (c.Text.List || c.Text.Slots.Any(s => s.HoldsNames)));
			}
		}

		/// <summary>
		/// Whether the text is drawn as in English: English itself, and sample data (the same in every language, README 8.8) in any language
		/// but zh-CN, which draws in another font (README section 2); a key-less text composed of translated parts (the search result's
		/// page and label) is a translation, measured as one
		/// </summary>
		internal bool AsEnglish(LayoutPass pass)
		{
			// Only while the window shows the mock-up's own text: a slot's value or a name in its place (user data) is measured, in English too
			// (the coordinator's rule of 2026-12-07: it grows, or a name drawn with "…" is cut and shown whole on hover or keyboard focus)
			if (pass.TextOf(this) != this.Text.Source)
			{
				return false;
			}

			return (pass.IsEnglish && !pass.MeasureEveryText) || (this.Text.Key == null && !this.Text.Composed && !EngineFonts.IsChinese(pass.Language));
		}

		/// <summary>
		/// How much a one-line text drawn as in English needs beyond its room: what MockupText measures past it, where that is more than the
		/// measuring slack and at most LayoutPass.EnglishGrowth, so the box grows to fit and pushes what follows (the coordinator's decision
		/// 2026-12-07, E19). 0 for a text that fits, one the mock-up wraps, sample data and a text the page gives (user data), a text the
		/// mock-up draws past its room (DrawnPastRoom: built cut, as drawn), and a text wider by more, which stays a measuring difference
		/// (LayoutPass.CheckEnglish)
		/// </summary>
		internal float EnglishOver(LayoutPass pass)
		{
			// The mock-up's own text only: a text the page gives (a name, a slot's value) is user data, measured whole (AsEnglish; the E17-E20
			// review's F2, narrowed by the batch 1 review's N14: a sample drawn as written is the mock-up's text, under the design rule A)
			if (this.Text.Reflows || pass.TextOf(this) != this.Text.Source || this.DrawnPastRoom)
			{
				return 0f;
			}

			float over = pass.Runs(this).OneLine - this.Room;
			return over > LayoutPass.MeasuringSlack && over <= LayoutPass.EnglishGrowth ? over : 0f;
		}

		/// <summary>Whether the mock-up draws its one English line past its room, cut with its ellipsis (ElementData.DrawnPastRoom): built cut.</summary>
		internal bool DrawnPastRoom => this.Data.DrawnPastRoom;

		internal float OwnNeedW(LayoutPass pass)
		{
			// User data in a box drawn with an ellipsis never grows it (D5), not even by what MockupText measures wider than the browser: the
			// mock-up draws it cut (04-members excerpt-2's 'Maximilian von Ravenscroft-Voss', box 171.3 px, the browser's 172.52; 09:07Z)
			if (this.Text.Sample && this.Text.Ellipsis)
			{
				return this.Floor.Width;
			}

			// Drawn as in English: the English box, grown to fit a text MockupText measures a little wider
			if (this.AsEnglish(pass))
			{
				return this.Floor.Width + this.EnglishOver(pass);
			}

			TextRuns runs = pass.Runs(this);
			float content;
			if (this.Text.Reflows)
			{
				content = runs.WidestPiece;
			}
			else if (pass.FormOf(this) == TextForm.TwoLines && this.MayTakeSecondLine(pass))
			{
				content = Math.Min(runs.OneLine, Math.Max(this.Room, runs.WidthFor(2)));
			}
			else if (runs.CuttableRuns > 0f)
			{
				// the window is grown for the fixed words and the name's end mark only, never for the name (A)
				content = runs.OneLine - runs.CuttableRuns + runs.CuttableFloor;
			}
			else
			{
				content = runs.OneLine;
			}

			return Math.Max(this.Floor.Width, content + this.Insets);
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureWidth(pass);
			}

			// A fixed-width text (02's slider value, 32 to 34) blends toward its 1280 form as a box does (B5)
			this.NeedW = pass.Blended(this, this.OwnNeedW(pass));
			// User data (a slot's value the page set: a profile's name) grows its text where there is room; where its row has none it gives the
			// width up down to its drawn width and is cut, shown whole on hover or keyboard focus (the coordinator's rule of 2026-12-07; E-r9-3)
			this.ShowsUserData = pass.TextOf(this) != this.Text.Source && this.Text.Slots.Any(TextNode.HoldsUserData);
			this.MinW = this.ShowsUserData ? Math.Min(this.NeedW, this.Floor.Width) : this.NeedW;
		}

		/// <summary>
		/// How much wider a text whose name run cuts itself with an ellipsis (a title's) would stand with its name whole than the room the window
		/// is grown for, which is the fixed words whole and the name down to its mark: the name takes the room there is (a flex row's spacer
		/// gives it) and is cut where there is none (A). 0 for any other text
		/// </summary>
		internal float NameWants(LayoutPass pass)
		{
			TextRuns runs = pass.Runs(this);
			return this.AsEnglish(pass) || runs.CuttableRuns <= 0f ? 0f : Math.Max(0f, runs.OneLine + this.Insets - this.NeedW);
		}

		/// <summary>
		/// Whether a slot holds a value the page sets as written (user data): a slot of its own value, or a composed slot (TextSlot.Parts)
		/// with such a slot in one of its parts, at any depth (06's settings it could not read, by name). A slot composed of the record's rows
		/// and their separators only (06's unticked groups) holds none, nor does a part written as drawn (a space)
		/// </summary>
		internal static bool HoldsUserData(TextSlot slot)
		{
			return slot.Parts.Count == 0 ? slot.Key == null : slot.Parts.Any(part => part.Slots.Any(TextNode.HoldsUserData));
		}

		/// <summary>Whether the text shows a value the page set in a slot of its own (user data), as last measured.</summary>
		internal bool ShowsUserData { get; private set; }

		internal override void ArrangeX(LayoutPass pass, float x, float width)
		{
			this.Bounds.X = x;
			this.Bounds.Width = width;
			float content = width - this.Insets;
			TextRuns runs = pass.Runs(this);
			bool oneLine = !this.Text.Reflows && (this.AsEnglish(pass) || pass.FormOf(this) == TextForm.OneLine || !this.MayTakeSecondLine(pass));
			IReadOnlyList<LayoutLine> lines = oneLine ? runs.Wrap(float.MaxValue) : runs.Wrap(content);
			if (this.AsEnglish(pass) && this.Text.Reflows)
			{
				// English wraps in its own room, or in the box's when the window made it wider (a maximized page kept its 930 px lines)
				lines = runs.Wrap(Math.Max(this.Room, content));
			}

			float left = x + this.InsetStart(true);
			foreach (LayoutLine line in lines)
			{
				float shift = this.AlignShift(content - line.Width);
				foreach (LayoutRun run in line.Runs)
				{
					run.X += left + shift;
				}
			}

			this.Lines = lines;
			this.PlaceRunElementsX(pass);
		}

		/// <summary>
		/// The inline elements (an icon, a key chip) where their runs stand. In English they keep the browser's places (the text is the mock-up's);
		/// in another language each moves by how much its run moved against the English text's run, measured the same way
		/// </summary>
		private void PlaceRunElementsX(LayoutPass pass)
		{
			Dictionary<string, (float X, int Line)> english = pass.EnglishRunPlaces(this);
			for (int k = 0; k < this.Lines.Count; k++)
			{
				foreach (LayoutRun run in this.Lines[k].Runs.Where(r => r.Element != null))
				{
					LayoutNode child = this.Children.FirstOrDefault(c => c.Name == run.Element);
					if (child == null)
					{
						continue;
					}

					// An inline element with text (a bold run, a key chip) stands where its run is laid out, as wide as its text, where its text is
					// drawn; in English it keeps its box
					if (run.Text != null && !this.AsEnglish(pass))
					{
						// a run that cuts itself with an ellipsis (a title's name) ends where its text does (A)
						child.ArrangeX(pass, run.X, child.Data.RunEllipsis ? Math.Max(0f, Math.Min(run.Width, this.Bounds.Width - this.Insets - run.X)) : run.Width);
						continue;
					}

					// The English text laid out in its English box gives the element's English run place: the element moves as its run moved
					float x = english.TryGetValue(run.Element, out (float X, int Line) at) && at.Line == k ? child.Floor.X + (run.X - at.X) : run.X;

					child.ArrangeX(pass, x, child.NeedW);
				}
			}

			foreach (LayoutNode child in this.Children.Where(c => c.Data.IsAbsolute))
			{
				child.ArrangeX(pass, this.AnchoredX(child), this.AnchoredWidth(child));
			}
		}

		internal override void MeasureHeight(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureHeight(pass);
			}

			// A text the mock-up wraps loses lines in a box made wider than its floor, down to one; otherwise English's lines are the floor
			bool wider = this.Text.Reflows && this.Bounds.Width > this.Floor.Width + 0.01f;
			int extra = wider ? Math.Max(1, this.Lines.Count) - this.EnglishLines : Math.Max(0, this.Lines.Count - this.EnglishLines);
			this.NeedH = this.Floor.Height + (extra * this.LineHeight);
			this.MinH = this.NeedH;
		}

		internal override void ArrangeY(LayoutPass pass, float y, float height)
		{
			this.Bounds.Y = y;
			this.Bounds.Height = height;
			float top = y + this.FirstLineOffset(height);
			for (int k = 0; k < this.Lines.Count; k++)
			{
				this.Lines[k].Top = top + (k * this.LineHeight);
				this.Lines[k].Height = this.LineHeight;
			}

			Dictionary<string, (float X, int Line)> english = pass.EnglishRunPlaces(this);
			for (int k = 0; k < this.Lines.Count; k++)
			{
				foreach (LayoutRun run in this.Lines[k].Runs.Where(r => r.Element != null))
				{
					LayoutNode child = this.Children.FirstOrDefault(c => c.Name == run.Element);
					if (child == null)
					{
						continue;
					}

					int englishLine = english.TryGetValue(run.Element, out (float X, int Line) at) ? at.Line : 0;
					// A flex item beside the text stays centred on the box; an inline one moves with its line
					float moved = this.Text.Flex ? (height - this.Floor.Height) / 2f : (k - englishLine) * this.LineHeight;
					child.ArrangeY(pass, child.Floor.Y + (y - this.Floor.Y) + moved, child.NeedH);
				}
			}

			foreach (LayoutNode child in this.Children.Where(c => c.Data.IsAbsolute))
			{
				child.ArrangeY(pass, this.AnchoredY(child), this.AnchoredHeight(child));
			}
		}

		/// <summary>
		/// Where the first line box starts below the box's top: the padding and border for a block text; in a flex box, and in a table's cell
		/// (CSS's vertical-align: middle; 06's import preview, 1174 log 2026-12-09), the text block is placed as the browser placed it: at the
		/// top, or centred (the mock-ups' rows and cells), then centred in the box's arranged height with the lines it has now, as its flex items
		/// beside it are (a stretched box kept the English top). A block text whose line holds a run's inline-level box taller than its line box
		/// (05's and 07's padded, bordered key chip .kbd, 15.5 px on a 12.27 or 13.42 px line) has its first line where the browser put it: the
		/// line box grows round the chip and the text stands lower on the line's baseline, so its line starts where the record's does
		/// (RecordedLineTop), that far below the box's top. So does an inline text (a span: 03's import status chips, a picker's name): its
		/// record's box is its font's content area, not its line box, and Segoe UI's (15 px at 10.67 px) is taller than its 12.27 px line, so the
		/// line starts below the box's top
		/// </summary>
		private float FirstLineOffset(float height)
		{
			float inset = this.InsetStart(false);
			bool cell = this.Parent?.Data.Layout == "trow";
			if (!(this.Text.Flex || cell) && this.Text.Lines.Count > 0 && (this.HoldsTallInline() || this.Data.Inline))
			{
				return this.RecordedLineTop() - this.Floor.Y;
			}

			if (!(this.Text.Flex || cell) || this.Text.Lines.Count == 0)
			{
				return inset;
			}

			float lineBoxTop = this.Text.Lines[0][1] - ((this.LineHeight - (this.Text.Lines[0][3] - this.Text.Lines[0][1])) / 2f);
			float englishOffset = lineBoxTop - this.Floor.Y;
			float insets = inset + this.InsetEnd(false);
			float centredInEnglish = inset + ((this.Floor.Height - insets - (this.EnglishLines * this.LineHeight)) / 2f);
			if (Math.Abs(englishOffset - centredInEnglish) >= Math.Abs(englishOffset - inset))
			{
				return inset;
			}

			return inset + ((height - insets - (Math.Max(1, this.Lines.Count) * this.LineHeight)) / 2f);
		}

		/// <summary>
		/// The top of the record's first line box: its text's content top (the recorded line) less the half-leading the browser puts above
		/// the text, floored to a whole px as Blink's CalculateLeadingSpace floors it (MockupText.FallbackBaseline)
		/// </summary>
		private float RecordedLineTop()
		{
			float[] line = this.Text.Lines[0];
			return line[1] - (float)Math.Floor((this.LineHeight - (line[3] - line[1])) / 2f);
		}

		// Whether a run's inline-level box (an inline element the record draws inline-block: a key chip) is taller than the text's line box
		private bool HoldsTallInline()
		{
			return this.Children.Any(c => c.Data.Inline && !c.Data.IsAbsolute && this.Text.Runs.Contains(c.Name) && c.Floor.Height > this.LineHeight);
		}
	}

	/// <summary>
	/// A text of a label column (D1, approved unless a mock-up draws otherwise: the form rows' label column, .frow .fl): the labels that share one fixed width in one container grow as
	/// one column, so each needs what the widest needs
	/// </summary>
	public sealed class LabelColumnNode : TextNode
	{
		public LabelColumnNode(ElementData data) : base(data)
		{
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			base.MeasureWidth(pass);
			this.Widen(pass.GroupNeed(this.Data.Group));
			pass.UseReading("D1", this);
		}
	}
}
