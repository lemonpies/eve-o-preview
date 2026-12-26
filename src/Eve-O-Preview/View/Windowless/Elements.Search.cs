using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using InteropConstants = EveOPreview.Services.InteropConstants;

namespace EveOPreview.View.Windowless
{
	/// <summary>One result of the top bar's search: the page's label and the setting's name ("Page › setting").</summary>
	public sealed class SearchResult
	{
		public SearchResult(string page, string setting)
		{
			this.Page = page ?? string.Empty;
			this.Setting = setting ?? string.Empty;
		}

		public string Page { get; }

		public string Setting { get; }

		/// <summary>The page part as drawn, with its separator (.srch-pg and .srch-sep: "Page › ").</summary>
		public string Prefix => this.Page.Length == 0 ? string.Empty : this.Page + " › ";

		public string Text => this.Prefix + this.Setting;
	}

	/// <summary>
	/// The top bar's search box (shell-top-bar-search.html section 1, CSS 244-262, drawn at 409, light 539-542): a click on the magnifier
	/// (.tb-btn) puts the 356 x 22 box in its place, its right edge where the magnifier's was, with the prompt and the caret after it. The box is
	/// 03's .searchbox: the text box's colours, its 12 px magnifier icon 7 px inside the border, the prompt 6 px after the icon; both show only
	/// while the box is empty, a word typed stands where the icon was. Typing opens the results (section 2, SearchResultsPopup) once there is a
	/// word, the first one selected as drawn (state 2); Enter opens the selected result, as a click on it does; Esc closes the results and the
	/// box. The focus leaving the box, a press elsewhere on the canvas included, closes the results and clears the box back to its resting look,
	/// the magnifier. What the search finds is the page's: QueryChanged asks it, Results answers
	/// </summary>
	public class SearchBoxElement : TextFieldElement
	{
		public const float BoxWidth = 356f;
		public const float IconLeft = 8f;
		public const float IconSize = 12f;
		public const float IconGap = 6f;

		private IReadOnlyList<SearchResult> _results = Array.Empty<SearchResult>();
		private ButtonElement _magnifier;
		private bool _typed;

		public SearchBoxElement(string name, string placeholder, string noResultsText)
			: base(name, string.Empty, placeholder)
		{
			this.NoResultsText = noResultsText ?? string.Empty;
			this.Visible = false;
			this.ValueChanged += (sender, e) =>
			{
				// The text's place moves with the first letter and when the box is cleared: its hidden box follows
				bool typed = this.Value.Length > 0;
				if (typed != this._typed)
				{
					this._typed = typed;
					this.Canvas?.LayoutHiddenControls();
				}

				this.QueryChanged?.Invoke(this, EventArgs.Empty);
			};
			this.Box.KeyDown += this.BoxKeyDown;
		}

		/// <summary>The word typed changed: the page answers with Results (none while the box is empty).</summary>
		public event EventHandler QueryChanged;

		/// <summary>A result was opened (Enter on the selected one, or a click on one).</summary>
		public event EventHandler<SearchResult> ResultChosen;

		/// <summary>The box closed (Esc): the magnifier is back.</summary>
		public event EventHandler Closed;

		/// <summary>The line of the one plain row shown when the word finds nothing (section 3: "No settings found").</summary>
		public string NoResultsText { get; }

		/// <summary>The results list while it is open (the test seam), else null.</summary>
		public SearchResultsPopup ResultsPopup { get; private set; }

		/// <summary>The result Enter opens: the selected row (the first when the results change), -1 with none.</summary>
		public int SelectedResult { get; private set; } = -1;

		internal override bool TakesEnter => true;

		/// <summary>The results of the word typed now: the list opens with the first one selected; with a word and no result it shows NoResultsText.</summary>
		public IReadOnlyList<SearchResult> Results
		{
			get => this._results;
			set
			{
				this._results = value ?? Array.Empty<SearchResult>();
				this.SelectedResult = this._results.Count > 0 ? 0 : -1;
				this.CloseResults();
				// No results popup opens until the user types (section 1)
				if (this.Value.Length > 0)
				{
					this.ResultsPopup = new SearchResultsPopup(this);
					this.ResultsPopup.ShowBelow();
					this.Canvas?.WatchDeactivation();
				}
			}
		}

		// The prompt after the icon; a word typed at the box's own inset, the icon gone
		protected override (float Left, float Right) TextRoom =>
			(this.Bounds.Left + (this.Value.Length > 0 ? TextInset : IconLeft + IconSize + IconGap), this.Bounds.Right - TextInset);

		protected override bool PlaceholderWhileFocused => true;

