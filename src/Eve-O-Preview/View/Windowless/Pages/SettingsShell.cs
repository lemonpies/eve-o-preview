using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The settings window's shell as shell-top-bar-search.html draws it (README sections 5 and 6): the top bar with EVE-O's original icon,
	/// the title, the search and the window's minimize and close buttons; the side menu, always open at its drawn width (its items' press
	/// animation and keyboard: SideMenuElement); the page host, 802 x 498 at the English size, where the old pages stand until their
	/// rebuild (the transition rule); the footer with the save time or what the saving says instead. Built from its record's data on the
	/// window's canvas when the window is first shown (M2); a press on the top bar or the window's background moves the borderless window,
	/// a menu item chooses its page, the buttons raise what the window acts on
	/// </summary>
	public sealed class SettingsShell
	{
		/// <summary>The shell's record in LayoutData (the one record EVE-O reads at run time).</summary>
		public const string DataName = "shell-top-bar-search";

		/// <summary>The settings window's name in window-sizes.tsv: its size and its texts' forms per language.</summary>
		public const string WindowName = "settings";

		// The shell's elements by their names in the record
		internal const string TopBarName = "top";
		internal const string MenuName = "nav";
		internal const string MinimizeButtonName = "wb#0";
		internal const string CloseButtonName = "wb#1";
		internal const string HostName = "host";
		internal const string FooterName = "foot:6d7ea191cf";
		// The footer's text where the record draws it in a span of its own inside the footer (the Previews page's two tabs)
		internal const string FooterSpanName = "span:6d7ea191cf";
		internal const string ResultsListName = "plist.srch-pop";
		// The top-left icon (the original icon, README section 5), in its box app-ico
		internal const string AppIconName = "svg#0";
		// The search box: the record's drawn box (open in view page, typed in 2a and 3a), every view's "searchbox…"
		internal const string SearchBoxName = "searchbox";
		// The magnifier the box takes the place of: every page's record draws it at rest left of minimize (06-profiles, 02-previews: .tb-btn)
		internal const string MagnifierName = "tb-btn";

		// The magnifier at rest as the pages draw it (06-profiles.layout.json page view: tb-btn [829, 6.5, 28, 24], a Bare button with no fill
		// or border of its own and its Search icon 12 px in TitleButtonGlyph): 6 px left of minimize (wb#0 at 863)
		internal const float MagnifierWidth = 28f;
		internal const float MagnifierHeight = 24f;
		internal const float MagnifierGap = 6f;

		/// <summary>The settings window's drawn size, English's (README section 3), where the table has no row for a language.</summary>
		public static readonly SizeF DrawnSize = new SizeF(930f, 560f);

		/// <summary>
		/// The page host's place in the window, from the record (host [127, 37, 802, 498] in the 930 x 560 frame): its left and top, and the
		/// shell's room right of it and under it (the frame's 1 px edge; the footer's 24 px and the edge). The window places the old pages'
		/// host by it before the shell's first layout (M2, lesson E-r9-8)
		/// </summary>
		public static readonly (float Left, float Top, float Right, float Bottom) HostInsets = (127f, 37f, 1f, 25f);

		/// <summary>The page host's place in a window of this size (logical px), as the shell's layout gives it.</summary>
		public static RectangleF HostIn(SizeF window) => RectangleF.FromLTRB(HostInsets.Left, HostInsets.Top, window.Width - HostInsets.Right, window.Height - HostInsets.Bottom);

		// The footer's status rows (02-previews.spec.tsv, its texts row): the locale rows of the keys the record lists for the footer
		private static readonly Dictionary<FooterLine, string> FooterKeys = new Dictionary<FooterLine, string>
		{
			[FooterLine.NotSaved] = "3d56409d02",
			[FooterLine.HotkeyNotSaved] = "75bc23c31c",
			[FooterLine.SavingPaused] = "19dbaa8628",
			[FooterLine.Reloaded] = "75050c6d85",
			[FooterLine.SwitchedToNewProfile] = "d6d5e458d6",
			// 08-about-footer-after-copy: the line after Copy version info worked, and the one when another program holds the clipboard
			[FooterLine.Copied] = "0e73834873",
			[FooterLine.ClipboardInUse] = "8ec0c9f00c",
		};

		/// <summary>How long the footer's "Copied to clipboard" line stays (08f's notes, D14).</summary>
		internal const int CopiedMilliseconds = 3000;

		/// <summary>How long the footer's "clipboard is in use" line stays (08f's notes, D15).</summary>
		internal const int ClipboardInUseMilliseconds = 5000;

		// What each of the side menu's 8 drawn items hosts until its page is rebuilt (the brief), in the drawn order: the old page by its key
		// in the window (MainForm.RegisterAllPages), at most one per item
		private static readonly string[][] Transition =
		{
			// General: no old page; the drawn page 01 on its own record's canvas (MainForm.GeneralCanvas.cs)
			Array.Empty<string>(),
			// Previews: no old page; the drawn page on its two tabs' canvases (MainForm.PreviewsCanvas.cs)
			Array.Empty<string>(),
			// Characters: no old page; the drawn page 03 on its own record's canvas (MainForm.CharactersCanvas.cs)
			Array.Empty<string>(),
			// Cycle groups: no old page; the drawn page 04 on its own record's canvas (MainForm.CycleGroupsCanvas.cs)
			Array.Empty<string>(),
			// Intel: no old page; the drawn page 05 on its own record's canvas (MainForm.IntelCanvas.cs)
			Array.Empty<string>(),
			// Profiles: no old page; the drawn page 06 on its own record's canvas (MainForm.ProfilesPage.cs)
			Array.Empty<string>(),
			// Setup: no old page; the drawn page 07 on its own record's canvas (MainForm.SetupCanvas.cs)
			Array.Empty<string>(),
			// About: no old page; the drawn page 08 on its own record's canvas (MainForm.AboutCanvas.cs)
			Array.Empty<string>(),
		};

		private static LayoutData _data;

		private readonly Canvas _canvas;
		private readonly ViewData _view;
		private FooterLine _footer;
		private bool _quiet;
		// The last line the window gave (a save, a status): what the footer shows again when a copy line's time is up
		private (FooterLine Line, DateTime Time, string Profile) _given = (FooterLine.None, default, null);
		// When the copy line shown goes (ms on FooterClock), or null while none shows
		private long? _copyUntil;
		private Timer _copyTimer;

		private SettingsShell(Canvas canvas, ViewData view, Func<LayoutTexts, PageFromData.Built> build)
		{
			this._canvas = canvas;
			this._view = view;
			// The borderless window moves by its background: the top bar and the window's empty parts (README section 6)
			canvas.MovesWindow = true;
			// The texts take the forms the size solver chose at the window's width in the language
			canvas.LayoutWindow = WindowName;
			this.Built = build(this.Texts);
			this.Bind();
		}

		/// <summary>The shell's record, read on the first build (M2).</summary>
		public static LayoutData Data => SettingsShell._data ??= LayoutData.Load(DataName);

		/// <summary>The number of the side menu's drawn items.</summary>
		public static int ItemCount => SettingsShell.Transition.Length;

		/// <summary>The side menu's General item (01, the 1st drawn item): the drawn page 01, its record's whole window.</summary>
		public const int GeneralItem = 0;

		/// <summary>The side menu's Previews item (the 2nd drawn item): the drawn page, its two tabs each its record's whole window.</summary>
		public const int PreviewsItem = 1;

		/// <summary>The side menu's Characters item (03, the 3rd drawn item): the drawn page 03, its record's whole window.</summary>
		public const int CharactersItem = 2;

		/// <summary>The side menu's Cycle groups item (04, the 4th drawn item): the drawn page 04, its record's whole window.</summary>
		public const int CycleGroupsItem = 3;

		/// <summary>The side menu's Profiles item (06, the 6th drawn item): the drawn page 06, its record's whole window.</summary>
		public const int ProfilesItem = 5;

		/// <summary>The side menu's Intel item (05, the 5th drawn item): the drawn page 05, its record's whole window.</summary>
		public const int IntelItem = 4;

		/// <summary>The side menu's Setup item (07, the 7th drawn item): the drawn page 07, its record's whole window.</summary>
		public const int SetupItem = 6;

		/// <summary>The side menu's About item (08, the 8th drawn item): the drawn page 08, its record's whole window.</summary>
		public const int AboutItem = 7;

		public Canvas Canvas => this._canvas;

		internal PageFromData.Built Built { get; }

		public SideMenuElement Menu { get; private set; }

		public ButtonElement MinimizeButton { get; private set; }

		public ButtonElement CloseButton { get; private set; }

		/// <summary>The magnifier at rest (view page only; null in a view that draws the box open).</summary>
		public ButtonElement Magnifier { get; private set; }

		/// <summary>The search box (view page: shown in the magnifier's place while the search is open).</summary>
		public SearchBoxElement SearchBox { get; private set; }

		/// <summary>The page host: where an old page stands (the Characters and Setup items).</summary>
		public Element Host { get; private set; }

		/// <summary>The clock the copy lines' time runs on (ms); a test steps it and calls CheckCopyLine, no test waits (D16).</summary>
		internal Func<long> FooterClock { get; set; } = () => Environment.TickCount64;

		/// <summary>The footer's line as the layout gave it.</summary>
		public Element Footer { get; private set; }

		/// <summary>A side-menu item chose its page (its index in the drawn order).</summary>
		public Action<int> PageChosen { get; set; }

		public Action MinimizeRequested { get; set; }

		public Action CloseRequested { get; set; }

		/// <summary>The word typed in the search changed (empty: the box was cleared).</summary>
		public Action<string> SearchQueryChanged { get; set; }

		/// <summary>A result of the search was opened: its index in the results the window gave last.</summary>
		public Action<int> SearchResultChosen { get; set; }

		/// <summary>The search box closed (Esc, the focus leaving it).</summary>
		public Action SearchClosed { get; set; }

		/// <summary>
		/// The settings window's size in a language in logical px, its default and its minimum (README section 3): the size solver's
		/// (window-sizes.tsv), the drawn 930 x 560 where the table has no row
		/// </summary>
		public static SizeF WindowSizeIn(string language) => WindowSizes.Of(WindowName, language) ?? DrawnSize;

		/// <summary>Builds the shell's view (page: the window's; 2a and 3a: the search's drawn states) on a canvas, in the canvas's language.</summary>
		public static SettingsShell Create(Canvas canvas, ViewData view = null)
		{
			view ??= SettingsShell.Data.View("page");
			return new SettingsShell(canvas, view, texts => PageFromData.Build(canvas, view, texts));
		}

		/// <summary>
		/// The shell round a rebuilt page: a page's record draws the whole window, the shell's parts under the same names round its page in the
		/// host (06-profiles' page view). The page builds its view on the canvas with the shell's texts (the footer's line), then the shell binds
		/// its parts in it; the magnifier the page's record draws takes the search box as the shell's does
		/// </summary>
		internal static SettingsShell Around(Canvas canvas, ViewData view, Func<LayoutTexts, PageFromData.Built> buildPage)
		{
			return new SettingsShell(canvas, view, buildPage);
		}

		/// <summary>The old page a drawn side-menu item hosts until its page is rebuilt (none or one).</summary>
		public static IReadOnlyList<string> HostedBy(int item)
		{
			return item >= 0 && item < SettingsShell.Transition.Length ? SettingsShell.Transition[item] : Array.Empty<string>();
		}

		/// <summary>The side-menu item that hosts an old page by its key, or -1 for a key no item hosts.</summary>
		public static int ItemOf(string page)
		{
			for (int item = 0; item < SettingsShell.Transition.Length; item++)
			{
				if (SettingsShell.Transition[item].Any(hosted => string.Equals(hosted, page, StringComparison.OrdinalIgnoreCase)))
				{
					return item;
				}
			}

			return -1;
		}

		private void Bind()
		{
			T Find<T>(string name) where T : Element => this._canvas.Find(name) as T;
			this.Menu = Find<SideMenuElement>(MenuName);
			this.MinimizeButton = Find<ButtonElement>(MinimizeButtonName);
			this.CloseButton = Find<ButtonElement>(CloseButtonName);
			this.Host = this._canvas.Find(HostName);
			this.Footer = this._canvas.Find(FooterName) ?? this._canvas.Find(FooterSpanName);
			if (Find<BoxElement>(TopBarName) is BoxElement top)
			{
				top.MovesWindowOnDrag = true;
			}

			this.Menu.SelectionChanged += (sender, e) => this.MenuChose(this.Menu.SelectedIndex);
			this.MinimizeButton.Clicked += (sender, e) => this.MinimizeRequested?.Invoke();
			this.CloseButton.Clicked += (sender, e) => this.CloseRequested?.Invoke();
			// The settings search is the top bar's only, never a box of the page host (page 04's Add to group box is the page's own)
			Element topBar = Find<BoxElement>(TopBarName);
			List<Element> drawnSearch = this._canvas.Elements.OfType<TextFieldElement>().Where(b => b.Name.StartsWith(SearchBoxName, StringComparison.Ordinal) && SettingsShell.IsIn(b, topBar)).Cast<Element>().ToList();
			// A page's record draws the magnifier at rest where the shell's draws the box open (06-profiles' tb-btn): it takes the box the same way,
			// in each page view a page is built from (a second tab on a canvas of its own)
			if (drawnSearch.Count == 0 && this._view.Kind == "page" && Find<ButtonElement>(MagnifierName) is ButtonElement drawnMagnifier && SettingsShell.IsIn(drawnMagnifier, topBar))
			{
				drawnSearch.Add(drawnMagnifier);
			}

			foreach (Element drawn in drawnSearch)
			{
				this.BindSearch(drawn);
			}

			// The results the record draws open (2a: "preview", 3a: "No settings found"): a row picked opens its result, as a click on a row of
			// the box's popup does (SearchResultsPopup)
			if (Find<ListBoxElement>(ResultsListName) is ListBoxElement results)
			{
				results.SelectionChanged += (sender, e) => this.SearchResultChosen?.Invoke(results.SelectedIndex);
			}
		}

		// Whether an element is in the top bar (none drawn: everywhere, as before)
		private static bool IsIn(Element element, Element topBar)
		{
			if (topBar == null)
			{
				return true;
			}

			for (Element walk = element; walk != null; walk = walk.Parent)
			{
				if (ReferenceEquals(walk, topBar))
				{
					return true;
				}
			}

			return false;
		}

		// The view page draws the box open (state 1a, the prompt and the caret): at rest the window shows the magnifier in its place, the box
		// the engine's search box over it (SearchBoxElement). A view that draws the box typed (2a, 3a) keeps it as drawn, its word the query. A
		// page's record draws the magnifier itself, in each of its page views: it is put in the same place the same way
		private void BindSearch(Element drawn)
		{
			if (this._view.Name != "page" && drawn is TextFieldElement typed)
			{
				typed.ValueChanged += (sender, e) => this.SearchQueryChanged?.Invoke(typed.Value);
				return;
			}

			Element parent = drawn.Parent;
			int? place = drawn.DocumentIndex;
			parent.Remove(drawn);
			this.Magnifier = parent.Add(new ButtonElement(MagnifierName, string.Empty, ButtonStyle.Bare)
			{
				Icon = IconName.Search,
				BareIconSize = SearchBoxElement.IconSize,
				DocumentIndex = place,
			});
			string placeholder = LayoutPass.LocaleText(SettingsShell.Data.View("page").Find("span:69dc5abf9c"), this._canvas.Language);
			string nothing = LayoutPass.LocaleText(SettingsShell.Data.View("page-3a-dark-theme-930-560-px").Find("srch-txt:89bb9fcb1e"), this._canvas.Language);
			// A page that draws a search box of its own by that name (04's Add to group) keeps the name: the top bar's takes another, so what
			// finds an element by its name finds the page's
			string name = this._canvas.Find(SearchBoxName) == null ? SearchBoxName : SearchBoxName + ".top";
			this.SearchBox = parent.Add(new SearchBoxElement(name, placeholder, nothing) { DocumentIndex = place });
			this.SearchBox.Attach(this.Magnifier);
			this.SearchBox.QueryChanged += (sender, e) => this.SearchQueryChanged?.Invoke(this.SearchBox.Value);
			// The row opened (a click opens the row clicked, Enter the selected one): its place among the results the box lists
			this.SearchBox.ResultChosen += (sender, result) => this.SearchResultChosen?.Invoke(this.SearchBox.Results.ToList().IndexOf(result));
			this.SearchBox.Closed += (sender, e) => this.SearchClosed?.Invoke();
			this.PlaceMagnifier();
			this._canvas.Resize += (sender, e) => this.PlaceMagnifier();
		}

		/// <summary>The magnifier at rest where every page draws it: 6 px left of minimize, centred on it in height.</summary>
		internal void PlaceMagnifier()
		{
			// A shell the window built again (a language change) left the canvas: its magnifier is placed no more
			if (this.Magnifier?.Canvas == null)
			{
				return;
			}

			// The canvas lays out again at its new size after this event: the pass is asked for now, and reading minimize's place runs it
			this._canvas.LayOut();
			RectangleF minimize = this.MinimizeButton.Bounds;
			this.Magnifier.Bounds = new RectangleF(minimize.Left - MagnifierGap - MagnifierWidth, minimize.Top + ((minimize.Height - MagnifierHeight) / 2f), MagnifierWidth, MagnifierHeight);
		}

		private void MenuChose(int index)
		{
			if (!this._quiet)
			{
				this.PageChosen?.Invoke(index);
			}
		}

		/// <summary>The item of the page shown, selected in the menu (nothing is raised).</summary>
		public void ShowItem(int index)
		{
			bool was = this._quiet;
			this._quiet = true;
			try
			{
				this.Menu.SelectedIndex = index;
			}
			finally
			{
				this._quiet = was;
			}
		}

		/// <summary>
		/// The footer's line: Saved and Reloaded with the time in the language's long time format, the switch with the profile's name; "Not
		/// saved", "Hotkey not saved" and "Saving paused" in 08's footer amber, the others in the footer's colour; None shows nothing
		/// (before the first save). A line stays until the next replaces it
		/// </summary>
		public void ShowFooter(FooterLine line, DateTime time = default, string profile = null)
		{
			// A line from the window (a save comes sooner) takes the copy line's place at once
			this._given = (line, time, profile);
			this._copyUntil = null;
			this._copyTimer?.Stop();
			this.ShowLine(line, time, profile);
		}

		/// <summary>
		/// The footer's line after Copy version info (08f, D14, D15): "Copied to clipboard" for 3 s, or the clipboard-in-use line for 5 s; a
		/// repeated copy restarts the time. When it is up the line the window gave last comes back (CheckCopyLine; Q2)
		/// </summary>
		internal void ShowCopyLine(bool copied)
		{
			this._copyUntil = this.FooterClock() + (copied ? CopiedMilliseconds : ClipboardInUseMilliseconds);
			this.ShowLine(copied ? FooterLine.Copied : FooterLine.ClipboardInUse, default, null);
			if (this._copyTimer == null)
			{
				this._copyTimer = new Timer { Interval = 100 };
				this._copyTimer.Tick += (sender, e) => this.CheckCopyLine();
			}

			this._copyTimer.Start();
		}

		/// <summary>The line the footer shows now, the copy lines included (test seam).</summary>
		internal FooterLine FooterShown => this._footer;

		/// <summary>Whether a copy line shows now (its time is not up yet).</summary>
		internal bool CopyLineShown => this._copyUntil.HasValue;

		/// <summary>The copy line goes when its time is up: the line the window gave last is shown again.</summary>
		internal void CheckCopyLine()
		{
			if (this._canvas.IsDisposed)
			{
				this._copyTimer?.Stop();
				return;
			}

			if (this._copyUntil.HasValue && this.FooterClock() >= this._copyUntil.Value)
			{
				this._copyUntil = null;
				this._copyTimer?.Stop();
				this.ShowLine(this._given.Line, this._given.Time, this._given.Profile);
			}
		}

		private void ShowLine(FooterLine line, DateTime time, string profile)
		{
			this._footer = line;
			if (this.Footer is BoxElement box)
			{
				box.TextInk = line == FooterLine.NotSaved || line == FooterLine.HotkeyNotSaved || line == FooterLine.SavingPaused || line == FooterLine.ClipboardInUse
					? Token.CharactersAltImpStWarnText
					: line == FooterLine.Copied ? Token.CharactersGridImpStOpenText : Token.FooterText;
			}

			if (line == FooterLine.Saved || line == FooterLine.Reloaded)
			{
				this._canvas.SetTimeSlot(this.Footer, 0, time);
			}
			else if (line == FooterLine.SwitchedToNewProfile)
			{
				this._canvas.SetSlot(this.Footer, 0, profile ?? string.Empty);
			}
			else
			{
				this._canvas.LayOut();
			}
		}

		// Every text of the view in a language: the footer's the line it shows (the record draws "Saved {0}"; a status row in its place, nothing
		// before the first save), every other text the locale's
		private string Texts(ElementData element, string language)
		{
			if ((element.Name == FooterName) || (element.Name == FooterSpanName))
			{
				// Nothing before the first save (the record's "Saved 20:18:28" is its sample data, README 5)
				if (this._footer == FooterLine.None)
				{
					return string.Empty;
				}

				if (SettingsShell.FooterKeys.TryGetValue(this._footer, out string key))
				{
					return TextAlternates.Text(new TextAlternate { Key = key, Locale = "Windowless.t." + key }, language, string.Empty);
				}
			}

			return LayoutPass.LocaleText(element, language);
		}
	}

	/// <summary>The footer's lines: none yet, the save time, or what the saving says instead.</summary>
	public enum FooterLine
	{
		None,
		Saved,
		Reloaded,
		NotSaved,
		HotkeyNotSaved,
		SavingPaused,
		SwitchedToNewProfile,
		Copied,
		ClipboardInUse,
	}
}
