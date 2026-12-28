using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>Where an element built from layout data takes its place, its text's lines and its drawn parts' places from (PageFromData).</summary>
	public sealed class LayoutLink
	{
		/// <summary>The element's node in the layout data.</summary>
		public string Node { get; set; }

		/// <summary>The node whose text the element shows (itself, or the text inside it its kind draws: a button's label), or null.</summary>
		public string TextNode { get; set; }

		/// <summary>The text nodes of a kind that draws several (a segmented bar's options, a tab strip's tabs).</summary>
		public List<string> PartTexts { get; } = new List<string>();

		/// <summary>The nodes of the parts the kind draws itself, by the mock-up's class or tag (its icon "svg", arrow "ca", dot "dot").</summary>
		public Dictionary<string, string> Places { get; } = new Dictionary<string, string>();
	}

	/// <summary>
	/// The canvas lays a page built from layout data out (README section 3): at its size, in its language, by LayoutPass, and again when the
	/// language or the scale changes. English stands where the mock-up draws it; another language grows as the layout tools say
	/// </summary>
	public partial class Canvas
	{
		private readonly Dictionary<Element, LayoutLink> _links = new Dictionary<Element, LayoutLink>();
		private ViewData _layoutView;
		private LayoutTexts _layoutTexts;

		// The view laid out last with nodes hidden (HiddenNodes): the view it was made from, the nodes it leaves out, and the view itself
		private (ViewData From, string Hidden, ViewData Shown) _shownView;

		/// <summary>The view the canvas's elements were built from, or null.</summary>
		public ViewData LayoutView => this._layoutView;

		/// <summary>The texts the view is laid out with (its page's, or a test's), or null (PageFromData.Attach builds a donor's elements with them).</summary>
		internal LayoutTexts LayoutTexts => this._layoutTexts;

		/// <summary>The last layout: every element's bounds and lines, and its report (a layout that is due runs first).</summary>
		public LayoutResult LayoutResult
		{
			get
			{
				this.FlushLayout();
				return this._layoutResult;
			}

			private set => this._layoutResult = value;
		}

		private LayoutResult _layoutResult;

		// A layout is due (LayOut asked for one), one is posted to the message loop, one is running
		private bool _layoutDue;
		private bool _layoutPosted;
		private bool _layingOut;

		// The engine's own work that reads the layout and waits for the due pass instead of running it (AfterLayout)
		private readonly List<(Element Element, Action Work)> _afterLayout = new List<(Element Element, Action Work)>();

		/// <summary>The layout passes the canvas has run: the test seam of performance review M1's tests (deferred and coalesced passes).</summary>
		internal int LayoutPasses { get; private set; }

		/// <summary>
		/// Whether the canvas is on screen: its window made and shown, and its form not minimized (a settings window hidden to the tray, or
		/// minimized without the tray, lays nothing out; performance review M1, batch-2 review finding 1 (c))
		/// </summary>
		internal bool OnScreen => Canvas.OnScreenFor(this.IsHandleCreated, this.Visible, this.FindForm()?.WindowState);

		/// <summary>
		/// Test seam (step 7, the): OnScreen from its three inputs, a minimized form included (a form never shown can't be minimized in a
		/// test); no form (a canvas not in one yet) counts as not minimized
		/// </summary>
		internal static bool OnScreenFor(bool handleCreated, bool visible, FormWindowState? state)
		{
			return handleCreated && visible && state != FormWindowState.Minimized;
		}

		/// <summary>
		/// The engine's own work that reads the layout (a list laying its rows out, scrolling a row into view, placing the hidden boxes) waits
		/// for a due pass instead of running it (M1): true when the work was kept, to run once after that pass; false when no pass is due and
		/// the caller runs it now. Reads from outside the engine (an element's bounds, text or lines) still run the due pass at once
		/// </summary>
		internal bool AfterLayout(Element element, Action work)
		{
			if (!this._layoutDue || this._layingOut)
			{
				return false;
			}

			if (!this._afterLayout.Any(w => ReferenceEquals(w.Element, element) && w.Work == work))
			{
				this._afterLayout.Add((element, work));
			}

			return true;
		}

		/// <summary>
		/// Whether the view is laid out at the size it needs itself, not at least the canvas's (a dialog that hosts a page's dialog view takes
		/// its own size, DialogWindow.HostView)
		/// </summary>
		internal bool LaysOutAtOwnSize { get; set; }

		/// <summary>
		/// The height in logical px the screen has for the window of a canvas laid out at its own size, asked at each pass, or null while it is
		/// on none (DialogWindow): where that is less than the ceiling, a body that scrolls past the ceiling scrolls past it
		/// </summary>
		internal Func<float?> RoomOnScreen { get; set; }

		/// <summary>
		/// The window the canvas lays a view out for, by its name in window-sizes.tsv ("settings", "page/view"; E8), or null. Set, each layout
		/// chooses its texts' forms at the width it lays out at (LayoutPass.ChooseForms: a second line where the solver would take one) in place
		/// of LayoutForms, and a view laid out at its own size takes the table's width for the language
		/// </summary>
		public string LayoutWindow { get; set; }

		/// <summary>
		/// The page's 1280 x 800 form (FormBlend.WideFormOf), or null. Set, a page laid out wider than the language's default width blends its
		/// fixed columns toward their 1280 widths (B5): the default width is LayoutWindow's for the language, else the view's own
		/// </summary>
		public ViewData WideForm { get; set; }

		/// <summary>The form each one-line text takes where it doesn't fit (the size solver's choice for the language's size).</summary>
		public Dictionary<string, TextForm> LayoutForms { get; } = new Dictionary<string, TextForm>();

		private readonly Dictionary<string, int> _rowCounts = new Dictionary<string, int>();

		// The slot values a page set (SetSlot), by text node and slot number
		private readonly Dictionary<string, Dictionary<int, string>> _slotValues = new Dictionary<string, Dictionary<int, string>>();

		/// <summary>
		/// Sets a slot of an element's text built from layout data ("Active: {0}": the profile's name in slot 0; tooling review P2-2), in every
		/// language: the layout fills it from now on. A value that is user data (a slot the record holds no row for) is cut with "…" where its
		/// box ends and shows whole in the cut-name tooltip
		/// </summary>
		public void SetSlot(Element element, int slot, string value)
		{
			this.SetSlotValue(element, slot, value, true);
		}

		private void SetSlotValue(Element element, int slot, string value, bool userData)
		{
			if (!this._links.TryGetValue(element, out LayoutLink link) || link.TextNode == null)
			{
				throw new InvalidOperationException(element.Name + ": not built from layout data with a text, so it has no slot");
			}

			if (!this._slotValues.TryGetValue(link.TextNode, out Dictionary<int, string> values))
			{
				values = new Dictionary<int, string>();
				this._slotValues[link.TextNode] = values;
			}

			values[slot] = value ?? string.Empty;
			TextSlot recorded = this._layoutView?.Find(link.TextNode)?.Text?.Slots.FirstOrDefault(s => s.Slot == slot);
			if (userData && element is LabelElement label && recorded != null && recorded.Key == null)
			{
				label.UserData = true;
				label.NamePart = value;
			}

			this.LayOut();
		}

		/// <summary>
		/// Sets a slot to a count (P2-2): its digits, so the text takes its singular twin for 1 (and 0 in French) and its plural row else; a
		/// count is no name (the cut-name tooltip never shows it alone)
		/// </summary>
		public void SetCount(Element element, int slot, int count)
		{
			this.SetSlotValue(element, slot, count.ToString(System.Globalization.CultureInfo.InvariantCulture), false);
		}

		/// <summary>
		/// Sets a slot to a clock time in the canvas's language's long time format (the footer's save time, "Saved 20:18:28"; the approved
		/// note's "formatted for the culture"; the tools measure the same form, SlotTexts.Sample)
		/// </summary>
		public void SetTimeSlot(Element element, int slot, DateTime time)
		{
			this.SetSlot(element, slot, time.ToString("T", System.Globalization.CultureInfo.GetCultureInfo(this.Language)));
		}

		// The page's texts with the slot values it set: the twin those values choose, if any; then each "{n}" of the language's row, or in a
		// text drawn with its sample value (English's source), that sample
		private LayoutTexts WithSlots(LayoutTexts texts)
		{
			if (this._slotValues.Count == 0 && this._nodeTexts.Count == 0)
			{
				return texts;
			}

			return (element, language) =>
			{
				// A whole text the page gave the node (SetNodeText: a runtime table cell) is user data in every language
				if (this._nodeTexts.TryGetValue(element.Name, out string given))
				{
					return this._nodeMarked.Contains(element.Name) ? given : TextRuns.Escape(given);
				}

				string text = texts(element, language);
				if (text == null || !this._slotValues.TryGetValue(element.Name, out Dictionary<int, string> values))
				{
					return text;
				}

				// The values may make it its twin (one character, not two: P1-5; none in French for 0 too), or a drawn twin its plural; the
				// rows have the same markers
				TextAlternate row = TextAlternates.RowFor(element.Text, values, language);
				if (row != null)
				{
					text = TextAlternates.Text(row, language, text);
				}

				// English's drawn text holds sample values, not markers: every sample is found in the text as drawn, in slot order, before any
				// value goes in (a value must not be taken for a later sample), and replaced from the last to the first
				List<(int At, int Length, string Value)> places = new List<(int At, int Length, string Value)>();
				int from = 0;
				foreach (TextSlot sample in (element.Text?.Slots ?? Enumerable.Empty<TextSlot>()).OrderBy(s => s.Slot))
				{
					if (string.IsNullOrEmpty(sample.Source) || text.Contains(Canvas.SlotMarker(sample.Slot), StringComparison.Ordinal))
					{
						continue;
					}

					int at = text.IndexOf(sample.Source, from, StringComparison.Ordinal);
					if (at < 0)
					{
						continue;
					}

					from = at + sample.Source.Length;
					if (values.TryGetValue(sample.Slot, out string value))
					{
						places.Add((at, sample.Source.Length, value));
					}
				}

				foreach ((int at, int length, string value) in places.OrderByDescending(p => p.At))
				{
					text = text.Substring(0, at) + TextRuns.Escape(value) + text.Substring(at + length);
				}

				foreach (KeyValuePair<int, string> value in values)
				{
					text = text.Replace(Canvas.SlotMarker(value.Key), TextRuns.Escape(value.Value), StringComparison.Ordinal);
				}

				return text;
			};
		}

		private static string SlotMarker(int slot)
		{
			return "{" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
		}

		/// <summary>
		/// The seam of a list's row count (06's B6): a list built from layout data holds this many rows; it grows by their height to the
		/// page's bottom and scrolls past that. The page tells it whenever it fills the list
		/// </summary>
		public void SetRowCount(string node, int rows)
		{
			if (this._rowCounts.TryGetValue(node, out int was) && was == rows)
			{
				return;
			}

			this._rowCounts[node] = rows;
			this.LayOut();
		}

		// The box grown past its drawn size and the text over it as wide as it, by their node names, and the most the window may take for them
		// (GrowBox); null: none
		private (string Node, string Text, SizeF Size, SizeF Window)? _grownBox;

		/// <summary>
		/// Gives 02's Dummy canvas (node) a size past its drawn one, and the window as much more: the hint over it (text) may be as wide as it, and
		/// what stands under it moves down. Window is the most a window laid out at its own size may take for it, in place of the ceiling where
		/// that is less; null: the drawn size, the hint's recorded max width and the ceiling again
		/// </summary>
		internal void GrowBox((string Node, string Text, SizeF Size, SizeF Window)? grown)
		{
			if (this._grownBox != grown)
			{
				this._grownBox = grown;
				this.LayOut();
			}
		}

		/// <summary>
		/// The height a window laid out at its own size takes round a box grown so (GrowBox), measured without laying the canvas out: a wider box
		/// may leave its texts fewer lines
		/// </summary>
		internal float HeightRoundBox((string Node, string Text, SizeF Size, SizeF Window) grown)
		{
			ViewData view = this.ShownView();
			LayoutPass pass = this.NewPass(view, grown);
			return pass.MeasureHeight(this.OwnWidth(pass, view, Canvas.CeilingOf(grown).Width)) - grown.Size.Height;
		}

		// The most a window laid out at its own size takes: the ceiling, or what it may take for a grown box where that is more
		private static SizeF CeilingOf((string Node, string Text, SizeF Size, SizeF Window)? grown)
		{
			SizeF window = grown?.Window ?? SizeF.Empty;
			return new SizeF(Math.Max(LayoutPass.CeilingWidth, window.Width), Math.Max(LayoutPass.CeilingHeight, window.Height));
		}

		/// <summary>Lays the canvas's elements out from a view's data (PageFromData calls it once the tree is built).</summary>
		public void UseLayout(ViewData view, LayoutTexts texts, IReadOnlyDictionary<Element, LayoutLink> links)
		{
			this._layoutView = view;
			this._layoutTexts = texts;
			this._shownView = default;
			this._links.Clear();
			foreach (KeyValuePair<Element, LayoutLink> link in links)
			{
				this._links[link.Key] = link.Value;
			}

			this.LayOut();
		}

		/// <summary>
		/// Whether a body the page was built with as a scroll box (ScrollBoxElement) scrolls past the ceiling now (README section 3: the window at
		/// 672 px, the rest of it pinned) or needs its whole height, so its window grows for it. The view laid out must be the canvas's own copy
		/// </summary>
		internal void ScrollPastCeiling(string key, bool scrolls)
		{
			ElementData body = this._layoutView?.Elements.FirstOrDefault(e => e.Key == key);
			if (body != null && body.ScrollPastCeiling != scrolls)
			{
				body.ScrollPastCeiling = scrolls;
				this._shownView = default;
				this.LayOut();
			}
		}

		/// <summary>
		/// The canvas lets go of the view its page was built from (the window hidden to the tray took its pages down: MainForm.LazyPages.cs):
		/// the view, its texts, its elements' links, the wide form, the work waiting for a pass, the last layout and the values the page gave
		/// its nodes (row counts, slot values, node texts), so nothing on the canvas keeps that page or its record. The next page built lays it
		/// out again (UseLayout) and gives its nodes their values
		/// </summary>
		internal void ForgetLayout()
		{
			this._layoutView = null;
			this._layoutTexts = null;
			this._layoutResult = null;
			this._shownView = default;
			this._links.Clear();
			this._afterLayout.Clear();
			this._rowCounts.Clear();
			this._grownBox = null;
			this._slotValues.Clear();
			this._nodeTexts.Clear();
			this._nodeNames.Clear();
			this._nodeMarked.Clear();
			this._layoutDue = false;
			this.WideForm = null;
		}

		/// <summary>
		/// Asks for the elements to be laid out again (performance review M1): it only marks a pass due. While the canvas is on screen
		/// (<see cref="OnScreen"/>) one pass is posted to the message loop, so the requests of one turn run one pass; off screen (hidden to
		/// the tray, minimized, never shown) none is posted, and the pass runs when the canvas is shown or painted. Until then the engine's
		/// own reads wait for it (repaints, a list's rows, the hidden boxes: <see cref="AfterLayout"/>); reading LayoutResult or an
		/// element's bounds, text, lines or places from outside runs it at once
		/// </summary>
		internal void LayOut()
		{
			if (this._layoutView == null)
			{
				return;
			}

			this._layoutDue = true;
			this.PostLayout();
		}

		private void PostLayout()
		{
			if (!this._layoutDue || this._layoutPosted || !this.OnScreen)
			{
				return;
			}

			this._layoutPosted = true;
			this.BeginInvoke((Action)(() =>
			{
				this._layoutPosted = false;
				this.FlushLayout();
			}));
		}

		/// <summary>Runs a due layout now (once: a pass that reads bounds while it runs doesn't start another), then the work that waited for it.</summary>
		internal void FlushLayout()
		{
			if (!this._layoutDue || this._layingOut)
			{
				return;
			}

			this._layoutDue = false;
			this._layingOut = true;
			try
			{
				this.LayoutPasses++;
				this.LayOutNow();
				List<(Element Element, Action Work)> waiting = this._afterLayout.ToList();
				this._afterLayout.Clear();
				foreach ((Element element, Action work) in waiting)
				{
					if (ReferenceEquals(element.Canvas, this))
					{
						work();
					}
				}
			}
			finally
			{
				// No catch: an exception still ends the pass, so a later flush isn't a no-op (batch-2 review note 10)
				this._layingOut = false;
			}

			this.RaiseLayoutDone();
			this.LayoutHiddenControls();
			this.Invalidate();
			this.Rehover();
			this.SyncTooltip();
		}

		// A canvas laid out at its window's size lays out again when that size changes (1173's R8-8: the window asked for it on its Resize); one
		// laid out at its own size sets the window's size itself
		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			this.DropDragScene();
			this.ResizeGpu();
			if (!this.LaysOutAtOwnSize)
			{
				this.LayOut();
			}
		}

		// Shown, the due pass runs and the tip comes back where a cut name still wants one; hidden (its window to the tray), the tip goes with it,
		// the keyboard's too (the)
		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (this.Visible)
			{
				this.FlushLayout();
				this.SyncTooltip();
			}
			else
			{
				this.DropTooltip();
				// A hidden window has no pointer over it: the next pass after it shows again hovers nothing until the pointer moves
				this.PointerLeave();
				// Nor a render target: no video memory while it is hidden (Canvas.Direct2D.cs)
				this.ReleaseGpuTarget();
			}
		}

		// A pass posted to a window that is then destroyed never runs (a theme change remakes the handles): post again on the new window
		// (batch-2 review note 3)
		protected override void OnHandleDestroyed(EventArgs e)
		{
			this._layoutPosted = false;
			// The window's surface presents to the window gone (Canvas.Direct2D.cs)
			this.DropGpu();
			base.OnHandleDestroyed(e);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			this.PostLayout();
		}

		/// <summary>An element changed its Visible: one laid out from layout data gives up its room or takes it back.</summary>
		internal void LinkedVisibilityChanged(Element element)
		{
			if (this._links.ContainsKey(element))
			{
				this.LayOut();
			}
		}

		/// <summary>
		/// The nodes of the elements laid out from layout data that are hidden (Visible false: display none), which give up their room (FloorFlow);
		/// an element its record draws hidden (visibility hidden, R-46) keeps its room, as the browser keeps it
		/// </summary>
		internal List<string> HiddenNodes()
		{
			List<string> hidden = new List<string>();
			foreach (KeyValuePair<Element, LayoutLink> link in this._links)
			{
				if (!link.Key.Visible && this._layoutView.Find(link.Value.Node) is ElementData node && node.Parent != null && !node.Hidden)
				{
					hidden.Add(link.Value.Node);
				}
			}

			hidden.Sort(StringComparer.Ordinal);
			return hidden;
		}

		// The view as laid out: the canvas's own, without the hidden elements' nodes, their room given up (made once per set of them)
		private ViewData ShownView()
		{
			List<string> hidden = this.HiddenNodes();
			if (hidden.Count == 0)
			{
				return this._layoutView;
			}

			string key = string.Join("\n", hidden);
			if (!ReferenceEquals(this._shownView.From, this._layoutView) || this._shownView.Hidden != key)
			{
				this._shownView = (this._layoutView, key, FloorFlow.Without(this._layoutView, hidden));
			}

			return this._shownView.Shown;
		}

		// The pass itself: at the canvas's logical size (at least the view's), in its language
		private void LayOutNow()
		{
			// The elements move: a drag's window painted once under it is painted again
			this.DropDragScene();
			if (this._layoutView == null)
			{
				return;
			}

			ViewData view = this.ShownView();

			float scale = this.EngineScale;
			LayoutPass pass = this.NewPass(view, this._grownBox);
			float width;
			float height;
			if (this.LaysOutAtOwnSize)
			{
				SizeF ceiling = Canvas.CeilingOf(this._grownBox);
				width = this.OwnWidth(pass, view, ceiling.Width);

				// Its height as the solver gives it: a body that scrolls past the ceiling stops the window there (review F1)
				// and where the screen has less room than the ceiling, there
				pass.Ceiling = Math.Min(ceiling.Height, this.RoomOnScreen?.Invoke() ?? ceiling.Height);
				height = pass.WindowHeight(width, pass.Ceiling);
			}
			else
			{
				width = Canvas.Spanned(view.Size.Width, this.ClientSize.Width, scale);
				// A view whose body scrolls past the ceiling is at least the ceiling's height, not its full drawn height
				bool scrollBody = view.Elements.Any(e => e.ScrollPastCeiling);
				height = Canvas.Spanned(scrollBody ? Math.Min(view.Size.Height, LayoutPass.CeilingHeight) : view.Size.Height, this.ClientSize.Height, scale);
				if (this.LayoutWindow != null)
				{
					pass.ChooseForms(width);
				}
			}

			LayoutResult result = pass.Arrange(width, height);
			this.LayoutResult = result;
			foreach (KeyValuePair<Element, LayoutLink> pair in this._links)
			{
				Element element = pair.Key;
				LayoutLink link = pair.Value;
				if (!ReferenceEquals(view, this._layoutView) && !result.Bounds.ContainsKey(link.Node))
				{
					// Hidden with its room given up (ShownView): it keeps what it was last laid out with until it shows again
					continue;
				}

				if (result.Bounds.TryGetValue(link.Node, out RectangleF bounds))
				{
					element.Bounds = bounds;
				}

				if (link.TextNode != null && result.Lines.TryGetValue(link.TextNode, out IReadOnlyList<LayoutLine> lines))
				{
					element.LayoutLines = lines;
					element.TakeLayoutText(Canvas.Plain(pass, view.Find(link.TextNode)));
				}

				if (link.PartTexts.Count > 0)
				{
					element.PartLines = link.PartTexts.Select(p => result.Lines.TryGetValue(p, out IReadOnlyList<LayoutLine> part) ? part : new List<LayoutLine>()).ToList();
					element.PartBoxes = link.PartTexts.Select(p => result.Bounds.TryGetValue(p, out RectangleF box) ? box : RectangleF.Empty).ToList();
					element.TakeLayoutParts(link.PartTexts.Select(p => Canvas.Plain(pass, view.Find(p))).ToList());
				}

				if (link.Places.Count > 0)
				{
					element.LayoutPlaces = link.Places.Where(p => result.Bounds.ContainsKey(p.Value)).ToDictionary(p => p.Key, p => result.Bounds[p.Value]);
				}
			}

			foreach (Element element in this.Elements.ToList())
			{
				element.LaidOut();
			}
		}

		// A pass of a view in the canvas's language with what the page told the canvas, and a box grown past its drawn size (GrowBox)
		private LayoutPass NewPass(ViewData view, (string Node, string Text, SizeF Size, SizeF Window)? grown)
		{
			LayoutPass pass = new LayoutPass(view, this._language, this.WithSlots(this._layoutTexts)) { OneLineNodes = this._nodeNames, ReportWhenRead = true };
			foreach (KeyValuePair<string, TextForm> form in this.LayoutForms)
			{
				pass.Forms[form.Key] = form.Value;
			}

			foreach (KeyValuePair<string, int> rows in this._rowCounts)
			{
				pass.RowCounts[rows.Key] = rows.Value;
			}

			if (grown is (string node, string text, SizeF size, _))
			{
				pass.GrownSizes[node] = size;
				pass.MostWidths[text] = size.Width;
			}

			if (this.WideForm != null)
			{
				SizeF? own = this.LayoutWindow != null ? WindowSizes.Of(this.LayoutWindow, this._language) : null;
				pass.Blend = new FormBlend(view, this.WideForm, own?.Width ?? view.Size.Width);
			}

			return pass;
		}

		// The width of a window laid out at its own size, up to a ceiling, its texts' forms chosen at it
		private float OwnWidth(LayoutPass pass, ViewData view, float ceiling)
		{
			SizeF? table = this.LayoutWindow != null ? WindowSizes.Of(this.LayoutWindow, this._language) : null;
			float width = table.HasValue ? WindowSizes.Own(table.Value, view.Size).Width : pass.MeasureWidth();
			if (this.LayoutWindow != null)
			{
				pass.ChooseForms(width);
			}

			// A run-time text the table's width can't hold (an unbreakable name in 06's Reset dialog) widens the window, up to the ceiling
			// (it was cut at the table's width)
			float tableWidth = width;
			width = Math.Min(Math.Max(width, pass.MeasureWidth()), Math.Max(view.Size.Width, ceiling));
			if (this.LayoutWindow != null && width > tableWidth + 0.01f)
			{
				// The texts that took a second line at the table's width may fit on one at the wider width (the batch-2 review's note 1)
				pass.ChooseForms(width);
			}

			return width;
		}

		// The length a view is laid out at in a client area: its own, exact, where the area is no larger than the px it spans (WindowToDevice),
		// the area's where that is larger. The area's whole px laid 06's tallest import preview out 661 px high where the mock-up draws 660.5,
		// its footer and buttons 0.5 px low
		private static float Spanned(float drawn, int device, float scale)
		{
			return device <= Canvas.CeilingPx(drawn, scale) ? drawn : device / scale;
		}

		/// <summary>A node's text in the canvas's language without its markers (what the element shows and a screen reader says).</summary>
		private static string Plain(LayoutPass pass, ElementData node)
		{
			if (node?.Text == null)
			{
				return string.Empty;
			}

			// A drawn <br> (the run "br" at its {n/} marker, R-03) parts two sentences: a space in the plain text, which a screen reader says
			// (the batch-2 review's note 6), one space with the spaces beside it (the nit)
			string text = pass.Texts(node, pass.Language) ?? string.Empty;
			text = TextRuns.InnerMarker.Replace(text, m => Canvas.IsBr(node, m.Value) ? "\n" : string.Empty);
			return TextRuns.Unescape(Canvas.BrSpace.Replace(text, " ").Trim());
		}

		// A drawn <br> and the spaces beside it
		private static readonly Regex BrSpace = new Regex(" *\n *", RegexOptions.CultureInvariant);

		// A self-closing marker "{n/}" whose recorded run is "br"
		private static bool IsBr(ElementData node, string marker)
		{
			if (!marker.EndsWith("/}", StringComparison.Ordinal) || marker.StartsWith("{/", StringComparison.Ordinal))
			{
				return false;
			}

			int index = int.Parse(marker.Substring(1, marker.Length - 3), System.Globalization.CultureInfo.InvariantCulture);
			return index >= 1 && index - 1 < node.Text.Runs.Count && node.Text.Runs[index - 1] == "br";
		}
	}
}
