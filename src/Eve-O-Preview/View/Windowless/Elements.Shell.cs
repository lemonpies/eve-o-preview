using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The side menu (tokens.md "Nav rail"; README section 6): always open at its drawn width (126), with no minimize or fold control; it
	/// never moves, slides or folds, only its items have the press animation (MenuItemElement). Its items stack from its top (4 px, then each
	/// item 30 high with 1 px above and below and 6 px at the sides); one Tab stop, the arrow keys, Home and End choose the page, as a click
	/// does; Space or Enter plays the selected item's pulse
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

		internal void ItemChosen(MenuItemElement item)
		{
			int index = this.Items.ToList().IndexOf(item);
			if (index == this._selected)
			{
				item.Pulse();
				return;
			}

			this.ChooseWithPress(index);
		}

		// The user chose another page (a click or an arrow key): the two items' press change runs (a page that sets SelectedIndex itself, as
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

		/// <summary>Space or Enter on the menu: the selected item's pulse (its page is the one shown).</summary>
		public override void Activate()
		{
			if (this._selected >= 0)
			{
				this.Items[this._selected].Pulse();
			}
		}

		public override bool Arrow(Keys key)
		{
			int count = this.Items.Count;
			if (count == 0)
			{
				return false;
			}

			if (key != Keys.Up && key != Keys.Down && key != Keys.Home && key != Keys.End)
			{
				return false;
			}

			int next = ListBoxElement.ArrowTarget(this.Items.Select(i => i.IsLive).ToList(), this._selected, key);
			if (next >= 0)
			{
				this.ChooseWithPress(next);
			}

			return true;
		}
	}

	/// <summary>
	/// One side-menu item (05-profiles.geometry.txt "it", "it sel", "bar"): 8 px in, its 12 px icon, 8 px, its text; selected: the selected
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

		public bool Selected => this.Menu != null && this.Menu.SelectedIndex >= 0 && ReferenceEquals(this.Menu.Items[this.Menu.SelectedIndex], this);

		protected override ElementStates OwnStates => this.Selected ? ElementStates.Selected : ElementStates.None;

		public override AccessibleRole Role => AccessibleRole.PageTab;

		public override void Click(PointF point)
		{
			this.Menu?.ItemChosen(this);
		}

		public override void Activate()
		{
			this.Menu?.ItemChosen(this);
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
			(Token fill, Token _, Token text) = Palette.Resolve(ElementKind.MenuItem, this.State, rest, rest, selected ? Token.NavSelectedText : Token.NavText);
			if (selected || fill != rest)
			{
				context.Box(b, ItemRadius, fill, null);
			}

			if (selected)
			{
				RectangleF bar = this.TryPlace("bar", out RectangleF placedBar) ? placedBar : new RectangleF(b.Left + BarLeft, b.Top + ((b.Height - BarHeight) / 2f), BarWidth, BarHeight);
				context.Box(bar, BarRadius, Token.Accent, null);
			}

			RectangleF icon = this.TryPlace("ni", out RectangleF placedIcon) ? placedIcon : new RectangleF(b.Left + LeftPadding, b.Top + ((b.Height - IconSize) / 2f), IconSize, IconSize);
			context.Icon(this.Icon, icon, selected ? Token.Accent : Token.NavIcon);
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
