using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using InteropConstants = EveOPreview.Services.InteropConstants;
using MonitorClamping = EveOPreview.Services.MonitorClamping;

namespace EveOPreview.View.Windowless
{
	/// <summary>What opens a popup list: a drop-down (its items, the current one ticked) or a button with a menu (its rows, none current).</summary>
	internal interface IPopupOwner
	{
		/// <summary>The element the popup stands under.</summary>
		Element Anchor { get; }

		IReadOnlyList<DropDownItem> PopupItems { get; }

		/// <summary>A button's menu: no tick and no current row, its rows' text 9 px in (.dd-item.no-chk).</summary>
		bool IsMenu { get; }

		/// <summary>The row drawn current when the popup opens (-1: none).</summary>
		int PopupCurrent { get; }

		/// <summary>The popup's width in logical px.</summary>
		float PopupWidth { get; }

		/// <summary>Chooses a row and closes the popup.</summary>
		void Choose(int index);

		/// <summary>Closes the popup without choosing.</summary>
		void Close();
	}

	/// <summary>
	/// An open drop-down's list or a button's menu (00-shared-states-and-pickers.html section 3, mockup-v14: .dd-popup 731-756, light
	/// 1190-1197): one drawn popup window (README section 6) with its own canvas, 2 px below its box and at its left, as wide as says (the
	/// box's width unless the page gives the drawn one). The popup: radius 6, a 1 px border, a solid 2 px shadow to its right and below; its
	/// rows 24 high inside 2 px above and below, at most 8 shown (196 px) and then the 12 px scroll bar. A drop-down's current row is bold in
	/// the current colours with its 2 px strip at its left and its "✓" 6 px; a colour square or a profile's square stands 20 px in, 6 px
	/// before the text. The window never takes the activation from the window it belongs to (the keys stay). ONE row is highlighted, the one
	/// the last input put it on, a move of the pointer onto it or an arrow key, and Enter takes it; none shows until the first such input. The
	/// highlighted row takes 00's hovered row (00 3246, Palette.States.cs); the current row highlighted keeps its text, bold, strip and tick
	/// and takes the selected row's hover fill (ListRow, Selected, Hover). A row held down takes the tray menu's drawn pressed row, the list
	/// rows' pressed fill with the hovered row's text; the current row held down keeps its strip, tick and bold (the coordinator's choice,
	/// 2026-12-08)
	/// </summary>
	public sealed class DropDownPopup : Form
	{
		public const float RowHeight = 24f;
		public const float Inset = 2f;
		public const int MaxRows = 8;
		public const float ScrollingHeight = 196f;
		public const float PopupRadius = 6f;
		public const float Shadow = 2f;
		public const float Gap = 2f;

		private readonly IPopupOwner _owner;
		private readonly Canvas _canvas;
		private readonly PopupListElement _list;
		private readonly int _current;
		private bool _highlightShown;

		internal DropDownPopup(IPopupOwner owner)
		{
			this._owner = owner;
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.AutoScaleMode = AutoScaleMode.None;
			Canvas from = owner.Anchor.Canvas;
			this._canvas = new Canvas
			{
				Dock = DockStyle.Fill,
				Language = from?.Language ?? EngineFonts.CurrentLanguage,
				Palette = from?.Palette,
				Background = Token.PopupShadow,
			};
			this._canvas.DisableSelect();
			// Its owner's scale, whether its window gave it or its monitor's DPI did, as a tooltip's (TooltipWindow): the window is sized at it
			float scale = from?.EngineScale ?? 1f;
			this._canvas.UseScale(scale);
			this.Controls.Add(this._canvas);
			IReadOnlyList<DropDownItem> items = owner.PopupItems;
			float width = owner.PopupWidth;
			float height = items.Count > MaxRows ? ScrollingHeight : (2f * (1f + Inset)) + (items.Count * RowHeight);
			this._list = this._canvas.Root.Add(new PopupListElement(this) { Bounds = new RectangleF(0f, 0f, width, height) });
			for (int i = 0; i < items.Count; i++)
			{
				this._list.AddRow(new PopupRowElement(this, i, items[i]));
			}

			this._current = owner.IsMenu ? -1 : owner.PopupCurrent;
			this._list.SelectedIndex = owner.PopupCurrent;
			this.ClientSize = new Size(PaintContext.ToDevice(width + Shadow, scale), PaintContext.ToDevice(height + Shadow, scale));
			this.Region = DropDownPopup.Outline(PaintContext.ToDevice(new RectangleF(0f, 0f, width, height), scale), PaintContext.ToDevice(Shadow, scale), PaintContext.ToDevice(PopupRadius, scale));
		}

