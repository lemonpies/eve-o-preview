using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list box (tokens.md: radius 6, the list colours): its rows are its children, stacked from its top inside its 1 px border, each RowHeight high; it is
	/// one Tab stop, the arrow keys, Home and End move the selection, the wheel scrolls it (a list the mock-up draws scrolling keeps its drawn height). While
	/// its rows don't fit, its scroll bar stands at its right inside the border (03 283-287, 04 311-318: a 12 px gutter with a 1 px line at its left, a 7 px
	/// thumb 2 px after the line, radius 3) and the rows are that much narrower; the thumb is as long as the part shown and stands where it is; dragging it
	/// scrolls, a press beside it scrolls a page. The thumb's hover and dragged looks are 00's (3524, 3528). With ReorderByDrag a row dragged onto the list
	/// moves to the place it is dropped on; dropped anywhere else it goes back and nothing changes
	/// </summary>
	public partial class ListBoxElement : Element
	{
		public const float BoxRadius = 6f;

		private int _selected = -1;

		public ListBoxElement(string name, float rowHeight)
			: base(name)
		{
			this.RowHeight = rowHeight;
		}

		/// <summary>Raised when the selected row changes.</summary>
		public event EventHandler SelectionChanged;

		/// <summary>Raised after a drag moved a row: the row's old and new index.</summary>
		public event EventHandler<(int From, int To)> RowMoved;

		public override ElementKind Kind => ElementKind.ListBox;

		public float RowHeight { get; }

		public bool ReorderByDrag { get; set; }

		public override bool Focusable => true;

		public override bool ClipsChildren => true;

		// The rows stop at the list's rounded inside, as the browser clips them (the reference renders' row corners); a list with no border
		// of its own clips at its square edge, inside the frame that holds it
		internal override float ClipRadius => this.Edge > 0f ? BoxRadius : 0f;

		internal override bool ClipsInsideHairline => this.Edge > 0f;

		public override AccessibleRole Role => AccessibleRole.List;

		// A focused list draws its focus on its selected row (00 section 2, .foc-row), inside the list's border; with nothing selected on its
		// first live row, where the arrow keys start (E23); a list without a live row draws none
		internal override (RectangleF Bounds, float Radius)? FocusTarget =>
			this.FocusRow is int row ? (this.Rows[row].Bounds, 0f) : null;

		// The row the focus mark stands on: the selected one, else the first live one; null when there is none
		private int? FocusRow
		{
			get
			{
				IReadOnlyList<ListRowElement> rows = this.Rows;
				if (this._selected >= 0 && this._selected < rows.Count)
				{
					return this._selected;
				}

				for (int i = 0; i < rows.Count; i++)
				{
					if (rows[i].IsLive)
					{
						return i;
					}
				}

				return null;
			}
		}

		/// <summary>The rows in order, kept until the children change (read many times per layout and paint: performance review W5).</summary>
		public IReadOnlyList<ListRowElement> Rows => this._rows ??= this.Children.OfType<ListRowElement>().ToList();

		private List<ListRowElement> _rows;

		protected override void ChildrenChanged()
		{
			this._rows = null;
		}

		public int SelectedIndex
		{
			get => this._selected;
			set => this.Select(value, true);
		}

		/// <summary>Selects a row, scrolled into view or (a popup row the pointer moved onto: the note) where it is.</summary>
		internal void Select(int value, bool intoView)
		{
			int index = value < -1 || value >= this.Rows.Count ? -1 : value;
			if (index == this._selected)
			{
				return;
			}

			this._selected = index;
			if (intoView)
			{
				this.ScrollIntoView(index);
			}

			this.Invalidate();
			this.SelectionChanged?.Invoke(this, EventArgs.Empty);
		}

		public override string Value => this._selected >= 0 && this._selected < this.Rows.Count ? this.Rows[this._selected].AccessibleNameText : null;

		/// <summary>The rows' scroll in logical px.</summary>
		public float ScrollOffset => this.Scroll;

		/// <summary>The space above the first row and below the last, inside the border (an open list's 2 px, .dd-list).</summary>
		protected virtual float RowsInset => this.RowsPad;

		/// <summary>The rows' padding above the first and below the last where the data draws one (06's .dd-list drawn open on the page: 2 px).</summary>
		public float RowsPad { get; set; }

		/// <summary>
		/// The list's border: 1 px, none where the data draws none round the rows (06's .dd-list, whose .dd-popup draws the frame; 02's
		/// .st-rows): then the list paints no frame and its rows start at its edge
		/// </summary>
		public float Edge { get; set; } = 1f;

		private float InnerTop => this.Bounds.Top + this.Edge + this.RowsInset;

		private float InnerHeight => Math.Max(0f, this.Bounds.Height - (2f * this.Edge) - (2f * this.RowsInset));

		/// <summary>A row's height at a width of the rows: its drawn row's, else the list's one row height, unless a list's rows wrap (the search's results).</summary>
		protected virtual float HeightOf(ListRowElement row, float width)
		{
			return row.DrawnHeight ?? this.RowHeight;
		}

		private float RowsWidth(bool scrolls) => this.Bounds.Width - (2f * this.Edge) - (scrolls ? ScrollBarWidth : 0f);

		// The rows in the flow: a row lifted out of it for a drag (a positioned row, 04's .dnd-float-tr) does not count (E9)
		private float ContentHeightAt(float width) => this.Rows.Where(row => !row.Positioned).Sum(row => this.HeightOf(row, width));

		private float ContentHeight => this.ContentHeightAt(this.RowsWidth(this.ShowsGutter));

		// Where a row starts below the first one's top, at the rows' width
		private float TopOf(int index, float width)
		{
			IReadOnlyList<ListRowElement> rows = this.Rows;
			float top = 0f;
			for (int i = 0; i < index && i < rows.Count; i++)
			{
				top += this.HeightOf(rows[i], width);
			}

			return top;
		}

		/// <summary>Adds a row at the end and lays the rows out.</summary>
		public ListRowElement AddRow(ListRowElement row)
		{
			this.Add(row);
			this.LayoutRows();
			return row;
		}

		/// <summary>
		/// Makes the rows again where the player is: the scroll stays (clamped to the new rows; fromTop: at the top), and the keyboard focus
		/// goes to the same part of the row of the same name. The row at selected is selected, and scrolled into view only when it is another
		/// one than before (by its accessible name) or the selected one stood wholly in view
		/// </summary>
		internal void Refill(IReadOnlyList<ListRowElement> rows, int selected, bool fromTop = false)
		{
			float scroll = fromTop ? 0f : this.Scroll;
			ListRowElement was = this._selected >= 0 && this._selected < this.Rows.Count ? this.Rows[this._selected] : null;
			bool inView = was != null && this.IsInView(was);
			Element focused = this.Canvas?.FocusedElement;
			ListRowElement holder = focused == null ? null : this.Rows.FirstOrDefault(r => r.Descendants().Contains(focused));
			int part = holder?.Descendants().ToList().IndexOf(focused) ?? -1;
			bool focusInView = holder != null && this.IsInView(focused);

			foreach (ListRowElement row in this.Rows.ToList())
			{
				this.Remove(row);
			}

			foreach (ListRowElement row in rows)
			{
				this.Add(row);
			}

			this.Scroll = scroll;
			this.LayoutRows();
			bool another = selected >= 0 && selected < rows.Count && rows[selected].AccessibleNameText != was?.AccessibleNameText;
			this.Select(selected, another || inView);

			Element again = holder == null ? null : this.Rows.FirstOrDefault(r => r.Name == holder.Name)?.Descendants().ElementAtOrDefault(part);
			if (again != null)
			{
				float kept = this.Scroll;
				this.Canvas.FocusElement(again);
				// The player had scrolled away from the focused part: handing the focus back doesn't pull the list to it
				if (!focusInView)
				{
					this.Scroll = kept;
					this.LayoutRows();
				}
			}
		}

		/// <summary>Puts every row in its place (after rows were added, moved, or the list's bounds changed).</summary>
		public void LayoutRows()
		{
			// A due layout pass gives the list its bounds first: the rows wait for it (performance review M1)
			if (this.Canvas?.AfterLayout(this, this.SettleRows) == true)
			{
				return;
			}

			IReadOnlyList<ListRowElement> rows = this.Rows;
			this.Scroll = Math.Min(Math.Max(0f, this.Scroll), this.MaxScroll);
			float width = this.RowsWidth(this.ShowsGutter);
			float top = this.InnerTop - this.Scroll;
			void Place()
			{
				for (int i = 0; i < rows.Count; i++)
				{
					float height = this.HeightOf(rows[i], width);
					rows[i].MoveTo(new RectangleF(this.Bounds.Left + this.Edge, top, width, height));
					top += height;
				}
			}

			if (this.Canvas != null)
			{
				this.Canvas.PlaceHiddenControlsAfter(Place);
			}
			else
			{
				Place();
			}

			// A box the page put into the list, in the room the rows leave (RoomBox)
			this.PlaceRoomBox();

			// The rows stand inside the list, which clips them: the list alone is repainted (performance review W5)
			this.Invalidate();
		}

		protected override void BoundsChanged()
		{
			this.SettleRows();
		}

		// The rows in their places, and a selection made before the list had its height (or while a pass was due) scrolled into view
		private void SettleRows()
		{
			this.LayoutRows();
			// A row selected before the list had its height comes into view now
			if (this._scrollPending && this.InnerHeight > 0f)
			{
				this._scrollPending = false;
				this.ScrollIntoView(this._selected);
			}
		}

		// A row removed: the selection stays on its row (the removed one selected: none), the rows close up
		protected override void ChildRemoved(Element child, int index)
		{
			if (!(child is ListRowElement))
			{
				return;
			}

			int row = this.Children.Take(index).OfType<ListRowElement>().Count();
			bool lost = row == this._selected;
			if (lost)
			{
				this._selected = -1;
			}
			else if (row < this._selected)
			{
				this._selected--;
			}

			this.LayoutRows();
			if (lost)
			{
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		// A row was selected while the list had no height yet: scrolled into view once it has one
		private bool _scrollPending;

		private void ScrollIntoView(int index)
		{
			if (index < 0)
			{
				return;
			}

			// The list's height is not known yet, or a due layout pass may change it (M1): scrolled once the rows settle
			if (this.Canvas?.AfterLayout(this, this.SettleRows) == true || this.InnerHeight <= 0f)
			{
				this._scrollPending = true;
				return;
			}

			float width = this.RowsWidth(this.ShowsGutter);
			float top = this.TopOf(index, width);
			float height = index < this.Rows.Count ? this.HeightOf(this.Rows[index], width) : this.RowHeight;
			if (top < this.Scroll)
			{
				this.Scroll = top;
			}
			else if (top + height > this.Scroll + this.InnerHeight)
			{
				this.Scroll = top + height - this.InnerHeight;
			}

			this.LayoutRows();
		}

		/// <summary>Enter on the list activates its selected row, when the row acts on activation (06 B10: Enter makes a profile active).</summary>
		internal override bool EnterKey()
		{
			IReadOnlyList<ListRowElement> rows = this.Rows;
			ListRowElement row = this._selected >= 0 && this._selected < rows.Count ? rows[this._selected] : null;
			if (row == null || !row.Activates)
			{
				return false;
			}

			row.Activate();
			return true;
		}

		/// <summary>The arrows move the selected row, which draws the list's focus.</summary>
		// The selection (-1 when none): an arrow that selects the row the mark already stood on still turns the mark on (the batch 1 review's
		// N9)
		internal override int? FocusMarkIndex => this._selected;

		public override bool Arrow(Keys key)
		{
			int count = this.Rows.Count;
			if (count == 0)
			{
				return false;
			}

			if (key != Keys.Up && key != Keys.Down && key != Keys.Home && key != Keys.End)
			{
				return false;
			}

			int next = ArrowTarget(this.Rows.Select(r => r.IsLive).ToList(), this._selected, key);
			if (next >= 0)
			{
				this.SelectedIndex = next;
			}

			return true;
		}

		/// <summary>
		/// The entry an arrow key, Home or End goes to in a list of entries (live: whether each one can be chosen), passing disabled ones; -1
		/// when there is none that way
		/// </summary>
		internal static int ArrowTarget(IReadOnlyList<bool> live, int current, Keys key)
		{
			int step = key == Keys.Up || key == Keys.End ? -1 : 1;
			int at = key == Keys.Home ? -1 : key == Keys.End ? live.Count : current;
			for (int i = at + step; i >= 0 && i < live.Count; i += step)
			{
				if (live[i])
				{
					return i;
				}
			}

			return -1;
		}

		public override bool AcceptsDrop(Element dragged, PointF point)
		{
			return this.ReorderByDrag && dragged is ListRowElement row && ReferenceEquals(row.Parent, this) && this.Bounds.Contains(point);
		}

		/// <summary>The index a row dropped at a point takes: the row under the point (the end below the last).</summary>
		public int DropIndex(PointF point)
		{
			float width = this.RowsWidth(this.ShowsGutter);
			float bottom = 0f;
			List<float> bottoms = this.Rows.Select(row => bottom += this.HeightOf(row, width)).ToList();
			return Math.Max(0, Math.Min(this.Rows.Count - 1, ListBoxElement.RowUnder(point.Y - this.InnerTop + this.Scroll, bottoms)));
		}

		/// <summary>
		/// The row under a height among rows by their bottoms, top to bottom: the first whose bottom is below it, the count past the last. One
		/// routine for a list's rows and a table's runtime rows; each caller says what a place past the rows takes
		/// </summary>
		internal static int RowUnder(float y, IReadOnlyList<float> bottoms)
		{
			int index = 0;
			while (index < bottoms.Count && y >= bottoms[index])
			{
				index++;
			}

			return index;
		}

		public override void Drop(Element dragged, PointF point)
		{
			if (!(dragged is ListRowElement row))
			{
				return;
			}

			int from = this.Rows.ToList().IndexOf(row);
			int to = this.DropIndex(point);
			if (from < 0 || from == to)
			{
				return;
			}

			ListRowElement selected = this._selected >= 0 && this._selected < this.Rows.Count ? this.Rows[this._selected] : null;
			// The row's place is an index among the rows; the children may hold others (a room box), so it goes next to the target row's own child slot
			Element anchor = this.Rows[to];
			int slot = this.Children.Where(child => child != row).ToList().IndexOf(anchor) + (to > from ? 1 : 0);
			this.MoveChild(row, slot);
			this._selected = selected == null ? -1 : this.Rows.ToList().IndexOf(selected);
			this.LayoutRows();
			this.RowMoved?.Invoke(this, (from, to));
		}

		/// <summary>The rows' own row was clicked: it becomes the selected one.</summary>
		internal void RowClicked(ListRowElement row)
		{
			this.SelectedIndex = this.Rows.ToList().IndexOf(row);
		}

		/// <summary>The frame's fill and border where the data gives its own (the search results popup's), else the list's.</summary>
		public Token? FrameFill { get; set; }

		public Token? FrameBorder { get; set; }

		public override void Paint(PaintContext context)
		{
			if (this.Edge > 0f)
			{
				(Ink fill, Ink border, Ink _) = Palette.Resolve(ElementKind.ListBox, this.State, this.FrameFill ?? Token.ListBack, this.FrameBorder ?? Token.ListBorder, Token.Text);
				context.Box(this.Bounds, BoxRadius, fill, border);
			}

			this.PaintScrollBar(context);
		}
	}

	/// <summary>
	/// A list's row (tokens.md "list row"): the row's colour (plain, alternate as the page marks it, or selected), its 1 px line at the
	/// bottom, and while selected the 3 px bar at its left (2 px in, 5 px from top and bottom, radius 3). Its content (a swatch, a name, a
	/// sub-line, a pill) is its children, which the page lays out in it
	/// </summary>
	public partial class ListRowElement : Element
	{
		public const float BarWidth = 3f;
		public const float BarLeft = 2f;
		public const float BarInset = 5f;
		public const float BarRadius = 3f;

		public ListRowElement(string name, string accessibleName)
			: base(name)
		{
			this.ScreenReaderName = accessibleName;
		}

		/// <summary>Raised by a double-click, or Enter on the list with this row selected.</summary>
		public event EventHandler Activated;

		/// <summary>Whether the row acts on activation (a handler is bound to Activated).</summary>
		internal bool Activates => this.Activated != null;

		public override ElementKind Kind => ElementKind.ListRow;

		public override bool TakesPointer => !this.ReadOnly;

		/// <summary>
		/// A row that is text to read only (08's EULA bullets, .elist's li, in no list and acting on nothing): it takes no pointer, so no hover
		/// or press fill lights it, as the page draws none
		/// </summary>
		public bool ReadOnly { get; set; }

		/// <summary>The alternate row colour (the mock-up marks which rows have it).</summary>
		public bool Alternate { get; set; }

		/// <summary>
		/// A row of a drop-down's list a view draws open (.dd-popup's .dd-item: 06's view 18): no fill or line of its own at rest, the popup's
		/// back shows through, and hovered in the popup's look (Palette.States.cs "Popup", as DropDownPopup draws its rows)
		/// </summary>
		public bool PopupRow { get; set; }

		public ListBoxElement List => this.Parent as ListBoxElement;

		/// <summary>
		/// A row that stands in no list drawn selected (a sheet of sample controls: the specimen's .st-row.sel); a test seam: only tests set it,
		/// and a row in a list is selected by its list alone
		/// </summary>
		public bool SelectedAlone { get; set; }

		public bool Selected => this.List != null
			? this.List.SelectedIndex >= 0 && this.List.SelectedIndex < this.List.Rows.Count && ReferenceEquals(this.List.Rows[this.List.SelectedIndex], this)
			: this.SelectedAlone;

		protected override ElementStates OwnStates => this.Selected ? ElementStates.Selected : ElementStates.None;

		public override AccessibleRole Role => AccessibleRole.ListItem;

		protected override bool NamedByContent => true;

		public override void Click(PointF point)
		{
			this.List?.RowClicked(this);
		}

		public override void DoubleClick(PointF point)
		{
			this.List?.RowClicked(this);
			this.Activated?.Invoke(this, EventArgs.Empty);
		}

		public override void Activate()
		{
			this.List?.RowClicked(this);
			this.Activated?.Invoke(this, EventArgs.Empty);
		}

		public override void Paint(PaintContext context)
		{
			// Dragged: its ghost in its place, or lifted at the pointer (Elements.RowDrag.cs)
			if (ListRowElement.PaintDragUnder(context, this.Bounds, this.Lifted, this.LeftBehind && this.Ghost == RowGhost.Dashed, true))
			{
				return;
			}

			Ink back = this.Selected ? Token.RowSelectedBack : this.Alternate ? Token.RowAlternate : Token.RowBack;
			Ink rest = back;
			string variant = this.Selected ? "Selected" : this.PopupRow ? "Popup" : this.Alternate ? "Alternate" : "Plain";
			(back, Ink line, Ink text) = Palette.Resolve(ElementKind.ListRow, variant, this.State, back, Token.RowLine, Token.RowName);
			Rectangle device = context.Device(this.Bounds);
			RowRecordLook recorded = this.Recorded != null && this.Recorded.Selected == this.Selected && back == rest ? this.Recorded : null;
			if (recorded != null ? recorded.Fill.HasValue : !this.PopupRow || this.Selected || back != rest)
			{
				context.FillDevice(device, recorded != null ? recorded.Fill.Value : back);
			}

			if (this.BottomLine && !this.PopupRow)
			{
				context.HorizontalHairline(device, false, recorded?.Line is Token own ? own : line);
			}
			// A drop-down's row has no bar: the view draws its strip (.dd-item.cur::before); nor has a row whose list draws its own
			if (this.Selected && !this.PopupRow && this.Recorded?.OwnStrip != true)
			{
				// The bar stands 5 px inside the row above its 1 px line (06 159-160: top 5, bottom 5 of the padding box; 31.69 in a 42.69 row, 06 476)
				context.Box(new RectangleF(this.Bounds.Left + BarLeft, this.Bounds.Top + BarInset, BarWidth, this.Bounds.Height - 1f - (2 * BarInset)), BarRadius, Token.RowSelectedBar, null);
			}

			this.PaintOwnText(context, text);
		}
	}

	/// <summary>One item of a drop-down: its text and, for a colour list, its swatch.</summary>
	public sealed class DropDownItem
	{
		public DropDownItem(string text, Token? swatch = null)
		{
			this.Text = text;
			this.Swatch = swatch;
		}

		/// <summary>An item with a colour square of a user's colour (02's Bleed color, .csw).</summary>
		public DropDownItem(string text, Color color)
		{
			this.Text = text;
			this.SwatchColour = color;
		}

		public string Text { get; }

		/// <summary>A profile's colour square (.pico.sm).</summary>
		public Token? Swatch { get; }

		public Color? SwatchColour { get; }
	}

	/// <summary>
	/// A drop-down box, closed as the mock-up draws it (tokens.md "Combo": 164 x 22, radius 5, the input colours; a 12 px swatch, radius 3, 8
	/// px in and 6 px before the text; the "▼" 6 px wide at the right). The arrow keys, Home and End choose within it; a click, Space or Enter
	/// opens its list, which is one drawn popup window (DropDownPopup); while the list is open the arrows move in it, Enter chooses and Esc
	/// closes it. While the list is open the arrows move its one highlighted row (DropDownPopup; the current row keeps its tick): Enter takes
	/// it, Esc closes the list and keeps the value. The list is as wide as the box unless the page gives the drawn width (ListWidth: 00 section 3 draws three lists wider)
	/// </summary>
	public partial class DropDownElement : Element, IPopupOwner
	{
		public const float Width = 164f;
		public const float Height = 22f;
		public const float BoxRadius = 5f;
		public const float Inset = 8f;
		public const float SwatchSize = 12f;
		public const float SwatchRadius = 3f;
		public const float SwatchGap = 6f;
		// 02's colour square (.csw: 11 px, radius 2, 5 px before the text, 02 355-362)
		public const float ColourSquare = 11f;
		public const float ColourRadius = 2f;
		public const float ColourGap = 5f;
		// The "▼": its ink 6 wide and 5.3 high, its right edge 1 px inside the 6 px right padding, 1 px above the middle (R4)
		public const float ArrowPaddingRight = 6f;
		public const float ArrowInset = 1f;
		public const float ArrowDrop = -1f;

		private readonly List<DropDownItem> _items = new List<DropDownItem>();
		private int _selected = -1;

		/// <summary>
		/// The colour square's opacity while the box is disabled, in the dark and the light theme, where the record draws one (02's .cmb.dis
		/// .csw: 0.35), or null: drawn opaque (PageFromData.TakePartOpacity)
		/// </summary>
		public (float Dark, float Light)? DisabledSquareOpacity { get; set; }

		/// <summary>
		/// The "▼"'s colour while the box is live, where the record draws one (its .ca's: 01's, 03's and 06's 160,160,160 in the dark theme,
		/// GeneralAccountsAndCharactersWindowCmbCaText; the 06 groups), or null: InputArrow
		/// </summary>
		public Token? ArrowInk { get; set; }

		/// <summary>
		/// The height of the "▼"'s box the centred arrow is drawn for: the 8 px glyph's (01's, 05's and 06's .ca, 7.92 x 9.19). A record that draws
		/// its "▼" in a smaller box (02's 7.5 px .ca, 7.44 x 8.63) draws its glyph at the box's top, the box's width wide (ArrowFillsPlace)
		/// </summary>
		public const float CentredArrowBoxHeight = 9.19f;

		/// <summary>Whether the arrow takes its drawn box's place and width (its top, its width; the glyph's own proportions), not centred in it.</summary>
		public bool ArrowFillsPlace { get; set; }

		/// <summary>The small "▾" (03's .cmb .ca, 8 px, 03:181): it inks 4 x 3 px, centred in its drawn box.</summary>
		public const float SmallArrowWidth = 4f;

		public const float SmallArrowHeight = 3f;

		/// <summary>Whether the record draws its arrow as the small "▾" (SmallArrowWidth), not the "▼".</summary>
		public bool SmallArrow { get; set; }

		/// <summary>
		/// The arrow's box in the place the mock-up's "▼" stands in: the glyph at its own size in the middle of it, or at the place's top as
		/// wide as it (fills)
		/// </summary>
		internal static RectangleF ArrowBox(RectangleF place, bool fills)
		{
			return fills
				? new RectangleF(place.Left, place.Top, place.Width, place.Width * IconRegistry.DropArrowHeight / IconRegistry.CrossWidth)
				: new RectangleF(place.Left + ((place.Width - IconRegistry.CrossWidth) / 2f), place.Top + ((place.Height - IconRegistry.DropArrowHeight) / 2f), IconRegistry.CrossWidth, IconRegistry.DropArrowHeight);
		}

		/// <summary>Disabled, its record's fill, border, .cv text and .ca "▼" where drawn (PageFromData.TakeDisabledLook), else 00's .cmb.dis.</summary>
		public (Token? Fill, Token? Border, Token? Text, Token? Arrow) DisabledLook { get; set; }

		/// <summary>
		/// Whether the box draws its pressed look while its list is open (00 3242 .cmb.prs, the 06 profile icon list drawn open): true unless
		/// the record draws it open in its plain look (06's import preview, view 18: .cmb beside its open .dd-popup; the 06 groups)
		/// </summary>
		public bool PressedWhileOpen { get; set; } = true;

		private DropDownPopup _popup;

		public DropDownElement(string name)
			: base(name)
		{
		}

		public event EventHandler SelectionChanged;

		public override ElementKind Kind => ElementKind.DropDown;

		public IReadOnlyList<DropDownItem> Items => this._items;

		/// <summary>The open list's width in logical px (0: the box's own).</summary>
		public float ListWidth { get; set; }

		Element IPopupOwner.Anchor => this;

		IReadOnlyList<DropDownItem> IPopupOwner.PopupItems => this._items;

		bool IPopupOwner.IsMenu => false;

		int IPopupOwner.PopupCurrent => this._selected;

		// The box's width (or the page's drawn list width), grown only where a row needs more (its 20 px text start, the bold current row)
		float IPopupOwner.PopupWidth => Math.Max(this.ListWidth > 0f ? this.ListWidth : this.Bounds.Width,
			DropDownPopup.DropDownNeed(this._items, this._selected, this.Canvas?.Language ?? EngineFonts.CurrentLanguage));

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.ComboBox;

		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, this.Radius);

		/// <summary>The corner radius the box paints at: BoxRadius, or its record's own (02's .cmb.sm draws 4)</summary>
		public float Radius { get; set; } = BoxRadius;

		public override string Value => this._selected >= 0 ? this._items[this._selected].Text : null;

		public bool IsOpen => this._popup != null;

		/// <summary>The open list's window (null while closed).</summary>
		public DropDownPopup Popup => this._popup;

		protected override ElementStates OwnStates => this.IsOpen ? ElementStates.Open : ElementStates.None;

		public void SetItems(IEnumerable<DropDownItem> items)
		{
			this.Close();
			this._items.Clear();
			this._items.AddRange(items);
			this._selected = this._items.Count == 0 ? -1 : Math.Min(Math.Max(this._selected, -1), this._items.Count - 1);
			this.Invalidate();
		}

		public int SelectedIndex
		{
			get => this._selected;
			set
			{
				int index = value < -1 || value >= this._items.Count ? -1 : value;
				if (index == this._selected)
				{
					return;
				}

				// Another value pushed under the open list (a profile switch, a reload): the list closes, so Enter or a click can't write the
				// old value back (Choose has closed it already)
				this.Close();
				this._selected = index;
				this.Invalidate();
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override void Click(PointF point)
		{
			this.Activate();
		}

		/// <summary>A click, Space or Enter: opens the list, or chooses its highlighted item and closes it.</summary>
		public override void Activate()
		{
			if (!this.IsLive)
			{
				return;
			}

			if (this.IsOpen)
			{
				this.Choose(this._popup.Highlighted);
				return;
			}

			this.Open();
		}

		// Enter on the open list chooses its highlighted item, and only that: a dialog it stands in isn't accepted with it; closed, Enter goes
		// on as usual
		internal override bool EnterKey()
		{
			if (!this.IsOpen || !this.IsLive)
			{
				return false;
			}

			this.Choose(this._popup.Highlighted);
			return true;
		}

		/// <summary>Opens the list on the current item.</summary>
		public void Open()
		{
			if (this.IsOpen || this._items.Count == 0)
			{
				return;
			}

			this._popup = new DropDownPopup(this);
			this.Canvas?.PopupOpened(this);
			this._popup.ShowBelow();
			this.Invalidate();
		}

		/// <summary>Closes the list without choosing.</summary>
		public void Close()
		{
			DropDownPopup popup = this._popup;
			if (popup == null)
			{
				return;
			}

			this._popup = null;
			this.Canvas?.PopupClosed(this);
			popup.Dispose();
			this.Invalidate();
		}

		/// <summary>
		/// Whether an arrow key on the closed list opens it on its item, the arrows then moving the highlight and Enter, Space or a click
		/// choosing, instead of choosing the next item at once: a list whose every choice builds the window again (07's Language) takes it,
		/// so the keyboard can step through its items before one is chosen. Off: an arrow chooses at once, as the browser's closed list does
		/// </summary>
		public bool ArrowOpensList { get; set; }

		/// <summary>Chooses an item and closes the list.</summary>
		public void Choose(int index)
		{
			this.Close();
			if (index >= 0)
			{
				this.SelectedIndex = index;
			}
		}

		public override bool Arrow(Keys key)
		{
			if (this._items.Count == 0)
			{
				return false;
			}

			// A list whose choice builds the window again opens on an arrow instead of choosing (ArrowOpensList)
			if (!this.IsOpen && this.ArrowOpensList)
			{
				this.Open();
				return true;
			}

			int current = this.IsOpen ? this._popup.Highlighted : this._selected;
			int next = key switch
			{
				Keys.Up or Keys.Left => Math.Max(0, current - 1),
				Keys.Down or Keys.Right => Math.Min(this._items.Count - 1, current + 1),
				Keys.Home => 0,
				Keys.End => this._items.Count - 1,
				_ => current,
			};
			if (this.IsOpen)
			{
				this._popup.Highlighted = next;
			}
			else
			{
				this.SelectedIndex = next;
			}

			return true;
		}

		public override bool Cancel()
		{
			if (!this.IsOpen)
			{
				return false;
			}

			this.Close();
			return true;
		}

		public override void FocusChanged(bool focused)
		{
			if (!focused)
			{
				this.Close();
			}
		}

		protected override void Detached()
		{
			this.Close();
		}

		// 02's colour square: the user's colour under its 1 px border (white or black at 28 % and 25 %, 02 359-362 and 586); disabled, the
		// square and its border at the record's opacity (02's .cmb.dis .csw), each laid over once
		private void PaintColourSquare(PaintContext context, RectangleF square, Color colour)
		{
			if (this.IsLive || !(this.DisabledSquareOpacity is (float dark, float light)))
			{
				context.FillRoundedDevice(context.Device(square), context.Px(ColourRadius), colour);
				context.Box(square, ColourRadius, null, Token.PopupSwatchBorder);
				return;
			}

			float opacity = context.Palette.Theme == Theme.Light ? light : dark;
			Color border = Palette.WithOpacity(context.Palette[Token.PopupSwatchBorder], opacity);
			context.FillRoundedDevice(context.Device(square), context.Px(ColourRadius), Palette.WithOpacity(colour, opacity));
			context.Box(square, ColourRadius, null, Ink.State(border, border));
		}

		public override void Paint(PaintContext context)
		{
			// Open, the box draws its pressed look where the record draws it so (PressedWhileOpen)
			ElementStates states = this.IsOpen && this.PressedWhileOpen ? this.State | ElementStates.Pressed : this.State;
			// Disabled: 00's .cmb.dis (its "▼" in .cmb.dis .ca's colour, E22)
			(Ink fill, Ink border, Ink text) = Palette.Resolve(ElementKind.DropDown, "Plain", states, Token.InputBack, Token.InputBorder, Token.InputText);
			bool disabled = !this.IsLive;
			Ink arrowInk = disabled ? this.DisabledLook.Arrow ?? Palette.Look(ElementKind.DropDown, "Plain", StateSlot.Disabled).Icon.Value : this.ArrowInk ?? Token.InputArrow;
			(fill, border, text) = disabled ? (this.DisabledLook.Fill ?? fill, this.DisabledLook.Border ?? border, this.DisabledLook.Text ?? text) : (fill, border, text);
			if (this.IsOpen && !this.PressedWhileOpen && this.OpenBorder.HasValue)
			{
				border = this.OpenBorder.Value;
			}

			RectangleF b = this.Bounds;
			context.Box(b, this.Radius, fill, border);
			float left = b.Left + Inset;
			DropDownItem item = this._selected >= 0 ? this._items[this._selected] : null;
			if (this.LayoutLines != null)
			{
				if (item?.Swatch != null && this.TryPlace("pico", out RectangleF swatch))
				{
					context.Box(swatch, SwatchRadius, item.Swatch.Value, Token.SwatchBorder);
				}

				if (item?.SwatchColour != null && this.TryPlace("csw", out RectangleF square))
				{
					this.PaintColourSquare(context, square, item.SwatchColour.Value);
				}
				else if (item?.SwatchColour != null && this.TryPlace("pico", out RectangleF profile))
				{
					// A colour where the drop-down draws a profile's square (06's .cmb .pico.sm, its colour a profile's own): the profile
					// square's look in that colour
					context.FillRoundedDevice(context.Device(profile), context.Px(SwatchRadius), item.SwatchColour.Value);
					context.Box(profile, SwatchRadius, null, Token.SwatchBorder);
				}

				bool hasArrow = this.TryPlace("ca", out RectangleF placedArrow);
				if (!this.CutValue && this.LayoutLines.Count(l => l.Runs.Any(r => r.Text != null)) > 1)
				{
					// A fixed text the layout made two lines tall (02's Position in nb-NO) takes its lines in the room before the arrow, less the
					// drawn gap
					LayoutText.DrawWrapped(context, this.LayoutLines, context.Palette[text], item?.Text ?? string.Empty, hasArrow ? placedArrow.Left - this.ArrowGap : b.Right - Inset);
				}
				else
				{
					// A run-time value is cut in the room before the arrow, less the drawn gap; a fixed text is never cut here
					LayoutText.Draw(context, this.LayoutLines, text, null, item?.Text ?? string.Empty, this.CutValue && hasArrow ? placedArrow.Left - this.ArrowGap : 0f);
				}

				if (hasArrow)
				{
					RectangleF arrowBox = this.SmallArrow
						? new RectangleF(placedArrow.Left + ((placedArrow.Width - SmallArrowWidth) / 2f), placedArrow.Top + ((placedArrow.Height - SmallArrowHeight) / 2f), SmallArrowWidth, SmallArrowHeight)
						: DropDownElement.ArrowBox(placedArrow, this.ArrowFillsPlace);
					context.Icon(IconName.DropArrow, arrowBox, arrowInk);
				}

				return;
			}

			if (item?.Swatch != null)
			{
				context.Box(new RectangleF(left, b.Top + ((b.Height - SwatchSize) / 2f), SwatchSize, SwatchSize), SwatchRadius, item.Swatch.Value, Token.SwatchBorder);
				left += SwatchSize + SwatchGap;
			}
			else if (item?.SwatchColour != null)
			{
				this.PaintColourSquare(context, new RectangleF(left, b.Top + ((b.Height - ColourSquare) / 2f), ColourSquare, ColourSquare), item.SwatchColour.Value);
				left += ColourSquare + ColourGap;
			}

			float arrowLeft = b.Right - ArrowPaddingRight - ArrowInset - IconRegistry.CrossWidth;
			context.Text(item?.Text, FontRole.Body, text, new RectangleF(left, b.Top, Math.Max(0f, arrowLeft - left), b.Height));
			float arrowTop = b.Top + ((b.Height - IconRegistry.CrossWidth) / 2f) + ArrowDrop;
			RectangleF arrow = new RectangleF(arrowLeft, arrowTop, IconRegistry.CrossWidth, IconRegistry.DropArrowHeight);
			context.Icon(IconName.DropArrow, arrow, arrowInk);
		}
	}
}
