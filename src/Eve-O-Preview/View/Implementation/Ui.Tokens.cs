using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the design tokens of the mock-up ("Option B - Balanced Modern", tokens.md of the mock-up record, 2026-12-04), in one place. A page built from a
	// mock-up takes every size, radius, font size and colour from here and writes no copy of its own. Sizes are logical px at 100 % (96 DPI); Scaled
	// turns them into the device px of a control's window, through the window's DPI (Ui.Dpi, so the test DPI too). Hairline borders stay 1 px at
	// every scale. The Profiles section holds the numbers the Profiles page's spec measured (05-profiles.md)
	public static class UiTokens
	{
		// --- Fonts (points; 11.67 px is 8.75 pt) ---
		public const float BodyFontPt = 8.75f;
		public const float CardTitleFontPt = 9.25f;
		public const float SmallFontPt = 8f;
		public const float PillFontPt = 7.5f;

		// --- Corner radii ---
		public const int WindowRadius = 8;
		public const int CardRadius = 8;
		public const int BoxRadius = 6;
		public const int ButtonRadius = 5;
		public const int InputRadius = 5;
		public const int NavRadius = 5;
		public const int CellRadius = 4;
		public const int SmallSwatchRadius = 3;
		public const int BarRadius = 3;
		public const int PillRadius = 9;

		// --- Fixed sizes ---
		public const int TopBarHeight = 36;
		public const int DialogTitleBarHeight = 32;
		public const int FooterHeight = 24;
		public const int DialogFooterHeight = 34;
		public const int NavWidth = 126;
		public const int NavItemHeight = 30;
		public const int NavItemSideMargin = 6;
		public const int NavItemVerticalMargin = 1;
		public const int NavItemLeftPadding = 8;
		public const int NavIconSize = 12;
		public const int NavIconGap = 8;
		public const int PagePadding = 8;
		public const int Gap = 8;
		public const int ContentCap = 900;
		public const int CardPaddingTop = 8;
		public const int CardPaddingSide = 10;
		public const int CardPaddingBottom = 10;
		public const int CardHeaderHeight = 22;
		public const int CardHeaderGap = 8;
		public const int ButtonHeight = 24;
		public const int ButtonPadding = 9;
		public const int SmallButtonHeight = 22;
		public const int SmallButtonPadding = 8;
		public const int InputWidth = 164;
		public const int InputHeight = 22;
		public const int TextBoxHeight = 22;
		public const int FormRowHeight = 24;
		public const int FormRowGap = 7;
		public const int LabelColumnWidth = 102;
		// Between a form row's label and its input
		public const int FormLabelGap = 8;
		// The least room between a card header's title and what stands at its right, and between an action row's two groups of buttons
		public const int HeaderGap = 6;
		public const int PillHeight = 17;
		public const int PillPadding = 7;
		public const int PillDot = 5;
		public const int PillGap = 4;
		public const int DialogWidth = 368;
		public const int DialogPadding = 10;
		public const int DialogGap = 8;
		public const int DialogButtonGap = 6;
		public const int PrimaryButtonMinWidth = 74;
		// A mock-up dialog's title bar (MockupDialog): 8 px side padding, the 16 px icon square with its 10 px glyph, 7 px to the title, and
		// the 24 x 22 close button; the footer's buttons stand 8 px in from its right
		public const int DialogBarPadding = 8;
		public const int DialogIconSize = 16;
		public const int DialogGlyphSize = 10;
		public const int DialogTitleGap = 7;
		public const int DialogCloseWidth = 24;
		public const int DialogCloseHeight = 22;
		// The close button's x: the mock-up's 14 px "×", drawn as two lines in a square of this side
		public const float DialogCloseGlyph = 7f;
		// A dialog message's line (line height 1.35 of the body font)
		public const float DialogMessageLine = 15.75f;
		public const int SeparatorMargin = 8;
		public const int Hairline = 1;
		// The room a hairline takes in a layout, in logical px: the mock-up was measured at 150 %, where its 1 px lines are 2/3 logical px, so a
		// page counts a line as that much and stands where the measured mock-up does at 100 % and at 150 % (the line itself is drawn 1 px)
		public const float LayoutHairline = 2f / 3f;

		// --- The Profiles page (05-profiles.md and its geometry file) ---
		// The list column: 356 wide when the content is 787 wide (the 930 x 560 window), 396 at the content cap; in between it follows the content
		public const int ProfilesListWidth = 356;
		public const int ProfilesListWidthAtCap = 396;
		public const int ProfilesListBaseContent = 787;
		public const int ProfilesListMinHeight = 170;
		// A row: 7 / 8 / 7 / 10 padding, the name line, 2 px, the hotkey line, and the 1 px line under it
		public const float ProfileRowHeight = 42.33f;
		public const int ProfileRowPaddingTop = 7;
		public const int ProfileRowPaddingRight = 8;
		public const int ProfileRowPaddingLeft = 10;
		public const int ProfileSwatchSize = 18;
		public const int SmallSwatchSize = 12;
		public const int ProfileRowTextGap = 8;
		public const int ProfileRowLineGap = 2;
		public const int RowBarWidth = 3;
		public const int RowBarLeft = 2;
		public const int RowBarInset = 5;
		// The list's own scroll bar, drawn inside the rows' right padding (the mock-up shows none: its list never scrolls)
		public const int ListScrollBarWidth = 4;
		public const int ListScrollBarInset = 2;
		// Buttons side by side (the card header's and the action row's), and the gap between an action row's text and its button
		public const int ButtonGap = 4;
		public const int ActionRowGap = 12;
		// The combo and the key box inside: the text's left padding, the arrow's right padding, the gap after the swatch or the keycap
		public const int InputPaddingLeft = 7;
		public const int InputPaddingRight = 6;
		public const int InputIconGap = 6;
		public const int KeycapSize = 12;
		public const int KeycapGap = 5;
		public const int ButtonIconSize = 11;
		public const int ButtonIconGap = 4;
		public const int ComboArrowSize = 8;
		// Text lines (CSS line height times the font's px size): body and title 1.15, the intro 1.35, the action description 1.28
		public const float BodyLine = 13.42f;
		public const float CardTitleLine = 14.18f;
		public const float SmallLine = 12.27f;
		public const float IntroLine = 15.75f;
		public const float IntroPaddingTop = 2f;
		public const float DescriptionLine = 13.66f;

		/// <summary>Logical px as device px in the window of a control: rounded, at the window's DPI (the test DPI in a test).</summary>
		public static int Scaled(Control control, float logical)
		{
			return (int)Math.Round(logical * Ui.Dpi(control) / 96f, MidpointRounding.AwayFromZero);
		}

		/// <summary>Logical px as device px, unrounded: the layouts add these up and round each edge once.</summary>
		public static float ScaledF(Control control, float logical)
		{
			return logical * Ui.Dpi(control) / 96f;
		}

		/// <summary>
		/// The height Windows draws one line of a font in (TextRenderer, no padding). It is more than the token line heights (CSS line height
		/// 1.15 of the font's size), so a label or a text box holding one line is this high, centred where the mock-up's line box is, and its
		/// text stands where the mock-up's does (the window walker's text-fit rule measures the line so)
		/// </summary>
		public static int DrawnLineHeight(Font font)
		{
			return TextRenderer.MeasureText("Xg", font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
		}

		/// <summary>The height of a one-line text of a font in a box the token's line height (logical px) asks for: the larger of the two, in device px.</summary>
		public static float LineBoxHeight(Control control, Font font, float tokenLine)
		{
			return Math.Max(UiTokens.ScaledF(control, tokenLine), UiTokens.DrawnLineHeight(font));
		}

		/// <summary>A font of another token size, made from a control's own font: the control's font follows the window's DPI (and a test's scaled font), and so does this one.</summary>
		public static Font FontLike(Font controlFont, float controlFontPt, float wantedPt, FontStyle style)
		{
			return new Font(controlFont.FontFamily, controlFont.Size * (wantedPt / controlFontPt), style, controlFont.Unit);
		}

		/// <summary>A token font at its own size, in the family of the window's body font.</summary>
		public static Font NewFont(float pt, FontStyle style)
		{
			return new Font(MainForm.BodyFont.FontFamily, pt, style);
		}

		/// <summary>The colours of the theme the window shows now.</summary>
		public static MockupColors Colors => ReferenceEquals(Ui.CurrentPalette, Ui.LightPalette) ? UiTokens.Light : UiTokens.Dark;

		public static readonly MockupColors Dark = new MockupColors
		{
			WindowBack = Color.FromArgb(32, 32, 32),
			WindowBorder = Color.FromArgb(72, 72, 72),
			DialogBorder = Color.FromArgb(82, 82, 88),
			TopBarBack = Color.FromArgb(25, 25, 25),
			TopBarLine = Color.FromArgb(48, 48, 48),
			DialogFooterBack = Color.FromArgb(28, 28, 30),
			DialogFooterLine = Color.FromArgb(50, 50, 54),
			NavBack = Color.FromArgb(28, 28, 28),
			NavLine = Color.FromArgb(50, 50, 50),
			NavPinLine = Color.FromArgb(44, 44, 44),
			NavText = Color.FromArgb(182, 182, 182),
			NavSelectedBack = Color.FromArgb(45, 45, 48),
			NavSelectedText = Color.FromArgb(240, 240, 240),
			Accent = Color.FromArgb(56, 189, 248),
			CardBack = Color.FromArgb(37, 37, 37),
			CardBorder = Color.FromArgb(62, 62, 62),
			CardTitle = Color.FromArgb(125, 211, 252),
			Text = Color.FromArgb(240, 240, 240),
			Muted = Color.FromArgb(182, 182, 182),
			Hint = Color.FromArgb(168, 168, 174),
			Placeholder = Color.FromArgb(142, 142, 142),
			FormLabel = Color.FromArgb(224, 224, 228),
			ListBack = Color.FromArgb(31, 31, 31),
			ListBorder = Color.FromArgb(58, 58, 58),
			RowBack = Color.FromArgb(33, 33, 35),
			RowAlternate = Color.FromArgb(36, 36, 38),
			RowLine = Color.FromArgb(44, 44, 46),
			RowSelectedBack = Color.FromArgb(30, 68, 92),
			RowSelectedBar = Color.FromArgb(56, 189, 248),
			RowSelectedSub = Color.FromArgb(206, 234, 252),
			RowName = Color.FromArgb(240, 240, 240),
			RowSub = Color.FromArgb(166, 166, 172),
			InputBack = Color.FromArgb(54, 54, 54),
			InputBorder = Color.FromArgb(88, 88, 88),
			InputArrow = Color.FromArgb(172, 172, 178),
			ButtonBack = Color.FromArgb(60, 60, 60),
			ButtonBorder = Color.FromArgb(96, 96, 96),
			ButtonText = Color.FromArgb(240, 240, 240),
			PrimaryBack = Color.FromArgb(30, 68, 92),
			PrimaryBorder = Color.FromArgb(56, 189, 248),
			PrimaryText = Color.FromArgb(240, 240, 240),
			DangerBack = Color.FromArgb(72, 40, 44),
			DangerBorder = Color.FromArgb(164, 84, 90),
			DangerText = Color.FromArgb(252, 212, 216),
			DisabledBack = Color.FromArgb(44, 44, 46),
			DisabledBorder = Color.FromArgb(66, 66, 70),
			DisabledText = Color.FromArgb(124, 124, 130),
			PillBack = Color.FromArgb(20, 56, 46),
			PillBorder = Color.FromArgb(62, 156, 104),
			PillText = Color.FromArgb(186, 248, 210),
			PillDot = Color.FromArgb(74, 222, 128),
			Separator = Color.FromArgb(52, 52, 56),
			SwatchBorder = Color.FromArgb(56, 255, 255, 255),
			ActionTitle = Color.FromArgb(236, 236, 240),
			ActionDescription = Color.FromArgb(166, 166, 174),
			HeaderMeta = Color.FromArgb(156, 156, 162),
			KeyBoxUnsetText = Color.FromArgb(142, 142, 148),
			WarningGlyph = Color.FromArgb(252, 206, 210)
		};

		// The mock-up's light values; the ones it has none for are the light palette's (Ui.LightPalette)
		public static readonly MockupColors Light = new MockupColors
		{
			WindowBack = Color.FromArgb(243, 243, 243),
			WindowBorder = Color.FromArgb(180, 180, 180),
			DialogBorder = Color.FromArgb(180, 180, 180),
			TopBarBack = Ui.LightPalette.TopBarBack,
			TopBarLine = Ui.LightPalette.CardBorder,
			DialogFooterBack = Ui.LightPalette.FooterBack,
			DialogFooterLine = Ui.LightPalette.CardBorder,
			NavBack = Ui.LightPalette.NavBack,
			NavLine = Ui.LightPalette.CardBorder,
			NavPinLine = Ui.LightPalette.CardBorder,
			NavText = Ui.LightPalette.NavText,
			NavSelectedBack = Ui.LightPalette.NavSelectedBack,
			NavSelectedText = Ui.LightPalette.NavSelectedText,
			Accent = Ui.LightPalette.Accent,
			CardBack = Ui.LightPalette.CardBack,
			CardBorder = Ui.LightPalette.CardBorder,
			CardTitle = Color.FromArgb(3, 105, 161),
			Text = Ui.LightPalette.BodyText,
			Muted = Ui.LightPalette.MutedText,
			Hint = Ui.LightPalette.MutedText,
			Placeholder = Ui.LightPalette.DisabledText,
			FormLabel = Ui.LightPalette.BodyText,
			ListBack = Color.FromArgb(255, 255, 255),
			ListBorder = Color.FromArgb(204, 204, 204),
			RowBack = Color.FromArgb(255, 255, 255),
			RowAlternate = Color.FromArgb(249, 249, 251),
			RowLine = Color.FromArgb(224, 224, 224),
			RowSelectedBack = Color.FromArgb(224, 242, 254),
			RowSelectedBar = Color.FromArgb(2, 132, 199),
			RowSelectedSub = Color.FromArgb(3, 105, 161),
			RowName = Color.FromArgb(26, 26, 26),
			RowSub = Color.FromArgb(102, 102, 102),
			InputBack = Color.FromArgb(255, 255, 255),
			InputBorder = Color.FromArgb(184, 184, 184),
			InputArrow = Color.FromArgb(90, 90, 96),
			ButtonBack = Color.FromArgb(245, 245, 245),
			ButtonBorder = Color.FromArgb(188, 188, 188),
			ButtonText = Color.FromArgb(26, 26, 26),
			PrimaryBack = Color.FromArgb(224, 242, 254),
			PrimaryBorder = Color.FromArgb(2, 132, 199),
			PrimaryText = Color.FromArgb(3, 105, 161),
			DangerBack = Color.FromArgb(254, 226, 226),
			DangerBorder = Color.FromArgb(220, 38, 38),
			DangerText = Color.FromArgb(185, 28, 28),
			DisabledBack = Color.FromArgb(236, 236, 238),
			DisabledBorder = Color.FromArgb(206, 206, 210),
			DisabledText = Color.FromArgb(126, 126, 132),
			PillBack = Color.FromArgb(220, 252, 231),
			PillBorder = Color.FromArgb(134, 239, 172),
			PillText = Color.FromArgb(21, 128, 61),
			PillDot = Color.FromArgb(22, 163, 74),
			Separator = Ui.LightPalette.CardBorder,
			SwatchBorder = Color.FromArgb(56, 0, 0, 0),
			ActionTitle = Ui.LightPalette.BodyText,
			ActionDescription = Ui.LightPalette.MutedText,
			HeaderMeta = Ui.LightPalette.MutedText,
			KeyBoxUnsetText = Color.FromArgb(108, 108, 108),
			// The mock-up has no light dialog: the warning glyph is the danger button's text colour
			WarningGlyph = Color.FromArgb(185, 28, 28)
		};

		// The flat colour square of each profile icon: the list and the combo draw only these, never the icon pictures (the mock-up
		// doesn't use them). Default (Grey), Mint and Cherry are the mock-up's; Dark (Charcoal), Amber (Orange), Blue, Dal (Pink),
		// Purple (Indigo) and Urns (Violet) are measured from the main colour of each icon. Each icon's name in the combo says this
		// colour (MainForm.IconNames)
		private static readonly (string Id, Color Swatch)[] IconSwatches =
		{
			("IconDefault", Color.FromArgb(72, 72, 76)),
			("IconAmber", Color.FromArgb(172, 69, 2)),
			("IconBlue", Color.FromArgb(25, 110, 174)),
			("IconCherry", Color.FromArgb(190, 30, 60)),
			("IconDal", Color.FromArgb(253, 37, 85)),
			("IconDark", Color.FromArgb(40, 40, 44)),
			("IconMint", Color.FromArgb(62, 180, 137)),
			("IconPurple", Color.FromArgb(73, 59, 174)),
			("IconUrns", Color.FromArgb(136, 38, 248))
		};

		/// <summary>The swatch colour of a profile icon (its id, "IconMint"); the default icon's for an id it doesn't know.</summary>
		public static Color IconSwatch(string iconId)
		{
			foreach ((string id, Color swatch) in UiTokens.IconSwatches)
			{
				if (string.Equals(id, iconId, StringComparison.OrdinalIgnoreCase))
				{
					return swatch;
				}
			}

			return UiTokens.IconSwatches[0].Swatch;
		}
	}

	/// <summary>The mock-up's colours of one theme (UiTokens.Dark, UiTokens.Light).</summary>
	public sealed class MockupColors
	{
		public Color WindowBack { get; init; }
		public Color WindowBorder { get; init; }
		public Color DialogBorder { get; init; }
		public Color TopBarBack { get; init; }
		public Color TopBarLine { get; init; }
		public Color DialogFooterBack { get; init; }
		public Color DialogFooterLine { get; init; }
		public Color NavBack { get; init; }
		public Color NavLine { get; init; }
		public Color NavPinLine { get; init; }
		public Color NavText { get; init; }
		public Color NavSelectedBack { get; init; }
		public Color NavSelectedText { get; init; }
		public Color Accent { get; init; }
		public Color CardBack { get; init; }
		public Color CardBorder { get; init; }
		public Color CardTitle { get; init; }
		public Color Text { get; init; }
		public Color Muted { get; init; }
		public Color Hint { get; init; }
		public Color Placeholder { get; init; }
		public Color FormLabel { get; init; }
		public Color ListBack { get; init; }
		public Color ListBorder { get; init; }
		public Color RowBack { get; init; }
		public Color RowAlternate { get; init; }
		public Color RowLine { get; init; }
		public Color RowSelectedBack { get; init; }
		public Color RowSelectedBar { get; init; }
		public Color RowSelectedSub { get; init; }
		public Color RowName { get; init; }
		public Color RowSub { get; init; }
		public Color InputBack { get; init; }
		public Color InputBorder { get; init; }
		public Color InputArrow { get; init; }
		public Color ButtonBack { get; init; }
		public Color ButtonBorder { get; init; }
		public Color ButtonText { get; init; }
		public Color PrimaryBack { get; init; }
		public Color PrimaryBorder { get; init; }
		public Color PrimaryText { get; init; }
		public Color DangerBack { get; init; }
		public Color DangerBorder { get; init; }
		public Color DangerText { get; init; }
		public Color DisabledBack { get; init; }
		public Color DisabledBorder { get; init; }
		public Color DisabledText { get; init; }
		public Color PillBack { get; init; }
		public Color PillBorder { get; init; }
		public Color PillText { get; init; }
		public Color PillDot { get; init; }
		public Color Separator { get; init; }
		public Color SwatchBorder { get; init; }
		public Color ActionTitle { get; init; }
		public Color ActionDescription { get; init; }
		public Color HeaderMeta { get; init; }
		public Color KeyBoxUnsetText { get; init; }
		// The warning glyph on a mock-up dialog's danger square (Reset and Delete; the profile glyph is CardTitle on the primary square)
		public Color WarningGlyph { get; init; }
	}
}
