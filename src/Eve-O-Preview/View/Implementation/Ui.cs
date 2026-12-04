using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	public static class Ui
	{
		public const int Gap = 8;
		// The nav list is open all the time at NavListWidth, with the window wider by the difference to NavStripWidth. A player who minimized it
		// has an icon strip of NavStripWidth next to the page that slides out to NavListWidth over the page (MainForm.NavStrip.cs). 126 is 10%
		// narrower than the 140 it was. measured 35 to 40% on English (88 to 91 fits every English name), but checked every language: the Previews
		// page of Swedish, Danish and Norwegian is one 17-letter word (Förhandsvisningar, Forhåndsvisninger) that needs 99 px of text in the
		// selected (bold) row after the largest shrink GetNavItemFont allows, which is 124 with the icon and margins; 126 leaves 2 px. Without
		// those three names the widest is French Renseignement at 83 px of text, which is 108
		public const int NavListWidth = 126;
		public const int NavStripWidth = 26;
		public const int TopBarHeight = 36;
		public const int FooterHeight = 24;
		public const int MinimumWindowWidth = 660;
		// 507 is the window's minimum height, set (it was 420, when the Advanced cards could be hidden), and not the Overlay page's ask: with its
		// six cards (put the Preview card on it) the page asks 514 of the host with the Advanced switch on and 510 with it off, so below the default
		// height the host may scroll it (reworded this)
		public const int MinimumWindowHeight = 507;
		public const int CompactWindowWidth = 780;
		// 600 makes the host 540 high, which holds every page at the default size: General, the tallest, needs 474 with the Advanced switch off and
		// 516 with it on, measured at 780 wide; at 520 the host was 460 and General was cut by 14 and 56 with no scroll bar
		public const int CompactWindowHeight = 600;
		public const int AdvancedWindowWidth = 800;
		// The window height the Advanced switch sets when on (the automatic size, MainForm.ApplyAutomaticWindowSize): room for the tallest page with
		// its Advanced cards, the game log's card included, without a scroll bar
		public const int AdvancedWindowHeight = 660;
		// The height before the game log's card: profiles still hold it as the automatic size (MainForm.WithoutOldAutomaticSize)
		public const int OldAdvancedWindowHeight = 560;
		public const int DefaultWindowWidth = CompactWindowWidth;
		public const int DefaultWindowHeight = CompactWindowHeight;

		// Spacing (logical pixels, scaled by DPI at runtime)
		public const int PagePadding = 8;
		public const int GroupGap = 8;
		public const int CardInnerPadding = 8;
		public const int RowGap = 2;
		public const int CardHeaderPadTop = 4;
		public const int NavItemHeight = 30;
		// The widest a wrapped line of text inside a card may be (logical pixels): long check box and hint texts wrap here instead of stretching the card
		public const int CardTextMaxWidth = 300;
		// how far the left edge of a page's cards, intro line and loose controls lies from the page's padding (logical pixels): the margin of
		// a card in a column. A page that docks its cards on the page itself (Profiles) or places its labels (About) adds it
		public const int PageContentInset = 4;

		// (layout plan rules R1 to R5, logical pixels): the widest a page's content stands (R1), and the Characters page's own
		public const int PageMaxWidth = 1080;
		public const int CharactersPageMaxWidth = 1360;
		// The widest a line of standalone prose or a notice wraps at (R2), and how far a sub-bullet's lines stand past its heading
		public const int ReadingWidth = 600;
		public const int HangingIndent = 16;
		// A dialog's outer padding (R3)
		public const int DialogPadding = 12;
		// Below these page-host widths a page's cards stand in one column (R5): the general card pages, and Intel's two cards
		public const int CardColumnBreakpoint = 640;
		public const int IntelBreakpoint = 520;
		// The narrowest a card in a column may be, and the Profiles card's limits (outer, with its frame): its list scrolls inside
		public const int CardMinWidth = 240;
		public const int ProfilesCardMinWidth = 360;
		public const int ProfilesCardMaxWidth = 760;
		public const int ProfilesCardMaxHeight = 480;

		public static readonly UiPalette DarkPalette = new UiPalette
		{
			WindowBack = Color.FromArgb(32, 32, 32),
			TopBarBack = Color.FromArgb(25, 25, 25),
			FooterBack = Color.FromArgb(25, 25, 25),
			NavBack = Color.FromArgb(28, 28, 28),
			NavSelectedBack = Color.FromArgb(45, 45, 48),
			NavSelectedText = Color.FromArgb(255, 255, 255),
			NavText = Color.FromArgb(208, 208, 208),
			PageBack = Color.FromArgb(32, 32, 32),
			CardBack = Color.FromArgb(37, 37, 37),
			CardBorder = Color.FromArgb(62, 62, 62),
			HeadingText = Color.FromArgb(125, 211, 252),
			BodyText = Color.FromArgb(240, 240, 240),
			MutedText = Color.FromArgb(182, 182, 182),
			// Text of a disabled control: 4.7:1 on the card (5.0:1 on the page), clearly below BodyText
			DisabledText = Color.FromArgb(142, 142, 142),
			InputBack = Color.FromArgb(54, 54, 54),
			InputBorder = Color.FromArgb(88, 88, 88),
			ButtonBack = Color.FromArgb(60, 60, 60),
			ButtonBorder = Color.FromArgb(96, 96, 96),
			Accent = Color.FromArgb(56, 189, 248),
			HeaderLinkText = Color.FromArgb(56, 189, 248),
			HeaderMutedText = Color.FromArgb(182, 182, 182),
			AccentSoft = Color.FromArgb(30, 68, 92),
			GridHeaderBack = Color.FromArgb(52, 52, 52),
			GridSelectionBack = Color.FromArgb(30, 68, 92)
		};

		public static readonly UiPalette LightPalette = new UiPalette
		{
			WindowBack = Color.FromArgb(243, 243, 243),
			TopBarBack = Color.FromArgb(234, 234, 234),
			FooterBack = Color.FromArgb(234, 234, 234),
			NavBack = Color.FromArgb(238, 238, 238),
			NavSelectedBack = Color.FromArgb(226, 232, 240),
			NavSelectedText = Color.FromArgb(15, 23, 42),
			NavText = Color.FromArgb(54, 54, 54),
			PageBack = Color.FromArgb(243, 243, 243),
			CardBack = Color.FromArgb(238, 238, 238),
			CardBorder = Color.FromArgb(204, 204, 204),
			HeadingText = Color.FromArgb(3, 105, 161),
			BodyText = Color.FromArgb(26, 26, 26),
			MutedText = Color.FromArgb(102, 102, 102),
			// Text of a disabled control: 4.5:1 on the card (4.7:1 on the page), the dark palette's relationship to its own background
			DisabledText = Color.FromArgb(108, 108, 108),
			InputBack = Color.FromArgb(255, 255, 255),
			InputBorder = Color.FromArgb(184, 184, 184),
			ButtonBack = Color.FromArgb(245, 245, 245),
			ButtonBorder = Color.FromArgb(188, 188, 188),
			Accent = Color.FromArgb(2, 132, 199),
			// Text on the group header band (226) and its selected look (224, 242, 254) needs 4.5:1; Accent is 3.2:1 there
			HeaderLinkText = Color.FromArgb(3, 105, 161),
			HeaderMutedText = Color.FromArgb(96, 96, 96),
			AccentSoft = Color.FromArgb(224, 242, 254),
			GridHeaderBack = Color.FromArgb(226, 226, 226),
			GridSelectionBack = Color.FromArgb(224, 242, 254)
		};

		// the test seam for the main window's DPI. A test process runs at 96 DPI and cannot be made to run at another (WinForms keeps the system DPI
		// in an initonly field), so a test sets the DPI one main window answers at, and the window's own layout code (Px and Dpi below, in place of
		// LogicalToDeviceUnits and DeviceDpi) then lays out as it would at that DPI. Only tests set it. It applies to the window it was set for, and
		// to the controls inside it, on the thread that set it: a dialog, or a control nobody has put in that window yet, answers at the DPI
		// WinForms gives it. With nothing set, Px and Dpi are the plain WinForms calls
		[ThreadStatic]
		private static Form _testDpiWindow;

		[ThreadStatic]
		private static int _testDpi;

		/// <summary>The logical pixels as device pixels for a control: its LogicalToDeviceUnits, or the same scaling at the test DPI when the control is in the window a test set one for.</summary>
		public static int Px(Control control, int logical)
		{
			int testDpi = Ui.TestDpiOf(control);
			return testDpi == 0 ? control.LogicalToDeviceUnits(logical) : (int)Math.Round(logical * (testDpi / 96.0));
		}

		/// <summary>The DPI a control answers at: its DeviceDpi, or the test DPI when the control is in the window a test set one for.</summary>
		public static int Dpi(Control control)
		{
			int testDpi = Ui.TestDpiOf(control);
			return testDpi == 0 ? control.DeviceDpi : testDpi;
		}

		/// <summary>Tests only: the main window and its controls answer at this DPI (144 is 150 %) on this thread, until <see cref="ClearTestDpi"/>.</summary>
		public static void SetTestDpi(Form window, int dpi)
		{
			Ui._testDpiWindow = window;
			Ui._testDpi = dpi;
		}

		/// <summary>Tests only: takes the test DPI back, when it was set for this window.</summary>
		public static void ClearTestDpi(Form window)
		{
			if (Ui._testDpiWindow == window)
			{
				Ui._testDpiWindow = null;
				Ui._testDpi = 0;
			}
		}

		private static int TestDpiOf(Control control)
		{
			if (Ui._testDpiWindow == null || control == null)
			{
				return 0;
			}

			return control.TopLevelControl == Ui._testDpiWindow ? Ui._testDpi : 0;
		}

		public static UiPalette CurrentPalette { get; set; } = DarkPalette;

		public static UiPalette PaletteOf(bool dark) => dark ? DarkPalette : LightPalette;

		public static void ApplyTheme(AppTheme theme)
		{
			CurrentPalette = PaletteOf(theme != AppTheme.Light);
		}
	}

	public sealed class UiPalette
	{
		public Color WindowBack { get; init; }
		public Color TopBarBack { get; init; }
		public Color FooterBack { get; init; }
		public Color NavBack { get; init; }
		public Color NavSelectedBack { get; init; }
		public Color NavSelectedText { get; init; }
		public Color NavText { get; init; }

		/// <summary>The soft highlight of the page under the pointer: the selected page's background, a little lighter (nearer the strip's).</summary>
		public Color NavHoverBack => Color.FromArgb(
			this.NavBack.R + (this.NavSelectedBack.R - this.NavBack.R) * 3 / 4,
			this.NavBack.G + (this.NavSelectedBack.G - this.NavBack.G) * 3 / 4,
			this.NavBack.B + (this.NavSelectedBack.B - this.NavBack.B) * 3 / 4);
		public Color PageBack { get; init; }
		public Color CardBack { get; init; }
		public Color CardBorder { get; init; }
		public Color HeadingText { get; init; }
		public Color BodyText { get; init; }
		public Color MutedText { get; init; }

		/// <summary>The text colour of a disabled control (a button, check box, radio button or label): readable, and clearly less than BodyText in both themes.</summary>
		public Color DisabledText { get; init; }
		public Color InputBack { get; init; }
		public Color InputBorder { get; init; }
		public Color ButtonBack { get; init; }
		public Color ButtonBorder { get; init; }
		public Color Accent { get; init; }
		public Color AccentSoft { get; init; }

		/// <summary>The colours of text on a group header band of the Characters grid (the band and its selected look): a link-like text, and the muted keys text. The dark palette's equal Accent and MutedText; the light palette's are darker, for 4.5:1.</summary>
		public Color HeaderLinkText { get; init; }
		public Color HeaderMutedText { get; init; }
		public Color GridHeaderBack { get; init; }
		public Color GridSelectionBack { get; init; }

		private SolidBrush _cardBackBrush;
		private Pen _cardBorderPen;
		private SolidBrush _pageBackBrush;
		private SolidBrush _navBackBrush;
		private SolidBrush _navSelectedBackBrush;
		private SolidBrush _navHoverBackBrush;
		private SolidBrush _accentBrush;

		public SolidBrush CardBackBrush => this._cardBackBrush ??= new SolidBrush(this.CardBack);
		public Pen CardBorderPen => this._cardBorderPen ??= new Pen(this.CardBorder, 1f);
		public SolidBrush PageBackBrush => this._pageBackBrush ??= new SolidBrush(this.PageBack);
		public SolidBrush NavBackBrush => this._navBackBrush ??= new SolidBrush(this.NavBack);
		public SolidBrush NavSelectedBackBrush => this._navSelectedBackBrush ??= new SolidBrush(this.NavSelectedBack);
		public SolidBrush NavHoverBackBrush => this._navHoverBackBrush ??= new SolidBrush(this.NavHoverBack);
		public SolidBrush AccentBrush => this._accentBrush ??= new SolidBrush(this.Accent);
	}
}
