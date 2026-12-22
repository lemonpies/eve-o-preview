using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	// The Import cycle groups window's own rules: the tab, each tab's rows and their ticks, the count line, Bring in, and the drawn view they
	// make. The launcher tab reads nothing until Scan Launcher (B13); the config file tab reads the path in its box when the focus leaves it or
	// on Browse… (B24). Bring in hands the ticked rows to the presenter and the window stays open, the rows brought in showing "already exists"
	// (B19); only Bring in is ever greyed, while no row is ticked
	internal sealed partial class CycleGroupsImportWindow
	{
		// The Characters cell names every character of a group of up to three, else the first two and "+ {N-2} more" (B16, lt:198)
		internal const int NamesShownWhole = 3;
		internal const int NamesShownCut = 2;

		// The key text of a direction with no key (the drawn "F18 / —", rd:917)
		internal const string NoKey = "—";

		// The rows of the window's texts (the approved rows the records draw)
		private const string CharactersMoreRow = "01af2476cd";
		private const string IdRow = "5f01deae7c";
		private const string NewRow = "f3e0eb627c";
		private const string NewOneIdRow = "bd231ced67";
		private const string NewIdsRow = "d436579e6f";
		private const string ExistsRow = "57fc2642d8";
		private const string FileNewRow = "c2a6b03f19";
		private const string MembersRow = "4a772ba93b";
		private const string MembersPriorityRow = "dfd7f9cffb";
		private const string MemberRow = "71daeee868";
		private const string MemberPriorityRow = "36a05b1128";

		private readonly List<CycleGroupImportRow> _launcherRows = new List<CycleGroupImportRow>();
		private readonly List<CycleGroupImportRow> _fileRows = new List<CycleGroupImportRow>();
		private readonly HashSet<string> _ticked = new HashSet<string>(StringComparer.Ordinal);
		// Weak: a re-made row's old tick is not kept for the window's life
		private readonly System.Runtime.CompilerServices.ConditionalWeakTable<CheckBoxElement, object> _wiredTicks = new System.Runtime.CompilerServices.ConditionalWeakTable<CheckBoxElement, object>();
		private CycleGroupsImportTab _tab = CycleGroupsImportTab.Launcher;
		private bool _scanned;
		private bool _fileRead;
		private string _readPath;
		private bool _quiet;
		private bool _syncing;

		/// <summary>Scan Launcher: the launch groups found (the presenter asks the game-log question first), or null where nothing was read.</summary>
		internal Func<IReadOnlyList<CycleGroupImportRow>> ScanRequested { get; set; }

		/// <summary>A path to read (typed, or picked by Browse…): the file's cycle groups, or null where it can't be read (the presenter says so).</summary>
		internal Func<string, IReadOnlyList<CycleGroupImportRow>> ReadRequested { get; set; }

		/// <summary>Browse…: the path Windows' open dialog gives, or null.</summary>
		internal Func<string> BrowseRequested { get; set; }

		/// <summary>Bring in: the presenter adds the ticked rows (a tab's, in the table's order) and answers the keys it left off.</summary>
		internal Func<CycleGroupsImportTab, IReadOnlyList<CycleGroupImportRow>, IReadOnlyList<CycleGroupKeyLeftOff>> BringInRequested { get; set; }

		/// <summary>Whether a cycle group has a name now (a row shows "already exists").</summary>
		internal Func<string, bool> NameInUse { get; set; }

		/// <summary>
		/// Whether another profile was loaded since the window opened: Scan Launcher, the path and Bring in then do nothing, the window left
		/// as it is
		/// </summary>
		internal Func<bool> ProfileChanged { get; set; }

		private bool Stale => this.ProfileChanged?.Invoke() ?? false;

		/// <summary>The tab shown.</summary>
		internal CycleGroupsImportTab Tab => this._tab;

		/// <summary>The rows of the tab shown, in the table's order.</summary>
		internal IReadOnlyList<CycleGroupImportRow> ShownRows => this._tab == CycleGroupsImportTab.Launcher ? this._launcherRows : this._fileRows;

		/// <summary>The rows of the tab shown that are ticked, in the table's order.</summary>
		internal IReadOnlyList<CycleGroupImportRow> TickedRows => this.ShownRows.Where((row, i) => this._ticked.Contains(this.KeyOf(i))).ToList();

		/// <summary>Whether Bring in can be pressed: a row of the tab shown is ticked.</summary>
		internal bool CanBringIn => this.TickedRows.Count > 0;

		/// <summary>The drawn view the window shows now ("page/view").</summary>
		internal string ShownView => this.States.Shown.Page + "/" + this.States.Shown.Name;

		/// <summary>
		/// A test seam (row L52): the launcher tab's view for the picture builder only, 2a's own part-import-launcher, which the window never
		/// shows by itself (its launcher tab is always the launcher table's drawing); null in the product
		/// </summary>
		internal string PicturedView { get; set; }

		/// <summary>The keys the last Bring in left off, as the lines under the table say them (B28), at most five holders and "+ {0} more".</summary>
		internal IReadOnlyList<string> KeyLines { get; private set; } = Array.Empty<string>();

		/// <summary>
		/// Opens the window on a tab, the path box holding a path (the newest configuration found) or empty: the launcher tab before its scan,
		/// or the config file tab with that path read at once (the path is read when the tab first shows)
		/// </summary>
		internal void Start(CycleGroupsImportTab tab, string path)
		{
			this._tab = tab;
			this.Quietly(() =>
			{
				this._tabs.SelectedIndex = tab == CycleGroupsImportTab.Launcher ? 0 : 1;
				this._pathBox.TextValue = path ?? string.Empty;
			});
			if (tab == CycleGroupsImportTab.ConfigFile)
			{
				this.ReadPath();
			}

			this.Refresh();
		}

		// The page's rules once its elements are found: the tabs, Scan Launcher, the path box, Browse…, Bring in and the ticks
		private void Bound()
		{
			this._tabs.SelectionChanged += (sender, e) => this.Raise(this.TabChosen);
			this._scanButton.Clicked += (sender, e) => this.Raise(this.Scan);
			this._browseButton.Clicked += (sender, e) => this.Raise(this.Browse);
			this._bringInButton.Clicked += (sender, e) => this.Raise(this.BringIn);
			// The typed path is read when the focus leaves the box (B24, C6 (a))
			this._pathBox.Box.LostFocus += (sender, e) => this.Raise(this.ReadPath);
			this.Canvas.LayoutDone += (sender, e) => this.WireTicks();
		}

		// Enter in the path box reads the path; elsewhere it presses Bring in while it can be pressed, and the window stays open
		private void TakeEnter()
		{
			this.Canvas.AcceptAction = () =>
			{
				if (ReferenceEquals(this.Canvas.FocusedElement, this._pathBox))
				{
					this.ReadPath();
				}
				else if (this.CanBringIn)
				{
					this.BringIn();
				}
			};
		}

		private void Raise(Action action)
		{
			if (!this._quiet)
			{
				action();
			}
		}

		private void Quietly(Action action)
		{
			bool was = this._quiet;
			this._quiet = true;
			try
			{
				action();
			}
			finally
			{
				this._quiet = was;
			}
		}

		private void TabChosen()
		{
			// Each tab keeps the player's ticks: a tab's rows are ticked as found only when they are read
			this._tab = this._tabs.SelectedIndex == 1 ? CycleGroupsImportTab.ConfigFile : CycleGroupsImportTab.Launcher;
			if (this._tab == CycleGroupsImportTab.ConfigFile)
			{
				// The path the window opened with (the newest configuration found) is read the first time the tab shows
				this.ReadPath();
			}

			this.Refresh();
		}

		private void Scan()
		{
			if (this.Stale)
			{
				return;
			}

			IReadOnlyList<CycleGroupImportRow> found = this.ScanRequested?.Invoke();
			if (found == null)
			{
				return;
			}

			this._scanned = true;
			this._launcherRows.Clear();
			this._launcherRows.AddRange(found);
			this.TickAsFound();
			this.Refresh();
		}

		private void Browse()
		{
			string path = this.BrowseRequested?.Invoke();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			this.Quietly(() => this._pathBox.TextValue = path);
			this._readPath = null;
			this.ReadPath();
		}

		// The path in the box read once per change (focus leaving, Enter, Browse…): its cycle groups, or none where it is empty or can't be read
		private void ReadPath()
		{
			string path = (this._pathBox.TextValue ?? string.Empty).Trim();
			if (string.Equals(path, this._readPath, StringComparison.Ordinal) || this.Stale)
			{
				return;
			}

			this._readPath = path;
			IReadOnlyList<CycleGroupImportRow> rows = path.Length == 0 ? null : this.ReadRequested?.Invoke(path);
			this._fileRead = rows != null;
			this._fileRows.Clear();
			this._fileRows.AddRange(rows ?? Array.Empty<CycleGroupImportRow>());
			this.KeyLines = Array.Empty<string>();
			this.TickAsFound();
			this.Refresh();
		}

		private void BringIn()
		{
			List<CycleGroupImportRow> ticked = this.TickedRows.ToList();
			if (ticked.Count == 0 || this.Stale)
			{
				return;
			}

			IReadOnlyList<CycleGroupKeyLeftOff> leftOff = this.BringInRequested?.Invoke(this._tab, ticked) ?? Array.Empty<CycleGroupKeyLeftOff>();
			List<CycleGroupImportRow> rows = this._tab == CycleGroupsImportTab.Launcher ? this._launcherRows : this._fileRows;
			for (int i = 0; i < rows.Count; i++)
			{
				rows[i] = rows[i].WithExists(this.NameInUse?.Invoke(rows[i].Name) ?? rows[i].Exists);
			}

			this.KeyLines = CycleGroupsImportWindow.LinesOf(leftOff, this._language);
			this.TickAsFound();
			this.Refresh();
		}

		// A tab's rows ticked as the drawings tick them: a new group ticked, one that already exists not (rd:871-873, lt:223-233)
		private void TickAsFound()
		{
			// the shown tab's rows only: the other tab keeps the player's ticks
			string prefix = this.TabPrefix;
			this._ticked.RemoveWhere(key => key.StartsWith(prefix, StringComparison.Ordinal));
			IReadOnlyList<CycleGroupImportRow> rows = this.ShownRows;
			for (int i = 0; i < rows.Count; i++)
			{
				if (!rows[i].Exists)
				{
					this._ticked.Add(this.KeyOf(i));
				}
			}
		}

		private string KeyOf(int index) => this.TabPrefix + index.ToString(CultureInfo.InvariantCulture);

		// The shown tab's rows' keys start with it: each tab's ticks are its own
		private string TabPrefix => this._tab == CycleGroupsImportTab.Launcher ? "launch" : "file";

		/// <summary>Shows the state the model makes: its view, its rows and their texts, the count line and Bring in.</summary>
		internal void Refresh()
		{
			string language = this._language;
			using (this.States.Hold())
			{
				this.States.ShowView(this.ViewOfState());
				this.Rows.SetRows(this.ShownRows.Select((row, i) => this.TableRowOf(row, i, language)));
			}

			this.SetRowTexts(language);
			this.SetKeyLineTexts();
			this.SetCounts();
			this.ShowParts();
			this._bringInButton.Enabled = this.CanBringIn;
			this.WireTicks();
		}

		// The view of the state: the config file tab's, or the launcher tab's, which is always the launcher table's drawing (its columns, row
		// L52: "item 22: lt's widths, not rd:868's"); 2a's own launcher view is pictured only (PicturedView). With key lines under the table
		// (B28), the tab's view with that many lines (KeyLinesView)
		private string ViewOfState()
		{
			if (this._tab == CycleGroupsImportTab.ConfigFile)
			{
				return CycleGroupsImportWindow.DataName + "/" + this.WithKeyLinesShown(CycleGroupsImportWindow.FileName);
			}

			// The lines stand under the table: before Scan Launcher, with no table shown, the drawn view
			return this.PicturedView ?? CycleGroupsImportWindow.TableDataName + "/" + (this._scanned ? this.WithKeyLinesShown(CycleGroupsImportWindow.TableName) : CycleGroupsImportWindow.TableName);
		}

		// What the state leaves out of the drawn view (2026-12-08, T15): before Scan Launcher only the line and the button, with no table, no
		// hint and no count; a config file tab with no file read shows the table's header and no count
		private void ShowParts()
		{
			bool launcher = this._tab == CycleGroupsImportTab.Launcher;
			this.ShowIfDrawn(this._tableFrame, !launcher || this._scanned);
			this.ShowIfDrawn(this._launcherHint, this._scanned);
			this.ShowIfDrawn(this._launcherCount, this._scanned);
			this.ShowIfDrawn(this._fileCount, this._fileRead);
		}

		// An element the shown view draws, shown or left out; one it doesn't draw stays as the states leave it
		private void ShowIfDrawn(Element element, bool shown)
		{
			string key = this.Built.Elements.First(e => ReferenceEquals(e.Value, element)).Key;
			if (this.States.Shown.Elements.Any(e => e.Key == key))
			{
				element.Visible = shown;
			}
		}

		private void SetCounts()
		{
			int ticked = this.TickedRows.Count;
			if (this._tab == CycleGroupsImportTab.Launcher && this._scanned)
			{
				this.Canvas.SetCount(this._launcherCount, 0, this._launcherRows.Count);
				this.Canvas.SetCount(this._launcherCount, 1, ticked);
			}
			else if (this._tab == CycleGroupsImportTab.ConfigFile && this._fileRead)
			{
				this.Canvas.SetCount(this._fileCount, 0, this._fileRows.Count);
				this.Canvas.SetCount(this._fileCount, 1, ticked);
			}
		}

		// A row's cells in column order: the tick and the name's cell hold no text of their own (their parts are set by SetRowTexts), the
		// Characters or Members cell its text, the Status cell its part. Its status names the recorded row it is painted: "already exists"
		// (lt's and 2b's third row, its status in CharactersAltImpStText), else the tab's drawn "new"
		private TableRow TableRowOf(CycleGroupImportRow row, int index, string language)
		{
			string third = row.Characters != null ? CycleGroupsImportWindow.CharactersText(row, language) : CycleGroupsImportWindow.MembersText(row, language);
			return new TableRow(this.KeyOf(index), null, null, third, null)
			{
				Statuses = new[] { row.Exists ? CycleGroupsImportWindow.ExistsRow : row.Characters != null ? CycleGroupsImportWindow.NewRow : CycleGroupsImportWindow.FileNewRow },
			};
		}

		// The name and the status of each row: parts of their cells (the drawn <b> and .imp-st), each set as the row's text in the language
		private void SetRowTexts(string language)
		{
			IReadOnlyList<CycleGroupImportRow> rows = this.ShownRows;
			for (int i = 0; i < rows.Count; i++)
			{
				string key = this.KeyOf(i);
				LabelElement name = this.Rows.Cell<LabelElement>(key, 1);
				LabelElement status = this.Rows.Cell<LabelElement>(key, 3);
				if (name != null)
				{
					this.Canvas.SetNodeText(name.Name, rows[i].Name, rows[i].Name);
				}

				if (status != null)
				{
					this.Canvas.SetNodeText(status.Name, CycleGroupsImportWindow.StatusText(rows[i], language));
				}
			}
		}

		/// <summary>The Characters cell (B16): up to three names joined, else the first two and "+ {N-2} more"; a character with no name "ID {0}".</summary>
		internal static string CharactersText(CycleGroupImportRow row, string language)
		{
			List<string> labels = row.Characters.Select(c => c.Name ?? ProfilesPage.Row(CycleGroupsImportWindow.IdRow, language, c.Id.ToString(CultureInfo.InvariantCulture))).ToList();
			if (labels.Count <= CycleGroupsImportWindow.NamesShownWhole)
			{
				return ListText.JoinIn(labels, language);
			}

			return ProfilesPage.Row(CycleGroupsImportWindow.CharactersMoreRow, language, ListText.JoinIn(labels.Take(CycleGroupsImportWindow.NamesShownCut), language),
				(labels.Count - CycleGroupsImportWindow.NamesShownCut).ToString(CultureInfo.InvariantCulture));
		}

		/// <summary>The Members &amp; hotkeys cell (B25): the member count and each direction's first key, "· priority" for the priority group.</summary>
		internal static string MembersText(CycleGroupImportRow row, string language)
		{
			string forward = row.Forward == Keys.None ? CycleGroupsImportWindow.NoKey : HotkeyDisplay.Format(row.Forward);
			string backward = row.Backward == Keys.None ? CycleGroupsImportWindow.NoKey : HotkeyDisplay.Format(row.Backward);
			string key = row.Members == 1
				? (row.Priority ? CycleGroupsImportWindow.MemberPriorityRow : CycleGroupsImportWindow.MemberRow)
				: (row.Priority ? CycleGroupsImportWindow.MembersPriorityRow : CycleGroupsImportWindow.MembersRow);
			return ProfilesPage.Row(key, language, row.Members.ToString(CultureInfo.InvariantCulture), forward, backward);
		}

		/// <summary>The Status cell (B17): "already exists", or new with the character count and, on the launcher tab, how many are known by id only.</summary>
		internal static string StatusText(CycleGroupImportRow row, string language)
		{
			if (row.Exists)
			{
				return ProfilesPage.Row(CycleGroupsImportWindow.ExistsRow, language);
			}

			if (row.Characters == null)
			{
				return ProfilesPage.Row(CycleGroupsImportWindow.FileNewRow, language);
			}

			string count = row.Characters.Count.ToString(CultureInfo.InvariantCulture);
			int ids = row.Characters.Count(c => c.Name == null);
			return ids == 0 ? ProfilesPage.Row(CycleGroupsImportWindow.NewRow, language, count)
				: ProfilesPage.Row(ids == 1 ? CycleGroupsImportWindow.NewOneIdRow : CycleGroupsImportWindow.NewIdsRow, language, count, ids.ToString(CultureInfo.InvariantCulture));
		}

		// The lines under the table for the keys Bring in left off (B28,:272-273): one per holder, "Hotkeys that are already used by {1} were
		// not imported: {0}.", at most five, then "+ {0} more"
		internal static IReadOnlyList<string> LinesOf(IReadOnlyList<CycleGroupKeyLeftOff> leftOff, string language)
		{
			const int Shown = CycleGroupsImportWindow.KeyLinesShown;
			List<IGrouping<string, CycleGroupKeyLeftOff>> holders = leftOff.GroupBy(loss => loss.HolderRow + "\u0001" + loss.HolderName, StringComparer.Ordinal).ToList();
			List<string> lines = holders.Take(Shown).Select(holder =>
			{
				CycleGroupKeyLeftOff first = holder.First();
				string who = ProfilesPage.Row(first.HolderRow, language, first.HolderName);
				return ProfilesPage.Row(CycleGroupsImportWindow.KeyLineRow, language, ListText.JoinIn(holder.Select(loss => loss.Key).Distinct(StringComparer.Ordinal), language), who);
			}).ToList();
			if (holders.Count > Shown)
			{
				lines.Add(ProfilesPage.Row(CycleGroupsImportWindow.MoreRow, language, (holders.Count - Shown).ToString(CultureInfo.InvariantCulture)));
			}

			return lines;
		}

		// A row's tick box: the rows are made again as the state changes (TableRows), so each new tick box is wired once, and every tick box
		// shows the model's tick
		private void WireTicks()
		{
			if (this._syncing)
			{
				return;
			}

			this._syncing = true;
			try
			{
				foreach (string key in this.Rows.Keys)
				{
					CheckBoxElement tick = this.Rows.Cell<CheckBoxElement>(key, 0);
					if (tick == null)
					{
						continue;
					}

					tick.Checked = this._ticked.Contains(key);
					if (this._wiredTicks.TryAdd(tick, null))
					{
						string row = key;
						tick.CheckedChanged += (sender, e) => this.TickChanged(row, tick.Checked);
					}
				}
			}
			finally
			{
				this._syncing = false;
			}
		}

		private void TickChanged(string key, bool on)
		{
			if (this._syncing || this._quiet || this._ticked.Contains(key) == on)
			{
				return;
			}

			if (on)
			{
				this._ticked.Add(key);
			}
			else
			{
				this._ticked.Remove(key);
			}

			this.SetCounts();
			this._bringInButton.Enabled = this.CanBringIn;
		}
	}
}