		/// <summary>The magnifier this box takes the place of: its click opens the box.</summary>
		public void Attach(ButtonElement magnifier)
		{
			this._magnifier = magnifier;
			magnifier.Clicked += (sender, e) => this.Open();
		}

		/// <summary>Puts the box where the magnifier is (its right edge there, centred on it in height) and gives it the focus.</summary>
		public void Open()
		{
			if (this._magnifier != null)
			{
				RectangleF m = this._magnifier.Bounds;
				this.Bounds = new RectangleF(m.Right - BoxWidth, m.Top + ((m.Height - Height) / 2f), BoxWidth, Height);
				this._magnifier.Visible = false;
			}

			this.Visible = true;
			// The box opens empty: Enter must not open a hit of the word searched before
			this.Results = Array.Empty<SearchResult>();
			// Its hidden box where it now stands
			this.Canvas?.LayoutHiddenControls();
			this.Canvas?.FocusElement(this);
		}

		// The focus leaving the box closes its results and clears it back to the magnifier, the focus staying where it went (341). A click in
		// the results window leaves the canvas's focus on the box
		public override void FocusChanged(bool focused)
		{
			base.FocusChanged(focused);
			if (!focused && this.Visible)
			{
				this.Shut(false);
			}
		}

		/// <summary>A press on the canvas off the box and its results takes the focus off it, as the browser's press on the page does.</summary>
		internal override bool LeavesOnPressElsewhere => true;

		/// <summary>Esc: the results close, then the box (the magnifier is back with the focus).</summary>
		public override bool Cancel()
		{
			this.Close();
			return true;
		}

		/// <summary>Closes the results and the box; the word is cleared, and the magnifier takes the focus.</summary>
		public void Close()
		{
			this.Shut(true);
		}

		// The results and the box close, the word is cleared and the magnifier is back; it takes the focus when the box gives it (Esc, a result
		// chosen), not when the focus went elsewhere. Hidden first, so the focus leaving it on the way doesn't shut it again
		private void Shut(bool focusMagnifier)
		{
			this.Visible = false;
			this.CloseResults();
			this.Box.Text = string.Empty;
			if (this._magnifier != null)
			{
				this._magnifier.Visible = true;
				if (focusMagnifier)
				{
					this.Canvas?.FocusElement(this._magnifier);
				}
			}

			this.Closed?.Invoke(this, EventArgs.Empty);
		}

		/// <summary>Enter: the selected result opens.</summary>
		public override void Activate()
		{
			this.Choose(this.SelectedResult);
		}

		internal void Choose(int index)
		{
			if (index < 0 || index >= this._results.Count)
			{
				return;
			}

			SearchResult result = this._results[index];
			this.Close();
			this.ResultChosen?.Invoke(this, result);
		}

		protected override Ink PaintFrame(PaintContext context, ElementStates states, bool disabled)
		{
			Ink text = base.PaintFrame(context, states, disabled);
			if (this.Value.Length == 0)
			{
				RectangleF b = this.Bounds;
				context.Icon(IconName.Search, new RectangleF(b.Left + IconLeft, b.Top + ((b.Height - IconSize) / 2f), IconSize, IconSize), disabled ? Token.DisabledText : Token.SearchIcon);
			}

			return text;
		}

		protected override void Detached()
		{
			this.CloseResults();
			base.Detached();
		}

		/// <summary>The results close (the box stays): its window lost the activation.</summary>
		internal void CloseResults()
		{
			if (this.ResultsPopup != null)
			{
				this.ResultsPopup.Close();
				this.ResultsPopup.Dispose();
				this.ResultsPopup = null;
			}
		}

		// Up and Down move the selected result while the results are open (the open list's rule)
		private void BoxKeyDown(object sender, KeyEventArgs e)
		{
			if (this.ResultsPopup == null || (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down))
			{
				return;
			}

			this.MoveSelection(e.KeyCode == Keys.Down ? 1 : -1);
			e.Handled = true;
		}

		/// <summary>Up (-1) or Down (+1) on the results (the hidden box's key handler; the test seam): the selection moves, stopping at the ends.</summary>
		internal void MoveSelection(int step)
		{
			if (this.ResultsPopup == null || this._results.Count == 0)
			{
				return;
			}

			this.SelectedResult = Math.Max(0, Math.Min(this._results.Count - 1, this.SelectedResult + step));
			this.ResultsPopup.Select(this.SelectedResult);
		}
	}