		/// <summary>
		/// The width a menu needs for its widest row in a language, in logical px: the frame, the row's text inset, its colour square, its text
		/// at its own width and the right padding (a menu never cuts a row; 06's "Import from config file" in eight languages, E9)
		/// </summary>
		internal static float MenuNeed(IReadOnlyList<DropDownItem> items, string language)
		{
			Font font = EngineFonts.Get(FontRole.Body, 1f, language);
			float widest = 0f;
			foreach (DropDownItem item in items)
			{
				float square = item.Swatch.HasValue ? PopupRowElement.ProfileSquare + PopupRowElement.SquareGap
					: item.SwatchColour.HasValue ? PopupRowElement.ColorSquare + PopupRowElement.SquareGap : 0f;
				widest = Math.Max(widest, square + MockupText.Width(item.Text, font));
			}

			float scrollBar = items.Count > MaxRows ? ListBoxElement.ScrollBarWidth : 0f;
			return (float)Math.Ceiling(2f + PopupRowElement.MenuTextLeft + widest + PopupRowElement.RightPadding + scrollBar);
		}

		/// <summary>
		/// The width a drop-down's list needs for its rows in a language, in logical px: the frame, the 20 px text start, a colour square, the
		/// row's text at its own width (the current row bold) and the right padding, and the scroll bar when the list scrolls. A drop-down's
		/// list grows to it, never narrower than its box (DropDownElement.PopupWidth; 1225 gap 3)
		/// </summary>
		internal static float DropDownNeed(IReadOnlyList<DropDownItem> items, int current, string language)
		{
			Font regular = EngineFonts.Get(FontRole.Body, 1f, language);
			Font bold = EngineFonts.Get(FontRole.BodyBold, 1f, language);
			float widest = 0f;
			for (int i = 0; i < items.Count; i++)
			{
				DropDownItem item = items[i];
				float square = item.Swatch.HasValue ? PopupRowElement.ProfileSquare + PopupRowElement.SquareGap
					: item.SwatchColour.HasValue ? PopupRowElement.ColorSquare + PopupRowElement.SquareGap : 0f;
				widest = Math.Max(widest, square + MockupText.Width(item.Text, i == current ? bold : regular));
			}

			float scrollBar = items.Count > MaxRows ? ListBoxElement.ScrollBarWidth : 0f;
			return (float)Math.Ceiling(2f + PopupRowElement.TextLeft + widest + PopupRowElement.RightPadding + scrollBar);
		}

		/// <summary>The list's canvas (its rows are its elements: the test seam and the accessibility tree read them).</summary>
		public Canvas ListCanvas => this._canvas;

		/// <summary>The list in the popup (its rows, its scroll).</summary>
		public ListBoxElement List => this._list;

		/// <summary>
		/// Test seam (E-r9-5, Canvas.Parts.cs): paints the open popup as its window shows it, its shadow under the list's rounded box, with the
		/// list's top left at a point (logical px) of another canvas's paint (a part view's frame)
		/// </summary>
		internal void PaintAt(PaintContext context, PointF at)
		{
			Point offset = Canvas.DeviceOffset(this._list.Bounds.Location, at, context.Scale);
			Rectangle list = PaintContext.ToDevice(this._list.Bounds, context.Scale);
			list.Offset(offset);
			using (Region shape = DropDownPopup.Outline(list, PaintContext.ToDevice(Shadow, context.Scale), PaintContext.ToDevice(PopupRadius, context.Scale)))
			using (SolidBrush shadow = new SolidBrush(context.Palette[Token.PopupShadow]))
			{
				PaintTarget.FillRegion(context.Graphics, shadow, shape);
			}

			this._canvas.PaintElementAt(context, this._list, at);
		}

