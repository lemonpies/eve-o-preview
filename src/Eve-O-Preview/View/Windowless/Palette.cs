using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace EveOPreview.View.Windowless
{
	/// <summary>The two themes every mock-up draws: its dark rules and its `.light` rules (README section 2).</summary>
	public enum Theme
	{
		Dark,
		Light,
	}

	/// <summary>
	/// How the keyboard focus is drawn (00-shared-states-and-pickers.html section 2): a 2 px ring in the accent colour, outside a standalone
	/// control with a 1 px gap (Outer), inside the border of a box (Inset: the border and 1 px within it), inside a list row's edge (Row), or
	/// 2 px around a slider's thumb in its own colour (Thumb)
	/// </summary>
	public enum FocusRing
	{
		Outer,
		Inset,
		Row,
		Thumb,
	}

	/// <summary>
	/// The looks of the states no page draws (README section 2): 00-shared-states-and-pickers.html draws them, per element kind and variant in
	/// Palette.States.cs. A slot a kind has no look for draws nothing: the element keeps its drawn look. Nothing here is invented and nothing is
	/// today's EVE-O look
	/// </summary>
	public enum StateSlot
	{
		// mockup-missing.md 1: the pointer over an element
		Hover,
		// mockup-missing.md 1: a button held down
		Pressed,
		// The element with the keyboard focus: drawn for every kind 00 section 2 draws (FocusRing); a key box's x is no Tab stop, the side
		// menu's is its item's
		KeyboardFocus,
		// The scroll bar's thumb under the pointer and while it is dragged (its rest look is drawn: the Scroll tokens)
		ScrollThumbHover,
		ScrollThumbDragged,
		// The dragged row while a drag is under way: its place left behind and the row lifted at the pointer (00 section 5, point 4)
		DragUnderWay,
		// mockup-missing.md 5: where a drop would land (the drop line, the box that takes it)
		DropPlace,
		// mockup-missing.md "Still for all pages": a cut user-data name's full text on hover
		Tooltip,
		// A key box whose key failed to register: its rest look (06 BM5, 00 .keybox.reg-err); its hover and pressed are the "Refused" variant's
		Refused,
		// The disabled look of the kinds whose disabled state no mock-up draws (a label, an icon, a list, a row, a side-menu item, a pill, a
		// swatch, a segmented bar, a tab strip, a chip, 03's slider, and 03's check box while it is ticked); buttons, text boxes, key boxes,
		// drop-downs, check boxes, 02's slider and the colour tiles draw their pages' disabled looks
		Disabled,
	}

	/// <summary>A state's look over an element's drawn one: the tokens it changes (null: unchanged). Filled from the drawing.</summary>
	public sealed class StateLook
	{
		public Ink? Fill { get; init; }

		public Ink? Border { get; init; }

		public Ink? Text { get; init; }

		public Ink? Icon { get; init; }

		/// <summary>A 1 px outline round the element (a colour tile's hover and pressed, 00 2704-2705).</summary>
		public Ink? Outline { get; init; }

		/// <summary>The keyboard focus's mark (StateSlot.KeyboardFocus), drawn over the element after every element is drawn.</summary>
		public FocusRing? Ring { get; init; }

		/// <summary>A hard shadow under the element: its offset in px and its colour (00's .st-row.dragged, 2px 2px; states_palette.py's shadow).</summary>
		public (float X, float Y, Ink Ink)? Shadow { get; init; }
	}

	/// <summary>
	/// The engine's one palette (README section 6): the token values of one theme, and the solid brushes and pens of them, made once per
	/// thread and kept (a GDI+ object is used by one thread at a time). Palette.Current is the theme the windows draw in; setting it raises
	/// Changed, and each canvas repaints from the other theme's palette
	/// </summary>
	public sealed partial class Palette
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
			[Token.SearchIcon] = Color.FromArgb(156, 156, 162),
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
			[Token.SearchIcon] = Color.FromArgb(108, 108, 108),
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

		// The profile colour squares, the same in both themes, as 06 and 00 draw them: Mint, Grey and Red on 06's sample profiles, Sky and Amber in
		// 00's open Profile icon list (00:3242-3247), Purple on its sample profile (00:3542): the six saved names of a colour
		private static readonly Dictionary<Token, Color> SwatchValues = new Dictionary<Token, Color>
		{
			[Token.SwatchMint] = Color.FromArgb(62, 180, 137),
			[Token.SwatchSky] = Color.FromArgb(56, 189, 248),
			[Token.SwatchAmber] = Color.FromArgb(245, 158, 11),
			[Token.SwatchGrey] = Color.FromArgb(72, 72, 76),
			[Token.SwatchRed] = Color.FromArgb(190, 30, 60),
			[Token.SwatchPurple] = Color.FromArgb(167, 139, 250),
		};

		// A saved profile icon id and the colour it shows: each of the six by its name; an older id named for one of the six by that name (the
		// player chose a colour called Amber, coordinator 2026-12-07); the other older ids by their old square's colour, the same colour where one
		// of the six is it (Default = Grey, Cherry = Red), else the nearest of the six by CIELAB distance (06 B34)
		private static readonly Dictionary<string, Token> IconSwatches = new Dictionary<string, Token>(StringComparer.OrdinalIgnoreCase)
		{
			["Mint"] = Token.SwatchMint,
			["Sky"] = Token.SwatchSky,
			["Amber"] = Token.SwatchAmber,
			["Grey"] = Token.SwatchGrey,
			["Red"] = Token.SwatchRed,
			["Purple"] = Token.SwatchPurple,
			// 72,72,76
			["IconDefault"] = Token.SwatchGrey,
			// By its name (its old square 172,69,2 is nearest Red)
			["IconAmber"] = Token.SwatchAmber,
			// 25,110,174: Sky at 31.5
			["IconBlue"] = Token.SwatchSky,
			// 190,30,60
			["IconCherry"] = Token.SwatchRed,
			// 253,37,85: Red at 21.4
			["IconDal"] = Token.SwatchRed,
			// 40,40,44: Grey at 14.5
			["IconDark"] = Token.SwatchGrey,
			// By its name (62,180,137, Mint's own colour)
			["IconMint"] = Token.SwatchMint,
			// By its name (73,59,174, Purple at 32.7 too)
			["IconPurple"] = Token.SwatchPurple,
			// 136,38,248: Purple at 57.3
			["IconUrns"] = Token.SwatchPurple,
		};

		// The state looks the drawing give (StateSlot); a slot without an entry for a kind is empty. The keyboard focus: 00 section 2 (rule
		// lines 947-949): the outer ring on standalone controls, the inset one on boxes, the row's on a list's row (a list draws its focus on
		// its selected row), and the slider's own ring round its thumb
		private static readonly Dictionary<(ElementKind Kind, StateSlot Slot), StateLook> StateLooks = new Dictionary<(ElementKind Kind, StateSlot Slot), StateLook>
		{
			[(ElementKind.Button, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.CheckBox, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.Segmented, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.Slider, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Thumb },
			[(ElementKind.TextField, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Inset },
			[(ElementKind.KeyBox, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Inset },
			[(ElementKind.DropDown, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Inset },
			[(ElementKind.ListBox, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Row },
			// 00 3001, 3009, 3017: the number box's inset ring, the chip's, the chosen tab's and the colour tile's outer ring
			[(ElementKind.NumberBox, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Inset },
			[(ElementKind.Chip, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.TabStrip, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.ColorTile, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			// 00 10.2 (4732-4803): the toggle's, the radio's and the accordion's outer ring
			[(ElementKind.Toggle, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.Radio, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			[(ElementKind.Accordion, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			// A cut name that is a Tab stop of its own (LabelElement.Focusable): 06's .foc-out, the outer ring (2 px, 1 px off the box;
			// 06-profiles-import-preview-source-line-focus.html 170-171, 00:723)
			[(ElementKind.Label, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			// The side menu draws it on its focused item: the 2 px inset ring (shell-side-menu-press-animation.html 494, 509)
			[(ElementKind.SideMenu, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Inset },
			// The Select colour window (v9 A2, all-pages-cut-name-tooltip-and-colour-palette-states.html 130, 139, 151): the slider thumb's ring
			// (outline 2 px, 2 px out) round the colour field's reticle and the hue bar's mark, and the outer ring round a palette cell
			[(ElementKind.ColorField, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Thumb },
			[(ElementKind.HueBar, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Thumb },
			[(ElementKind.ColorPreset, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
			// An inline link (D3): the shared outer ring, as a button's
			[(ElementKind.Link, StateSlot.KeyboardFocus)] = new StateLook { Ring = FocusRing.Outer },
		};

		// A variant's look taken from 00's rules where no specimen draws it (Palette.States.cs holds the recorded specimens). The plain
		// disabled drop-down, 00's .s10 .cmb.dis and its "▼" (1289-1290, light 1636-1637; E22, the batch 1 review's finding 5): 00 draws
		// it plain only in 07's wizard (8326, 8528), whose light rule is the wizard's own (2450-2451), so the look is the rules'; the
		// wizard's look waits for its page
		private static readonly Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook> RuleLooks = new Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook>
		{
			[(ElementKind.DropDown, "Plain", StateSlot.Disabled)] = new StateLook { Fill = S(42, 42, 44, 238, 238, 238), Border = S(64, 64, 68, 204, 204, 204), Text = S(118, 118, 126, 130, 130, 136), Icon = S(96, 96, 102, 156, 156, 164) },
		};

		public static readonly Palette Dark = new Palette(Theme.Dark, DarkValues);

		public static readonly Palette Light = new Palette(Theme.Light, LightValues);

		private static Palette _current = Palette.Dark;

		private readonly Dictionary<Token, Color> _values;

		[ThreadStatic]
		private static Dictionary<(Theme, Ink), SolidBrush> _brushes;

		private Palette(Theme theme, Dictionary<Token, Color> values)
		{
			this.Theme = theme;
			this._values = new Dictionary<Token, Color>(values);
			foreach (KeyValuePair<Token, Color> swatch in SwatchValues)
			{
				this._values[swatch.Key] = swatch.Value;
			}

			foreach (KeyValuePair<Token, Color> control in Palette.ControlValues(theme))
			{
				this._values[control.Key] = control.Value;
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

		/// <summary>An ink's colour in this theme (a token's, or a state colour's).</summary>
		public Color this[Ink ink] => ink.In(this);

		/// <summary>The solid brush of an ink, made once per thread and kept: never disposed by the caller.</summary>
		public SolidBrush Brush(Ink ink)
		{
			Dictionary<(Theme, Ink), SolidBrush> brushes = Palette._brushes ??= new Dictionary<(Theme, Ink), SolidBrush>();
			if (!brushes.TryGetValue((this.Theme, ink), out SolidBrush brush))
			{
				brush = new SolidBrush(this[ink]);
				brushes[(this.Theme, ink)] = brush;
			}

			return brush;
		}

		/// <summary>The colour square of a saved profile icon id (an unknown id: Grey, the default icon's).</summary>
		public static Token SwatchOf(string iconId)
		{
			return iconId != null && Palette.IconSwatches.TryGetValue(iconId, out Token token) ? token : Token.SwatchGrey;
		}

		/// <summary>Whether a saved profile icon id has a colour square of its own (one of the six, or an old icon's), not the grey an unknown id takes.</summary>
		public static bool HasSwatch(string iconId)
		{
			return iconId != null && Palette.IconSwatches.ContainsKey(iconId);
		}

		/// <summary>
		/// The exact colour a saved profile icon id names when it is a picked one, "#RRGGBB" (the Select colour window's hex, either case), else null:
		/// a named id (the six colours, an old icon) is Swatch's, a text that is no six-digit hex names no colour
		/// </summary>
		public static Color? CustomColorOf(string iconId)
		{
			if (iconId == null || iconId.Length != 7 || iconId[0] != '#' || !int.TryParse(iconId.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
			{
				return null;
			}

			return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
		}

		/// <summary>The colour a saved profile icon id shows: a picked "#RRGGBB" as it is, else its named square's (an unknown id: Grey, the default icon's).</summary>
		public static Color ProfileColorOf(string iconId)
		{
			return Palette.CustomColorOf(iconId) ?? Palette.Dark[Palette.SwatchOf(iconId)];
		}

		/// <summary>The look a state slot gives an element kind, or null while the drawing for it is not in (the slot is empty).</summary>
		public static StateLook Look(ElementKind kind, StateSlot slot)
		{
			return Palette.Look(kind, null, slot);
		}

		/// <summary>
		/// The look a state slot gives an element kind in a variant (a button's style, a selected or alternate row, a chip that is on: the
		/// rest look the drawing changes; Palette.States.cs, else RuleLooks), else the kind's own look for the slot, else null (the slot is empty)
		/// </summary>
		public static StateLook Look(ElementKind kind, string variant, StateSlot slot)
		{
			if (variant != null && Palette.VariantLooks.TryGetValue((kind, variant, slot), out StateLook drawn))
			{
				return drawn;
			}

			if (variant != null && Palette.RuleLooks.TryGetValue((kind, variant, slot), out StateLook ruled))
			{
				return ruled;
			}

			return Palette.StateLooks.TryGetValue((kind, slot), out StateLook look) ? look : null;
		}

		/// <summary>
		/// An element's tokens in its states: each of the disabled, hover, pressed and keyboard-focus slots that has a look for the kind changes the tokens
		/// it names, in that order; with the slots empty the drawn look is returned unchanged
		/// </summary>
		public static (Ink Fill, Ink Border, Ink Text) Resolve(ElementKind kind, ElementStates states, Ink fill, Ink border, Ink text)
		{
			return Palette.Resolve(kind, null, states, fill, border, text);
		}

		/// <summary>Resolve for an element in a variant (Look's variant): the variant's looks first, else the kind's.</summary>
		public static (Ink Fill, Ink Border, Ink Text) Resolve(ElementKind kind, string variant, ElementStates states, Ink fill, Ink border, Ink text)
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
				StateLook look = (states & state) != 0 ? Palette.Look(kind, variant, slot) : null;
				if (look != null)
				{
					fill = look.Fill ?? fill;
					border = look.Border ?? border;
					text = look.Text ?? text;
				}
			}

			return (fill, border, text);
		}
	}
}