	/// <summary>
	/// The search's results (shell-top-bar-search.html section 2, CSS 143-160 and 265-281, drawn at 691-707, light 847-870; section 3 at
	/// 1010-1017): one drawn popup window as wide as the box, at its left, 2.5 px below it (CSS top 31 under the box's 28.5), framed as an open
	/// list (radius 6, the popup's border and its flat 2 px edge). Its rows are 06's list rows (.prow, .prow.alt, .prow.sel with its bar): 7 px
	/// above and below, 10 px left and 8 px right; "Page › " in the row's second colour, the setting in the row's text colour; a long line wraps
	/// in its row, which grows taller (no result is cut); at most 8 rows show, then the 12 px scroll bar. With a word and no result: one plain
	/// row with the box's NoResultsText
	/// </summary>
	public sealed class SearchResultsPopup : Form
	{
		public const float Gap = 2.5f;
		public const int MaxRows = 8;

		private readonly SearchBoxElement _box;
		private readonly Canvas _canvas;
		private readonly ResultsListElement _list;

		internal SearchResultsPopup(SearchBoxElement box)
		{
			this._box = box;
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.AutoScaleMode = AutoScaleMode.None;
			Canvas from = box.Canvas;
			this._canvas = new Canvas
			{
				Dock = DockStyle.Fill,
				Language = from?.Language ?? EngineFonts.CurrentLanguage,
				Palette = from?.Palette,
				Background = Token.PopupShadow,
			};
			this._canvas.DisableSelect();
			// Its owner's scale, as an open list's (DropDownPopup): the rows wrap and the window is sized at it
			float scale = from?.EngineScale ?? 1f;
			this._canvas.UseScale(scale);

			this.Controls.Add(this._canvas);
			float width = box.Bounds.Width;
			this._list = this._canvas.Root.Add(new ResultsListElement() { Bounds = new RectangleF(0f, 0f, width, 0f) });
			IReadOnlyList<SearchResult> results = box.Results;
			if (results.Count == 0)
			{
				this._list.AddRow(new ResultRowElement(this, 0, null, box.NoResultsText) { ReadOnly = true });
			}

			for (int i = 0; i < results.Count; i++)
			{
				this._list.AddRow(new ResultRowElement(this, i, results[i], results[i].Text) { Alternate = i > 0 && i % 2 == 0 });
			}

			this._list.SelectedIndex = box.SelectedResult;
			float height = this._list.ShownHeight(MaxRows);
			this._list.Bounds = new RectangleF(0f, 0f, width, height);
			this.ClientSize = new Size(PaintContext.ToDevice(width + DropDownPopup.Shadow, scale), PaintContext.ToDevice(height + DropDownPopup.Shadow, scale));
			this.Region = DropDownPopup.Outline(PaintContext.ToDevice(new RectangleF(0f, 0f, width, height), scale), PaintContext.ToDevice(DropDownPopup.Shadow, scale), PaintContext.ToDevice(DropDownPopup.PopupRadius, scale));
		}

		/// <summary>The list's canvas (its rows are its elements: the test seam and the accessibility tree read them).</summary>
		public Canvas ListCanvas => this._canvas;