		/// <summary>
		/// The row Enter chooses: the current one when the list opens (none in a menu), then the one the last arrow key (this setter) or move
		/// of the pointer onto a row put it on; it shows from that first input on
		/// </summary>
		public int Highlighted
		{
			get => this._list.SelectedIndex;
			set => this.Highlight(value, true);
		}

		// The pointer on a row highlights it where it stands: a half-shown row at the list's edge doesn't scroll the list under the pointer
		private void Highlight(int value, bool intoView)
		{
			this._list.Select(this._owner.PopupItems.Count == 0 ? -1 : Math.Max(0, Math.Min(this._owner.PopupItems.Count - 1, value)), intoView);
			this._highlightShown = true;
			this._canvas.Invalidate();
		}

		/// <summary>The row drawn current (its value: bold, strip and tick), fixed while the list is open; -1 in a menu.</summary>
		public int Current => this._current;

		/// <summary>The row drawn highlighted, or -1 before the first input.</summary>
		public int ShownHighlight => this._highlightShown ? this._list.SelectedIndex : -1;

		internal bool IsMenu => this._owner.IsMenu;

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

		// The window's shape: the popup's rounded box and its shadow's, 2 px to the right and below (the corners outside both show nothing)
		internal static Region Outline(Rectangle popup, int shadow, int radius)
		{
			using (GraphicsPath box = PaintContext.RoundedPath(popup, radius))
			using (GraphicsPath behind = PaintContext.RoundedPath(new Rectangle(popup.Left + shadow, popup.Top + shadow, popup.Width, popup.Height), radius))
			{
				Region region = new Region(box);
				region.Union(behind);
				return region;
			}
		}

		/// <summary>
		/// Where a popup of a size opens for its box (screen px): below the box at its left, the gap between; when that would leave the screen's
		/// work area at the bottom, above the box (the browser's rule for a select list: below, else above; point); moved left where it would
		/// leave the work area at the right, never past its left
		/// </summary>
		internal static Point PlaceBelowOrAbove(Rectangle box, Size popup, Rectangle workArea, int gap)
		{
			int below = box.Bottom + gap;
			int top = below + popup.Height > workArea.Bottom && box.Top - gap - popup.Height >= workArea.Top ? box.Top - gap - popup.Height : below;
			int left = MonitorClamping.Within(box.Left, popup.Width, workArea.Left, workArea.Right);
			return new Point(left, top);
		}

		/// <summary>Shows the popup 2 px below its owner's box, at its left, or above it where below leaves the screen (only on a window that is shown: never in a test).</summary>
		internal void ShowBelow()
		{
			Canvas canvas = this._owner.Anchor.Canvas;
			// Only over a window on screen: a list opened while its window is hidden or not shown yet never shows on its own (1173's R8-8)
			if (canvas == null || !canvas.OnScreen || canvas.FindForm() == null)
			{
				return;
			}

			Rectangle box = canvas.RectangleToScreen(canvas.ToDevice(this._owner.Anchor.Bounds));
			this.Location = DropDownPopup.PlaceBelowOrAbove(box, this.Size, Screen.FromControl(canvas).WorkingArea, PaintContext.ToDevice(Gap, canvas.EngineScale));
			this.Show(canvas.FindForm());
		}

		internal void Choose(int index)
		{
			this._owner.Choose(index);
		}

		/// <summary>The popup's list: the box, its rows and its scroll bar; it takes no focus (the keys stay).</summary>
		private sealed class PopupListElement : ListBoxElement
		{
			public PopupListElement(DropDownPopup popup)
				: base("PopupList", DropDownPopup.RowHeight)
			{
				this.Popup = popup;
			}

			public DropDownPopup Popup { get; }

			public override bool Focusable => false;

			public override bool TakesPointer => true;

			public override AccessibleRole Role => this.Popup.IsMenu ? AccessibleRole.MenuPopup : AccessibleRole.List;

			protected override float RowsInset => Inset;

			public override void Paint(PaintContext context)
			{
				context.Box(this.Bounds, PopupRadius, Token.PopupBack, Token.PopupBorder);
				this.PaintScrollBar(context);
			}
		}

