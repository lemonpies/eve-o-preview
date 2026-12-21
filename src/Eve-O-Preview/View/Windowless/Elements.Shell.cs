using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The side menu (tokens.md "Nav rail"; README section 6): always open at its drawn width (126), with no minimize or fold control; it never
	/// moves, slides or folds, only its items have the press animation (MenuItemElement). Its items stack from its top (4 px, then each item 30
	/// high with 1 px above and below and 6 px at the sides). Its keyboard is the press-animation drawing's
	/// (shell-side-menu-press-animation.html section 3, 1525-1531, script 2365-2395): one Tab stop; Tab in puts the focus on the open page's
	/// item; Up and Down move only the focus, round at the ends, the page stays; Enter on the focused item opens its page with the press change,
	/// or pulses the open page's item; Space shows the held look while it is down and acts on its release (a key repeat adds nothing); Tab out
	/// leaves the open page's item selected without the focus. The focused item draws the 2 px inset ring and the focus text colour (493-494,
	/// 509) once the keyboard is in use (the drawing's:focus-visible): never after a click
	/// </summary>
	public class SideMenuElement : BoxElement
	{
		public const float MenuWidth = 126f;
		public const float TopPadding = 4f;
		public const float ItemHeight = 30f;
		public const float ItemSideMargin = 6f;
		public const float ItemVerticalMargin = 1f;

		private int _selected = -1;

		public SideMenuElement(string name)
			: base(name)
		{
			this.Fill = Token.NavBack;
			this.RightLine = Token.NavLine;
		}

		/// <summary>Raised when another page is chosen.</summary>
		public event EventHandler SelectionChanged;

		public override ElementKind Kind => ElementKind.SideMenu;

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.PageTabList;

		public IReadOnlyList<MenuItemElement> Items => this.Children.OfType<MenuItemElement>().ToList();

		public override string Value => this._selected >= 0 ? this.Items[this._selected].Text : null;

		public int SelectedIndex
		{
			get => this._selected;
			set
			{
				int index = value < -1 || value >= this.Items.Count ? -1 : value;
				if (index == this._selected)
				{
					return;
				}

				this._selected = index;
				this.Invalidate();
				this.Canvas?.Invalidate();
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>Adds a page's item under the others.</summary>
		public MenuItemElement AddItem(string name, string text, IconName icon)
		{
			MenuItemElement item = this.Add(new MenuItemElement(name, text, icon));
			this.LayoutItems();
			return item;
		}

		public void LayoutItems()
		{
			IReadOnlyList<MenuItemElement> items = this.Items;
			float pitch = ItemHeight + (2 * ItemVerticalMargin);
			for (int i = 0; i < items.Count; i++)
			{
				items[i].Bounds = new RectangleF(this.Bounds.Left + ItemSideMargin, this.Bounds.Top + TopPadding + ItemVerticalMargin + (i * pitch), this.Bounds.Width - (2 * ItemSideMargin), ItemHeight);
			}
		}

		protected override void BoundsChanged()
		{
			this.LayoutItems();
		}

		/// <summary>An item chosen by a click (byKeyboard false) or by Enter, Space or a screen reader: another page opens, or the open one pulses.</summary>
		internal void ItemChosen(MenuItemElement item, bool byKeyboard)
		{
			int index = this.Items.ToList().IndexOf(item);
			if (this._focused >= 0)
			{
				this._focused = index;
			}

			if (index == this._selected)
			{
				item.Pulse(byKeyboard);
				return;
			}

			this.ChooseWithPress(index);
		}

		// The user chose another page (a click, Enter or Space): the two items' press change runs (a page that sets SelectedIndex itself, as
		// when the window opens, draws the selection at once)
		private void ChooseWithPress(int index)
		{
			IReadOnlyList<MenuItemElement> items = this.Items;
			MenuItemElement before = this._selected >= 0 ? items[this._selected] : null;
			this.SelectedIndex = index;
			if (this._selected != index || ReferenceEquals(before, items[index]))
			{
				return;
			}

			before?.PressTo(false);
			items[index].PressTo(true);
		}

		// --- The keyboard ---

		private int _focused = -1;
		private bool _spaceDown;

		/// <summary>The item with the keyboard focus while the menu has it (-1: none).</summary>
		internal int FocusedIndex => this._focused;

		/// <summary>The focused item, if the menu has the focus.</summary>
		internal MenuItemElement FocusedItem => this._focused >= 0 && this._focused < this.Items.Count ? this.Items[this._focused] : null;

		/// <summary>Whether the focused item shows the ring now: the menu has the focus and the keyboard is in use (:focus-visible).</summary>
		internal bool ShowsFocus => this.FocusedItem != null && (this.Canvas?.FocusVisible ?? false) && ReferenceEquals(this.Canvas.FocusedElement, this);

		internal override (RectangleF Bounds, float Radius)? FocusTarget => this.ShowsFocus ? (this.FocusedItem.Bounds, MenuItemElement.ItemRadius) : null;

		internal override bool TakesEnter => true;

		public override void FocusChanged(bool focused)
		{
			// Tab in: the open page's item; out: no item has it, and a held Space lets go without acting (the drawing's blur)
			if (!focused)
			{
				this.LetGoHeldKey();
			}

			this._focused = focused ? this._selected : -1;
			// Its focus mark stands on one of its items: the menu alone is repainted (performance review W8)
			this.Invalidate();
		}

		/// <summary>Enter (and Space's release): the focused item's page opens with the press change; the open page's item pulses.</summary>
		public override void Activate()
		{
			MenuItemElement item = this.FocusedItem ?? (this._selected >= 0 ? this.Items[this._selected] : null);
			if (item != null)
			{
				this.ItemChosen(item, true);
			}
		}

		/// <summary>Space down shows the focused item held (once: a repeat adds nothing); its release acts as Enter does.</summary>
		internal override bool HoldSpace(bool down)
		{
			MenuItemElement item = this.FocusedItem;
			if (item == null)
			{
				return false;
			}

			if (down)
			{
				if (!this._spaceDown)
				{
					this._spaceDown = true;
					item.HoldByKey(true);
				}

				return true;
			}

			if (!this._spaceDown)
			{
				return false;
			}

			this._spaceDown = false;
			item.HoldByKey(false);
			this.Activate();
			return true;
		}

		/// <summary>Up and Down move the focused item.</summary>
		internal override int? FocusMarkIndex => this._focused;

		/// <summary>Up and Down move the focus only, round at the ends (the drawing's script); the page stays.</summary>
		public override bool Arrow(Keys key)
		{
			IReadOnlyList<MenuItemElement> items = this.Items;
			if (items.Count == 0 || (key != Keys.Up && key != Keys.Down))
			{
				return false;
			}

			int step = key == Keys.Down ? 1 : -1;
			int at = this._focused >= 0 ? this._focused : Math.Max(0, this._selected);
			for (int i = 1; i <= items.Count; i++)
			{
				int next = (((at + (step * i)) % items.Count) + items.Count) % items.Count;
				if (items[next].IsLive)
				{
					this.SetFocusedItem(next);
					break;
				}
			}

			return true;
		}

		private void SetFocusedItem(int index)
		{
			this.LetGoHeldKey();
			this._focused = index;
			this.Invalidate();
			// The item the arrows moved to is the focus a screen reader announces (the canvas's GetFocused gives it too: AccessibleFocusOf)
			MenuItemElement item = this.FocusedItem;
			if (item != null)
			{
				this.Canvas?.RaiseAccessible(item, AccessibleEvents.Focus);
			}
		}

		/// <summary>A held Space lets go without acting: the focus moved on or out, or the window lost the keyboard (the drawing's blur).</summary>
		internal override void LetGoHeldKey()
		{
			if (this._spaceDown)
			{
				this._spaceDown = false;
				this.FocusedItem?.HoldByKey(false);
			}
		}
	}

	/// <summary>
	/// One side-menu item (06-profiles.geometry.txt "it", "it.sel", "bar"): 8 px in, its 12 px icon, 8 px, its text; selected: the selected
	/// back (radius 5), the text bold in the selected colour, the icon and the 3 x 18 bar (2 px in, radius 3) in the accent colour
	/// </summary>
	public partial class MenuItemElement : Element
	{
		public const float ItemRadius = 5f;
		public const float LeftPadding = 8f;
		public const float IconSize = 12f;
		public const float IconGap = 8f;
		public const float BarWidth = 3f;
		public const float BarHeight = 18f;
		public const float BarLeft = 2f;
		public const float BarRadius = 3f;

		public MenuItemElement(string name, string text, IconName icon)
			: base(name)
		{
			this.Text = text;
			this.Icon = icon;
		}

		public override ElementKind Kind => ElementKind.MenuItem;

		public override bool TakesPointer => true;

		public IconName Icon { get; }

		public SideMenuElement Menu => this.Parent as SideMenuElement;

		public bool Selected => this.Menu != null ? this.Menu.SelectedIndex >= 0 && ReferenceEquals(this.Menu.Items[this.Menu.SelectedIndex], this) : this.DrawnSelected;

		/// <summary>
		/// An item a record draws outside a side menu (03's specimen .nav-demo): drawn selected where the record draws it so, its text and icon
		/// in the record's own colours where it names them (the demo's icon takes its text's colour), its icon where the record lays it
		/// </summary>
		public bool DrawnSelected { get; set; }

		public Token? DrawnText { get; set; }

		public Token? DrawnIcon { get; set; }

		// Focused follows the menu's focused item whether or not the ring shows (after a click too), so assistive technology finds the item;
		// the ring and the focus text follow ShowsFocus alone. No MenuItem focus look exists, so the drawing does not read it
		protected override ElementStates OwnStates => (this.Selected ? ElementStates.Selected : ElementStates.None) | (this.Menu != null && ReferenceEquals(this.Menu.FocusedItem, this) ? ElementStates.Focused : ElementStates.None);

		/// <summary>Whether this item draws the menu's focus now (the ring and the focus text colour).</summary>
		internal bool ShowsFocus => this.Menu != null && this.Menu.ShowsFocus && ReferenceEquals(this.Menu.FocusedItem, this);

		public override AccessibleRole Role => AccessibleRole.PageTab;

		public override void Click(PointF point)
		{
			if (this.TakeClick())
			{
				this.Menu?.ItemChosen(this, false);
			}
		}

		public override void Activate()
		{
			this.Menu?.ItemChosen(this, true);
		}

		public override void Paint(PaintContext context)
		{
			if (this.PaintPress(context))
			{
				return;
			}

			bool selected = this.Selected;
			RectangleF b = this.Bounds;
			// An item not selected has no back of its own (the menu's): only a state slot's look gives it one
			Token rest = selected ? Token.NavSelectedBack : Token.NavBack;
			(Ink fill, Ink _, Ink text) = Palette.Resolve(ElementKind.MenuItem, selected ? "Selected" : "Plain", this.State, rest, rest, this.ShowsFocus ? Token.NavFocusText : selected ? Token.NavSelectedText : Token.NavText);
			if (selected || fill != rest)
			{
				context.Box(b, ItemRadius, fill, null);
			}

			if (selected)
			{
				RectangleF bar = this.TryPlace("bar", out RectangleF placedBar) ? placedBar : new RectangleF(b.Left + BarLeft, b.Top + ((b.Height - BarHeight) / 2f), BarWidth, BarHeight);
				context.Box(bar, BarRadius, Token.Accent, null);
			}

			RectangleF icon = this.TryPlace("ni", out RectangleF placedIcon) || (this.Menu == null && this.TryPlace("svg", out placedIcon)) ? placedIcon
				: new RectangleF(b.Left + LeftPadding, b.Top + ((b.Height - IconSize) / 2f), IconSize, IconSize);
			context.Icon(this.Icon, icon, this.DrawnIcon ?? (selected ? Token.Accent : Token.NavIcon));
			// the record's text colour at rest; a pointer's state keeps the state's look
			text = this.DrawnText.HasValue && (this.State & (ElementStates.Hovered | ElementStates.Pressed)) == 0 ? this.DrawnText.Value : text;
			if (this.LayoutLines != null)
			{
				LayoutText.Draw(context, this.LayoutLines, text, selected ? FontRole.BodyBold : FontRole.Body);
				return;
			}

			context.Text(this.Text, selected ? FontRole.BodyBold : FontRole.Body, text, new RectangleF(icon.Right + IconGap, b.Top, Math.Max(0f, b.Right - icon.Right - IconGap), b.Height));
		}
	}

	/// <summary>
	/// An old control-based page hosted inside the drawn shell, unchanged, until its own rebuild (README section 6, the transition rule): the
	/// page is a real child control at the element's place and draws itself; the engine draws nothing over it
	/// </summary>
	public class HostElement : Element
	{
		public HostElement(string name, Control page)
			: base(name)
		{
			this.Page = page;
		}

		public override ElementKind Kind => ElementKind.Host;

		public Control Page { get; }

		internal override Control HiddenControl => this.Page;

		// The old page is its window's to keep (it may be hosted again)
		internal override bool OwnsHiddenControl => false;

		public override AccessibleRole Role => AccessibleRole.Client;

		internal override void JoinedCanvas(Canvas canvas)
		{
			canvas.AddHiddenControl(this, this.Page);
			this.Page.Visible = this.IsShown;
		}

		public override void Paint(PaintContext context)
		{
			// The page draws itself
		}
	}
}