		/// <summary>The list in the popup (its rows, its scroll).</summary>
		public ListBoxElement List => this._list;

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				parameters.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE);
				return parameters;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}

			base.WndProc(ref m);
		}

		internal void Select(int index)
		{
			this._list.SelectedIndex = index;
		}

		/// <summary>Shows the popup 2.5 px below the box, at its left (only on a window that is shown: never in a test).</summary>
		internal void ShowBelow()
		{
			Canvas canvas = this._box.Canvas;
			// Only over a window on screen: results given while the window is hidden or not shown yet never show on their own (1173's R8-8)
			if (canvas == null || !canvas.OnScreen || canvas.FindForm() == null)
			{
				return;
			}

			Rectangle box = canvas.RectangleToScreen(canvas.ToDevice(this._box.Bounds));
			this.Location = DropDownPopup.PlaceBelowOrAbove(box, this.Size, Screen.FromControl(canvas).WorkingArea, PaintContext.ToDevice(Gap, canvas.EngineScale));
			this.Show(canvas.FindForm());
		}

		/// <summary>The results' list: the open list's frame, 06's rows that wrap, the scroll bar past 8 rows; it takes no focus.</summary>
		private sealed class ResultsListElement : ListBoxElement
		{
			public ResultsListElement()
				: base("Results", ResultRowElement.MinHeight)
			{
			}

			public override bool Focusable => false;

			public override bool TakesPointer => true;

			public override AccessibleRole Role => AccessibleRole.List;

			/// <summary>
			/// The height that shows at most a number of rows (the 2 px of the border included), at the rows' width: beside the 12 px scroll bar
			/// where more rows follow (a row that wraps beside the bar is taller)
			/// </summary>
			public float ShownHeight(int rows)
			{
				float width = this.Bounds.Width - 2f - (this.Rows.Count > rows ? ScrollBarWidth : 0f);
				return 2f + this.Rows.Take(rows).Sum(row => this.HeightOf(row, width));
			}

			protected override float HeightOf(ListRowElement row, float width)
			{
				return row is ResultRowElement result ? result.HeightAt(width) : this.RowHeight;
			}

			public override void Paint(PaintContext context)
			{
				context.Box(this.Bounds, DropDownPopup.PopupRadius, Token.PopupBack, Token.PopupBorder);
				this.PaintScrollBar(context);
			}
		}

		/// <summary>One result: 06's row with the result's line, wrapped in its width.</summary>
		private sealed class ResultRowElement : ListRowElement
		{
			public const float PadTop = 7f;
			public const float PadLeft = 10f;
			public const float PadRight = 8f;
			public const float LineHeight = 1.15f;

			private readonly SearchResultsPopup _popup;
			private readonly SearchResult _result;

			public ResultRowElement(SearchResultsPopup popup, int index, SearchResult result, string text)
				: base("Result" + index, text)
			{
				this._popup = popup;
				this._result = result;
				this.Index = index;
				this.Text = text;
			}

			// One line: 7 px, the line box, 7 px and the 1 px line below (28.42 at 11.67 px)
			public static float MinHeight => (2f * PadTop) + (EngineFonts.SizePx(FontRole.Body) * LineHeight) + 1f;

			public int Index { get; }

			// The list reads a row's height many times per layout (its content, whether it scrolls, each row's place): the text is wrapped once
			// for each width, scale and language (performance review W6), measured at the scale Paint wraps it at: measured at 100 %, a text that
			// just fills its row could count a line more or less than Paint draws
			public float HeightAt(float width)
			{
				float scale = this._popup._canvas.EngineScale;
				if (width != this._heightWidth || scale != this._heightScale || this.Language != this._heightLanguage || this.Text != this._heightText)
				{
					int lines = Math.Max(1, MockupText.Wrap(this.Text, EngineFonts.Get(FontRole.Body, scale, this.Language), Math.Max(1f, width - PadLeft - PadRight) * scale).Count);
					this._height = (2f * PadTop) + (lines * EngineFonts.SizePx(FontRole.Body) * LineHeight) + 1f;
					(this._heightWidth, this._heightScale, this._heightLanguage, this._heightText) = (width, scale, this.Language, this.Text);
				}

				return this._height;
			}

			private float _height;
			private float _heightWidth = float.NaN;
			private float _heightScale;
			private string _heightLanguage;
			private string _heightText;

			private string Language => this._popup._canvas.Language;

			public override void Click(PointF point)
			{
				if (this._result != null)
				{
					this._popup._box.Choose(this.Index);
				}
			}

			public override void DoubleClick(PointF point)
			{
				this.Click(point);
			}

			public override void Activate()
			{
				this.Click(PointF.Empty);
			}

			public override void Paint(PaintContext context)
			{
				base.Paint(context);
				bool selected = this.Selected;
				Ink pageInk = selected ? Token.RowSelectedSub : Token.RowSub;
				RectangleF b = this.Bounds;
				float left = b.Left + PadLeft;
				float width = Math.Max(1f, b.Width - PadLeft - PadRight);
				Font font = context.Font(FontRole.Body);
				float line = context.LineBox(FontRole.Body, LineHeight);
				float top = (b.Top + PadTop) * context.Scale;
				string prefix = this._result?.Prefix ?? string.Empty;
				int at = 0;
				foreach (string text in MockupText.Wrap(this.Text, EngineFonts.Get(FontRole.Body, context.Scale, this.Language), width * context.Scale))
				{
					// The line's place in the whole text: the part before the prefix's end takes the page's colour
					int start = this.Text.IndexOf(text, at, StringComparison.Ordinal);
					start = start < 0 ? at : start;
					int coloured = Math.Max(0, Math.Min(text.Length, prefix.Length - start));
					float x = context.Px(left);
					if (coloured > 0)
					{
						string head = text.Substring(0, coloured);
						MockupText.DrawLine(context.Graphics, head, font, context.Palette[pageInk], x, top, line);
						x += MockupText.Width(head, font);
					}

					if (coloured < text.Length)
					{
						MockupText.DrawLine(context.Graphics, text.Substring(coloured), font, context.Palette[Token.RowName], x, top, line);
					}

					at = start + text.Length;
					top += line;
				}
			}
		}
	}
}
