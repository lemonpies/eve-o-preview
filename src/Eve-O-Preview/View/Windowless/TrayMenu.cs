using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>An item of the tray icon's menu: a row with its text (ticked or not, with a submenu or not), or a separator.</summary>
	public sealed class TrayMenuItem
	{
		public TrayMenuItem(string id, string text, IReadOnlyList<TrayMenuItem> submenu = null)
		{
			this.Id = id;
			this.Text = text;
			this.Submenu = submenu;
		}

		private TrayMenuItem()
		{
			this.IsSeparator = true;
		}

		public static TrayMenuItem Separator() => new TrayMenuItem();

		/// <summary>What the item is to its page (the profile's name, "settings"): the page acts on it.</summary>
		public string Id { get; }

		public string Text { get; }

		/// <summary>Ticked (.chk alone: "Hide all previews", "Hotkeys on", the active profile).</summary>
		public bool Ticked { get; set; }

		/// <summary>The text is user data (a profile's name): cut with "…" past TrayMenuElement.NameCap, its full text on hover.</summary>
		public bool UserData { get; set; }

		public IReadOnlyList<TrayMenuItem> Submenu { get; }

		public bool IsSeparator { get; }
	}

	/// <summary>
	/// The tray icon's menu as drawn (shell-tray-icon-menu.html H1, the coordinator's rules in its note at 97 and 305; step 6): 00's .dd-popup
	/// (1 px border, radius 6, the 2 px shadow drawn by its window), 2 px above and below its rows, 24 px rows with a 20 px tick gutter shared
	/// by every row and 8 px on the right, the tick alone for a ticked row (6 px in, 10 px), a submenu's chevron (12 px after a 6 px gap, 10
	/// px), a separator of 1 px with 3 px above and below and 6 px at its ends. As wide as its widest row, no minimum; a name past 320 px is
	/// cut. Hover and pressed are 00's (.dd-item.hov 757, .prow.prs 433). Keys as in our lists: Up and Down (round), Right opens a submenu and
	/// takes the keys into it, Left gives them back, Enter chooses, Esc closes; the pointer on a row highlights it and opens its submenu (my
	/// proposal Q4)
	/// </summary>
	public sealed class TrayMenuElement : Element
	{
		public const float RowHeight = 24f;
		public const float ListPadding = 2f;
		public const float Border = 1f;
		public const float Radius = 6f;
		public const float Gutter = 20f;
		public const float RightPadding = 8f;
		public const float TickLeft = 6f;
		public const float TickSize = 10f;
		public const float ArrowGap = 6f;
		public const float ArrowPadding = 12f;
		public const float ArrowSize = 10f;
		public const float SeparatorMarginY = 3f;
		public const float SeparatorMarginX = 6f;
		public const float NameCap = 320f;

		private readonly List<TrayMenuRowElement> _rows = new List<TrayMenuRowElement>();
		private int _highlighted = -1;

		public TrayMenuElement(string name, IReadOnlyList<TrayMenuItem> items, string language)
			: base(name)
		{
			this.Items = items;
			SizeF size = TrayMenuElement.Need(items, language);
			this.Bounds = new RectangleF(0f, 0f, size.Width, size.Height);
			float top = Border + ListPadding;
			for (int i = 0; i < items.Count; i++)
			{
				float height = items[i].IsSeparator ? 1f + (2f * SeparatorMarginY) : RowHeight;
				TrayMenuRowElement row = this.Add(new TrayMenuRowElement(this, i, items[i]));
				row.Bounds = new RectangleF(Border, top, size.Width - (2f * Border), height);
				this._rows.Add(row);
				top += height;
			}
		}

		/// <summary>A row was chosen (a click, Enter): the page acts on its item; a row with a submenu opens it instead.</summary>
		public event EventHandler<TrayMenuItem> Chosen;

		/// <summary>A row's submenu should open (the pointer on it, Right, Enter); keys: the keys go into it (Right, Enter).</summary>
		public event EventHandler<(int Index, bool Keys)> SubmenuWanted;

		/// <summary>Esc in the menu (its window closes), or Left in a submenu holding the keys (it gives them back).</summary>
		public event EventHandler Closing;

		/// <summary>The pointer or the keys moved to another row: an open submenu closes.</summary>
		public event EventHandler SubmenuLeft;

		public IReadOnlyList<TrayMenuItem> Items { get; }

		public IReadOnlyList<Element> Rows => this._rows;

		public override ElementKind Kind => ElementKind.ListBox;

		public override AccessibleRole Role => AccessibleRole.MenuPopup;

		public override bool Focusable => true;

		internal override bool TakesEnter => true;

		/// <summary>The highlighted row, or -1: hovered, or reached by Up and Down.</summary>
		public int Highlighted
		{
			get => this._highlighted;
			set
			{
				int next = value >= 0 && value < this.Items.Count && !this.Items[value].IsSeparator ? value : -1;
				if (next != this._highlighted)
				{
					this._highlighted = next;
					this.Invalidate();
					// The highlighted row is the focus and the selection a screen reader announces (Up and Down, or the pointer)
					if (next >= 0)
					{
						this.Canvas?.RaiseAccessible(this._rows[next], AccessibleEvents.Focus);
						this.Canvas?.RaiseAccessible(this._rows[next], AccessibleEvents.Selection);
					}
				}
			}
		}

		/// <summary>The submenu holding the keys while it is open (its window opens it; Right put the keys there), or null.</summary>
		internal TrayMenuElement KeysIn { get; set; }

		/// <summary>The size of a menu of items in a language (logical px): its widest row, the tick gutter and the right padding, its border.</summary>
		public static SizeF Need(IReadOnlyList<TrayMenuItem> items, string language)
		{
			Font font = EngineFonts.Get(FontRole.Body, 1f, language);
			float widest = 0f;
			float height = 2f * (Border + ListPadding);
			foreach (TrayMenuItem item in items)
			{
				height += item.IsSeparator ? 1f + (2f * SeparatorMarginY) : RowHeight;
				if (item.IsSeparator)
				{
					continue;
				}

				float text = TrayMenuElement.TextWidth(item, font);
				widest = Math.Max(widest, text + (item.Submenu != null ? ArrowGap + ArrowPadding + ArrowSize : 0f));
			}

			// As wide as its widest row needs, never narrower: up to the next 1/64 px, so its rows' text boxes (this width less whole px) hold
			// their text exactly. Its window and its border take the nearest device px, as the browser snaps the box's edge (H1: 144.03 px,
			// the window 144, its border at x 143, the submenu 88.39 at 146); rounded up to whole px, the border, the chevrons and the submenu
			// stood a pixel right of the drawing (its review)
			return new SizeF(TrayMenuElement.UpTo64th((2f * Border) + Gutter + widest + RightPadding), height);
		}

		// A width up to the next 1/64 px: a binary fraction, so whole px taken off it leave it exact
		private static float UpTo64th(float width)
		{
			return (float)(Math.Ceiling(width * 64.0) / 64.0);
		}

		// A row's text width, a name at most NameCap
		private static float TextWidth(TrayMenuItem item, Font font)
		{
			float width = MockupText.Width(item.Text, font);
			return item.UserData ? Math.Min(width, NameCap) : width;
		}

		public override bool Arrow(Keys key)
		{
			if (this.KeysIn != null)
			{
				if (key == Keys.Left)
				{
					this.KeysIn = null;
					return true;
				}

				return this.KeysIn.Arrow(key);
			}

			switch (key)
			{
				case Keys.Up:
				case Keys.Down:
					this.Highlighted = this.Next(key == Keys.Down ? 1 : -1);
					this.SubmenuLeft?.Invoke(this, EventArgs.Empty);
					return true;
				case Keys.Right:
					return this.OpenSubmenu(this._highlighted, true);
				case Keys.Left:
					this.Closing?.Invoke(this, EventArgs.Empty);
					return true;
				default:
					return false;
			}
		}

		internal override bool EnterKey()
		{
			if (this.KeysIn != null)
			{
				return this.KeysIn.EnterKey();
			}

			if (this._highlighted >= 0)
			{
				this.Choose(this._highlighted, true);
			}

			return true;
		}

		public override bool Cancel()
		{
			if (this.KeysIn != null)
			{
				this.KeysIn = null;
				return true;
			}

			this.Closing?.Invoke(this, EventArgs.Empty);
			return true;
		}

		public override void Paint(PaintContext context)
		{
			context.Box(this.Bounds, Radius, Token.PopupBack, Token.PopupBorder);
		}

		// Its rows inside its rounded inside, as the drawing's .dd-popup (overflow: hidden at radius 6): a lit first or last row's corners keep
		// to the border's curve (H1 (5)'s hovered "Profiles")
		public override bool ClipsChildren => true;

		internal override float ClipRadius => Radius;

		/// <summary>Chooses a row: its submenu opens (with the keys when chosen by Enter), any other row is chosen.</summary>
		internal void Choose(int index, bool byKey)
		{
			if (this.OpenSubmenu(index, byKey))
			{
				return;
			}

			if (index >= 0 && index < this.Items.Count && !this.Items[index].IsSeparator)
			{
				this.Chosen?.Invoke(this, this.Items[index]);
			}
		}

		internal bool OpenSubmenu(int index, bool keys)
		{
			if (index < 0 || index >= this.Items.Count || this.Items[index].Submenu == null)
			{
				return false;
			}

			this.SubmenuWanted?.Invoke(this, (index, keys));
			return true;
		}

		internal void LeaveSubmenu()
		{
			this.SubmenuLeft?.Invoke(this, EventArgs.Empty);
		}

		// The next row that isn't a separator, round from the end to the start; from none, the first or the last
		private int Next(int step)
		{
			int count = this.Items.Count;
			int at = this._highlighted < 0 ? (step > 0 ? -1 : count) : this._highlighted;
			for (int i = 0; i < count; i++)
			{
				at = (at + step + count) % count;
				if (!this.Items[at].IsSeparator)
				{
					return at;
				}
			}

			return -1;
		}

		/// <summary>One row of the menu, or its separator.</summary>
		private sealed class TrayMenuRowElement : Element
		{
			private readonly TrayMenuElement _menu;
			private readonly TrayMenuItem _item;

			private readonly RowText _text;

			public TrayMenuRowElement(TrayMenuElement menu, int index, TrayMenuItem item)
				: base("Item" + index)
			{
				this._menu = menu;
				this._item = item;
				this.Index = index;
				this.Text = item.Text;
				if (!item.IsSeparator)
				{
					// Its text is a label of its own: a name cut at NameCap shows the canvas's cut-name tooltip (00:944, 4346)
					this._text = this.Add(new RowText(this, item));
				}
			}

			/// <summary>The text's colour now: the hovered or pressed row's, else the menu's.</summary>
			internal Ink TextInk => this.Lit ? Palette.Look(ElementKind.ListRow, "Popup", StateSlot.Hover).Text.Value : (Ink)Token.PopupText;

			private bool Lit => (this.State & ElementStates.Pressed) != 0 || this._menu.Highlighted == this.Index || (this.ShownStates & ElementStates.Hovered) != 0;

			protected override void BoundsChanged()
			{
				if (this._text == null)
				{
					return;
				}

				RectangleF b = this.Bounds;
				float left = b.Left + Gutter;
				float right = b.Right - RightPadding - (this._item.Submenu != null ? ArrowSize + ArrowPadding + ArrowGap : 0f);
				float room = this._item.UserData ? Math.Min(NameCap, right - left) : right - left;
				this._text.Bounds = new RectangleF(left, b.Top, Math.Max(0f, room), b.Height);
			}

			public int Index { get; }

			public override ElementKind Kind => ElementKind.ListRow;

			public override AccessibleRole Role => this._item.IsSeparator ? AccessibleRole.Separator : AccessibleRole.MenuItem;

			public override bool TakesPointer => !this._item.IsSeparator;

			// A ticked row ("Hide all previews", "Hotkeys on", the active profile) reads as checked to a screen reader, as its tick shows it
			protected override ElementStates OwnStates => this._item.Ticked ? ElementStates.Checked : ElementStates.None;

			// The pointer moved onto the row: it is the highlighted one, and its submenu opens
			public override void PointerHover(PointF point)
			{
				this._menu.Highlighted = this.Index;
				if (!this._menu.OpenSubmenu(this.Index, false))
				{
					this._menu.LeaveSubmenu();
				}
			}

			public override void Click(PointF point)
			{
				this._menu.Choose(this.Index, false);
			}

			public override void Paint(PaintContext context)
			{
				RectangleF b = this.Bounds;
				if (this._item.IsSeparator)
				{
					context.FillRect(new RectangleF(b.Left + SeparatorMarginX, b.Top + SeparatorMarginY, b.Width - (2f * SeparatorMarginX), 1f), Token.TrayMenuSeparator);
					return;
				}

				// A row at rest is filled too, in the menu's own fill: its text is drawn inside the menu's rounded clip layer, where ClearType text
				// needs an opaque fill under it (DropDownPopup's rows, 1265a)
				bool pressed = (this.State & ElementStates.Pressed) != 0;
				context.FillRect(b, !this.Lit ? Token.PopupBack : pressed ? Palette.Look(ElementKind.ListRow, "Plain", StateSlot.Pressed).Fill.Value : Palette.Look(ElementKind.ListRow, "Popup", StateSlot.Hover).Fill.Value);

				if (this._item.Ticked)
				{
					float tick = MockupText.Width(CheckBoxElement.Tick, EngineFonts.Symbol(TickSize, false, context.Scale)) / context.Scale;
					context.Glyph(CheckBoxElement.Tick, TickSize, false, Token.PopupTick, new RectangleF(b.Left + TickLeft, b.Top, tick, b.Height));
				}

				if (this._item.Submenu != null)
				{
					float right = b.Right - RightPadding;
					context.Icon(IconName.ArrowRight, new RectangleF(right - ArrowSize, b.Top + ((b.Height - ArrowSize) / 2f), ArrowSize, ArrowSize), this.Lit ? this.TextInk : Token.TrayMenuArrow);
				}
			}
		}

		/// <summary>A row's text, in the row's colour; a name is cut with "…" where its box ends.</summary>
		private sealed class RowText : LabelElement
		{
			private readonly TrayMenuRowElement _row;

			public RowText(TrayMenuRowElement row, TrayMenuItem item)
				: base("Text", item.Text, FontRole.Body, Token.PopupText)
			{
				this._row = row;
				this.UserData = item.UserData;
			}

			public override void Paint(PaintContext context)
			{
				this.PaintLook(context, null, null, false, this._row.TextInk, null);
			}
		}
	}
}