		/// <summary>One row of the open list or the menu.</summary>
		private sealed class PopupRowElement : ListRowElement
		{
			public const float TickLeft = 6f;
			public const float TickSize = 10f;
			public const float TextLeft = 20f;
			public const float MenuTextLeft = 9f;
			public const float RightPadding = 8f;
			public const float StripWidth = 2f;
			public const float StripInset = 3f;
			public const float ColorSquare = 11f;
			public const float ColorRadius = 2f;
			public const float ProfileSquare = 12f;
			public const float ProfileRadius = 3f;
			public const float SquareGap = 6f;

			private readonly DropDownPopup _popup;
			private readonly DropDownItem _item;

			public PopupRowElement(DropDownPopup popup, int index, DropDownItem item)
				: base("Item" + index, item.Text)
			{
				this._popup = popup;
				this._item = item;
				this.Index = index;
				this.Text = item.Text;
			}

			public int Index { get; }

			public override AccessibleRole Role => this._popup.IsMenu ? AccessibleRole.MenuItem : AccessibleRole.ListItem;

			public override void Click(PointF point)
			{
				this._popup.Choose(this.Index);
			}

			// The pointer moved onto the row: it is the highlighted one now
			public override void PointerHover(PointF point)
			{
				if (this._popup.ShownHighlight != this.Index)
				{
					this._popup.Highlight(this.Index, false);
				}
			}

			public override void DoubleClick(PointF point)
			{
				this._popup.Choose(this.Index);
			}

			public override void Activate()
			{
				this._popup.Choose(this.Index);
			}

			public override void Paint(PaintContext context)
			{
				RectangleF b = this.Bounds;
				bool current = this.Index == this._popup.Current;
				bool pressed = (this.State & ElementStates.Pressed) != 0;
				// A still of a hovered row (Element.ShownStates, the layout tools' pictures) shows the highlight
				bool highlighted = this.Index == this._popup.ShownHighlight || (this.ShownStates & ElementStates.Hovered) != 0;
				StateLook hovered = Palette.Look(ElementKind.ListRow, "Popup", StateSlot.Hover);
				Ink back = current ? Token.PopupCurrentBack : Token.PopupBack;
				Ink text = current ? Token.PopupCurrentText : Token.PopupText;
				if (pressed)
				{
					back = Palette.Look(ElementKind.ListRow, "Plain", StateSlot.Pressed).Fill.Value;
					text = hovered.Text.Value;
				}
				else if (highlighted)
				{
					back = current ? Palette.Look(ElementKind.ListRow, "Selected", StateSlot.Hover).Fill.Value : hovered.Fill.Value;
					text = current ? text : hovered.Text.Value;
				}

				// Every row is filled, a row at rest too: its text is drawn inside the list's rounded clip layer, where ClearType text needs an
				// opaque fill under it (without one a rest row's dark text in the light palette is lost on the white popup until hovered)
				context.FillRect(b, back);
				if (current)
				{
					context.FillRect(new RectangleF(b.Left, b.Top + StripInset, StripWidth, b.Height - (2f * StripInset)), Token.PopupStrip);
					float tick = MockupText.Width(CheckBoxElement.Tick, EngineFonts.Symbol(TickSize, false, context.Scale)) / context.Scale;
					context.Glyph(CheckBoxElement.Tick, TickSize, false, Token.PopupTick, new RectangleF(b.Left + TickLeft, b.Top, tick, b.Height));
				}

				float left = b.Left + (this._popup.IsMenu ? MenuTextLeft : TextLeft);
				if (this._item.Swatch.HasValue)
				{
					context.Box(new RectangleF(left, b.Top + ((b.Height - ProfileSquare) / 2f), ProfileSquare, ProfileSquare), ProfileRadius, this._item.Swatch.Value, Token.SwatchBorder);
					left += ProfileSquare + SquareGap;
				}
				else if (this._item.SwatchColour.HasValue)
				{
					RectangleF square = new RectangleF(left, b.Top + ((b.Height - ColorSquare) / 2f), ColorSquare, ColorSquare);
					context.FillRoundedDevice(context.Device(square), context.Px(ColorRadius), this._item.SwatchColour.Value);
					context.Box(square, ColorRadius, null, Token.PopupSwatchBorder);
					left += ColorSquare + SquareGap;
				}

				context.Text(this.Text, current ? FontRole.BodyBold : FontRole.Body, text, new RectangleF(left, b.Top, Math.Max(0f, b.Right - RightPadding - left), b.Height));
			}
		}
	}
}
