using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>The two themes every mock-up draws: its dark rules and its `.light` rules (README section 2).</summary>
	public enum Theme
	{
		Dark,
		Light,
	}

	/// <summary>
	/// Every colour the engine draws, by its use (the values measured). A page names a token, never a colour: a colour change is an edit of
	/// this file only (README section 6)
	/// </summary>
	public enum Token
	{
		WindowBack,
		WindowBorder,
		DialogBorder,
		TopBarBack,
		TopBarLine,
		TopBarTitle,
		// The glyphs of the title bar's search, minimize and close buttons, and of a dialog's close x
		TitleButtonGlyph,
		FooterBack,
		FooterLine,
		FooterText,
		DialogTitleBack,
		// A dialog title bar's bottom line (not the window top bar's)
		DialogTitleLine,
		DialogTitle,
		DialogFooterBack,
		DialogFooterLine,
		DialogMessage,
		DialogIconBack,
		DialogIconBorder,
		DialogIconGlyph,
		WarningIconBack,
		WarningIconBorder,
		WarningIconGlyph,
		NavBack,
		NavLine,
		NavText,
		NavIcon,
		NavSelectedBack,
		NavSelectedText,
		// The selected side-menu item's icon and bar, and a key box's border while it captures (README section 6)
		Accent,
		CardBack,
		CardBorder,
		CardTitle,
		HeaderMeta,
		Text,
		Muted,
		Hint,
		MutedHint,
		Placeholder,
		FormLabel,
		ActionTitle,
		ActionDescription,
		Separator,
		ListBack,
		ListBorder,
		RowBack,
		RowAlternate,
		RowLine,
		RowSelectedBack,
		RowSelectedBar,
		RowSelectedSub,
		RowName,
		RowSub,
		InputBack,
		InputBorder,
		InputText,
		InputArrow,
		Caret,
		KeyBoxUnsetText,
		// The key box's clear "×" while a key is set
		KeyClear,
		ButtonBack,
		ButtonBorder,
		ButtonText,
		PrimaryBack,
		PrimaryBorder,
		PrimaryText,
		DangerBack,
		DangerBorder,
		DangerText,
		DisabledBack,
		DisabledBorder,
		DisabledText,
		PillBack,
		PillBorder,
		PillText,
		PillDot,
		SwatchBorder,
		// A profile's colour square (README section 5: each name says the colour it shows; the ids stay IconDefault, IconAmber ...)
		SwatchGrey,
		SwatchOrange,
		SwatchBlue,
		SwatchCherry,
		SwatchPink,
		SwatchCharcoal,
		SwatchMint,
		SwatchIndigo,
		SwatchViolet,
	}

	/// <summary>
	/// The looks no mock-up draws yet (README section 8 point 2; the drawing requests, mockup-missing.md sections 1 to 7 and the tooltip).
	/// Each is a named slot: while it is empty the engine draws nothing for it and the element keeps its drawn look. Nothing here is invented
	/// and nothing is today's EVE-O look
	/// </summary>
	public enum StateSlot
	{
		// mockup-missing.md 1: the pointer over an element
		Hover,
		// mockup-missing.md 1: a button held down
		Pressed,
		// mockup-missing.md 2: the element with the keyboard focus
		KeyboardFocus,
		// mockup-missing.md 3: an open drop-down list (its popup, rows, the current and the hovered row)
		OpenList,
		// mockup-missing.md 4: a list's scroll bar
		ScrollBar,
		// mockup-missing.md 5: the dragged row while a drag is under way
		DragUnderWay,
		// mockup-missing.md 5: where a drop would land (the drop line, the box that takes it)
		DropPlace,
		// mockup-missing.md 6: the colour picker window
		ColorPicker,
		// mockup-missing.md 7: the font picker window
		FontPicker,
		// mockup-missing.md "Still for all pages": a cut user-data name's full text on hover
		Tooltip,
		// Not in mockup-missing.md: the selected characters of a text box (drew it in the system's colours; asked)
		TextSelection,
		// The disabled look of the kinds whose disabled state no mock-up draws (a label, an icon, a list, a row, a side-menu item, a pill, a
		// swatch); buttons, text boxes, key boxes and drop-downs draw tokens.md's disabled colours
		Disabled,
	}

	/// <summary>A state's look over an element's drawn one: the tokens it changes (null: unchanged). Filled from the drawing.</summary>
	public sealed class StateLook
	{
		public Token? Fill { get; init; }

		public Token? Border { get; init; }

		public Token? Text { get; init; }

		public Token? Icon { get; init; }
	}

	/// <summary>
	/// The engine's one palette (README section 6): the token values of one theme, and the solid brushes and pens of them, made once per
	/// thread and kept (a GDI+ object is used by one thread at a time). Palette.Current is the theme the windows draw in; setting it raises
	/// Changed, and each canvas repaints from the other theme's palette
	/// </summary>
	public sealed class Palette
	{
		// tokens.md "Colours, dark theme (default)"; values
		private static readonly Dictionary<Token, Color> DarkValues = new Dictionary<Token, Color>
		{
			[Token.WindowBack] = Color.FromArgb(32, 32, 32),
			[Token.WindowBorder] = Color.FromArgb(72, 72, 72),
			[Token.DialogBorder] = Color.FromArgb(82, 82, 88),
			[Token.TopBarBack] = Color.FromArgb(25, 25, 25),
			[Token.TopBarLine] = Color.FromArgb(48, 48, 48),
			[Token.TopBarTitle] = Color.FromArgb(240, 240, 240),
			[Token.TitleButtonGlyph] = Color.FromArgb(182, 182, 182),
			[Token.FooterBack] = Color.FromArgb(25, 25, 25),
			[Token.FooterLine] = Color.FromArgb(48, 48, 48),
			[Token.FooterText] = Color.FromArgb(182, 182, 182),
			[Token.DialogTitleBack] = Color.FromArgb(25, 25, 25),
			[Token.DialogTitleLine] = Color.FromArgb(52, 52, 56),
			[Token.DialogTitle] = Color.FromArgb(240, 240, 240),
			[Token.DialogFooterBack] = Color.FromArgb(28, 28, 30),
			[Token.DialogFooterLine] = Color.FromArgb(50, 50, 54),
			[Token.DialogMessage] = Color.FromArgb(224, 224, 228),
			[Token.DialogIconBack] = Color.FromArgb(30, 68, 92),
			[Token.DialogIconBorder] = Color.FromArgb(56, 189, 248),
			[Token.DialogIconGlyph] = Color.FromArgb(125, 211, 252),
			[Token.WarningIconBack] = Color.FromArgb(72, 40, 44),
			[Token.WarningIconBorder] = Color.FromArgb(164, 84, 90),
			[Token.WarningIconGlyph] = Color.FromArgb(252, 206, 210),
			[Token.NavBack] = Color.FromArgb(28, 28, 28),
			[Token.NavLine] = Color.FromArgb(50, 50, 50),
			[Token.NavText] = Color.FromArgb(182, 182, 182),
			[Token.NavIcon] = Color.FromArgb(182, 182, 182),
			[Token.NavSelectedBack] = Color.FromArgb(45, 45, 48),
			[Token.NavSelectedText] = Color.FromArgb(240, 240, 240),
			[Token.Accent] = Color.FromArgb(56, 189, 248),
			[Token.CardBack] = Color.FromArgb(37, 37, 37),
			[Token.CardBorder] = Color.FromArgb(62, 62, 62),
			[Token.CardTitle] = Color.FromArgb(125, 211, 252),
			[Token.HeaderMeta] = Color.FromArgb(156, 156, 162),
			[Token.Text] = Color.FromArgb(240, 240, 240),
			[Token.Muted] = Color.FromArgb(182, 182, 182),
			[Token.Hint] = Color.FromArgb(168, 168, 174),
			[Token.MutedHint] = Color.FromArgb(142, 142, 148),
			[Token.Placeholder] = Color.FromArgb(142, 142, 142),
			[Token.FormLabel] = Color.FromArgb(224, 224, 228),
			[Token.ActionTitle] = Color.FromArgb(236, 236, 240),
			[Token.ActionDescription] = Color.FromArgb(166, 166, 174),
			[Token.Separator] = Color.FromArgb(52, 52, 56),
			[Token.ListBack] = Color.FromArgb(31, 31, 31),
			[Token.ListBorder] = Color.FromArgb(58, 58, 58),
			[Token.RowBack] = Color.FromArgb(33, 33, 35),
			[Token.RowAlternate] = Color.FromArgb(36, 36, 38),
			[Token.RowLine] = Color.FromArgb(44, 44, 46),
			[Token.RowSelectedBack] = Color.FromArgb(30, 68, 92),
			[Token.RowSelectedBar] = Color.FromArgb(56, 189, 248),
			[Token.RowSelectedSub] = Color.FromArgb(206, 234, 252),
			[Token.RowName] = Color.FromArgb(240, 240, 240),
			[Token.RowSub] = Color.FromArgb(166, 166, 172),
			[Token.InputBack] = Color.FromArgb(54, 54, 54),
			[Token.InputBorder] = Color.FromArgb(88, 88, 88),
			[Token.InputText] = Color.FromArgb(240, 240, 240),
			[Token.InputArrow] = Color.FromArgb(172, 172, 178),
			[Token.Caret] = Color.FromArgb(240, 240, 240),
			[Token.KeyBoxUnsetText] = Color.FromArgb(142, 142, 148),
			[Token.KeyClear] = Color.FromArgb(156, 156, 162),
			[Token.ButtonBack] = Color.FromArgb(60, 60, 60),
			[Token.ButtonBorder] = Color.FromArgb(96, 96, 96),
			[Token.ButtonText] = Color.FromArgb(240, 240, 240),
			[Token.PrimaryBack] = Color.FromArgb(30, 68, 92),
			[Token.PrimaryBorder] = Color.FromArgb(56, 189, 248),
			[Token.PrimaryText] = Color.FromArgb(240, 240, 240),
			[Token.DangerBack] = Color.FromArgb(72, 40, 44),
			[Token.DangerBorder] = Color.FromArgb(164, 84, 90),
			[Token.DangerText] = Color.FromArgb(252, 212, 216),
			[Token.DisabledBack] = Color.FromArgb(44, 44, 46),
			[Token.DisabledBorder] = Color.FromArgb(66, 66, 70),
			[Token.DisabledText] = Color.FromArgb(124, 124, 130),
			[Token.PillBack] = Color.FromArgb(20, 56, 46),
			[Token.PillBorder] = Color.FromArgb(62, 156, 104),
			[Token.PillText] = Color.FromArgb(186, 248, 210),
			[Token.PillDot] = Color.FromArgb(74, 222, 128),
			// White at 22 %
			[Token.SwatchBorder] = Color.FromArgb(56, 255, 255, 255),
		};

		// tokens.md "Colours, light theme": every value a `.light` rule of the mock-up
		private static readonly Dictionary<Token, Color> LightValues = new Dictionary<Token, Color>
		{
			[Token.WindowBack] = Color.FromArgb(243, 243, 243),
			[Token.WindowBorder] = Color.FromArgb(180, 180, 180),
			[Token.DialogBorder] = Color.FromArgb(180, 180, 180),
			[Token.TopBarBack] = Color.FromArgb(234, 234, 234),
			[Token.TopBarLine] = Color.FromArgb(204, 204, 204),
			[Token.TopBarTitle] = Color.FromArgb(26, 26, 26),
			[Token.TitleButtonGlyph] = Color.FromArgb(82, 82, 88),
			[Token.FooterBack] = Color.FromArgb(234, 234, 234),
			[Token.FooterLine] = Color.FromArgb(204, 204, 204),
			[Token.FooterText] = Color.FromArgb(102, 102, 102),
			[Token.DialogTitleBack] = Color.FromArgb(234, 234, 234),
			[Token.DialogTitleLine] = Color.FromArgb(204, 204, 204),
			[Token.DialogTitle] = Color.FromArgb(26, 26, 26),
			[Token.DialogFooterBack] = Color.FromArgb(234, 234, 234),
			[Token.DialogFooterLine] = Color.FromArgb(204, 204, 204),
			[Token.DialogMessage] = Color.FromArgb(26, 26, 26),
			[Token.DialogIconBack] = Color.FromArgb(224, 242, 254),
			[Token.DialogIconBorder] = Color.FromArgb(2, 132, 199),
			[Token.DialogIconGlyph] = Color.FromArgb(3, 105, 161),
			[Token.WarningIconBack] = Color.FromArgb(254, 226, 226),
			[Token.WarningIconBorder] = Color.FromArgb(220, 38, 38),
			[Token.WarningIconGlyph] = Color.FromArgb(185, 28, 28),
			[Token.NavBack] = Color.FromArgb(238, 238, 238),
			[Token.NavLine] = Color.FromArgb(204, 204, 204),
			[Token.NavText] = Color.FromArgb(64, 64, 70),
			[Token.NavIcon] = Color.FromArgb(96, 96, 104),
			[Token.NavSelectedBack] = Color.FromArgb(226, 232, 240),
			[Token.NavSelectedText] = Color.FromArgb(26, 26, 26),
			[Token.Accent] = Color.FromArgb(2, 132, 199),
			[Token.CardBack] = Color.FromArgb(238, 238, 238),
			[Token.CardBorder] = Color.FromArgb(204, 204, 204),
			[Token.CardTitle] = Color.FromArgb(3, 105, 161),
			[Token.HeaderMeta] = Color.FromArgb(102, 102, 102),
			[Token.Text] = Color.FromArgb(26, 26, 26),
			[Token.Muted] = Color.FromArgb(102, 102, 102),
			[Token.Hint] = Color.FromArgb(102, 102, 102),
			[Token.MutedHint] = Color.FromArgb(108, 108, 108),
			[Token.Placeholder] = Color.FromArgb(108, 108, 108),
			[Token.FormLabel] = Color.FromArgb(26, 26, 26),
			[Token.ActionTitle] = Color.FromArgb(26, 26, 26),
			[Token.ActionDescription] = Color.FromArgb(102, 102, 102),
			[Token.Separator] = Color.FromArgb(204, 204, 204),
			[Token.ListBack] = Color.FromArgb(255, 255, 255),
			[Token.ListBorder] = Color.FromArgb(204, 204, 204),
			[Token.RowBack] = Color.FromArgb(255, 255, 255),
			[Token.RowAlternate] = Color.FromArgb(247, 248, 250),
			[Token.RowLine] = Color.FromArgb(224, 224, 224),
			[Token.RowSelectedBack] = Color.FromArgb(224, 242, 254),
			[Token.RowSelectedBar] = Color.FromArgb(2, 132, 199),
			[Token.RowSelectedSub] = Color.FromArgb(3, 105, 161),
			[Token.RowName] = Color.FromArgb(26, 26, 26),
			[Token.RowSub] = Color.FromArgb(102, 102, 102),
			[Token.InputBack] = Color.FromArgb(255, 255, 255),
			[Token.InputBorder] = Color.FromArgb(184, 184, 184),
			[Token.InputText] = Color.FromArgb(26, 26, 26),
			[Token.InputArrow] = Color.FromArgb(90, 90, 96),
			[Token.Caret] = Color.FromArgb(26, 26, 26),
			[Token.KeyBoxUnsetText] = Color.FromArgb(108, 108, 108),
			[Token.KeyClear] = Color.FromArgb(102, 102, 102),
			[Token.ButtonBack] = Color.FromArgb(245, 245, 245),
			[Token.ButtonBorder] = Color.FromArgb(188, 188, 188),
			[Token.ButtonText] = Color.FromArgb(26, 26, 26),
			[Token.PrimaryBack] = Color.FromArgb(224, 242, 254),
			[Token.PrimaryBorder] = Color.FromArgb(2, 132, 199),
			[Token.PrimaryText] = Color.FromArgb(3, 105, 161),
			[Token.DangerBack] = Color.FromArgb(254, 226, 226),
			[Token.DangerBorder] = Color.FromArgb(220, 38, 38),
			[Token.DangerText] = Color.FromArgb(185, 28, 28),
			[Token.DisabledBack] = Color.FromArgb(238, 238, 238),
			[Token.DisabledBorder] = Color.FromArgb(204, 204, 204),
			[Token.DisabledText] = Color.FromArgb(108, 108, 108),
			[Token.PillBack] = Color.FromArgb(220, 252, 231),
			[Token.PillBorder] = Color.FromArgb(134, 239, 172),
			[Token.PillText] = Color.FromArgb(21, 128, 61),
			[Token.PillDot] = Color.FromArgb(22, 163, 74),
			// Black at 22 %
			[Token.SwatchBorder] = Color.FromArgb(56, 0, 0, 0),
		};

		// The profile colour squares, the same in both themes: Grey, Mint and Cherry are the mock-up's, the others measured from each icon's
		// main colour
		private static readonly Dictionary<Token, Color> SwatchValues = new Dictionary<Token, Color>
		{
			[Token.SwatchGrey] = Color.FromArgb(72, 72, 76),
			[Token.SwatchOrange] = Color.FromArgb(172, 69, 2),
			[Token.SwatchBlue] = Color.FromArgb(25, 110, 174),
			[Token.SwatchCherry] = Color.FromArgb(190, 30, 60),
			[Token.SwatchPink] = Color.FromArgb(253, 37, 85),
			[Token.SwatchCharcoal] = Color.FromArgb(40, 40, 44),
			[Token.SwatchMint] = Color.FromArgb(62, 180, 137),
			[Token.SwatchIndigo] = Color.FromArgb(73, 59, 174),
			[Token.SwatchViolet] = Color.FromArgb(136, 38, 248),
		};

		// The profile icon ids and the swatch each names (ids unchanged, README section 5)
		private static readonly Dictionary<string, Token> IconSwatches = new Dictionary<string, Token>(StringComparer.OrdinalIgnoreCase)
		{
			["IconDefault"] = Token.SwatchGrey,
			["IconAmber"] = Token.SwatchOrange,
			["IconBlue"] = Token.SwatchBlue,
			["IconCherry"] = Token.SwatchCherry,
			["IconDal"] = Token.SwatchPink,
			["IconDark"] = Token.SwatchCharcoal,
			["IconMint"] = Token.SwatchMint,
			["IconPurple"] = Token.SwatchIndigo,
			["IconUrns"] = Token.SwatchViolet,
		};

		// The state looks the drawing give (StateSlot). Empty until they come: no slot has a look
		private static readonly Dictionary<(ElementKind Kind, StateSlot Slot), StateLook> StateLooks = new Dictionary<(ElementKind Kind, StateSlot Slot), StateLook>();

		public static readonly Palette Dark = new Palette(Theme.Dark, DarkValues);

		public static readonly Palette Light = new Palette(Theme.Light, LightValues);

		private static Palette _current = Palette.Dark;

		private readonly Dictionary<Token, Color> _values;

		[ThreadStatic]
		private static Dictionary<(Theme, Token), SolidBrush> _brushes;

		[ThreadStatic]
		private static Dictionary<(Theme, Token, float), Pen> _pens;

		private Palette(Theme theme, Dictionary<Token, Color> values)
		{
			this.Theme = theme;
			this._values = new Dictionary<Token, Color>(values);
			foreach (KeyValuePair<Token, Color> swatch in SwatchValues)
			{
				this._values[swatch.Key] = swatch.Value;
			}
		}

		/// <summary>Raised after Current changed: every canvas repaints.</summary>
		public static event EventHandler Changed;

		public Theme Theme { get; }

		/// <summary>The palette the windows draw in.</summary>
		public static Palette Current
		{
			get => Palette._current;
			set
			{
				Palette next = value ?? Palette.Dark;
				if (ReferenceEquals(next, Palette._current))
				{
					return;
				}

				Palette._current = next;
				Palette.Changed?.Invoke(null, EventArgs.Empty);
			}
		}

		/// <summary>A token's colour in this theme; every token has one in both themes.</summary>
		public Color this[Token token] => this._values[token];

		/// <summary>The solid brush of a token, made once per thread and kept: never disposed by the caller.</summary>
		public SolidBrush Brush(Token token)
		{
			Dictionary<(Theme, Token), SolidBrush> brushes = Palette._brushes ??= new Dictionary<(Theme, Token), SolidBrush>();
			if (!brushes.TryGetValue((this.Theme, token), out SolidBrush brush))
			{
				brush = new SolidBrush(this[token]);
				brushes[(this.Theme, token)] = brush;
			}

			return brush;
		}

		/// <summary>The pen of a token at a width in device px, made once per thread and kept: never disposed by the caller.</summary>
		public Pen Pen(Token token, float width)
		{
			Dictionary<(Theme, Token, float), Pen> pens = Palette._pens ??= new Dictionary<(Theme, Token, float), Pen>();
			if (!pens.TryGetValue((this.Theme, token, width), out Pen pen))
			{
				pen = new Pen(this[token], width);
				pens[(this.Theme, token, width)] = pen;
			}

			return pen;
		}

		/// <summary>The colour square of a profile icon id (an unknown id: Grey, the default icon's).</summary>
		public static Token SwatchOf(string iconId)
		{
			return iconId != null && Palette.IconSwatches.TryGetValue(iconId, out Token token) ? token : Token.SwatchGrey;
		}

		/// <summary>The look a state slot gives an element kind, or null while the drawing for it is not in (the slot is empty).</summary>
		public static StateLook Look(ElementKind kind, StateSlot slot)
		{
			return Palette.StateLooks.TryGetValue((kind, slot), out StateLook look) ? look : null;
		}

		/// <summary>
		/// An element's tokens in its states: each of the disabled, hover, pressed and keyboard-focus slots that has a look for the kind changes the tokens
		/// it names, in that order; with the slots empty the drawn look is returned unchanged
		/// </summary>
		public static (Token Fill, Token Border, Token Text) Resolve(ElementKind kind, ElementStates states, Token fill, Token border, Token text)
		{
			(ElementStates State, StateSlot Slot)[] order =
			{
				(ElementStates.Disabled, StateSlot.Disabled),
				(ElementStates.Hovered, StateSlot.Hover),
				(ElementStates.Pressed, StateSlot.Pressed),
				(ElementStates.Focused, StateSlot.KeyboardFocus),
			};
			foreach ((ElementStates state, StateSlot slot) in order)
			{
				StateLook look = (states & state) != 0 ? Palette.Look(kind, slot) : null;
				if (look != null)
				{
					fill = look.Fill ?? fill;
					border = look.Border ?? border;
					text = look.Text ?? text;
				}
			}

			return (fill, border, text);
		}

		/// <summary>Whether any element kind has a look for the slot: a slot that draws a window or a mark of its own (an open list, a scroll bar, the tooltip) draws nothing while none has.</summary>
		public static bool IsDrawn(StateSlot slot)
		{
			foreach ((ElementKind _, StateSlot drawn) in Palette.StateLooks.Keys)
			{
				if (drawn == slot)
				{
					return true;
				}
			}

			return false;
		}
	}
}
