using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>What an element is: its look, its keyboard behaviour and its role for a screen reader follow from it.</summary>
	public enum ElementKind
	{
		Box,
		Label,
		Icon,
		Separator,
		Pill,
		Swatch,
		Button,
		TextField,
		KeyBox,
		DropDown,
		ListBox,
		ListRow,
		SideMenu,
		MenuItem,
		CheckBox,
		Slider,
		Segmented,
		TabStrip,
		Chip,
		ColorTile,
		NumberBox,
		Toggle,
		Radio,
		Accordion,
		// The pickers' parts: a window's own body, the colour field, the hue bar, a preset tile, the font picker's list
		CustomBody,
		ColorField,
		HueBar,
		ColorPreset,
		// A status marker's slot with its corner marks (02 .mk-slot; step 3)
		MarkerSlot,
		// An inline link run in a label's text (08's support line)
		Link,
	}

	/// <summary>The states an element can be in (README section 6; the test seam and the accessibility tree read them).</summary>
	[Flags]
	public enum ElementStates
	{
		None = 0,
		Disabled = 1,
		Hovered = 2,
		Pressed = 4,
		Focused = 8,
		Selected = 16,
		Capturing = 32,
		Open = 64,
		Dragging = 128,
		// A user-data text the layout cut with "…" (README section 2): its full text shows on hover
		Cut = 256,
		// A ticked check box, a chip that is on
		Checked = 512,
	}

	/// <summary>
	/// One drawn element of a windowless window (README section 6): data, not a child control. Its bounds are logical px at 100 %, in the
	/// canvas's coordinates (the page's layout data puts them there); it paints itself whole in the canvas's paint path, and its children
	/// paint after it, in their order, which is also the reading order of Tab and of a screen reader (the mock-up's own document order)
	/// </summary>
	public abstract class Element
	{
		private readonly List<Element> _children = new List<Element>();

		private bool _positionedFlag;
		private string _text = string.Empty;
		private bool _enabled = true;
		private bool _visible = true;
		private (float Dark, float Light) _opacity = (1f, 1f);
		private RectangleF _bounds;
		private IReadOnlyList<Layout.LayoutLine> _layoutLines;

		protected Element(string name)
		{
			this.Name = name ?? string.Empty;
		}

		/// <summary>The element's name: the test seam and the page's code find it by this.</summary>
		public string Name { get; }

		public abstract ElementKind Kind { get; }

		/// <summary>The bounds in logical px (100 %), in the canvas's coordinates.</summary>
		public RectangleF Bounds
		{
			// A layout that is due runs before what it gives an element is read: its bounds, text, lines and places (Canvas.LayOut,
			// performance review M1)
			get
			{
				this.Canvas?.FlushLayout();
				return this._bounds;
			}

			set
			{
				this._bounds = value;
				this.BoundsChanged();
				this.Invalidate();
			}
		}

		/// <summary>The text the element shows, in the current language (empty for an element without one).</summary>
		public string Text
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._text;
			}

			set
			{
				this._text = value ?? string.Empty;
				this.Invalidate();
			}
		}

		/// <summary>
		/// The text a layout gives the element in the canvas's language, at every layout (Canvas.LayOut): its Text; a text box built with its
		/// placeholder and a key box's unset words take it too, so a change of language reaches them (E13)
		/// </summary>
		internal virtual void TakeLayoutText(string text)
		{
			this.Text = text;
		}

		/// <summary>A layout pass has given the element and everything under it their places (a scrolling body puts its scroll back on).</summary>
		internal virtual void LaidOut()
		{
		}

		/// <summary>The keyboard focus came to an element under this one: a scrolling body scrolls it into view.</summary>
		internal virtual void ShowDescendant(Element element)
		{
		}

		/// <summary>Whether a press on the canvas off the focused element, where nothing else takes the focus, takes the focus off it (the search box).</summary>
		internal virtual bool LeavesOnPressElsewhere => false;

		/// <summary>Whether the element's focus mark shows whenever it has the focus, by the pointer too (a text box), not only while the keyboard is in use.</summary>
		internal virtual bool RingWhenFocused => false;

		/// <summary>The texts of the parts a kind draws beside its own text, in the canvas's language, at every layout (a section's value).</summary>
		internal virtual void TakeLayoutParts(IReadOnlyList<string> texts)
		{
		}

		/// <summary>
		/// The name a screen reader says for an element that shows only an icon (README section 6: under the Locale rule, never shown); an
		/// element with text is named by its text
		/// </summary>
		public string ScreenReaderName { get; set; }

		/// <summary>
		/// The lines the layout gave the element's text (PageFromData's elements, laid out by the canvas), or null where no layout gave any:
		/// then the kind places its text itself
		/// </summary>
		public IReadOnlyList<Layout.LayoutLine> LayoutLines
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._layoutLines;
			}

			set
			{
				this._layoutLines = value;
				this.Invalidate();
			}
		}

		/// <summary>A kind that draws several texts (a segmented bar's options, a tab strip's tabs): each part's lines, in order.</summary>
		public IReadOnlyList<IReadOnlyList<Layout.LayoutLine>> PartLines
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._partLines;
			}

			set => this._partLines = value;
		}

		private IReadOnlyList<IReadOnlyList<Layout.LayoutLine>> _partLines;

		/// <summary>
		/// Each part's box as the layout lays it (a tab strip's tabs), in order, beside PartLines; empty where the layout gave a part none, null
		/// where no layout gave any. A narrower language's part keeps English's width there: English is the layout's floor
		/// </summary>
		public IReadOnlyList<RectangleF> PartBoxes
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._partBoxes;
			}

			set => this._partBoxes = value;
		}

		private IReadOnlyList<RectangleF> _partBoxes;

		/// <summary>The places the layout gave the parts a kind draws itself (its icon, arrow, dot or bar), by the mock-up's class or tag.</summary>
		public IReadOnlyDictionary<string, RectangleF> LayoutPlaces
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._layoutPlaces;
			}

			set => this._layoutPlaces = value;
		}

		private IReadOnlyDictionary<string, RectangleF> _layoutPlaces;

		/// <summary>A part's place from the layout, if it gave one.</summary>
		internal bool TryPlace(string part, out RectangleF place)
		{
			place = RectangleF.Empty;
			return this.LayoutPlaces != null && this.LayoutPlaces.TryGetValue(part, out place);
		}

		/// <summary>
		/// Moves what the layout gave the element (its lines, its parts' lines and places) by an offset in logical px, as MoveTo moves its bounds:
		/// MoveTo calls it for every element it moves (a list's rows, a scrolled body's children, 02's Dummy canvas parts). Read without a
		/// layout: it runs in LaidOut
		/// </summary>
		internal void ShiftLaidOut(float dx, float dy)
		{
			this._layoutLines = Element.Shifted(this._layoutLines, dx, dy);
			this._partLines = this._partLines?.Select(lines => Element.Shifted(lines, dx, dy)).ToList();
			this._layoutPlaces = this._layoutPlaces?.ToDictionary(p => p.Key, p => new RectangleF(p.Value.X + dx, p.Value.Y + dy, p.Value.Width, p.Value.Height));
		}

		// Copies of laid-out lines moved by an offset (the pass's own lines stay as they were)
		private static IReadOnlyList<Layout.LayoutLine> Shifted(IReadOnlyList<Layout.LayoutLine> lines, float dx, float dy)
		{
			return lines?.Select(line =>
			{
				Layout.LayoutLine moved = new Layout.LayoutLine { Top = line.Top + dy, Height = line.Height, Width = line.Width };
				moved.Runs.AddRange(line.Runs.Select(run => new Layout.LayoutRun
				{
					Text = run.Text,
					Role = run.Role,
					Element = run.Element,
					X = run.X + dx,
					Width = run.Width,
					TextInset = run.TextInset,
					TextInsetEnd = run.TextInsetEnd,
					Underline = run.Underline,
				}));
				return moved;
			}).ToList();
		}

		/// <summary>What the element holds (a text box's text, a key, the chosen item), or null.</summary>
		public virtual string Value => null;

		public bool Enabled
		{
			get => this._enabled;
			set
			{
				if (this._enabled == value)
				{
					return;
				}

				this._enabled = value;
				if (!value)
				{
					this.Canvas?.ElementDisabled(this);
				}

				this.EnabledChanged();
				this.Canvas?.LiveChanged(this);
				this.Invalidate();
			}
		}

		public bool Visible
		{
			get => this._visible;
			set
			{
				if (this._visible == value)
				{
					return;
				}

				this._visible = value;
				if (!value)
				{
					this.Canvas?.ElementDisabled(this);
				}

				this.Canvas?.LiveChanged(this);
				// An element laid out from layout data gives up its room while hidden and takes it back when shown (Canvas.HiddenNodes)
				this.Canvas?.LinkedVisibilityChanged(this);
				this.Canvas?.Invalidate();
			}
		}

		/// <summary>
		/// How opaque the element is drawn, with its children, in the dark and the light theme (the record's opacity,: 02's dimmed swatches
		/// at 0.68 and 0.65, a disabled combo's swatch at 0.35); 1 in both where it isn't see-through. The drawing's value for the state it
		/// draws: a page that changes the element's state sets the opacity that state draws (Canvas.PaintSeeThrough)
		/// </summary>
		public (float Dark, float Light) Opacity
		{
			get => this._opacity;
			set
			{
				this._opacity = value;
				this.Invalidate();
			}
		}

		/// <summary>The opacity in a theme.</summary>
		internal float OpacityIn(Theme theme) => theme == Theme.Light ? this._opacity.Light : this._opacity.Dark;

		/// <summary>Enabled and visible, and so are all its parents.</summary>
		public bool IsLive
		{
			get
			{
				for (Element walk = this; walk != null; walk = walk.Parent)
				{
					if (!walk._enabled || !walk._visible)
					{
						return false;
					}
				}

				return true;
			}
		}

		public bool IsShown
		{
			get
			{
				for (Element walk = this; walk != null; walk = walk.Parent)
				{
					if (!walk._visible)
					{
						return false;
					}
				}

				return true;
			}
		}

		public Element Parent { get; private set; }

		public IReadOnlyList<Element> Children => this._children;

		/// <summary>The canvas the element is drawn on, or null before it is in one.</summary>
		public Canvas Canvas
		{
			get
			{
				Element root = this;
				while (root.Parent != null)
				{
					root = root.Parent;
				}

				return root.OwnerCanvas;
			}
		}

		// Set on the root element only
		internal Canvas OwnerCanvas { get; set; }

		/// <summary>Whether the element takes the keyboard focus (a Tab stop) when it is live: a disabled element is never one (README section 6).</summary>
		public virtual bool Focusable => false;

		/// <summary>
		/// Whether a press, a click, a double-click and a drag act on the element itself; a press on an element that doesn't (a row's text, swatch
		/// or pill) acts on the nearest one above it that does
		/// </summary>
		public virtual bool TakesPointer => this.Focusable || this.Draggable;

		/// <summary>Whether a press on the element and a drag from it move the borderless window (README section 6: the background).</summary>
		public virtual bool MovesWindow => false;

		/// <summary>The pointer's shape while it is over the element (a link's hand), or null: the canvas's default arrow.</summary>
		internal virtual Cursor PointerCursor => null;

		/// <summary>Whether the element can be dragged (a row the mock-up draws a drag for); a page sets it.</summary>
		public bool Draggable { get; set; }

		/// <summary>
		/// The element's own states beside the canvas's (hover, press, focus): selected, capturing, open, cut. The test seam and the accessibility
		/// tree read State, which adds the canvas's
		/// </summary>
		protected virtual ElementStates OwnStates => ElementStates.None;

		public ElementStates State
		{
			get
			{
				ElementStates states = this.OwnStates;
				if (!this.IsLive)
				{
					states |= ElementStates.Disabled;
				}

				Canvas canvas = this.Canvas;
				if (canvas != null)
				{
					states |= canvas.StatesOf(this);
				}

				return states | this.ShownStates;
			}
		}

		/// <summary>
		/// States the element shows as if the pointer or the keyboard gave them (Hovered, Pressed, Focused): the test seam of stills, the layout
		/// tools' pictures of a state a mock-up draws (E15). EVE-O never sets it; the focus mark itself is the canvas's (FocusVisible)
		/// </summary>
		internal ElementStates ShownStates { get; set; }

		/// <summary>The box-shadow the layout data gives it (E21), painted by the canvas; null: none.</summary>
		public BoxShadow Shadow { get; set; }

		/// <summary>The role a screen reader announces.</summary>
		public virtual AccessibleRole Role => AccessibleRole.Grouping;

		/// <summary>
		/// The name a screen reader says: the screen-reader name, else the text, else, for a kind named by what it draws inside, the texts of
		/// its label children (ContentName)
		/// </summary>
		public virtual string AccessibleNameText => !string.IsNullOrEmpty(this.ScreenReaderName) ? this.ScreenReaderName
			: !string.IsNullOrEmpty(this.Text) || !this.NamedByContent ? this.Text
			: this.ContentName();

		/// <summary>
		/// Whether its name is what it draws inside when it has no text of its own: a check box, radio, switch, list row or button the records
		/// build with its label as a child (01's .ck, 01's .hk-row with .hk-lbl, 02's .tgl-wrap), as WAI-ARIA names those roles from content.
		/// A text box, number box, key box, slider or list is named by a label beside it instead, which is the page's to give (ScreenReaderName)
		/// </summary>
		protected virtual bool NamedByContent => false;

		// The texts its shown children draw, in order, a space between; an acting child (a list row's key box or button) is left out with what
		// it holds, as it has a name of its own
		private string ContentName()
		{
			List<string> texts = new List<string>();
			Element.AddContent(this, texts);
			return string.Join(" ", texts);
		}

		private static void AddContent(Element parent, List<string> texts)
		{
			foreach (Element child in parent.Children)
			{
				if (!child.IsShown || child.TakesPointer)
				{
					continue;
				}

				if (!string.IsNullOrEmpty(child.Text))
				{
					texts.Add(child.Text);
				}

				Element.AddContent(child, texts);
			}
		}

		public T Add<T>(T child) where T : Element
		{
			if (child.Parent != null)
			{
				throw new InvalidOperationException($"{child.Name} is already in {child.Parent.Name}");
			}

			child.Parent = this;
			this._children.Add(child);
			this.ChildrenChanged();
			this.Canvas?.PositionedChanged();
			child.Attached();
			this.Canvas?.Invalidate();
			return child;
		}

		public void Remove(Element child)
		{
			int index = this._children.IndexOf(child);
			if (this._children.Remove(child))
			{
				this.ChildrenChanged();
				this.Canvas?.PositionedChanged();
				this.Canvas?.ElementRemoved(child);
				child.DetachSubtree();
				child.Parent = null;
				this.ChildRemoved(child, index);
				this.Canvas?.Invalidate();
			}
		}

		/// <summary>The children or their order changed (a list's cached rows go: performance review W5).</summary>
		protected virtual void ChildrenChanged()
		{
		}

		/// <summary>A child left the element; index: where it stood among the children (a list keeps its selection right).</summary>
		protected virtual void ChildRemoved(Element child, int index)
		{
		}

		/// <summary>
		/// Where the element stands in its view's document (the record's elements depth first), where it was built from one: a positioned
		/// element is added after its siblings, as it is painted over them (PageFromData.InPaintOrder), and still read in its place (InReadingOrder);
		/// null for an element the engine adds itself, read after its built siblings
		/// </summary>
		internal int? DocumentIndex { get; set; }

		/// <summary>
		/// Placed out of the flow (the record's position: absolute): painted over the canvas's in-flow elements and reached by the pointer
		/// first (Canvas.Positioned.cs)
		/// </summary>
		internal bool Positioned
		{
			get => this._positionedFlag;
			set
			{
				this._positionedFlag = value;
				this.Canvas?.PositionedChanged();
			}
		}

		/// <summary>
		/// The element and every element under it in reading order: depth first, each element's children in their document order
		/// (DocumentIndex), not their paint order (the top bar's search results popup before the side menu, shell-top-bar-search)
		/// </summary>
		internal IEnumerable<Element> InReadingOrder()
		{
			yield return this;
			foreach (Element child in this._children.OrderBy(c => c.DocumentIndex ?? int.MaxValue))
			{
				foreach (Element below in child.InReadingOrder())
				{
					yield return below;
				}
			}
		}

		/// <summary>The element and every element under it, in reading order (depth first).</summary>
		public IEnumerable<Element> Descendants()
		{
			yield return this;
			foreach (Element child in this._children)
			{
				foreach (Element below in child.Descendants())
				{
					yield return below;
				}
			}
		}

		/// <summary>The element of this name under this one (this one included), or null.</summary>
		public Element Find(string name)
		{
			foreach (Element element in this.Descendants())
			{
				if (element.Name == name)
				{
					return element;
				}
			}

			return null;
		}

		/// <summary>Repaints the element's place on its canvas.</summary>
		public void Invalidate()
		{
			this.Canvas?.InvalidateElement(this);
		}

		/// <summary>Whether a point (logical px) is on the element.</summary>
		public virtual bool HitTest(PointF point)
		{
			return this._bounds.Contains(point);
		}

		/// <summary>Draws the element whole (its children draw after it).</summary>
		public abstract void Paint(PaintContext context);

		/// <summary>A click on the live element (a press and a release on it with the left button).</summary>
		public virtual void Click(PointF point)
		{
		}

		/// <summary>A double-click on the live element.</summary>
		public virtual void DoubleClick(PointF point)
		{
		}

		/// <summary>A press on the live element, before the click.</summary>
		public virtual void PointerDown(PointF point, MouseButtons button, bool shift)
		{
		}

		/// <summary>The button pressed on the element was released, wherever the pointer is (before the click, if it is one).</summary>
		public virtual void PointerReleased()
		{
		}

		/// <summary>The pointer moved over the hovered element with no button held (a part of it with a look of its own: a list's thumb).</summary>
		public virtual void PointerHover(PointF point)
		{
		}

		/// <summary>The element became the hovered one (true) or stopped being it, its Hovered state already the new one (a side menu item fades its hover).</summary>
		internal virtual void HoverChanged(bool hovered)
		{
		}

		/// <summary>A move with a button held after a press on the element.</summary>
		public virtual void PointerDrag(PointF point, MouseButtons button)
		{
		}

		/// <summary>Space or Enter on the focused element (README section 6: they act).</summary>
		public virtual void Activate()
		{
		}

		/// <summary>An arrow key (or Home, End) on the focused element: true when it moved within a choice, list or slider.</summary>
		public virtual bool Arrow(Keys key)
		{
			return false;
		}

		/// <summary>The wheel over the element: true when it scrolled.</summary>
		public virtual bool Wheel(int delta)
		{
			return false;
		}

		/// <summary>The element got or lost the keyboard focus.</summary>
		public virtual void FocusChanged(bool focused)
		{
		}

		/// <summary>Esc on the focused element: true when it closed something of its own (an open list).</summary>
		public virtual bool Cancel()
		{
			return false;
		}

		/// <summary>Whether the element's children are drawn only inside its bounds (a list whose rows scroll).</summary>
		public virtual bool ClipsChildren => false;

		/// <summary>
		/// Paints its children itself, in its own order and places, inside the clip the canvas set (02's Dummy canvas: its parts where their cells
		/// put them, and a drag's looks between them; NineCellElement): true when it did, false to leave them to the canvas
		/// </summary>
		internal virtual bool PaintChildren(PaintContext context, Rectangle clip) => false;

		/// <summary>Paints over its children, inside the clip they were painted in (a collapsed table's cell borders: BoxElement.CollapsedBorders).</summary>
		internal virtual void PaintAfterChildren(PaintContext context)
		{
		}

		/// <summary>The radius of the rounded inside its children are clipped to (a list box's 6: the mock-up's overflow hidden with radius), 0 square.</summary>
		internal virtual float ClipRadius => 0f;

		/// <summary>The radius its children are clipped to in a paint: ClipRadius, but square for the window's own box where DWM rounds the window.</summary>
		internal virtual float ClipRadiusIn(PaintContext context) => this.ClipRadius;

		/// <summary>
		/// Whether its children are clipped a hairline inside its bounds, inside its 1 px border, when it clips them: false for a box with no
		/// border whose child draws on its edge (02's dashed-host canvas, whose svg outline is its outermost px; NineCellElement)
		/// </summary>
		internal virtual bool ClipsInsideHairline => true;

		/// <summary>
		/// Where the keyboard focus's mark goes while the element has the focus (logical px), and the corner radius of what it follows; null
		/// where no drawing gives this element's focus a look (StateSlot.KeyboardFocus says which ring a kind draws)
		/// </summary>
		internal virtual (RectangleF Bounds, float Radius)? FocusTarget => null;

		/// <summary>What a repaint of the element covers (logical px): its bounds, or more where its focus's mark goes round another box.</summary>
		internal virtual RectangleF RepaintBounds => this.Bounds;

		/// <summary>Whether Enter acts on the focused element rather than being the dialog's accept (a button, the side menu).</summary>
		internal virtual bool TakesEnter => false;

		/// <summary>
		/// Where the element's focus mark stands among its entries, for an element whose arrows (Home, End) move it: a list's row, a segmented
		/// bar's or a tab strip's choice, the side menu's item; null for one whose keys only change a value (a slider, a number box, a drop-down).
		/// An arrow turns the mark on only when this changes (coordinator, 2026-12-07, reviews R1 and F2)
		/// </summary>
		internal virtual int? FocusMarkIndex => null;

		/// <summary>
		/// Enter on the focused element where Enter alone acts and Space doesn't (a list's selected row): true when it acted; false lets Enter
		/// go on as usual (the dialog's accept)
		/// </summary>
		internal virtual bool EnterKey()
		{
			return false;
		}

		/// <summary>Space down (true) or up: true when the element acts on Space's release and took this (the side menu); false: Space acts on its press.</summary>
		internal virtual bool HoldSpace(bool down)
		{
			return false;
		}

		/// <summary>The keyboard went elsewhere while a key was held (the side menu's Space): the held look ends without acting.</summary>
		internal virtual void LetGoHeldKey()
		{
		}

		/// <summary>
		/// Moves the element and everything under it so its bounds become target (a row a list lays out), with what the layout gave each of them
		/// (its lines, parts' lines and places: ShiftLaidOut), so a moved box paints its text where it now stands (E5: the Add to group list's
		/// second section row painted its text where the pass had put it)
		/// </summary>
		public void MoveTo(RectangleF target)
		{
			this.MoveTo(target, true);
		}

		/// <summary>
		/// MoveTo, the canvas's real controls put in place after it (layoutHidden) or not: a body moving all its children at once places them
		/// once after the last (ScrollBoxElement.ScrollTo)
		/// </summary>
		internal void MoveTo(RectangleF target, bool layoutHidden)
		{
			float dx = target.X - this._bounds.X;
			float dy = target.Y - this._bounds.Y;
			bool shifts = dx != 0f || dy != 0f;
			// Every element moves first; only then each one lays out what it holds (a list its rows), on bounds that are all in place, so
			// nothing is moved twice
			List<Element> moving = this.Descendants().ToList();
			foreach (Element element in moving)
			{
				RectangleF moved = element._bounds;
				moved.Offset(dx, dy);
				if (ReferenceEquals(element, this))
				{
					moved.Size = target.Size;
				}

				element._bounds = moved;
				if (shifts)
				{
					element.ShiftLaidOut(dx, dy);
				}
			}

			foreach (Element element in moving)
			{
				element.BoundsChanged();
			}

			if (layoutHidden)
			{
				this.Canvas?.LayoutHiddenControls();
			}
		}

		/// <summary>Puts a child at another place in the order (its reading order and its place in a list).</summary>
		protected void MoveChild(Element child, int index)
		{
			if (this._children.Remove(child))
			{
				this._children.Insert(Math.Max(0, Math.Min(index, this._children.Count)), child);
				this.ChildrenChanged();
				this.Canvas?.PositionedChanged();
			}
		}

		/// <summary>Whether a drag of another element may be dropped here at a point (a valid place, README section 6).</summary>
		public virtual bool AcceptsDrop(Element dragged, PointF point)
		{
			return this.DropTable?.Accepts(dragged, point) ?? false;
		}

		/// <summary>A drag dropped on a valid place: the element moves the dragged one there.</summary>
		public virtual void Drop(Element dragged, PointF point)
		{
			this.DropTable?.Drop(dragged, point);
		}

		/// <summary>
		/// The table whose frame the element is, which takes the drops on it (its rows reordered by drag, rows taken from a list: .1; asked
		/// directly); null: none
		/// </summary>
		internal TableRows DropTable { get; set; }

		/// <summary>The real control behind the element, if it has one (a text box's, a key box's).</summary>
		internal virtual Control HiddenControl => null;

		/// <summary>Whether the hidden control is the element's own, disposed with it (a text box's, a key box's).</summary>
		internal virtual bool OwnsHiddenControl => this.HiddenControl != null;

		/// <summary>
		/// The element and everything under it leave the canvas: each stops what runs for it (a caret's or a press's timer, a popup), not only
		/// the element removed (performance review M3)
		/// </summary>
		internal void DetachSubtree()
		{
			foreach (Element gone in this.Descendants().ToList())
			{
				gone.Detached();
			}
		}

		/// <summary>Puts the element's real control in place, the element's bounds in device px at a scale (default: the whole bounds).</summary>
		internal virtual void PlaceControl(Control control, Rectangle device, float scale)
		{
			Element.PlaceAt(control, device);
		}

		/// <summary>A real control put at its bounds; one already there is left alone (no window move for a box that didn't move).</summary>
		internal static void PlaceAt(Control control, Rectangle bounds)
		{
			if (control.Bounds != bounds)
			{
				control.Bounds = bounds;
			}
		}

		protected virtual void Attached()
		{
			Canvas canvas = this.Canvas;
			if (canvas != null)
			{
				foreach (Element element in this.Descendants())
				{
					element.JoinedCanvas(canvas);
				}
			}
		}

		protected virtual void Detached()
		{
		}

		/// <summary>The element came onto a canvas (a page added it, or its tree was put on one).</summary>
		internal virtual void JoinedCanvas(Canvas canvas)
		{
		}

		protected virtual void BoundsChanged()
		{
		}

		protected virtual void EnabledChanged()
		{
		}

		public override string ToString()
		{
			return $"{this.Kind} {this.Name}";
		}
	}
}
