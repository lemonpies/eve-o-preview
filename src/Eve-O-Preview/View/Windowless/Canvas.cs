using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// One window's canvas (README section 6): the engine lays out and draws a tree of elements (data, not child controls) in its own paint
	/// path, at the engine's own scale (a logical px times the window's DPI over 96; Windows' automatic control scaling is not used). Its only
	/// child windows are the hidden real control behind the focused drawn face (a text box, a key box), which never shows (an empty window
	/// region). It keeps the hover, the press, the keyboard focus and a drag, and
	/// gives tests its elements and the same entry points its mouse and key handlers use (the test seam)
	/// </summary>
	public partial class Canvas : Control
	{
		private readonly RootElement _root;
		private float? _givenScale;
		private Palette _palette;
		private Token _background = Token.WindowBack;
		private string _language = EngineFonts.CurrentLanguage;
		private Element _hovered;
		private Element _pressed;
		private Element _focused;

		public Canvas()
		{
			this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
			this.TabStop = true;
			this._root = new RootElement(this);
			Palette.Changed += this.PaletteChanged;
		}

		// A non-activating popup's canvas (DropDownPopup, SearchResultsPopup, a tray submenu): never takes WinForms selection or OS focus
		// on mouse-down, so clicking a row cannot deactivate its owner window and close the popup before MouseUp chooses the row
		internal void DisableSelect()
		{
			this.SetStyle(ControlStyles.Selectable, false);
			this.TabStop = false;
		}

		/// <summary>The window's element tree: a page adds its elements here.</summary>
		public Element Root => this._root;

		/// <summary>The token the canvas's background is filled with.</summary>
		public Token Background
		{
			get => this._background;
			set
			{
				this._background = value;
				this.EdgeColourChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>
		/// The window's corner radius in logical px (tokens.md "window 8"), 0 for square. Above 0, after the elements the canvas paints all
		/// outside the window's rounded inside (the 1 px border and the corners beyond it) in the background colour, so the bands that fill to
		/// the edge are cut round as the mock-up's window cuts them (its border-radius with overflow hidden). DWM rounds the window itself on
		/// Windows 11 (SystemRoundsCorners); elsewhere the window stays square and only its inside is round
		/// </summary>
		public float WindowRadius { get; set; }

		/// <summary>
		/// Whether DWM rounds the canvas's window (Windows 11): its host sets it when DWM took DWMWCP_ROUND, and has DWM draw the window's
		/// border in the canvas's background colour. The window's live paint then leaves the rounded edge to DWM, whose radius is its own at
		/// each scale: the engine's edge under it showed as a dark crescent at 150 %. The record's own window box, drawn with the same corners,
		/// is square in that paint too (PaintContext.SquareWindow). A picture (PaintCanvas) still draws both round
		/// </summary>
		public bool SystemRoundsCorners { get; set; }

		/// <summary>The window's border colour may have changed (the palette, or Background): the host gives it to DWM again.</summary>
		internal event EventHandler EdgeColourChanged;

		/// <summary>Whether a press on the background (an element that moves the window) and a drag move the borderless window (README section 6).</summary>
		public bool MovesWindow { get; set; }

		/// <summary>The palette the canvas draws in: the current theme's, unless one is set (a picture of a theme).</summary>
		public Palette Palette
		{
			get => this._palette ?? Palette.Current;
			set
			{
				this._palette = value;
				this.DropDragScene();
				this.Invalidate();
				this.SyncTooltip();
				this.EdgeColourChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>The language the canvas draws in (zh-CN draws in Microsoft YaHei).</summary>
		public string Language
		{
			get => this._language;
			set
			{
				this._language = value ?? string.Empty;
				this.LayOut();
				// The due pass places the hidden boxes (M1: not a pass now); a canvas not built from data places them here
				this.LayoutHiddenControls();
				this.Invalidate();
			}
		}

		/// <summary>The engine's scale: the window's DPI over 96, or the one its window gives it (UseScale) or a test's (SetTestScale).</summary>
		public float EngineScale => this._givenScale ?? (this.DeviceDpi / 96f);

		/// <summary>
		/// The scale the canvas's window gives it, where that isn't the DPI's (the settings window scaled by its own factor; 1173's R8-8: the
		/// window called the test seam for it): the canvas lays out and draws at it from now on
		/// </summary>
		public void UseScale(float scale)
		{
			this._givenScale = scale;
			this.DropDragScene();
			this.LayOut();
			// The due pass places the hidden boxes (M1); a canvas not built from data places them here
			this.LayoutHiddenControls();
			this.Invalidate();
			this.ScaleChanged?.Invoke(this, EventArgs.Empty);
		}

		/// <summary>The canvas's scale changed (its window moved to a screen of another DPI, or UseScale) and it laid itself out at it (a dialog sizes its window again).</summary>
		public event EventHandler ScaleChanged;

		/// <summary>The test seam of scaling: the canvas lays out and draws at this scale (1.5 for 150 %), as UseScale does.</summary>
		internal void SetTestScale(float scale)
		{
			this.UseScale(scale);
		}

		/// <summary>A logical size in device px at the canvas's scale.</summary>
		public Size ToDevice(SizeF logical)
		{
			return new Size(PaintContext.ToDevice(logical.Width, this.EngineScale), PaintContext.ToDevice(logical.Height, this.EngineScale));
		}

		public Rectangle ToDevice(RectangleF logical)
		{
			return PaintContext.ToDevice(logical, this.EngineScale);
		}

		/// <summary>
		/// A window's client area in device px: the ceiling of its logical size at the canvas's scale, as the browser rasterises a box in the
		/// pixels it touches (render_mockup.py pictures a view in its ceiled size). Rounded, 06's 135.25 px high "no configuration found"
		/// dialog lost its last, half-covered row
		/// </summary>
		public Size WindowToDevice(SizeF logical)
		{
			return new Size(Canvas.CeilingPx(logical.Width, this.EngineScale), Canvas.CeilingPx(logical.Height, this.EngineScale));
		}

		// The whole px a logical length spans from 0 at a scale: its device length on Blink's grid of 1/64 px (LayoutUnit), so a float product
		// such as 115.00001 for 100 px at 115 % spans 115 px, not 116, then rounded up
		internal static int CeilingPx(float logical, float scale)
		{
			return (int)Math.Ceiling(Math.Round(logical * scale * 64f) / 64f);
		}

		/// <summary>A device point in logical px.</summary>
		public PointF ToLogical(Point device)
		{
			return new PointF(device.X / this.EngineScale, device.Y / this.EngineScale);
		}

		/// <summary>The element with the keyboard focus, or null.</summary>
		public Element FocusedElement => this._focused;

		/// <summary>The element under the pointer, or null.</summary>
		public Element HoveredElement => this._hovered;

		/// <summary>The element a press under way is on, while no drag is under way (it is drawn Pressed), or null.</summary>
		internal Element PressedElement => this._drag == null ? this._pressed : null;

		/// <summary>Enter, unless the focused element is a button: a dialog's accept (README section 6, the dialogs' Enter).</summary>
		public Action AcceptAction { get; set; }

		/// <summary>Esc: a dialog's cancel.</summary>
		public Action CancelAction { get; set; }

		// The text boxes' Esc callbacks (OnEscape); weak, so a row made again leaves none behind
		private readonly ConditionalWeakTable<TextFieldElement, Func<bool>> _escapePressed = new ConditionalWeakTable<TextFieldElement, Func<bool>>();

		/// <summary>
		/// Esc in a text box, for its page (03's Label cell, 04's Name box): true when it put typed text back, so Esc stops there and is not
		/// the window's cancel (the wizard's Skip setup?).
		/// </summary>
		internal void OnEscape(TextFieldElement field, Func<bool> escapePressed) => this._escapePressed.AddOrUpdate(field, escapePressed);

		/// <summary>Every element of the canvas, in reading order (the test seam: name, kind, state, value and bounds).</summary>
		public IEnumerable<Element> Elements => this._root.Descendants().Skip(1);

		/// <summary>The element of a name, or null.</summary>
		public Element Find(string name)
		{
			return this.Elements.FirstOrDefault(e => e.Name == name);
		}

		internal ElementStates StatesOf(Element element)
		{
			ElementStates states = ElementStates.None;
			if (ReferenceEquals(element, this._hovered))
			{
				states |= ElementStates.Hovered;
			}

			if (ReferenceEquals(element, this._pressed) && this._drag == null)
			{
				states |= ElementStates.Pressed;
			}

			if (ReferenceEquals(element, this._focused))
			{
				states |= ElementStates.Focused;
			}

			if (this.IsDragged(element))
			{
				states |= ElementStates.Dragging;
			}

			return states;
		}

		private void PaletteChanged(object sender, EventArgs e)
		{
			if (this._palette == null)
			{
				this.DropDragScene();
				this.Invalidate();
				this.EdgeColourChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.DropDragScene();
				this.DropGpu();
				Palette.Changed -= this.PaletteChanged;
				this._tooltip?.Dispose();
				this._tooltip = null;
				// The elements' timers stop with the canvas (performance review M3)
				this.Root.DetachSubtree();
				// The text and key boxes waiting outside the canvas (AddHiddenControl) go with it, as the joined one does
				foreach (Element element in this.Elements)
				{
					if (element.OwnsHiddenControl)
					{
						element.HiddenControl?.Dispose();
					}
				}
			}

			base.Dispose(disposing);
		}

		/// <summary>
		/// The canvas's paint path, which WM_PAINT runs and a picture or a test runs the same way: the background, then every shown element in
		/// reading order, then the keyboard focus's mark over them, then where a drag would drop and the dragged row lifted at the pointer, then the rounded window edge (<see cref="WindowRadius"/>); a cut name's tooltip is a window of its own, kept in step here
		/// </summary>
		public void PaintCanvas(Graphics graphics, Rectangle clip)
		{
			this.PaintCanvas(graphics, clip, false);
		}

		// live: the window's own paint (OnPaint), which leaves the rounded edge to DWM where DWM rounds the window (SystemRoundsCorners)
		internal void PaintCanvas(Graphics graphics, Rectangle clip, bool live)
		{
			// A due layout first (M1): a paint shows the elements where they stand now
			this.FlushLayout();
			// A row's drag moving repaints from the window painted once under it (Canvas.Drag.cs)
			if (this.PaintDragFromScene(graphics, clip, live))
			{
				return;
			}

			this.PaintPass(new PaintContext(graphics, this.EngineScale, this.Palette, this._language), clip, live);
		}

		// An element, then its children in order; a list's rows inside its border only
		private void PaintElement(PaintContext context, Element element, Rectangle clip)
		{
			if (!element.Visible || this.Lifts(context, element, clip))
			{
				return;
			}

			// An element drawn see-through: it and its children as one layer at its opacity (Canvas.Opacity.cs)
			if (element.OpacityIn(context.Palette.Theme) < 1f && !this._seeThrough.Contains(element))
			{
				this.PaintSeeThrough(context, element, clip);
				return;
			}

			// A dragged row left behind as a faded ghost (07's rows) is painted whole at 48 % (Canvas.Drag.cs)
			if (element is ListRowElement row && row.LeftBehind && row.Ghost == RowGhost.Faded)
			{
				this.PaintFaded(context, row);
				return;
			}

			Rectangle device = this.ToDevice(element.Bounds);
			if (Rectangle.Inflate(device, this.PaintMargin, this.PaintMargin).IntersectsWith(clip))
			{
				// Its shadow (E21): an outer one under the element, an inset one over the element's own paint, under its children
				BoxShadow shadow = element.Shadow;
				if (shadow != null && !shadow.Inset)
				{
					shadow.PaintOuter(context, element.Bounds);
				}

				element.Paint(context);
				if (shadow != null && shadow.Inset)
				{
					shadow.PaintInset(context, element.Bounds);
				}
			}

			if (element.Children.Count == 0)
			{
				element.PaintAfterChildren(context);
				return;
			}

			if (!element.ClipsChildren)
			{
				if (!element.PaintChildren(context, clip))
				{
					foreach (Element child in element.Children)
					{
						this.PaintElement(context, child, clip);
					}
				}

				element.PaintAfterChildren(context);
				return;
			}

			int edge = element.ClipsInsideHairline ? context.Hairline : 0;
			Rectangle inner = Rectangle.Intersect(clip, Rectangle.Inflate(device, -edge, -edge));
			PaintState state = context.Save();
			context.Clip(inner);
			float clipRadius = element.ClipRadiusIn(context);
			if (clipRadius > 0f)
			{
				// Inside its rounded corners, anti-aliased as the browser clips them (drift A4)
				Rectangle inside = Rectangle.Inflate(device, -edge, -edge);
				RoundedClip round = new RoundedClip(inside, Math.Max(0, context.Px(clipRadius) - edge), System.Drawing.Drawing2D.CombineMode.Intersect);
				context.Clipped(round, inner, (c, where) => this.PaintChildrenOf(c, element, where));
			}
			else
			{
				this.PaintChildrenOf(context, element, inner);
			}

			context.Restore(state);
		}

		// The children of an element that clips them, and what it paints after them, inside its clip
		private void PaintChildrenOf(PaintContext context, Element element, Rectangle clip)
		{
			if (!element.PaintChildren(context, clip))
			{
				foreach (Element child in element.Children)
				{
					this.PaintElement(context, child, clip);
				}
			}

			element.PaintAfterChildren(context);
		}

		/// <summary>A child as the canvas paints it, with what it holds, for an element that paints its children itself (Element.PaintChildren).</summary>
		internal void PaintChild(PaintContext context, Element child, Rectangle clip)
		{
			this.PaintInPlace(context, child, clip);
		}

		internal void InvalidateElement(Element element)
		{
			// What a screen reader reached in it may have changed
			this.AccessibleChanged(element);

			// A drag's window painted once under it no longer shows the element as it is now
			this.DropDragScene();

			// A user-data name or a key box that changed (its text or its place) may start or stop being cut: the tooltip follows it (performance
			// review W7)
			if ((element is LabelElement name && name.UserData) || element is KeyBoxElement)
			{
				this.SyncTooltip();
			}

			// Off screen nothing is repainted, and a pass, due or running, repaints the whole canvas at its end: reading the element's bounds
			// here would run a due one at once (performance review M1, batch-2 review finding 1)
			if (!this._layingOut && !this._layoutDue && this.OnScreen)
			{
				this.Invalidate(Rectangle.Inflate(this.ToDevice(element.RepaintBounds), this.PaintMargin, this.PaintMargin));
			}
		}

		// --- The keyboard (README section 6) ---

		/// <summary>The live focusable elements in reading order (the document's, Element.InReadingOrder): the Tab stops.</summary>
		public IReadOnlyList<Element> TabStops => this._root.InReadingOrder().Skip(1).Where(e => e.Focusable && e.IsLive).ToList();

		/// <summary>Gives an element the keyboard focus (null: none), scrolled into view; the real focus goes to its hidden control, or to the canvas.</summary>
		public void FocusElement(Element element, bool intoView = true)
		{
			if (element != null && (!element.Focusable || !element.IsLive || element.Canvas != this))
			{
				return;
			}

			Element old = this._focused;
			this._focused = element;
			// A text box's or key box's own box joins the canvas now (AddHiddenControl: it waits outside while its element hasn't the focus)
			Control hidden = element?.HiddenControl;
			if (hidden != null && element.OwnsHiddenControl)
			{
				this.AttachHiddenControl(element, hidden);
			}

			// The real focus first (a hidden control's, else the canvas's), so the element sees it when told; a hidden box that loses its
			// element's focus gives the real focus back to the canvas, so nothing types into it or captures with it any more
			if (hidden != null && hidden.CanFocus)
			{
				hidden.Focus();
			}
			else if ((element != null || (old?.HiddenControl?.ContainsFocus ?? false)) && this.CanFocus && !this.Focused)
			{
				this.Focus();
			}

			if (!ReferenceEquals(element, old))
			{
				// The box of the element that had the focus leaves the canvas once the real focus left it (its LostFocus committed what was
				// typed); kept for the element, which may take the focus again
				Control left = old?.HiddenControl;
				if (left != null && old.OwnsHiddenControl && this.Controls.Contains(left))
				{
					this.Controls.Remove(left);
				}

				old?.FocusChanged(false);
				element?.FocusChanged(true);
				old?.Invalidate();
				element?.Invalidate();
				for (Element walk = intoView ? element?.Parent : null; walk != null; walk = walk.Parent)
				{
					walk.ShowDescendant(element);
				}

				this.FocusMoved();
				this.SyncTooltip();
			}
		}

		/// <summary>Tab (forward) or Shift+Tab: the next or the previous Tab stop in reading order, round.</summary>
		public void MoveFocus(bool forward)
		{
			IReadOnlyList<Element> stops = this.TabStops;
			if (stops.Count == 0)
			{
				return;
			}

			int at = this._focused == null ? -1 : stops.ToList().IndexOf(this._focused);
			int next = at < 0 ? (forward ? 0 : stops.Count - 1) : (at + (forward ? 1 : -1) + stops.Count) % stops.Count;
			this.FocusElement(stops[next]);
		}

		/// <summary>
		/// A key the canvas acts on (the test seam; the key handlers call it): Tab and Shift+Tab move the focus (a capturing key box takes them), Space acts, Enter acts on a
		/// focused button and is the accept otherwise, Esc ends a drag or is the cancel, the arrows, Home and End move within the focused choice,
		/// list or slider. True when the key was used
		/// </summary>
		public bool PressKey(Keys keyData)
		{
			Keys before = this._pressingKey;
			this._pressingKey = keyData & Keys.KeyCode;
			try
			{
				return this.ActOnKey(keyData);
			}
			finally
			{
				this._pressingKey = before;
			}
		}

		/// <summary>
		/// The key whose press the canvas acts on now (PressKey), or none: an element acting on Space or Enter reads which key it was (the key
		/// box's "×" holds it, so its repeats don't start a capture: the coordinator's F3 of 2026-12-08)
		/// </summary>
		internal Keys PressingKey => this._pressingKey;

		private Keys _pressingKey;

		private bool ActOnKey(Keys keyData)
		{
			Keys key = keyData & Keys.KeyCode;
			bool shift = (keyData & Keys.Shift) == Keys.Shift;
			// Enter, Space and the arrows with Alt or Ctrl held are someone else's keys (Alt+Space is the window menu)
			bool chord = (keyData & (Keys.Control | Keys.Alt)) != Keys.None;
			if (chord && key != Keys.Tab && key != Keys.Escape)
			{
				return false;
			}

			switch (key)
			{
				case Keys.Tab when (keyData & (Keys.Control | Keys.Alt)) == Keys.None:
					// With no Tab stop the key goes on to the window
					if (this.TabStops.Count == 0)
					{
						return false;
					}

					// A key box that captures takes it as its key
					if (this._focused is KeyBoxElement keyBox && keyBox.TakeTab(keyData))
					{
						return true;
					}

					// A key that moves the focus turns its mark on (coordinator, 2026-12-07, F4 and R1): Tab, Shift+Tab, and the arrows,
					// Home and End where they move it; typing, Enter, Esc, Space and a key that only changes a value don't
					this.KeyboardUsed();
					this.MoveFocus(!shift);
					return true;
				case Keys.Escape:
					if (this._drag != null)
					{
						// The press ends with the drag: the next move doesn't start it again, the release drops nothing
						this.CancelDrag();
						this._pressed?.Invalidate();
						this._pressed = null;
						return true;
					}

					if (this._focused is TextFieldElement field && this._escapePressed.TryGetValue(field, out Func<bool> escape) && escape())
					{
						return true;
					}

					if (this._focused != null && this._focused.Cancel())
					{
						return true;
					}

					if (this.CancelAction != null)
					{
						this.CancelAction();
						return true;
					}

					return false;
				case Keys.Enter:
					if (this._focused != null && this._focused.EnterKey())
					{
						return true;
					}

					if (this._focused is ButtonElement || (this._focused?.TakesEnter ?? false) || this.AcceptAction == null)
					{
						if (this._focused == null)
						{
							return false;
						}

						this._focused.Activate();
						return true;
					}

					this.AcceptAction();
					return true;
				case Keys.Space:
					if (this._focused == null)
					{
						return false;
					}

					// A held Space repeats its key-down: it acts once until it is let go, as the browser's button does
					if (this._spaceHeld)
					{
						return true;
					}

					this._spaceHeld = true;
					// An element that acts on Space's release (the side menu) shows it held now
					if (!this._focused.HoldSpace(true))
					{
						this._focused.Activate();
					}

					return true;
				case Keys.Left:
				case Keys.Right:
				case Keys.Up:
				case Keys.Down:
				case Keys.Home:
				case Keys.End:
					Element before = this._focused;
					int? mark = before?.FocusMarkIndex;
					if (before == null || !before.Arrow(key))
					{
						return false;
					}

					// Only where the key moved the focus: to another element (a radio's group) or the element's own mark (a list's row); an
					// arrow at the end, which moves nothing, doesn't
					if (!ReferenceEquals(before, this._focused) || (mark.HasValue && mark != before.FocusMarkIndex))
					{
						this.KeyboardUsed();
					}

					return true;
				default:
					return false;
			}
		}

		protected override bool IsInputKey(Keys keyData)
		{
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Left:
				case Keys.Right:
				case Keys.Up:
				case Keys.Down:
				case Keys.Home:
				case Keys.End:
					return true;
				default:
					return base.IsInputKey(keyData);
			}
		}

		// Tab, Enter and Esc reach the canvas here, from itself and from a hidden text box or key box inside it
		protected override bool ProcessDialogKey(Keys keyData)
		{
			Keys key = keyData & Keys.KeyCode;
			if ((key == Keys.Tab || key == Keys.Enter || key == Keys.Escape) && this.PressKey(keyData))
			{
				return true;
			}

			return base.ProcessDialogKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (!e.Handled && this.PressKey(e.KeyData))
			{
				e.Handled = true;
			}
		}

		/// <summary>A key let go (the test seam; the key handler calls it): Space's release acts on an element that waits for it (the side menu).</summary>
		public bool ReleaseKey(Keys keyData)
		{
			if ((keyData & Keys.KeyCode) != Keys.Space)
			{
				return false;
			}

			this._spaceHeld = false;
			return this._focused != null && this._focused.HoldSpace(false);
		}

		// Space is down: its repeats do nothing (PressKey) until its release
		private bool _spaceHeld;

		protected override void OnKeyUp(KeyEventArgs e)
		{
			base.OnKeyUp(e);
			if (!e.Handled && this.ReleaseKey(e.KeyData))
			{
				e.Handled = true;
			}
		}

		// The real focus reaching the canvas while its focused element has a hidden control (a text box) goes on to that control: a window's
		// first focus, given before it was shown (DialogWindow.TakeFirstFocus in OnLoad), when the control couldn't take it yet (no caret,
		// and typing went nowhere)
		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			Control hidden = this._focused?.HiddenControl;
			if (hidden != null && hidden.CanFocus && !hidden.ContainsFocus)
			{
				hidden.Focus();
			}
		}

		// The window lost the keyboard (Alt+Tab, or the focus went to a hidden text box): a held key's release never comes here, so the focused
		// element lets it go without acting, as the drawing's blur does
		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this._spaceHeld = false;
			this._focused?.LetGoHeldKey();
		}

		/// <summary>
		/// Whether the keyboard is in use: set by a key that moves the focus (Tab, Shift+Tab, and the arrows, Home and End where they move it:
		/// coordinator, 2026-12-07),
		/// cleared by a press of the pointer; typing, Enter, Esc and Space leave it as it is.
		/// The focus's mark is drawn only while it is (Canvas.Focus.cs), the side menu's focus too (the press-animation drawing, 493-494)
		/// </summary>
		public bool FocusVisible { get; private set; }

		/// <summary>
		/// The keyboard is in use (a key the canvas acts on; the test seam calls it to stand for one). Whoever adds a key the canvas acts on
		/// (an access key, a shortcut) calls it too, so the focus's mark shows (the first round's r2 review note)
		/// </summary>
		internal void KeyboardUsed()
		{
			if (!this.FocusVisible)
			{
				this.FocusVisible = true;
				this._focused?.Invalidate();
				this.SyncTooltip();
			}
		}

		internal void PointerUsed()
		{
			if (this.FocusVisible)
			{
				this.FocusVisible = false;
				this._focused?.Invalidate();
				this.SyncTooltip();
			}
		}

		// An element that went out (disabled, hidden or removed) gives up the focus, the hover and the press it held
		internal void ElementDisabled(Element element)
		{
			bool Under(Element e) => e != null && element.Descendants().Contains(e);
			if (Under(this._focused))
			{
				this.FocusElement(null);
			}

			if (Under(this._hovered))
			{
				this.SetHovered(null);
			}

			if (Under(this._pressed))
			{
				this._pressed = null;
			}

			if (Under(this._drag))
			{
				this.CancelDrag();
			}
		}

		// An element went live or out (enabled, disabled, shown, hidden): its own hidden box and each one under it, the only ones it can change,
		// take their element's state, so a box behind a disabled or hidden face can't keep the focus, type or capture
		internal void LiveChanged(Element changed)
		{
			foreach (Element element in changed.Descendants())
			{
				Control control = element.HiddenControl;
				if (control == null)
				{
					continue;
				}

				control.Enabled = element.IsLive;
			}
		}

		internal void ElementRemoved(Element element)
		{
			this.ElementDisabled(element);
			foreach (Element gone in element.Descendants())
			{
				Control hidden = gone.HiddenControl;
				if (hidden != null && this.Controls.Contains(hidden))
				{
					this.Controls.Remove(hidden);
				}

				// Its own text or key box goes with it, joined or waiting outside: a window and a font each, kept until exit before
				// (performance review M3)
				if (hidden != null && gone.OwnsHiddenControl)
				{
					hidden.Dispose();
				}

				this.ForgetAccessible(gone);
			}
		}

		// --- The open drop-down list or button menu ---

		private IPopupOwner _openPopup;

		/// <summary>The drop-down whose list is open, or null.</summary>
		public DropDownElement OpenDropDown => this._openPopup as DropDownElement;

		/// <summary>The element whose popup (a list or a menu) is open, or null.</summary>
		public Element OpenPopupOwner => this._openPopup?.Anchor;

		/// <summary>The scale the window (UseScale) or a test gave the canvas, if one did (a test reads it); null: its window's DPI's.</summary>
		internal float? GivenScale => this._givenScale;

		internal void PopupOpened(IPopupOwner owner)
		{
			if (!ReferenceEquals(this._openPopup, owner))
			{
				this._openPopup?.Close();
			}

			this._openPopup = owner;
			this.WatchDeactivation();
		}

		private Form _watched;

		// The window that owns an open popup: its deactivation closes the popup (point; the browser closes a select list when its window
		// loses the activation)
		internal void WatchDeactivation()
		{
			Form form = this.FindForm();
			if (ReferenceEquals(form, this._watched))
			{
				return;
			}

			if (this._watched != null)
			{
				this._watched.Deactivate -= this.OwnerDeactivated;
			}

			this._watched = form;
			if (form != null)
			{
				form.Deactivate += this.OwnerDeactivated;
			}
		}

		private void OwnerDeactivated(object sender, EventArgs e)
		{
			this.WindowDeactivated();
		}

		/// <summary>The canvas's window lost the activation (the form's Deactivate; the test seam): an open list, menu or search result list closes.</summary>
		internal void WindowDeactivated()
		{
			this._openPopup?.Close();
			foreach (SearchBoxElement search in this.Elements.OfType<SearchBoxElement>())
			{
				search.CloseResults();
			}
		}

		internal void PopupClosed(IPopupOwner owner)
		{
			if (ReferenceEquals(this._openPopup, owner))
			{
				this._openPopup = null;
			}
		}

		// --- The hidden controls ---

		/// <summary>An element's real control joins the canvas (a hidden text box or key box once its element has the focus).</summary>
		internal void AddHiddenControl(Element element, Control control)
		{
			// An element that left its canvas gave its hidden box away (M3): it is not added again (the batch-2 review's note 2)
			if (control.IsDisposed)
			{
				throw new InvalidOperationException(element.Name + ": its hidden control was disposed when it left a canvas; an element removed from a canvas is not added again");
			}

			// Its element's state from the start (LiveChanged tells it each change from here on)
			control.Enabled = element.IsLive;

			// A text box's or key box's own box waits outside the canvas until its element takes the focus (FocusElement): a table's rows
			// kept a child window each, which a scroll moved, a selection repainted and a wizard step made and destroyed again
			if (element.OwnsHiddenControl && !ReferenceEquals(element, this._focused))
			{
				return;
			}

			this.AttachHiddenControl(element, control);
		}

		// The control joins the canvas's controls and is placed, or by the due pass (LayoutHiddenControls)
		private void AttachHiddenControl(Element element, Control control)
		{
			if (!this.Controls.Contains(control))
			{
				this.Controls.Add(control);
				this._attachedHidden[control] = element;
			}

			// A due pass places it when it runs, as LayoutHiddenControls does (M1): reading the element's bounds now would run it (the F1)
			if (this._layoutDue && !this._layingOut)
			{
				return;
			}

			this.PlaceHiddenControl(element, control);
		}

		// Moves under way whose hidden boxes are placed once after them (PlaceHiddenControlsAfter)
		private int _placingHeld;

		/// <summary>
		/// Runs work that moves many elements (a list placing its rows), then places the hidden boxes once: each element's move would place them
		/// all (performance review W5)
		/// </summary>
		internal void PlaceHiddenControlsAfter(Action work)
		{
			this._placingHeld++;
			try
			{
				work();
			}
			finally
			{
				this._placingHeld--;
			}

			this.LayoutHiddenControls();
		}

		private void PlaceHiddenControl(Element element, Control control)
		{
			element.PlaceControl(control, this.ToDevice(element.Bounds), this.EngineScale);
		}

		internal void LayoutHiddenControls()
		{
			// A due pass places them when it runs (M1): reading the elements' bounds now would run it; while many elements move at once they
			// are placed once after (PlaceHiddenControlsAfter)
			if ((this._layoutDue && !this._layingOut) || this._placingHeld > 0)
			{
				return;
			}

			foreach (KeyValuePair<Control, Element> attached in this._attachedHidden)
			{
				this.PlaceHiddenControl(attached.Value, attached.Key);
			}
		}

		protected override void OnDpiChangedAfterParent(EventArgs e)
		{
			base.OnDpiChangedAfterParent(e);
			this.LayOut();
			this.LayoutHiddenControls();
			this.Invalidate();
			this.ScaleChanged?.Invoke(this, EventArgs.Empty);
		}

		/// <summary>The root of the tree: the canvas's background (a press on it moves a borderless window).</summary>
		private sealed class RootElement : Element
		{
			private readonly Canvas _canvas;

			public RootElement(Canvas canvas)
				: base("Root")
			{
				this._canvas = canvas;
				this.OwnerCanvas = canvas;
			}

			public override ElementKind Kind => ElementKind.Box;

			public override bool MovesWindow => this._canvas.MovesWindow;

			public override bool HitTest(PointF point)
			{
				return true;
			}

			public override void Paint(PaintContext context)
			{
				// The canvas fills its background before the elements
			}
		}
	}
}
