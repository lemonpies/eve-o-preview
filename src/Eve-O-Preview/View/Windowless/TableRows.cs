using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>One row a page puts in a table (TableRows): its key, and its cells' texts in column order; or a section band with its title.</summary>
	public sealed class TableRow
	{
		/// <summary>A data row: its key (unique in its table) and its cells' texts, one per column (null for a cell that holds no text: a tick box).</summary>
		public TableRow(string key, params string[] cells)
		{
			this.Key = key ?? throw new ArgumentNullException(nameof(key));
			this.Cells = cells ?? Array.Empty<string>();
		}

		private TableRow(string key, string title, bool band)
			: this(key, title)
		{
			this.IsBand = band;
		}

		/// <summary>A section band (06's .grp row: "Previews (3)"), across every column.</summary>
		public static TableRow Band(string key, string title) => new TableRow(key, title, true);

		public string Key { get; }

		public bool IsBand { get; }

		/// <summary>
		/// The row is drawn as the table's .forgotten row (A6: the Accounts window's account the player pressed Forget on, pending until OK), in
		/// place of the plain or alternate row its place would give
		/// </summary>
		public bool Forgotten { get; set; }

		/// <summary>
		/// The row is drawn as the table's offline row (E7: 04's Members table, .off and .alt.off, its cells as drawn with the Offline badge and
		/// its dot), the alternate one where its place would give the alternate row and the table draws one, in place of the plain or alternate
		/// row
		/// </summary>
		public bool Offline { get; set; }

		/// <summary>
		/// The part of the first cell's text that is run-time names (an account's character names): the cell never takes a second line, the
		/// engine cuts this part with "…" where the cell's room ends, and the words after it stay whole (a)
		/// </summary>
		public string Names { get; set; }

		/// <summary>
		/// The text of the row's name label: its one text node of the class tx inside a cell (03's Character cell, 04's Members name cell),
		/// user data given with the row, so the row's first layout shows it (no pass with the record's sample name first: 1256 C3); null, or
		/// a row whose template has no one such node: the record's own
		/// </summary>
		public string NameText { get; set; }

		public IReadOnlyList<string> Cells { get; }

		/// <summary>
		/// The cells whose text carries the record's run markers (04's Members # cell: "{1}⋮⋮{/1}1", the grip in its run, then the place),
		/// by index: the page escapes any user value in them (TextRuns.Escape). Every other cell's text is user data, its braces shown as typed
		/// </summary>
		public IReadOnlyCollection<int> RunCells { get; set; }

		/// <summary>
		/// The row's statuses as the page names them, each the text row a recorded row draws as a status (04's import "already exists",
		/// 57fc2642d8; 04's Members, an App member in other groups: the App pill and the "also in" tag). The row is painted from the recorded
		/// row that draws them together with its kind (76, O7); a plain or alternate row whose kind no such row draws, from the first that
		/// draws them; none (null or empty), or statuses no recorded row draws together: by its kind
		/// </summary>
		public IReadOnlyList<string> Statuses { get; set; }

		/// <summary>The row's statuses, none for null.</summary>
		internal IReadOnlyList<string> AllStatuses => this.Statuses ?? Array.Empty<string>();
	}

	/// <summary>
	/// A recorded table's rows at run time (06's import preview .tbox and .tbox.plist-tbl): the page sets them by key; each is built from a row
	/// the table's records draw (its template) and laid out by the layout pass as a row of the table, so its cells take the columns of the view
	/// shown (the header the view draws: 2, 3, 4 or 5 columns, one view per tab), cut a text that doesn't fit with "…" (user data), and the
	/// table's frame scrolls them. The template of a row is the kind the records draw: a band (.grp), a plain row, the alternate row (.alt)
	/// every second data row after a band or the table's top where the table draws one, and the selected row (.sel) where the table draws one,
	/// the only tables whose rows a click selects. A table with no rows draws its header only, as the records draw an empty one. A row keeps its
	/// elements while its template stays (the keyboard focus and a tick stay); a row that changes template is built again with its controls'
	/// state (ticks, texts and carets, keys, choices) and focus carried over
	/// </summary>
	public sealed partial class TableRows
	{
		// A runtime row's place in its parent's reading order: after every recorded element (Element.DocumentIndex)
		private const int RowsReadAfter = 1000000;

		private readonly ViewStates _states;
		private readonly string _frame;
		private readonly string _place;
		private readonly List<TableRow> _rows = new List<TableRow>();
		private readonly Dictionary<string, Made> _made = new Dictionary<string, Made>(StringComparer.Ordinal);
		private string _selected;
		private bool _reveal;

		// One row's elements: its template, the row element, and each element made for it with the node it is laid out by
		private sealed class Made
		{
			public string Template;
			public TableRowElement Row;
			public List<(Element Element, string Node)> Parts = new List<(Element Element, string Node)>();

			// Each cell's nodes, in column order (Cell)
			public List<HashSet<string>> Cells = new List<HashSet<string>>();

			// The row's name labels (a text node of the class tx) with the room their box keeps at its right end (WidenNames), set at each Compose
			public List<(LabelElement Label, float Inset)> Names = new List<(LabelElement Label, float Inset)>();

			// The row's nodes in the view laid out, set at each Compose (FitTag)
			public ElementData Copy;
		}

		internal TableRows(ViewStates states, string frame, string place)
		{
			this._states = states;
			this._frame = frame;
			this._place = place;
			states.Canvas.LayoutDone += this.CanvasLaidOut;
		}

		/// <summary>Takes the table's handler off its canvas, before the window builds its page again on the same canvas (a language change).</summary>
		internal void Detach()
		{
			this._states.Canvas.LayoutDone -= this.CanvasLaidOut;
		}

		/// <summary>The rows' keys, in order.</summary>
		public IReadOnlyList<string> Keys => this._rows.Select(r => r.Key).ToList();

		/// <summary>
		/// Whether the table's rows can be reordered by drag inside it, turned on by the page (.1 (1); 04's Members table, B45, L35): a data row
		/// is dragged as a list's row is, its place left as 00's dashed ghost (tr.ghost td), the row lifted at the pointer (.dnd-float-tr) and the
		/// 2 px drop line with its marker on the border where it would land (.dnd-line); a row dropped in the table moves there (RowMoved),
		/// anywhere else it goes back. Off: the table is as before
		/// </summary>
		public bool ReorderByDrag { get; set; }

		/// <summary>
		/// Whether a selectable table takes the keyboard, turned on by the page (04's Members, B72): it is one Tab stop, its selected row (its first
		/// row while none is), and Up, Down, Home and End select another row, which takes the focus with the selection. Off: as before
		/// </summary>
		public bool KeyboardSelect { get; set; }

		/// <summary>
		/// The list whose rows the table takes by drag, named by the page (.1 (2); 04's Add to group into Members, B57, L45), or null: none. A
		/// row of it over the table shows the table's frame as a drop target (00's .tbox.drop-active) and dropped there is given to the page with
		/// the place it was dropped at (RowTaken); the table changes only as the page sets its rows
		/// </summary>
		public ListBoxElement TakesFrom { get; set; }

		/// <summary>A row was dragged to another place in the table (its old and new index); the rows are in their new order.</summary>
		public event EventHandler<(int From, int To)> RowMoved;

		/// <summary>A row of the list the table takes from (TakesFrom) was dropped on the table, at a row's index (the rows' count: below the last).</summary>
		public event EventHandler<(ListRowElement Row, int Index)> RowTaken;

		/// <summary>Raised when the selected row changes (a click, or SelectedKey set to another key).</summary>
		public event EventHandler SelectionChanged;

		/// <summary>Whether a row can be selected: one of the table's records draws a selected row (06's profile list).</summary>
		public bool Selectable => this.Templates().Any(t => t.Kind == RowKind.Selected);

		/// <summary>The selected row's key, or null; a key the table doesn't hold selects nothing. It is drawn as the records draw a selected row and scrolled into view.</summary>
		public string SelectedKey
		{
			get => this._selected;
			set
			{
				string key = value != null && this._rows.Any(r => r.Key == value && !r.IsBand) ? value : null;
				if (key == this._selected)
				{
					return;
				}

				if (key != null && !this.Selectable)
				{
					throw new InvalidOperationException(this._frame + ": the table's records draw no selected row");
				}

				bool hadFocus = this._states.Canvas.FocusedElement is TableRowElement focused && ReferenceEquals(focused.Table, this);
				this._selected = key;
				this._reveal = key != null;
				this._states.LayOut();
				// A row of the table that had the focus hands it on to the row selected now (KeyboardSelect: the selected row is the Tab stop)
				TableRowElement selected = key == null ? null : this.RowOf(key);
				if (hadFocus && selected != null)
				{
					this._states.Canvas.FocusElement(selected);
				}

				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>Sets the rows, in this order; the selected row stays selected where its key is still there.</summary>
		public void SetRows(IEnumerable<TableRow> rows)
		{
			List<TableRow> next = rows.ToList();
			string twice = next.GroupBy(r => r.Key, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
			if (twice != null)
			{
				throw new ArgumentException(this._frame + ": the key " + twice + " is given to two rows", nameof(rows));
			}

			bool selectionGone = this._selected != null && !next.Any(r => r.Key == this._selected && !r.IsBand);
			foreach (string gone in this._made.Keys.Where(k => !next.Any(r => r.Key == k)).ToList())
			{
				this.Unmake(gone);
			}

			this._rows.Clear();
			this._rows.AddRange(next);
			if (selectionGone)
			{
				this._selected = null;
			}

			this._states.LayOut();
			if (selectionGone)
			{
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>A row's element, or null where the table has no row of that key or no view drawing the table was shown since it was set (in a view that doesn't draw the table it is hidden with the table's frame).</summary>
		public TableRowElement RowOf(string key)
		{
			return this._made.TryGetValue(key, out Made made) ? made.Row : null;
		}

		/// <summary>
		/// A row's cell: the element made for the column's cell (a text cell's label, a cell box), or the first element in it of a kind (06's
		/// tick box in a profile row's first cell: Cell&lt;CheckBoxElement&gt;(key, 0)); null where there is none
		/// </summary>
		public T Cell<T>(string key, int column) where T : Element
		{
			if (!this._made.TryGetValue(key, out Made made) || column < 0 || column >= made.Cells.Count)
			{
				return null;
			}

			return made.Parts.Where(p => made.Cells[column].Contains(p.Node)).Select(p => p.Element).OfType<T>().FirstOrDefault();
		}

		// ------------------------------------------------------------------ laying the rows out in the view shown

		/// <summary>
		/// The rows into the shown view's copy (laid): a copy of each row's template, under the table's body, placed one below the other and
		/// across the shown view's columns; the rows' elements made where they are new and linked to their copies (links)
		/// </summary>
		internal void Compose(ViewData shown, ViewData laid, Dictionary<Element, LayoutLink> links)
		{
			ElementData frame = this._states.At(shown, this._place);
			if (frame == null)
			{
				return;
			}

			ElementData drawnGrid = frame.Descendants().First(d => d.Layout == "table");
			ElementData grid = laid.Find(drawnGrid.Name);
			ElementData body = grid.Children.FirstOrDefault(c => ViewStates.Stem(c) == "tbody");
			if (body == null)
			{
				// A view that draws the header only (the Accounts window with no account: the table stands empty under its own line)
				// Its rows, if the page set any, stay hidden while it is shown (a view that draws a header and its own empty line)
				foreach (Made hidden in this._made.Values)
				{
					hidden.Row.Visible = false;
				}

				return;
			}

			List<ElementData> columns = TableRows.HeaderColumns(grid);
			string signature = TableRows.Signature(columns);
			List<Template> templates = this.Templates().Where(t => t.Signature == signature).ToList();
			Element parent = this.ParentElement(shown, drawnGrid);
			float top = body.Box.Y;
			float y = top;
			float gridBelow = grid.Box.Bottom - body.Box.Bottom;
			List<ElementData> rows = new List<ElementData>();
			int inSection = 0;
			for (int i = 0; i < this._rows.Count; i++)
			{
				TableRow row = this._rows[i];
				Template template = this.TemplateOf(row, inSection, templates, shown);
				inSection = row.IsBand ? 0 : inSection + 1;
				string name = this._frame + "~" + row.Key;
				ElementData copy = TableRows.CopyOf(template.Row, name, columns, y);
				this.ApplyOwnParts(copy, name, template);
				y += template.Row.Box.Height;
				rows.Add(copy);
				Made made = this.Make(row, template, copy, parent);
				made.Row.Visible = true;
				// In the reading order after the header's cells, in the rows' order
				made.Row.DocumentIndex = RowsReadAfter + i;
				made.Row.Index = i;
				links[made.Row] = new LayoutLink { Node = copy.Name };
				Dictionary<string, ElementData> byName = copy.Descendants().ToDictionary(d => d.Name, StringComparer.Ordinal);
				// a copy's nodes hold no parent: the box a name stands in is found from the copy's children
				Dictionary<ElementData, ElementData> boxOf = copy.Descendants().SelectMany(d => d.Children.Select(c => (Child: c, Box: d))).ToDictionary(p => p.Child, p => p.Box);
				made.Names.Clear();
				made.Copy = copy;
				foreach ((Element element, string node) in made.Parts)
				{
					links[element] = PageFromData.Link(byName[node]);
					ElementData data = byName[node];
					if (element is LabelElement label && data.Text != null && PageFromData.HasClass(data, "tx") && boxOf.TryGetValue(data, out ElementData box))
					{
						made.Names.Add((label, box.PadAt(1) + box.BorderAt(1)));
					}
				}

				this.GiveTexts(row, copy, made);
			}

			body.Children = rows;
			body.BoxValues[3] = y - top;
			this.MarkBars();
			this.MarkDrops();
			float recordedGrid = grid.Box.Height;
			grid.BoxValues[3] = (y - grid.Box.Y) + gridBelow;
			TableRows.GrowFrame(laid, frame, grid, recordedGrid);
		}

		// A data row is dragged where the table reorders by drag; the frame takes the drops the table accepts
		private void MarkDrops()
		{
			foreach (Made made in this._made.Values)
			{
				made.Row.Draggable = this.ReorderByDrag && this._rows.Any(r => r.Key == made.Row.Key && !r.IsBand);
			}

			// The frame asks the table (it accepts nothing while the page turns neither on)
			if (this._states.ElementAt(this._place) is Element frame)
			{
				frame.DropTable = this;
			}
		}

		/// <summary>Whether an element is the frame of the table in the view shown.</summary>
		internal bool IsFrame(Element element)
		{
			return element != null && ReferenceEquals(element, this._states.ElementAt(this._place));
		}

		/// <summary>Whether a drag may be dropped on the table's frame at a point: a row of its own where it reorders, a row of the list it takes from.</summary>
		internal bool Accepts(Element dragged, PointF point)
		{
			return this.Reorders(dragged) || (this.TakesFrom != null && dragged is ListRowElement row && ReferenceEquals(row.Parent, this.TakesFrom));
		}

		/// <summary>A drag dropped on the table's frame: its own row moved there, or a row of the list it takes from taken there (RowTaken).</summary>
		internal void Drop(Element dragged, PointF point)
		{
			if (this.Reorders(dragged))
			{
				TableRowElement row = (TableRowElement)dragged;
				int from = this._rows.FindIndex(r => r.Key == row.Key);
				int to = this.DropIndex(point, false);
				if (from < 0 || to < 0 || from == to)
				{
					return;
				}

				TableRow moved = this._rows[from];
				this._rows.RemoveAt(from);
				this._rows.Insert(to, moved);
				this._states.LayOut();
				this.RowMoved?.Invoke(this, (from, to));
				return;
			}

			if (dragged is ListRowElement taken)
			{
				this.RowTaken?.Invoke(this, (taken, this.DropIndex(point, true)));
			}
		}

		// A row of this table, where it reorders by drag
		private bool Reorders(Element dragged)
		{
			return this.ReorderByDrag && dragged is TableRowElement row && ReferenceEquals(row.Table, this) && this._made.ContainsKey(row.Key);
		}

		// The index a row dropped at a point takes: the row under the point (above the first: the first; below the last: the last, or the end for
		// a row taken from elsewhere); -1 with no row shown
		private int DropIndex(PointF point, bool taken)
		{
			List<TableRowElement> shown = this._rows.Select(r => this.RowOf(r.Key)).ToList();
			if (shown.Count == 0 || shown.Any(r => r == null || !r.Visible))
			{
				return taken ? this._rows.Count : -1;
			}

			int under = ListBoxElement.RowUnder(point.Y, shown.Select(r => r.Bounds.Bottom).ToList());
			return under < shown.Count || taken ? under : shown.Count - 1;
		}

		/// <summary>
		/// The drop line's place while a row of the table would move inside it (logical px; empty: none): on the border below the row it lands on
		/// when it moves down, above it when it moves up, as a list's (Canvas.DropLineBounds)
		/// </summary>
		internal RectangleF DropLine(TableRowElement row, Element target, PointF point)
		{
			if (!this.Reorders(row) || !this.IsFrame(target))
			{
				return RectangleF.Empty;
			}

			int from = this._rows.FindIndex(r => r.Key == row.Key);
			int to = this.DropIndex(point, false);
			if (from < 0 || to < 0 || to == from)
			{
				return RectangleF.Empty;
			}

			RectangleF lands = this.RowOf(this._rows[to].Key).Bounds;
			float border = to > from ? lands.Bottom : lands.Top;
			return new RectangleF(lands.Left, border - (Canvas.DropLineHeight / 2f), lands.Width, Canvas.DropLineHeight);
		}

		// The scroll bar the table's frame draws (its .vsb) keeps its gutter while the table has rows (ScrollBarElement.BesideRows); a frame that
		// draws no bar has none to mark
		private void MarkBars()
		{
			if (this._states.ElementAt(this._place) is Element frame)
			{
				foreach (ScrollBarElement bar in TableRows.Below(frame).OfType<ScrollBarElement>())
				{
					bar.BesideRows = this._rows.Count > 0;
				}
			}
		}

		// A frame its view draws without a scroll bar and with no height of its own grows and shrinks with its rows (the Accounts window's
		// table of 1 to 10 accounts): its scroll body is as tall as the grid, and the boxes round the frame are stacked again to the rows'
		// end, the window with them. A view that draws the bar keeps its viewport; a frame with a height of its own keeps it
		private static void GrowFrame(ViewData laid, ElementData shownFrame, ElementData grid, float recordedGrid)
		{
			bool bar = shownFrame.Descendants().Any(d => d.DrawnBy == shownFrame.Name && (" " + d.Classes + " ").Contains(" vsb ", StringComparison.Ordinal));
			ElementData frame = laid.Find(shownFrame.Name);
			if (bar || frame.SpecH != null || frame.Layout != "column" || Math.Abs(grid.Box.Height - recordedGrid) < 0.01f)
			{
				return;
			}

			if (!ReferenceEquals(grid.Parent, frame))
			{
				grid.Parent.BoxValues[3] = grid.Box.Height;
			}

			HashSet<ElementData> dirty = new HashSet<ElementData>();
			for (ElementData walk = frame; walk != null; walk = walk.Parent)
			{
				dirty.Add(walk);
			}

			ViewStates.Lay(laid.Root, null, dirty);
		}

		// A row's template: a band's, the selected row's where it is selected, the offline row's (its alternate one every second data row of a
		// section where the table draws one) where it is offline, the alternate row's every second data row of a section, else the plain row's
		private Template TemplateOf(TableRow row, int inSection, List<Template> templates, ViewData shown)
		{
			RowKind kind = row.IsBand ? RowKind.Band
				: row.Forgotten ? RowKind.Forgotten
				: row.Key == this._selected ? RowKind.Selected
				: row.Offline ? (inSection % 2 == 1 && templates.Any(t => t.Kind == RowKind.OfflineAlternate) ? RowKind.OfflineAlternate : RowKind.Offline)
				: inSection % 2 == 1 && templates.Any(t => t.Kind == RowKind.Alternate) ? RowKind.Alternate
				: RowKind.Plain;
			// A row's statuses and its kind are painted together where a recorded row draws them together (an offline member in other groups
			// shows the "also in" tag as the stand-in draws it); of the rows that draw its statuses, those that draw no other status a row of
			// the table names come first. A plain or alternate row whose kind no such row draws takes the first that draws its statuses, as
			// before; any other kind with none, its kind's row
			IReadOnlyList<string> wanted = row.AllStatuses;
			if (wanted.Count > 0 && kind != RowKind.Band && kind != RowKind.Forgotten)
			{
				HashSet<string> named = new HashSet<string>(this._rows.SelectMany(r => r.AllStatuses), StringComparer.Ordinal);
				List<Template> drawing = this.StatusTemplates().Where(t => t.Signature == TableRows.Signature(this.ColumnsIn(shown)) && wanted.All(t.Draws.Contains)).ToList();
				List<Template> only = drawing.Where(t => t.Draws.Count(named.Contains) == wanted.Distinct(StringComparer.Ordinal).Count()).ToList();
				drawing = only.Count > 0 ? only : drawing;
				Template together = drawing.FirstOrDefault(t => t.Kind == kind);
				if (together != null)
				{
					return together;
				}

				if (drawing.Count > 0 && (kind == RowKind.Plain || kind == RowKind.Alternate))
				{
					return drawing[0];
				}
			}

			Template drawn = templates.FirstOrDefault(t => t.Kind == kind)
				?? throw new InvalidDataException(this._frame + ": no record draws a " + kind + " row of the table with the columns " + TableRows.Signature(this.ColumnsIn(shown)));
			return this.WithOwnBadge(drawn, wanted, shown);
		}

		private List<ElementData> ColumnsIn(ViewData view)
		{
			return TableRows.ColumnsOf(this._states.At(view, this._place));
		}

		private static List<ElementData> ColumnsOf(ElementData frame)
		{
			return TableRows.HeaderColumns(frame.Descendants().First(d => d.Layout == "table"));
		}

		// A table's header cells, or none where it draws no header (07's Collect diagnostics file list: a body only, its rows' cells where drawn)
		internal static List<ElementData> HeaderColumns(ElementData grid)
		{
			return grid.Children.FirstOrDefault(c => ViewStates.Stem(c) == "thead")?.Children.First().Children ?? new List<ElementData>();
		}

		/// <summary>
		/// The views that draw the table's rows, each with its frame: the states' views first, then the record's other window views whose frame stands at
		/// the same place (a stand-), which no state shows (.2,: a table takes row templates from the other views of the same record; no second page state),
		/// then the excerpts of a companion record that show this page ("page NN", a built record whose name begins "NN-") with a frame of the table's (its
		/// key without the record's number) holding a table of its columns (04's members record draws the Members table's App rows). A record that isn't
		/// built in (a test's) has none
		/// </summary>
		private IEnumerable<(ViewData View, ElementData Frame)> DrawingViews()
		{
			List<ViewData> shown = this._states.Views.ToList();
			foreach (ViewData view in shown)
			{
				yield return (view, this._states.At(view, this._place));
			}

			IReadOnlyList<string> built = LayoutData.Pages();
			foreach (string page in shown.Select(v => v.Page).Where(p => p != null && built.Contains(p)).Distinct(StringComparer.Ordinal).ToList())
			{
				foreach (ViewData other in LayoutData.Load(page).Views.Where(v => v.IsWindow && !shown.Any(s => s.Page == v.Page && s.Name == v.Name)))
				{
					if (ViewStates.Places(other).TryGetValue(this._place, out ElementData frame) && ViewStates.Stem(frame) == ViewStates.Stem(this._states.At(shown[0], this._place) ?? frame))
					{
						yield return (other, frame);
					}
				}
			}

			ElementData own = this._states.At(shown[0], this._place);
			List<string> numbers = shown.Select(v => v.Page).Where(p => p != null && p.Length > 3 && char.IsDigit(p[0]) && char.IsDigit(p[1]) && p[2] == '-')
				.Select(p => p.Substring(0, 2)).Distinct(StringComparer.Ordinal).ToList();
			foreach (string page in built.Where(p => numbers.Any(n => p.StartsWith(n + "-", StringComparison.Ordinal)) && !shown.Any(v => v.Page == p)))
			{
				foreach (ViewData excerpt in LayoutData.Load(page).Views.Where(v => v.Kind == "excerpt" && numbers.Any(n => v.Shows == "page " + n)))
				{
					// the same table: a frame of its key holding a table of its columns (another window's table of that key, 04's import, takes none)
					ElementData frame = own == null ? null
						: excerpt.Elements.FirstOrDefault(e => ViewStates.Stem(e) == ViewStates.Stem(own) && e.Descendants().Any(d => d.Layout == "table")
							&& TableRows.Signature(TableRows.ColumnsOf(e)) == TableRows.Signature(TableRows.ColumnsOf(own)));
					if (frame != null)
					{
						yield return (excerpt, frame);
					}
				}
			}
		}

		// The cells' texts the page gave, as user data of the copy's text nodes; a band's title goes to its last cell, the one across the columns
		// left (its leading cells, a tick, hold no text)
		private void GiveTexts(TableRow row, ElementData copy, Made made)
		{
			int titleCell = row.IsBand ? copy.Children.Count - 1 : -1;
			for (int c = 0; c < copy.Children.Count; c++)
			{
				string text = row.IsBand ? (c == titleCell && row.Cells.Count > 0 ? row.Cells[0] : null) : c < row.Cells.Count ? row.Cells[c] : null;
				ElementData texted = copy.Children[c].Text != null ? copy.Children[c] : null;
				if (texted == null && text != null)
				{
					throw new ArgumentException(this._frame + ": the row " + row.Key + "'s cell " + c.ToString(CultureInfo.InvariantCulture) + " holds no text");
				}

				if (texted != null && row.RunCells != null && row.RunCells.Contains(c))
				{
					// its runs as the record draws them (TableRow.RunCells): the markers are read, never shown
					this._states.Canvas.SetNodeRunText(texted.Name, text ?? string.Empty);
				}
				else if (texted != null)
				{
					string names = c == 0 ? row.Names : null;
					this._states.Canvas.SetNodeText(texted.Name, text ?? string.Empty, names);
					if (names != null && made.Parts.FirstOrDefault(p => p.Node == texted.Name).Element is BoxElement cell)
					{
						cell.TextCutInset = texted.PadAt(1) + texted.BorderAt(1);
						cell.TextNamePart = names;
					}
				}
			}

			// The name label's text, where the row gives one and its cells hold one name label (TableRow.NameText)
			List<ElementData> nameLabels = row.NameText == null ? null
				: copy.Children.SelectMany(c => c.Descendants()).Where(d => d.Text != null && PageFromData.HasClass(d, "tx")).Take(2).ToList();
			if (nameLabels?.Count == 1)
			{
				this._states.Canvas.SetNodeText(nameLabels[0].Name, row.NameText);
			}
		}

		// The row's elements: kept while its template stays, else made again (its controls' state and the focus carried over: CarryOver)
		private Made Make(TableRow row, Template template, ElementData copy, Element parent)
		{
			string id = template.Id;
			if (this._made.TryGetValue(row.Key, out Made made) && made.Template == id)
			{
				return made;
			}

			Made next = new Made { Template = id, Row = new TableRowElement(copy.Name, this, row.Key) { Alternate = template.Kind == RowKind.Alternate || template.Kind == RowKind.OfflineAlternate } };
			next.Cells.AddRange(copy.Children.Select(c => new HashSet<string>(c.Descendants().Select(d => d.Name), StringComparer.Ordinal)));
			parent.Add(next.Row);
			PageFromData.Built built = this._states.Built;
			HashSet<Element> before = new HashSet<Element>(built.Links.Keys);
			foreach (ElementData cell in copy.Children)
			{
				PageFromData.Add(next.Row, cell, built, this._states.Texts, this._states.Canvas.Language);
			}

			// The parts in the copy's document order (a node's own elements in the row's tree order), never in the links' order: a dictionary
			// that lost entries hands them out in another order, and a cell's first label was a badge's, not its name's (1256 B2)
			List<ElementData> nodes = copy.Descendants().ToList();
			Dictionary<string, int> document = nodes.Select((d, i) => (d.Name, i)).ToDictionary(p => p.Name, p => p.i, StringComparer.Ordinal);
			Dictionary<Element, int> tree = TableRows.Below(next.Row).Select((e, i) => (e, i)).ToDictionary(p => p.e, p => p.i);
			foreach (KeyValuePair<Element, LayoutLink> link in built.Links.Where(l => !before.Contains(l.Key))
				.OrderBy(l => l.Value.Node != null && document.TryGetValue(l.Value.Node, out int at) ? at : int.MaxValue)
				.ThenBy(l => tree.TryGetValue(l.Key, out int at) ? at : int.MaxValue)
				.ToList())
			{
				next.Parts.Add((link.Key, link.Value.Node));
				built.Links.Remove(link.Key);
				if (link.Key is LabelElement label && link.Value.Node != null && document.TryGetValue(link.Value.Node, out int node) && nodes[node].Text != null)
				{
					label.UserData = true;
				}
			}

			// Kept before the old row goes: what its going raises (a text box's LostFocus) may set the rows again, which then finds this one
			this._made[row.Key] = next;
			if (TableRows.CollapsedTable(next.Row) is BoxElement table)
			{
				// The cells alone: a badge's or a gear's border is its own, round as its record draws it
				PageFromData.CollapseRuntimeCells(table, Array.Empty<Element>(), next.Parts.Where(p => copy.Children.Any(c => c.Name == p.Node)).Select(p => p.Element));
			}

			if (made != null)
			{
				this.TakeDown(made, next);
			}

			return next;
		}

		private void Unmake(string key)
		{
			Made made = this._made[key];
			this._made.Remove(key);
			this.TakeDown(made, null);
		}

		// A row's elements go (its texts and keys with them); what the user set in its controls and the focus go to the row made in its place, if any
		private void TakeDown(Made made, Made replacement)
		{
			if (replacement != null)
			{
				this.CarryOver(made.Row, replacement.Row);
			}

			if (TableRows.CollapsedTable(made.Row) is BoxElement table)
			{
				PageFromData.CollapseRuntimeCells(table, made.Parts.Select(p => p.Element).ToList(), Array.Empty<Element>());
			}

			foreach ((Element element, string node) in made.Parts)
			{
				this._states.Canvas.SetNodeText(node, null);
				string builtKey = this._states.Built.Elements.FirstOrDefault(e => ReferenceEquals(e.Value, element)).Key;
				if (builtKey != null)
				{
					this._states.Built.Elements.Remove(builtKey);
				}
			}

			made.Row.Parent?.Remove(made.Row);
		}

		// A row made again for another look (TemplateOf) takes the old row's controls' state, control by control of each kind in order: a tick,
		// a text box's text and caret, a key, a drop-down's items and choice; and the focus where one of them had it
		private void CarryOver(Element from, Element to)
		{
			List<Element> now = TableRows.Below(to).ToList();
			Element focused = this._states.Canvas.FocusedElement;
			Element focusTo = null;
			foreach (IGrouping<Type, Element> kind in TableRows.Below(from).GroupBy(e => e.GetType()))
			{
				List<Element> made = now.Where(e => e.GetType() == kind.Key).ToList();
				foreach ((Element was, Element next) in kind.Zip(made, (was, next) => (was, next)))
				{
					TableRows.Carry(was, next);
					if (ReferenceEquals(focused, was))
					{
						focusTo = next;
					}
				}
			}

			if (focusTo != null)
			{
				this._states.Canvas.FocusElement(focusTo);
			}
		}

		// One control's state to its like (the same type: CarryOver pairs them)
		private static void Carry(Element was, Element next)
		{
			switch (was)
			{
				case CheckBoxElement tick:
					((CheckBoxElement)next).Checked = tick.Checked;
					break;
				case TextFieldElement field:
					TextFieldElement box = (TextFieldElement)next;
					box.Box.Text = field.Box.Text;
					box.Box.Select(field.Box.SelectionStart, field.Box.SelectionLength);
					break;
				case KeyBoxElement keys:
					((KeyBoxElement)next).Hotkey = keys.Hotkey;
					break;
				case DropDownElement list:
					DropDownElement choice = (DropDownElement)next;
					choice.SetItems(list.Items);
					choice.SelectedIndex = list.SelectedIndex;
					break;
			}
		}

		// The collapsed table a row stands in (its borders painted over its cells), or null
		private static BoxElement CollapsedTable(Element row)
		{
			for (Element walk = row.Parent; walk != null; walk = walk.Parent)
			{
				if (walk is BoxElement box && box.CollapsedBorders != null)
				{
					return box;
				}
			}

			return null;
		}

		// The element the rows go under: the table's own (a collapsed table is one), else the nearest above it
		private Element ParentElement(ViewData shown, ElementData grid)
		{
			Dictionary<string, ElementData> places = ViewStates.Places(shown);
			for (ElementData walk = grid; walk != null; walk = walk.Parent)
			{
				string place = places.First(p => p.Value == walk).Key;
				Element made = this._states.ElementAt(place);
				if (made != null)
				{
					return made;
				}
			}

			return this._states.Canvas.Root;
		}

		internal void RowClicked(string key)
		{
			if (this.Selectable)
			{
				this.SelectedKey = key;
				return;
			}

			// A row of a table whose rows have a tick cell: the click toggles its tick
			this.RowOf(key)?.Tick?.Activate();
		}

		/// <summary>Whether a row is the table's Tab stop (KeyboardSelect): the selected row, else the first row.</summary>
		internal bool IsKeyboardRow(string key)
		{
			return this.KeyboardSelect && this.Selectable && key == (this._selected ?? this._rows.FirstOrDefault(r => !r.IsBand)?.Key);
		}

		/// <summary>
		/// Up, Down, Home or End on the table's focused row (KeyboardSelect): the live row that way is selected, and takes the focus (SelectedKey);
		/// true when the key is one of the four, as a list takes them
		/// </summary>
		internal bool ArrowFrom(System.Windows.Forms.Keys key)
		{
			List<TableRow> rows = this._rows.Where(r => !r.IsBand).ToList();
			bool arrow = key == System.Windows.Forms.Keys.Up || key == System.Windows.Forms.Keys.Down || key == System.Windows.Forms.Keys.Home || key == System.Windows.Forms.Keys.End;
			if (!this.KeyboardSelect || rows.Count == 0 || !arrow)
			{
				return false;
			}

			int next = ListBoxElement.ArrowTarget(rows.Select(r => this.RowOf(r.Key)?.IsLive ?? false).ToList(), rows.FindIndex(r => r.Key == this._selected), key);
			if (next >= 0)
			{
				this.SelectedKey = rows[next].Key;
			}

			return true;
		}

		// The selected row scrolled into view once the pass placed it
		private void CanvasLaidOut(object sender, EventArgs e)
		{
			this.WidenNames();
			if (!this._reveal || this._selected == null || !this._made.TryGetValue(this._selected, out Made made))
			{
				return;
			}

			this._reveal = false;
			for (Element walk = made.Row.Parent; walk != null; walk = walk.Parent)
			{
				if (walk is ScrollBoxElement scroll)
				{
					scroll.ShowDescendant(made.Row);
					return;
				}
			}
		}

		private static IEnumerable<Element> Below(Element element)
		{
			foreach (Element child in element.Children)
			{
				yield return child;
				foreach (Element under in TableRows.Below(child))
				{
					yield return under;
				}
			}
		}

		// ------------------------------------------------------------------ templates

		private enum RowKind
		{
			Plain,
			Alternate,
			Selected,
			Band,
			Forgotten,
			Offline,
			OfflineAlternate,
		}

		// A row the table's records draw: its kind, the columns of its table's header, and the view it is drawn in
		private sealed class Template
		{
			public RowKind Kind;
			public string Signature;
			public ViewData View;
			public ElementData Row;

			// The text rows its cells draw (the statuses a row is painted by: TableRow.Statuses)
			public HashSet<string> Draws;

			// Another row's status badge this row's own replaces, and another row whose tag this one gets (WithOwnBadge), or null
			public ElementData Badge;
			public ElementData TagRow;

			public string Id => this.Kind + "|" + this.Signature + "|" + this.View.Page + "/" + this.View.Name + "|" + this.Row.Name + (this.Badge == null ? string.Empty : "|" + this.Badge.Text.Key)
				+ (this.TagRow == null ? string.Empty : "|tag:" + this.TagRow.Name);
		}

		private List<Template> _templates;

		private List<Template> _statusTemplates;

		// Every row the table's records draw, each with the text rows it draws, in the records' order (TableRow.Statuses)
		private List<Template> StatusTemplates()
		{
			if (this._statusTemplates != null)
			{
				return this._statusTemplates;
			}

			this._statusTemplates = new List<Template>();
			foreach ((ViewData view, ElementData frame) in this.DrawingViews())
			{
				ElementData grid = frame?.Descendants().FirstOrDefault(d => d.Layout == "table");
				ElementData body = grid?.Children.FirstOrDefault(c => ViewStates.Stem(c) == "tbody");
				if (body == null)
				{
					continue;
				}

				string signature = TableRows.Signature(TableRows.ColumnsOf(frame));
				foreach (ElementData row in body.Children.Where(r => r.Layout == "trow"))
				{
					this._statusTemplates.Add(new Template
					{
						Kind = TableRows.KindOf(row), Signature = signature, View = view, Row = row,
						Draws = new HashSet<string>(row.Descendants().Where(d => d.Text?.Key != null).Select(d => d.Text.Key), StringComparer.Ordinal),
					});
				}
			}

			return this._statusTemplates;
		}

		// Every row the table's records draw (StatusTemplates), the first of each kind and columns in each view kept
		private List<Template> Templates()
		{
			return this._templates ??= this.StatusTemplates().GroupBy(t => (t.Kind, t.Signature, t.View)).Select(same => same.First()).ToList();
		}

		private static RowKind KindOf(ElementData row)
		{
			string classes = " " + (row.Classes ?? string.Empty) + " ";
			return classes.Contains(" grp ", StringComparison.Ordinal) ? RowKind.Band
				: classes.Contains(" sel ", StringComparison.Ordinal) || (row.State != null && row.State.Contains(nameof(ElementStates.Selected), StringComparison.Ordinal)) ? RowKind.Selected
				: classes.Contains(" forgotten ", StringComparison.Ordinal) ? RowKind.Forgotten
				: classes.Contains(" off ", StringComparison.Ordinal) ? (classes.Contains(" alt ", StringComparison.Ordinal) ? RowKind.OfflineAlternate : RowKind.Offline)
				: classes.Contains(" alt ", StringComparison.Ordinal) ? RowKind.Alternate
				: RowKind.Plain;
		}

		// A header's columns by their keys without the record's number ("th:709a23220f|th:8dce170de2"; 06's profile list's first column "c")
		private static string Signature(List<ElementData> columns) => string.Join("|", columns.Select(ViewStates.Stem));

		/// <summary>
		/// A copy of a template row for one runtime row: every node renamed under the row's name (its parts' links and its texts' runs too), placed at y, and each cell
		/// across its column of the shown header (a band's one cell across them all; a band of fewer cells than columns, its leading cells on their
		/// columns and its last cell across the columns left: a folder band's tick and title). Under no header (HeaderColumns: none) every cell
		/// stays across and the row as wide as the template draws them
		/// </summary>
		internal static ElementData CopyOf(ElementData template, string name, List<ElementData> columns, float y)
		{
			ElementData copy = ViewStates.Copy(template);
			bool headed = columns.Count > 0;
			bool spanningBand = TableRows.KindOf(template) == RowKind.Band && copy.Children.Count > 1 && copy.Children.Count < columns.Count;
			if (headed && copy.Children.Count != columns.Count && copy.Children.Count != 1 && !spanningBand)
			{
				throw new InvalidDataException(template.Name + ": a row of " + copy.Children.Count.ToString(CultureInfo.InvariantCulture) + " cells under a header of " + columns.Count.ToString(CultureInfo.InvariantCulture));
			}

			float dy = y - template.Box.Y;
			TableRows.NameUnder(copy, name, name);
			foreach (ElementData node in copy.Descendants())
			{
				TableRows.Move(node, 0f, dy);
			}

			if (!headed)
			{
				return copy;
			}

			for (int c = 0; c < copy.Children.Count; c++)
			{
				ElementData cell = copy.Children[c];
				bool spansTheRest = copy.Children.Count == 1 || (spanningBand && c == copy.Children.Count - 1);
				ElementData first = copy.Children.Count == 1 ? columns[0] : columns[c];
				ElementData last = spansTheRest ? columns[columns.Count - 1] : columns[c];
				float dx = first.Box.X - cell.Box.X;
				foreach (ElementData node in cell.Descendants())
				{
					TableRows.Move(node, dx, 0f);
				}

				cell.BoxValues[2] = last.Box.Right - first.Box.X;
			}

			float left = columns[0].Box.X;
			copy.BoxValues[0] = left;
			copy.BoxValues[2] = columns[columns.Count - 1].Box.Right - left;
			return copy;
		}

		// A node and its recorded text lines moved
		internal static void Move(ElementData node, float dx, float dy)
		{
			node.BoxValues[0] += dx;
			node.BoxValues[1] += dy;
			foreach (float[] line in node.Text?.Lines ?? new List<float[]>())
			{
				line[0] += dx;
				line[1] += dy;
				line[2] += dx;
				line[3] += dy;
			}
		}
	}
}
