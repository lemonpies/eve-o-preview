using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// One row of the 03 Characters page: its title (the key of its settings), the name shown (a character's without "EVE - ", an application
	/// window's label), whether it is an application window (its App tag, its Login Screen box greyed), online or not, and the values its cells show
	/// </summary>
	internal sealed class CharacterEntry
	{
		internal CharacterEntry(string title, string name, bool application, bool online)
		{
			this.Title = title ?? throw new ArgumentNullException(nameof(title));
			this.Name = string.IsNullOrEmpty(name) ? title : name;
			this.Application = application;
			this.Online = online;
		}

		internal string Title { get; }

		internal string Name { get; }

		internal bool Application { get; }

		internal bool Online { get; }

		/// <summary>The character's own label (the Label cell; empty: none).</summary>
		internal string Label { get; init; } = string.Empty;

		internal Keys Hotkey { get; init; }

		internal bool NeverMinimize { get; init; }

		internal bool HidePreview { get; init; }

		/// <summary>Login screen support is used for the character (the Login Screen box ticked, P18: the stored flag read the other way round).</summary>
		internal bool LoginScreen { get; init; }

		/// <summary>The character has More settings values (the gear's .has-custom look, P19).</summary>
		internal bool Custom { get; init; }

		/// <summary>The bin forgets the row (P20, C10): an offline character, or an application window's entry open or not.</summary>
		internal bool CanForget { get; init; }
	}

	/// <summary>
	/// The 03 Characters page's own rules (the hand half of page_code_gen.py's CharactersPage, README 9.15): the table's rows from the entries the
	/// window gives (P26: characters A to Z by the name shown, online and offline mixed, then the application windows A to Z), filtered by the search
	/// box (P6), each row's look by its kind (selected, alternate, offline, App; TableRows) and its in-row controls wired as the table makes them
	/// (P14-P20: the Label cell committed by Enter or leaving it, the Hotkey cell, the three ticks, the gear and the bin); the selection kept while
	/// EVE-O runs (P27); the empty table's line (C8) and the refused key's line under the table (C9). The page keeps no setting: the window gives it
	/// the entries and hands its acts on
	/// </summary>
	internal sealed partial class CharactersPage
	{
		// The rows of the page's own texts: the empty table and no match (C8), a key another program holds (C9), the Online and Offline badges and
		// the App tag the rows draw (their statuses: TableRows paints a row from the recorded row that draws them)
		internal const string NoCharactersRow = "2de62b4a42";
		internal const string NoMatchRow = "79b39c8645";
		internal const string HeldRow = "d73c85b6a1";
		internal const string MouseRow = "fedf310e14";
		internal const string OnlineRow = "1296b979a3";
		internal const string OfflineRow = "375a8d165a";
		internal const string AppRow = "fc4a695f02";

		// The empty line's box: the shared sheet's .tbox .empty-box (the drawn empty box C8 names, as 04 shows its Members table's), with the bold run
		// of its line taken from the sheet's row that draws one
		internal const string SharedSheet = "all-pages-ticked-greyed-check-box";
		private const string EmptyBox = "empty-box#1";
		private const string RunsRow = "63fbf93d5b";

		// The refused key's line: the Keys… window's capture-refusal line (01-general-keys-dialog-message-line, its 4a view's .kmsg.err)
		private const string LineRecord = "01-general-keys-dialog-message-line";
		private const string LineView = "dialog-keys-of-minimize-all-clients-4a-another-hotkey-has-the-key-single-lin-dark";
		private const string LineKey = "kmsg.err:c220764313";

		/// <summary>The Add application… button, and its menu's rows: how the entry a tick makes finds its window.</summary>
		internal const string AddApplicationButton = "btn:e5db594405";
		internal const string ByProcessRow = "ad6ca41fad";
		internal const string ByTitleRow = "21270ee7b0";
		private static readonly (string Row, EntryMatch Match)[] AddApplicationMenu = { (ByProcessRow, EntryMatch.Process), (ByTitleRow, EntryMatch.WindowTitle) };

		private const int LabelColumn = 1;
		private const int HotkeyColumn = 2;
		private const int GearColumn = 6;
		private const int BinColumn = 7;

		// Weak: a re-made row's old elements are not kept for the page's life
		private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Element, object> _wired = new System.Runtime.CompilerServices.ConditionalWeakTable<Element, object>();
		// the rows whose Label cell was typed in since its last commit, as the Cycle groups page's name field: only a typed cell commits
		private readonly HashSet<string> _labelTyped = new HashSet<string>(StringComparer.Ordinal);
		private readonly Dictionary<string, CharacterEntry> _byTitle = new Dictionary<string, CharacterEntry>(StringComparer.Ordinal);
		private (Element Box, string Text) _empty;
		private ButtonElement _addApplicationButton;
		private Element _line;
		private string _refusal;
		private HashSet<string> _held = new HashSet<string>(StringComparer.Ordinal);
		private string _lineShown;

		/// <summary>The entries the page shows, in the table's order before the search; null until the window gives them (the drawn sample shows).</summary>
		internal IReadOnlyList<CharacterEntry> Entries { get; private set; }

		/// <summary>The titles of the rows shown now, in the table's order.</summary>
		internal IReadOnlyList<string> Shown => this.Rows.Keys;

		/// <summary>The selected row's title, or null.</summary>
		internal string SelectedTitle => this.Rows.SelectedKey;

		/// <summary>A row of Add application…'s menu was chosen: the dialog opens for entries that find their window this way.</summary>
		internal Action<EntryMatch> AddApplicationChosen { get; set; }

		/// <summary>(title, label): a Label cell's text committed by Enter or by leaving the cell (P14); the empty text clears the label.</summary>
		internal Action<string, string> LabelCommitted { get; set; }

		/// <summary>(title, key): a Hotkey cell took a key, or its × cleared it (P15).</summary>
		internal Action<string, Keys> HotkeyChanged { get; set; }

		/// <summary>(title, ticked): Never Minimize (P16).</summary>
		internal Action<string, bool> NeverMinimizeChanged { get; set; }

		/// <summary>(title, ticked): Hide Preview (P17).</summary>
		internal Action<string, bool> HidePreviewChanged { get; set; }

		/// <summary>(title, ticked): Login Screen, ticked = login screen support used (P18).</summary>
		internal Action<string, bool> LoginScreenChanged { get; set; }

		/// <summary>(title): the gear (P19) opens the row's More settings window.</summary>
		internal Action<string> MoreSettingsClicked { get; set; }

		/// <summary>(title): the bin (P20) asks before it forgets the row.</summary>
		internal Action<string> ForgetClicked { get; set; }

		/// <summary>The line under the table shown now (a refused key's reason, or a held key's), or null.</summary>
		internal string LineShown => this._line != null && this._line.Visible ? this._lineShown : null;

		/// <summary>The empty table's line shown now, or null.</summary>
		internal string EmptyLineShown => this._empty.Box != null && this._empty.Box.Visible ? this._emptyRow : null;

		private string _emptyRow;

		/// <summary>An approved row in the canvas's language, its slots filled (ProfilesPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return ProfilesPage.Row(key, this.Canvas.Language, args);
		}

		/// <summary>
		/// The entries the table shows: sorted (P26), filtered by the search box, the selection on selectTitle where it is shown, else on the row
		/// selected before, else on the first row (P27)
		/// </summary>
		internal void SetEntries(IReadOnlyList<CharacterEntry> entries, string selectTitle = null)
		{
			string keep = selectTitle ?? this.Rows.SelectedKey;
			this.Entries = CharactersPage.Ordered(entries);
			this._byTitle.Clear();
			foreach (CharacterEntry entry in this.Entries)
			{
				this._byTitle[entry.Title] = entry;
			}

			this.ShowRows(keep);
		}

		/// <summary>Selects a row by its title without raising the page's Actions; null or a title not shown: the first row.</summary>
		internal void SelectTitle(string title)
		{
			IReadOnlyList<string> shown = this.Rows.Keys;
			string chosen = title != null && shown.Contains(title) ? title : shown.FirstOrDefault();
			this.Quietly(() => this.Rows.SelectedKey = chosen);
			this.LayOutAndWire();
		}

		/// <summary>Opens Add application…'s menu, as a click on the button does (a settings-search hit).</summary>
		internal void OpenAddApplicationMenu()
		{
			// The menu closes when its button isn't the focused element
			this.Canvas.FocusElement(this._addApplicationButton);
			this._addApplicationButton.OpenMenu();
		}

		/// <summary>Characters A to Z by the name shown, online and offline mixed, then the application windows A to Z (P26).</summary>
		internal static IReadOnlyList<CharacterEntry> Ordered(IEnumerable<CharacterEntry> entries)
		{
			return entries.OrderBy(e => e.Application).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.Title, StringComparer.Ordinal).ToList();
		}

		/// <summary>The row's element of a title, or null.</summary>
		internal TableRowElement RowOf(string title) => this.Rows.RowOf(title);

		/// <summary>A row's control of a kind in a column (TableRows.Cell), or null.</summary>
		internal T CellOf<T>(string title, int column)
			where T : Element
		{
			return this.Rows.Cell<T>(title, column);
		}

		/// <summary>A row's Label cell.</summary>
		internal TextFieldElement LabelCell(string title) => this.CellOf<TextFieldElement>(title, CharactersPage.LabelColumn);

		/// <summary>A row's Hotkey cell.</summary>
		internal KeyBoxElement HotkeyCell(string title) => this.CellOf<KeyBoxElement>(title, CharactersPage.HotkeyColumn);

		/// <summary>A row's tick of a column: 3 Never Minimize, 4 Hide Preview, 5 Login Screen.</summary>
		internal CheckBoxElement TickOf(string title, int column) => this.CellOf<CheckBoxElement>(title, column);

		/// <summary>A row's gear.</summary>
		internal ButtonElement GearOf(string title) => this.CellOf<ButtonElement>(title, CharactersPage.GearColumn);

		/// <summary>A row's bin.</summary>
		internal ButtonElement BinOf(string title) => this.CellOf<ButtonElement>(title, CharactersPage.BinColumn);

		/// <summary>The name a row shows in its Character cell.</summary>
		internal string NameShown(string title) => this.NameLabel(title)?.Text;

		/// <summary>Whether a row's gear shows its custom mark (the accent dot of .gear-btn.has-custom).</summary>
		internal bool CustomShown(string title)
		{
			Element dot = this.CustomDot(title);
			return dot != null && dot.Visible;
		}

		/// <summary>A key refused at its capture (C9): the reason line under the table; the cell keeps its old key. It stays until a capture starts.</summary>
		internal void ShowRefusal(string text)
		{
			this._refusal = text;
			this.ShowLine();
		}

		/// <summary>The capture refusal line goes; a held key's line stays while it is held.</summary>
		internal void ClearRefusal()
		{
			this._refusal = null;
			this.ShowLine();
		}

		/// <summary>The capture of the Hotkey cell that has the focus is over (KeyBoxElement.EndCapture): its key was taken.</summary>
		internal void EndHotkeyCapture()
		{
			this.Canvas.EndKeyCapture();
		}

		/// <summary>The titles whose key another program holds: their cells' refused look (.hk-cell.reg-err) and the line under the table (d73c85b6a1).</summary>
		internal void SetHeld(IEnumerable<string> titles)
		{
			this._held = new HashSet<string>(titles ?? Array.Empty<string>(), StringComparer.Ordinal);
			this.WireRows();
			this.ShowLine();
		}

		private partial void Bound()
		{
			// A selected or offline application window's row keeps its App tag
			this.Rows.AddsTags = true;
			// Every row's gear has the custom mark, shown where the character has settings of its own (FillRow)
			this.Rows.AddsGearDots = true;

			// Add application… opens a menu, as Setup's Import configuration… does; as wide as the button or its widest row
			this._addApplicationButton = this.Find<ButtonElement>(CharactersPage.AddApplicationButton);
			this._addApplicationButton.MenuItems = CharactersPage.AddApplicationMenu.Select(item => this.Row(item.Row)).ToArray();
			this._addApplicationButton.MenuChosen += (sender, index) => this.Raise(() => this.AddApplicationChosen?.Invoke(CharactersPage.AddApplicationMenu[index].Match));

			// The search box keeps the rows whose name holds its text (P6)
			this._searchTextField.ValueChanged += (sender, e) => this.ShowRows(this.Rows.SelectedKey);

			// The empty table's line, hidden until the table is empty (C8): the shared sheet's box under the table's scroll body, after the grid
			ViewData sheet = LayoutData.Load(CharactersPage.SharedSheet).View("excerpt-1");
			this._empty = PageFromData.AttachEmptyBox(this.Canvas, this.Built, sheet, CharactersPage.EmptyBox, this.KeyOf("tscroll"), this.KeyOf("grid"), CharactersPage.RunsRow);

			// The refused key's line, hidden under the table until a key is refused or held (C9)
			ElementData donor = ViewStates.Copy(LayoutData.Load(CharactersPage.LineRecord).View(CharactersPage.LineView).Elements.First(e => e.Key == CharactersPage.LineKey));
			ElementData table = this.View.Elements.First(e => e.Key == this.Key("tbox@60b5f13c1d"));
			TableRows.Move(donor, table.Box.X - donor.Box.X, 0f);
			donor.BoxValues[2] = table.Box.Width;
			// under the line stands the table's hint, with its own drawn room above it
			donor.Margin = new[] { GlobalKeyLines.MarginsAfter(table, table.Parent)[0], 0f, 0f, 0f };
			donor.Link(null);
			this._line = PageFromData.Attach(this.Canvas, this.Built, donor, table.Parent.Key, table.Key);
			this._line.Visible = false;

			// The rows' controls, wired as the table makes them (a row made again is wired again)
			this.Canvas.LayoutDone += this.CanvasLaidOut;
		}

		/// <summary>Takes the page's handlers off its canvas, before the window builds the page again on the same canvas (a language change).</summary>
		internal void Detach()
		{
			this.Canvas.LayoutDone -= this.CanvasLaidOut;
			this.States.Detach();
		}

		private void CanvasLaidOut(object sender, EventArgs e)
		{
			this.WireRows();
		}

		private string KeyOf(string name) => this.View.Elements.First(e => e.Name == this.Key(name)).Key;

		// The rows the search leaves, in the table, the selection kept where it is still shown (else the first row: P27)
		private void ShowRows(string keep)
		{
			if (this.Entries == null)
			{
				return;
			}

			string query = (this._searchTextField.TextValue ?? string.Empty).Trim();
			List<CharacterEntry> shown = this.Entries.Where(e => query.Length == 0 || e.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
			this.Quietly(() =>
			{
				// The rows and the selected one composed once, together
				using (this.States.Hold())
				{
					this.Rows.SetRows(shown.Select(CharactersPage.TableRowOf));
					string selected = keep != null && shown.Any(e => e.Title == keep) ? keep : shown.FirstOrDefault()?.Title;
					this.Rows.SelectedKey = selected;
				}
			});
			this.ShowEmpty(this.Entries.Count == 0 ? CharactersPage.NoCharactersRow : shown.Count == 0 ? CharactersPage.NoMatchRow : null);
			this.LayOutAndWire();
		}

		// Whether the rows were wired since LayOutAndWire last asked
		private bool _rowsWired;

		// The due pass run now, which wires the rows as it ends (CanvasLaidOut); with none due (the same rows, other values) they are wired here
		private void LayOutAndWire()
		{
			this._rowsWired = false;
			this.Canvas.FlushLayout();
			if (!this._rowsWired)
			{
				this.WireRows();
			}
		}

		// A row: its key, its name (shown from its first layout), its kind (offline) and its statuses: its badge, and the App tag on an
		// application window's row
		private static TableRow TableRowOf(CharacterEntry entry)
		{
			return new TableRow(entry.Title)
			{
				NameText = entry.Name,
				Offline = !entry.Online,
				Statuses = entry.Application ? new[] { CharactersPage.AppRow, entry.Online ? CharactersPage.OnlineRow : CharactersPage.OfflineRow }
					: new[] { entry.Online ? CharactersPage.OnlineRow : CharactersPage.OfflineRow },
			};
		}

		// Each row's cells as its entry says: the name, the label, the key (its refused look while another program holds it), the ticks (Login
		// Screen greyed on an application window's row), the gear's chip and custom mark and the bin (greyed where it can't forget); each control wired once
		private void WireRows()
		{
			if (this.Entries == null)
			{
				return;
			}

			this._rowsWired = true;
			// Every row's name is read before any row changes: the read runs a due pass, and a row's change (its gear's mark shown or hidden)
			// makes one due, so reading and changing row by row ran a pass for each row
			List<(string Node, string Name)> renamed = new List<(string Node, string Name)>();
			foreach (string title in this.Rows.Keys)
			{
				LabelElement name = this.NameLabel(title);
				if (name != null && this._byTitle.TryGetValue(title, out CharacterEntry entry) && name.Text != entry.Name)
				{
					renamed.Add((name.Name, entry.Name));
				}
			}

			foreach ((string node, string name) in renamed)
			{
				this.Canvas.SetNodeText(node, name);
			}

			foreach (string title in this.Rows.Keys)
			{
				if (!this._byTitle.TryGetValue(title, out CharacterEntry entry) || this.Rows.RowOf(title) == null)
				{
					continue;
				}

				this.Quietly(() => this.FillRow(title, entry));
				this.NameRow(title, entry);
				this.WireRow(title);
			}
		}

		// The rows of the names a screen reader says for a row's controls with no words of their own: its column headers (Hotkey, Never
		// Minimize, Hide Preview, Login Screen), the More settings window's title for the gear, and Forget or Remove for the bin
		private const string HotkeyHeaderRow = "22f6b6c33d";
		private static readonly string[] TickHeaderRows = { "93af88053d", "1ab3bb000f", "48f88e92e0" };
		private const string MoreSettingsTitleRow = "3661eecd27";
		private const string ForgetNameRow = "14175ced19";
		private const string RemoveNameRow = "c9318bc7a3";

		// A row's key box and ticks named by the row's name and their column, the gear by the window it opens, the bin by what it does to the
		// row (an application window's entry is removed, a character forgotten), so a screen reader tells the rows' controls apart (README 6)
		private void NameRow(string title, CharacterEntry entry)
		{
			KeyBoxElement key = this.HotkeyCell(title);
			if (key != null)
			{
				key.ScreenReaderName = entry.Name + " " + this.Row(CharactersPage.HotkeyHeaderRow);
			}

			for (int i = 0; i < CharactersPage.TickHeaderRows.Length; i++)
			{
				CheckBoxElement tick = this.TickOf(title, 3 + i);
				if (tick != null)
				{
					tick.ScreenReaderName = entry.Name + " " + this.Row(CharactersPage.TickHeaderRows[i]);
				}
			}

			ButtonElement gear = this.GearOf(title);
			if (gear != null)
			{
				gear.ScreenReaderName = TextRuns.StripMarkers(this.Row(CharactersPage.MoreSettingsTitleRow, entry.Name));
			}

			ButtonElement bin = this.BinOf(title);
			if (bin != null)
			{
				bin.ScreenReaderName = this.Row(entry.Application ? CharactersPage.RemoveNameRow : CharactersPage.ForgetNameRow, entry.Name);
			}
		}

		private void FillRow(string title, CharacterEntry entry)
		{
			TextFieldElement label = this.LabelCell(title);
			if (label != null && !ReferenceEquals(this.Canvas.FocusedElement, label) && label.TextValue != entry.Label)
			{
				label.TextValue = entry.Label;
			}

			KeyBoxElement key = this.HotkeyCell(title);
			if (key != null)
			{
				// Also while the cell captures: the capture goes on over the new key, and the cell never keeps one the profile no longer has
				if (key.Hotkey != entry.Hotkey)
				{
					key.Hotkey = entry.Hotkey;
				}

				key.Refused = this._held.Contains(title);
			}

			CheckBoxElement[] ticks = { this.TickOf(title, 3), this.TickOf(title, 4), this.TickOf(title, 5) };
			bool[] values = { entry.NeverMinimize, entry.HidePreview, entry.LoginScreen && !entry.Application };
			for (int i = 0; i < ticks.Length; i++)
			{
				if (ticks[i] != null && ticks[i].Checked != values[i])
				{
					ticks[i].Checked = values[i];
				}
			}

			if (ticks[2] != null)
			{
				ticks[2].Enabled = !entry.Application;
			}

			Element dot = this.CustomDot(title);
			if (dot != null)
			{
				dot.Visible = entry.Custom;
			}

			ButtonElement gear = this.GearOf(title);
			if (gear != null)
			{
				this.Rows.GiveGearLook(title, gear, entry.Custom);
			}

			ButtonElement bin = this.BinOf(title);
			if (bin != null)
			{
				bin.Enabled = entry.CanForget;
			}
		}

		private void WireRow(string title)
		{
			TextFieldElement label = this.LabelCell(title);
			if (label != null && this._wired.TryAdd(label, null))
			{
				label.ValueChanged += (sender, e) =>
				{
					if (!this._quiet)
					{
						this._labelTyped.Add(title);
					}
				};
				// Enter commits (the canvas hands it to the field: it never reaches the box's KeyDown, Elements.TextField EnterPressed)
				label.EnterPressed = () =>
				{
					this.CommitLabel(title, label);
					return true;
				};
				label.Box.KeyDown += (sender, e) =>
				{
					if (e.KeyCode == Keys.Enter)
					{
						this.CommitLabel(title, label);
						e.SuppressKeyPress = true;
					}
					else if (e.KeyCode == Keys.Escape)
					{
						this.DiscardLabel(title, label);
						e.SuppressKeyPress = true;
					}
				};
				this.Canvas.OnEscape(label, () => this.DiscardLabel(title, label));
				label.Box.LostFocus += (sender, e) => this.CommitLabel(title, label);
			}

			KeyBoxElement key = this.HotkeyCell(title);
			if (key != null && this._wired.TryAdd(key, null))
			{
				key.HotkeyChanged += (sender, e) => this.Raise(() => this.HotkeyChanged?.Invoke(title, key.Hotkey));
				key.Box.CaptureStarted += (sender, e) => this.ClearRefusal();
				key.Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(this.Row(CharactersPage.MouseRow));
			}

			(int Column, Action<string, bool> Act)[] ticks =
			{
				(3, (t, on) => this.NeverMinimizeChanged?.Invoke(t, on)),
				(4, (t, on) => this.HidePreviewChanged?.Invoke(t, on)),
				(5, (t, on) => this.LoginScreenChanged?.Invoke(t, on)),
			};
			foreach ((int column, Action<string, bool> act) in ticks)
			{
				CheckBoxElement tick = this.TickOf(title, column);
				if (tick != null && this._wired.TryAdd(tick, null))
				{
					tick.CheckedChanged += (sender, e) => this.Raise(() => act(title, tick.Checked));
				}
			}

			ButtonElement gear = this.GearOf(title);
			if (gear != null && this._wired.TryAdd(gear, null))
			{
				gear.Clicked += (sender, e) => this.Raise(() => this.MoreSettingsClicked?.Invoke(title));
			}

			ButtonElement bin = this.BinOf(title);
			if (bin != null && this._wired.TryAdd(bin, null))
			{
				bin.Clicked += (sender, e) => this.Raise(() => this.ForgetClicked?.Invoke(title));
			}
		}

		// Esc in a Label cell: the row's label again. True when typed text was put back
		private bool DiscardLabel(string title, TextFieldElement label)
		{
			string shown = (this._byTitle.TryGetValue(title, out CharacterEntry entry) ? entry.Label : null) ?? string.Empty;
			bool discarded = this._labelTyped.Remove(title) && !string.Equals(label.TextValue, shown, StringComparison.Ordinal);
			this.Quietly(() => label.TextValue = shown);
			return discarded;
		}

		/// <summary>A Label cell typed in and not yet committed is committed now (the window closes, minimizes or switches profile).</summary>
		internal void CommitActiveLabel()
		{
			foreach (string title in this._labelTyped.ToList())
			{
				TextFieldElement label = this.LabelCell(title);
				if (label != null)
				{
					this.CommitLabel(title, label);
				}
			}
		}

		/// <summary>
		/// Every Label cell typed in and not yet committed shows its row's label again, committing nothing (another profile loads: the text
		/// belongs to a row of the profile being left); the cell's losing the focus afterwards then commits nothing either
		/// </summary>
		internal void DropTypedLabels()
		{
			foreach (string title in this._labelTyped.ToList())
			{
				TextFieldElement label = this.LabelCell(title);
				if (label != null)
				{
					this.Quietly(() => label.TextValue = this._byTitle.TryGetValue(title, out CharacterEntry entry) ? entry.Label : string.Empty);
				}
			}

			this._labelTyped.Clear();
		}

		// A typed Label cell's text as the row's label: an unchanged text commits nothing
		private void CommitLabel(string title, TextFieldElement label)
		{
			if (this._quiet || !this._labelTyped.Remove(title) || !this._byTitle.TryGetValue(title, out CharacterEntry entry))
			{
				return;
			}

			string typed = (label.TextValue ?? string.Empty).Trim();
			if (!string.Equals(typed, entry.Label ?? string.Empty, StringComparison.Ordinal))
			{
				this.Raise(() => this.LabelCommitted?.Invoke(title, typed));
			}
		}

		private LabelElement NameLabel(string title)
		{
			TableRowElement row = this.Rows.RowOf(title);
			return row?.Descendants().OfType<LabelElement>().FirstOrDefault(l => CharactersPage.NodeStem(l.Name) == "tx");
		}

		private Element CustomDot(string title)
		{
			ButtonElement gear = this.GearOf(title);
			return gear?.Children.FirstOrDefault(c => CharactersPage.NodeStem(c.Name).EndsWith("::after", StringComparison.Ordinal));
		}

		// A runtime row's node's own name without its row ("tbox@…~title/tx#3" is "tx")
		private static string NodeStem(string name)
		{
			string own = name.Substring(name.LastIndexOf('/') + 1);
			int hash = own.LastIndexOf('#');
			return hash > 0 ? own.Substring(0, hash) : own;
		}

		// The empty box shown with a row's words (null: hidden)
		private void ShowEmpty(string row)
		{
			this._emptyRow = row;
			if (this._empty.Box == null)
			{
				return;
			}

			this._empty.Box.Visible = row != null;
			if (row != null)
			{
				this.Canvas.SetNodeRunText(this._empty.Text, this.Row(row));
			}
		}

		// The line under the table: a capture refusal, else a held key's reason (the first held row shown), else hidden
		private void ShowLine()
		{
			if (this._line == null)
			{
				return;
			}

			string held = this.Entries?.Where(e => this._held.Contains(e.Title) && e.Hotkey != Keys.None).Select(e => e.Hotkey).Select(k => this.Row(CharactersPage.HeldRow, UI.Hotkeys.HotkeyDisplay.Format(k))).FirstOrDefault();
			string text = this._refusal ?? held;
			if (text != null && text != this._lineShown)
			{
				this.Canvas.SetNodeText(this._line.Descendants().OfType<LabelElement>().Select(l => l.Name).DefaultIfEmpty(this._line.Name).First(), text);
			}

			this._lineShown = text;
			this._line.Visible = text != null;
		}
	}
}
