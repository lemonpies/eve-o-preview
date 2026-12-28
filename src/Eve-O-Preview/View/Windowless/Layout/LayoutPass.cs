using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>A view's text in a language (with its markers): the locale's at run time, the recorded translations in the layout tools.</summary>
	public delegate string LayoutTexts(ElementData element, string language);

	/// <summary>What a layout found (README section 10): every entry names the view and the element.</summary>
	public sealed class LayoutReport
	{
		/// <summary>
		/// English texts MockupText measures more than EnglishGrowth wider than their room (a text up to that much wider grows its box, E19), or
		/// wraps otherwise: for the coordinator
		/// </summary>
		public List<string> MeasuringDifferences { get; } = new List<string>();

		public List<string> Overlaps { get; } = new List<string>();

		/// <summary>Texts cut or leaving their box (a translated text: a failure; README section 2).</summary>
		public List<string> Cut { get; } = new List<string>();

		/// <summary>User data cut with "…" where the mock-up draws one (README section 2, D5): allowed, shown in full on hover.</summary>
		public List<string> UserDataCut { get; } = new List<string>();

		public List<string> LeavesBox { get; } = new List<string>();

		public List<string> SecondLines { get; } = new List<string>();

		/// <summary>Boxes whose children need more than they have along an axis.</summary>
		public List<string> Overflows { get; } = new List<string>();

		/// <summary>Elements that grew, with how much: (name, px wider, px taller).</summary>
		public List<(string Name, float Wider, float Taller)> Grew { get; } = new List<(string, float, float)>();

		/// <summary>The approved readings D1-D3 this layout applied, each with its element (listed so each mock-up delivery can be checked against them).</summary>
		public List<string> Readings { get; } = new List<string>();

		/// <summary>Texts that don't fit their box at a scale (README section 4: reported, never fixed by moving the 100 % layout).</summary>
		public List<string> ScaledCut { get; } = new List<string>();

		/// <summary>Whether nothing failed: no overlap, nothing cut or leaving its box, no overflow.</summary>
		public bool Clean => this.Overlaps.Count == 0 && this.Cut.Count == 0 && this.LeavesBox.Count == 0 && this.Overflows.Count == 0;
	}

	/// <summary>A view laid out: every element's bounds, every text's lines, the size and the report.</summary>
	public sealed class LayoutResult
	{
		public Dictionary<string, RectangleF> Bounds { get; } = new Dictionary<string, RectangleF>();

		public Dictionary<string, IReadOnlyList<LayoutLine>> Lines { get; } = new Dictionary<string, IReadOnlyList<LayoutLine>>();

		public SizeF Size { get; set; }

		private LayoutReport _report;
		private Func<LayoutReport> _makeReport;

		/// <summary>What the layout found, made by its first read where the pass was told to wait for one (LayoutPass.ReportWhenRead).</summary>
		public LayoutReport Report
		{
			get
			{
				if (this._report == null)
				{
					this._report = this._makeReport?.Invoke() ?? new LayoutReport();
					this._makeReport = null;
				}

				return this._report;
			}
		}

		/// <summary>Whether the report was made (test seam: a layout nobody asks for its report makes none).</summary>
		internal bool HasReport => this._report != null;

		internal void MakeReportWith(Func<LayoutReport> make)
		{
			this._makeReport = make;
		}
	}

	/// <summary>
	/// The measure and arrange pass of one view in one language (README sections 3 and 10). English is the floor and stands exactly where the
	/// mock-up draws it, but for a text MockupText measures a little wider than its box (EnglishGrowth); another language grows a box only
	/// past that floor, by the rules of the node kinds (LayoutNode). Nothing is measured on the screen: MockupText measures on a bitmap's
	/// graphics. The size solver asks for the width the view needs, the height it needs at a width, and the arrangement at a size
	/// </summary>
	public sealed partial class LayoutPass
	{
		public const string English = "en-US";

		/// <summary>Every window's ceiling height in logical px (README section 3: 1024 x 672; a body past it scrolls).</summary>
		public const float CeilingHeight = 672f;

		/// <summary>Every window's ceiling width in logical px (README section 3: 1024 x 672).</summary>
		public const float CeilingWidth = 1024f;

		/// <summary>
		/// How much wider than its room an English text MockupText measures may be and still grow its box to fit, pushing what follows as a
		/// translation does (the coordinator's decision 2026-12-07, E19); a text wider by more stays in its box, a measuring difference
		/// </summary>
		public const float EnglishGrowth = 4f;

		/// <summary>
		/// How much wider than its room an English text may measure and still fit it: 1 px between MockupText's measure and the width the
		/// browser recorded, and a little for float arithmetic. A synthetic bold's offset is no part of it (MockupText.Width doesn't count it)
		/// </summary>
		internal const float MeasuringSlack = 1.005f;

		/// <summary>
		/// The step the importer records a box in (0.01 px) and a little for float arithmetic: boxes drawn side by side can end one step past
		/// their parent (00's Select colour, cp-io-row#1: 220.88 + 74.13 = 295.01 in a row ending at 295), and that step passes down to a child
		/// when a translation fills the row (zh-CN span#7: its children 0.01 px over; 09:07Z). A child short by up to one step is no overflow
		/// </summary>
		internal const float RecordedStep = 0.011f;

		private readonly LayoutTexts _texts;
		private readonly Dictionary<TextNode, TextRuns> _runs = new Dictionary<TextNode, TextRuns>();
		private readonly Dictionary<TextNode, string> _strings = new Dictionary<TextNode, string>();
		private readonly Dictionary<TextNode, Dictionary<string, (float X, int Line)>> _englishPlaces = new Dictionary<TextNode, Dictionary<string, (float, int)>>();
		private readonly Dictionary<string, float> _groupNeed = new Dictionary<string, float>();
		private readonly Dictionary<string, ElementData> _byName;
		private readonly HashSet<string> _readings = new HashSet<string>();
		private readonly List<string> _overflows = new List<string>();

		public LayoutPass(ViewData view, string language, LayoutTexts texts = null)
		{
			this.View = view;
			this.Language = language ?? English;
			this._texts = texts ?? LayoutPass.LocaleText;
			this.Root = LayoutNode.Create(view.Root);
			this._byName = view.Elements.GroupBy(e => e.Name).ToDictionary(g => g.Key, g => g.First());
		}

		public ViewData View { get; }

		public string Language { get; }

		public bool IsEnglish => this.Language == English;

		/// <summary>
		/// Whether every text with a key is measured, English too: a run-time dialog's floor is its shape with the least content, not an
		/// English mock-up (DialogLayout)
		/// </summary>
		public bool MeasureEveryText { get; set; }

		/// <summary>The text nodes whose text the page gave with run-time names: they never take a second line (a).</summary>
		internal ISet<string> OneLineNodes { get; set; } = new HashSet<string>();

		/// <summary>Where the view's texts come from in a language.</summary>
		public LayoutTexts Texts => this._texts;

		public LayoutNode Root { get; }

		/// <summary>The form each one-line text takes where it doesn't fit (by element name); one line where not set.</summary>
		public Dictionary<string, TextForm> Forms { get; } = new Dictionary<string, TextForm>();

		/// <summary>The rows a list holds now, by the list's node name (a page's real entries): the list grows with them (ScrollAreaNode).</summary>
		public Dictionary<string, int> RowCounts { get; } = new Dictionary<string, int>();

		internal int? RowCountOf(string node) => !this._withoutRows && this.RowCounts.TryGetValue(node, out int rows) ? rows : (int?)null;

		/// <summary>
		/// The size 02's Dummy canvas is asked to have past its drawn one, by its node name (Canvas.GrowBox): it needs that much, so the window
		/// grows round it and what stands under it moves down (ScalingCanvasNode)
		/// </summary>
		public Dictionary<string, SizeF> GrownSizes { get; } = new Dictionary<string, SizeF>();

		/// <summary>
		/// The most width a box takes in place of its record's max width, by its node name (Canvas.GrowBox): the hint over 02's grown Dummy canvas
		/// is as wide as the canvas, as the mock-up draws it
		/// </summary>
		public Dictionary<string, float> MostWidths { get; } = new Dictionary<string, float>();

		/// <summary>The most size a box takes along an axis: the one the pass was given for it (MostWidths), else its record's (LayoutNode.MaxSize), or null.</summary>
		internal float? MostSize(LayoutNode node, bool horizontal) => horizontal && this.MostWidths.TryGetValue(node.Name, out float width) ? width : node.MaxSize(horizontal);

		// While the view is measured as drawn, without the rows its lists were told (Arrange's least height)
		private bool _withoutRows;

		public IEnumerable<TextNode> TextNodes => this.Root.Descendants().OfType<TextNode>();

		/// <summary>
		/// The locale's text of an element in the window's current language (sample data stays as the mock-up writes it, README 8.8): the
		/// texts a page doesn't give itself. A page's own LayoutTexts gets every text node in every language, English and user data included
		/// (its slot values, a profile's name), and returns this for the rest. The language only tells English from the others: any other
		/// language gets the current language's row (LocalizationExtensions holds English and the current language only), so switch languages
		/// first (E14). A composed text (a list, or keyed parts) is its parts' own rows (ListText.Compose)
		/// </summary>
		public static string LocaleText(ElementData element, string language)
		{
			return LayoutPass.LocaleText(element, language, LocalizationExtensions.GetString);
		}

		// The test seam: row gives a locale row's text in the current language (ListText.Compose)
		internal static string LocaleText(ElementData element, string language, Func<string, string, string> row)
		{
			TextData text = element.Text;
			if (text.Composed)
			{
				return ListText.Compose(element, language, row);
			}

			if (text.Fixed || text.Key == null || text.Locale == null || language == English)
			{
				return text.Source;
			}

			return row(text.Locale, text.Source);
		}

		internal TextForm FormOf(TextNode node)
		{
			return this.Forms.TryGetValue(node.Name, out TextForm form) ? form : TextForm.OneLine;
		}

		internal TextRuns Runs(TextNode node)
		{
			if (!this._runs.TryGetValue(node, out TextRuns runs))
			{
				runs = new TextRuns(node.Data, this.TextOf(node), this.Language, 1f, this.Element);
				this._runs[node] = runs;
			}

			return runs;
		}

		/// <summary>A text node's text in the pass's language as the window shows it (the page's: a slot's value, a name), asked once.</summary>
		internal string TextOf(TextNode node)
		{
			if (!this._strings.TryGetValue(node, out string text))
			{
				text = this._texts(node.Data, this.Language);
				this._strings[node] = text;
			}

			return text;
		}

		private ElementData Element(string name)
		{
			return name != null && this._byName.TryGetValue(name, out ElementData e) ? e : null;
		}

		/// <summary>Where each inline element of a text stands when the English text is laid out in its English box (absolute x, line).</summary>
		internal Dictionary<string, (float X, int Line)> EnglishRunPlaces(TextNode node)
		{
			if (!this._englishPlaces.TryGetValue(node, out Dictionary<string, (float X, int Line)> places))
			{
				places = new Dictionary<string, (float, int)>();
				TextRuns english = new TextRuns(node.Data, node.Text.Source, English, 1f, this.Element);
				IReadOnlyList<LayoutLine> lines = node.Text.Reflows ? english.Wrap(node.Room) : english.Wrap(float.MaxValue);
				float left = node.Floor.X + node.Data.PadAt(3) + node.Data.BorderAt(3);
				for (int k = 0; k < lines.Count; k++)
				{
					float shift = node.AlignShift(node.Room - lines[k].Width);
					foreach (LayoutRun run in lines[k].Runs.Where(r => r.Element != null))
					{
						places[run.Element] = (left + shift + run.X, k);
					}
				}

				this._englishPlaces[node] = places;
			}

			return places;
		}

		internal float GroupNeed(string group)
		{
			return group != null && this._groupNeed.TryGetValue(group, out float need) ? need : 0f;
		}

		internal void UseReading(string reading, LayoutNode node)
		{
			if (!this.IsEnglish)
			{
				this._readings.Add($"{reading} {this.View.Name}/{node.Name}");
			}
		}

		internal void Overflow(LayoutNode node, bool horizontal, float px)
		{
			this._overflows.Add(FormattableString.Invariant($"{this.View.Name}/{node.Name}: its children need {px:0.##} px more {(horizontal ? "width" : "height")} than it has"));
		}

		/// <summary>
		/// The blend toward the page's 1280 form (B5), or null: then a fixed column keeps its width at every window width. It works while the
		/// view is measured at a width (MeasureHeight, Arrange); the width the view needs (MeasureWidth) is its default form's
		/// </summary>
		public FormBlend Blend { get; set; }

		// The window width the view is measured at now (MeasureHeight), or null: none, the default form (MeasureWidth)
		private float? _blendAt;

		/// <summary>A node's width need where the blend widens it at the width measured now (FormBlend.Width), else as it is.</summary>
		internal float Blended(LayoutNode node, float need)
		{
			return this.Blend != null && this._blendAt is float width ? this.Blend.Width(node.Name, need, width) : need;
		}

		/// <summary>The width the view needs with the current forms (at least its English width).</summary>
		public float MeasureWidth()
		{
			this._blendAt = null;
			return this.MeasureWidthAt();
		}

		private float MeasureWidthAt()
		{
			this._groupNeed.Clear();
			foreach (LabelColumnNode label in this.Root.Descendants().OfType<LabelColumnNode>())
			{
				float need = label.OwnNeedW(this);
				this._groupNeed[label.Data.Group] = Math.Max(this.GroupNeed(label.Data.Group), need);
			}

			this.Root.MeasureWidth(this);
			if (this.TakeSharedWidths())
			{
				this.Root.MeasureWidth(this);
			}

			return this.Root.NeedW;
		}

		// The rows that share a width (SharedWidthRowNode), once measured alone: each group's widest need, taken by its rows when they are
		// measured again. False where every row has its group's width already
		private bool TakeSharedWidths()
		{
			List<SharedWidthRowNode> rows = this.Root.Descendants().OfType<SharedWidthRowNode>().ToList();
			foreach (SharedWidthRowNode row in rows)
			{
				this._groupNeed[row.Data.Group] = Math.Max(this.GroupNeed(row.Data.Group), row.NeedW);
			}

			return rows.Any(row => row.NeedW < this.GroupNeed(row.Data.Group) - 0.001f);
		}

		/// <summary>The height the view needs when it is a width wide (texts wrap in the widths they get there).</summary>
		public float MeasureHeight(float width)
		{
			this._overflows.Clear();
			this._blendAt = width;
			this.MeasureWidthAt();
			this.Root.ArrangeX(this, 0f, width);
			this.Root.MeasureHeight(this);
			return this.Root.NeedH;
		}

		/// <summary>
		/// The window height the view needs at a width with a ceiling: its height, or the ceiling where a body that scrolls past the ceiling
		/// (ScrollBodyNode) takes the rest; never below the least the window can hold
		/// </summary>
		public float WindowHeight(float width, float ceiling)
		{
			float need = this.MeasureHeight(width);
			return this.Root.GivesWayAtCeiling && need > ceiling + 0.01f ? Math.Max(this.Root.MinH, ceiling) : need;
		}

		// The least height a view is arranged at: its need; where a body scrolls past the ceiling and the need is past it, the ceiling (never
		// below the least the window can hold): below the ceiling such a window grows as any other (review R1)
		private float LeastHeight => this.Root.GivesWayAtCeiling ? Math.Min(this.Root.NeedH, Math.Max(this.Root.MinH, this.Ceiling)) : this.Root.NeedH;

		/// <summary>The window's most height where a body scrolls past it: the ceiling, or less on a screen with less room (Canvas.RoomOnScreen).</summary>
		public float Ceiling { get; set; } = LayoutPass.CeilingHeight;

		/// <summary>
		/// Whether the report is made only when it is read (LayoutResult.Report): EVE-O's own windows, which read none, skip its walk of every
		/// text and every pair of boxes. The pass must lay nothing else out after it. Off: Arrange makes it at once, as the layout tools read it
		/// </summary>
		internal bool ReportWhenRead { get; set; }

		/// <summary>The window is being arranged below the height it needs, its flex: 1 lists giving the difference up (E8).</summary>
		internal bool Yielding { get; private set; }

		/// <summary>The view laid out at a size (logical px at 100 %), scaled, with its report.</summary>
		public LayoutResult Arrange(float width, float height, float scale = 1f)
		{
			this._readings.Clear();
			this.MeasureHeight(width);
			float least = this.LeastHeight;
			if (this.RowCounts.Count > 0)
			{
				// A list grown with its rows (R-37) takes the room the window has and gives the rest up: it never makes the window taller
				// than the view needs with the rows it draws (06's B6: the card grows to the page bottom, then the list scrolls)
				this._withoutRows = true;
				this.MeasureHeight(width);
				least = Math.Min(least, this.LeastHeight);
				this._withoutRows = false;
				this.MeasureHeight(width);
			}

			// A window held at a fixed height below what it needs (the 1280 x 800 stand-) is arranged at that height where its flex: 1 lists
			// can give the difference up (LayoutNode.YieldH, E8); the height it needs is not changed by it
			float arranged = height < least ? Math.Max(height, least - this.Root.YieldH) : height;
			this.Yielding = arranged < least - 0.001f;
			this.Root.ArrangeY(this, 0f, arranged);
			this.Yielding = false;
			LayoutResult result = new LayoutResult { Size = new SizeF(width * scale, arranged * scale) };
			foreach (LayoutNode node in this.Root.Descendants())
			{
				result.Bounds[node.Name] = LayoutPass.Scale(node.Bounds, scale);
				if (node is TextNode text)
				{
					result.Lines[node.Name] = text.Lines.Select(l => LayoutPass.Scale(l, scale)).ToList();
				}
			}

			result.MakeReportWith(() => this.MakeReport(scale));
			if (!this.ReportWhenRead)
			{
				// Made now: the caller may lay the pass out again before it reads it (the size solver)
				_ = result.Report;
			}

			return result;
		}

		// What the arranged view shows wrong, with what its measuring noted on the way
		private LayoutReport MakeReport(float scale)
		{
			LayoutReport report = new LayoutReport();
			this.Check(report, scale);
			report.Overflows.AddRange(this._overflows);
			report.Readings.AddRange(this._readings.OrderBy(r => r, StringComparer.Ordinal));
			return report;
		}

		/// <summary>One view laid out at a width (its needed height, or a given one), in a language, at a scale.</summary>
		public static LayoutResult Arrange(ViewData view, float width, float scale, string language, LayoutTexts texts = null, float? height = null, IDictionary<string, TextForm> forms = null)
		{
			LayoutPass pass = new LayoutPass(view, language, texts);
			if (forms != null)
			{
				foreach (KeyValuePair<string, TextForm> form in forms)
				{
					pass.Forms[form.Key] = form.Value;
				}
			}

			return pass.Arrange(width, height ?? view.Size.Height, scale);
		}

		private static RectangleF Scale(RectangleF r, float scale)
		{
			return scale == 1f ? r : new RectangleF(r.X * scale, r.Y * scale, r.Width * scale, r.Height * scale);
		}

		private static LayoutLine Scale(LayoutLine line, float scale)
		{
			LayoutLine scaled = new LayoutLine { Top = line.Top * scale, Height = line.Height * scale, Width = line.Width * scale };
			foreach (LayoutRun run in line.Runs)
			{
				scaled.Runs.Add(new LayoutRun
				{
					Text = run.Text, Role = run.Role, Element = run.Element, X = run.X * scale, Width = run.Width * scale,
					TextInset = run.TextInset * scale, TextInsetEnd = run.TextInsetEnd * scale, Underline = run.Underline,
				});
			}

			return scaled;
		}

		private void Check(LayoutReport report, float scale)
		{
			string view = this.View.Name;
			foreach (TextNode text in this.TextNodes)
			{
				float content = text.Bounds.Width - text.Insets;
				float widest = text.Lines.Count == 0 ? 0f : text.Lines.Max(l => l.Width);
				if (text.AsEnglish(this))
				{
					// Drawn as in English: English's measuring rule (a difference is reported once, in English)
					if (this.IsEnglish)
					{
						this.CheckEnglish(report, text);
					}
				}
				else if (widest > content + 0.5f)
				{
					string entry = FormattableString.Invariant($"{view}/{text.Name}: \"{text.Text.English}\" needs {widest:0.##} px, has {content:0.##} px");
					// a title whose name run cuts itself with an ellipsis is cut user data only when its room holds the fixed words and the
					// name's end mark; else it is a cut text (A and 62)
					TextRuns held = this.Runs(text);
					bool nameCut = held.CuttableRuns > 0f && widest - held.CuttableRuns + held.CuttableFloor <= content + 0.5f;
					if ((text.Text.Sample && text.Text.Ellipsis) || nameCut)
					{
						report.UserDataCut.Add(entry);
					}
					else
					{
						report.Cut.Add(entry);
					}
				}

				if (text.Lines.Count > text.EnglishLines)
				{
					report.SecondLines.Add($"{view}/{text.Name}: {text.Lines.Count} lines (English {text.EnglishLines})");
				}

				if (scale != 1f && text.Text.Key != null)
				{
					TextRuns scaled = new TextRuns(text.Data, this._texts(text.Data, this.Language), this.Language, scale, this.Element);
					float need = text.Lines.Count <= 1 ? scaled.OneLine : scaled.Wrap(content).Max(l => l.Width);
					if (need > content + 0.5f)
					{
						report.ScaledCut.Add(FormattableString.Invariant($"{view}/{text.Name} at {scale * 100:0} %: needs {need:0.##} px of {content:0.##} (100 % px)"));
					}
				}
			}

			foreach (LayoutNode node in this.Root.Descendants())
			{
				float wider = node.Bounds.Width - node.Floor.Width;
				float taller = node.Bounds.Height - node.Floor.Height;
				if (node is TextNode && (node.NeedW > node.Floor.Width + 0.01f || node.NeedH > node.Floor.Height + 0.01f))
				{
					report.Grew.Add((node.Name, Math.Max(0f, wider), Math.Max(0f, taller)));
				}

				LayoutNode parent = node.Parent;
				if (parent == null || node.Data.Furniture)
				{
					continue;
				}

				// A list's or a scrolling body's content runs on below it (README section 3): what doesn't fit down is scrolled to, not cut, so
				// only leaving sideways counts there. And only past the parent's edge, beyond what English already drew there (a child that moved
				// nearer an edge and stays inside, a wizard step's number in its step, is no finding)
				bool scrolls = parent is ScrollAreaNode || (parent is ScrollBodyNode body && body.Scrolls);
				float over = LayoutPass.Outside(node.Bounds, parent.Bounds, scrolls) - Math.Max(0f, LayoutPass.Outside(node.Floor, parent.Floor, scrolls));
				if (over > 0.5f)
				{
					report.LeavesBox.Add(FormattableString.Invariant($"{view}/{node.Name} leaves {parent.Name} by {over:0.##} px"));
				}
			}

			foreach (LayoutNode parent in this.Root.Descendants())
			{
				List<LayoutNode> flow = parent.Children.Where(c => !c.Data.IsAbsolute).ToList();
				for (int i = 0; i < flow.Count; i++)
				{
					for (int j = i + 1; j < flow.Count; j++)
					{
						float now = LayoutPass.Overlap(flow[i].Bounds, flow[j].Bounds);
						float was = LayoutPass.Overlap(flow[i].Floor, flow[j].Floor);
						if (now > was + 0.5f)
						{
							report.Overlaps.Add(FormattableString.Invariant($"{view}/{flow[i].Name} overlaps {flow[j].Name} ({now:0.##} px deep)"));
						}
					}
				}
			}
		}

		private void CheckEnglish(LayoutReport report, TextNode text)
		{
			TextRuns runs = this.Runs(text);
			string entry = $"{this.View.Name}/{text.Name}: \"{text.Text.English}\"";
			if (!text.Text.Reflows)
			{
				// A name run that cuts itself with "…" (a title's, runEllipsis) is user data: the room holds the fixed words whole and the name's
				// end mark, as the window is grown for them
				bool nameCut = runs.CuttableRuns > 0f;
				float measured = nameCut ? runs.OneLine - runs.CuttableRuns + runs.CuttableFloor : runs.OneLine;
				// Up to EnglishGrowth wider, the box grew to fit it (TextNode.EnglishOver): only a text wider by more is a difference
				if (measured - text.Room > LayoutPass.EnglishGrowth && !(text.Text.Sample && text.Text.Ellipsis))
				{
					string what = nameCut ? " with the name at its end mark" : string.Empty;
					report.MeasuringDifferences.Add(FormattableString.Invariant($"{entry} MockupText {measured:0.##} px{what}, room {text.Room:0.##} px (the browser's {text.Text.MaxContent - text.Insets:0.##} px)"));
				}
			}
			else if (runs.Wrap(text.Room).Count != text.EnglishLines)
			{
				report.MeasuringDifferences.Add(FormattableString.Invariant($"{entry} MockupText wraps it in {runs.Wrap(text.Room).Count} lines at {text.Room:0.##} px, the browser in {text.EnglishLines}"));
			}
		}

		private static float Outside(RectangleF child, RectangleF parent, bool acrossOnly = false)
		{
			float across = Math.Max(parent.X - child.X, child.Right - parent.Right);
			return acrossOnly ? across : Math.Max(across, Math.Max(parent.Y - child.Y, child.Bottom - parent.Bottom));
		}

		// How deep two boxes overlap: the shorter side of their common area. A drawn overlap that only grows along (a drag line over a row
		// that widens: 04 duplicate-and-move excerpt-5, 229 px² as drawn and 231 at 2 px wider) is no deeper (08:04Z). Internal: the test
		// seam of EngineRound6SolverAsksTests
		internal static float Overlap(RectangleF a, RectangleF b)
		{
			float w = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
			float h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
			return w > 0.5f && h > 0.5f ? Math.Min(w, h) : 0f;
		}
	}
}
