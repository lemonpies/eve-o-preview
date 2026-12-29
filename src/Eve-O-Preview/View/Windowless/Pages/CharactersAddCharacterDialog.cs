using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>One character of a configuration file, as 4b's table lists it (A4): its title, the name shown, what the file holds for it, whether it is on the page.</summary>
	internal sealed class CharacterFileRow
	{
		internal CharacterFileRow(string title, string name, IReadOnlyList<string> savedIn, bool onThePage, bool ticked)
		{
			this.Title = title;
			this.Name = name;
			this.SavedIn = savedIn ?? Array.Empty<string>();
			this.OnThePage = onThePage;
			this.Ticked = ticked;
		}

		internal string Title { get; }

		internal string Name { get; }

		/// <summary>The settings the file holds for the character, each in its own words ("Label", "Hotkey (F1)").</summary>
		internal IReadOnlyList<string> SavedIn { get; }

		internal bool OnThePage { get; }

		internal bool Ticked { get; set; }
	}

	/// <summary>
	/// The Add character dialog (A1-A8): one 560 px window with three tabs, each its drawn view of the page record at its own height (C4: one width
	/// per language over the three, each tab's drawn height): 4a Import automatically (the EVE folder scanned, the characters found, a nameless
	/// one taking a typed name), 4b Import from config file (a file's characters; with its box ticked the whole file, in a window of its own size:
	/// CharactersAddCharacterDialog.FullProfile.cs), 4c Enter manually. Each tab is hosted as its own state when it is chosen; the dialog keeps what
	/// its tabs show and gives it back
	/// </summary>
	internal sealed partial class CharactersAddCharacterDialog : IDisposable
	{
		internal const string AutomaticView = "dialog-add-character";
		internal const string FileView = "dialog-add-character-4b-add-character-import-from-config-file";
		internal const string ManualView = "dialog-add-character-4c-add-character-enter-manually-560-166-";

		/// <summary>The three tabs' views, in the tab strip's order.</summary>
		internal static readonly string[] TabViews = { AutomaticView, FileView, ManualView };

		private const string TitleRow = "8aa76d4606";
		private const string CloseRow = "bbfa773e5a";
		private const string ScanRow = "63d9f4fca6";
		private const string BringInRow = "d6fbc9d2bd";
		private const string BrowseRow = "c1b20f5242";
		private const string AddRow = "61cc55aa04";
		private const string NameBoxRow = "7a735ec9f2";
		private const string FoundRow = "9b1025eab3";

		// The count line's eight forms: one file name (4), one folder (2), one character (1) added up
		private static readonly string[] FoundRows = { FoundRow, "7439f45d05", "92d3d0fe43", "3ed42bb7ff", "0aaa989435", "fa1df87be4", "a4481b1d50", "483bfa68ea" };
		private const string NamedRow = "e787b4b2bd";
		private const string AutomaticFooterRow = "507806572f";
		private const string FileFooterRow = "6862485857";
		private const string GroupRow = "78edd11d8a";
		private const string GroupCountRow = "4aec5d0a8b";
		private const string TypeNameRow = "af67f8e731";

		// The statuses a row draws (its status pill): open now, on the page, new, no name
		internal const string OpenNowRow = "5173895205";
		internal const string OnThePageRow = "996513f10e";
		internal const string NewRow = "c2a6b03f19";
		internal const string NoNameRow = "4ea26d69d5";

		private string _language;
		private readonly LayoutTexts _texts;
		private readonly HashSet<Element> _wired = new HashSet<Element>();
		private CharacterImportState _automatic = new CharacterImportState();
		private IReadOnlyList<CharacterFileRow> _fileRows = Array.Empty<CharacterFileRow>();
		private string _path = string.Empty;
		private string _typedName = string.Empty;
		// A nameless row's name as typed, the dialog's own until Enter or Import; and those the store would not take
		private readonly Dictionary<string, string> _typedNames = new Dictionary<string, string>();
		private readonly HashSet<string> _refusedNames = new HashSet<string>(StringComparer.Ordinal);
		private bool _quiet;

		/// <summary>The dialog on a tab; wholeProfile: 4b's box starts ticked (the setup wizard opens it so).</summary>
		internal CharactersAddCharacterDialog(string language, LayoutTexts texts, int tab = 0, bool wholeProfile = false)
		{
			this._language = language;
			this._texts = texts;
			this._wholeProfile = wholeProfile;
			this.Dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.NavCharacter);
			bool handedOver = false;
			try
			{
				this.Dialog.DialogCanvas.Language = language;
				this.Dialog.Text = this.Row(TitleRow);
				this.ShowTab(tab);
				handedOver = true;
			}
			finally
			{
				// A dialog the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					this.Dialog.Dispose();
				}
			}
		}

		internal DialogWindow Dialog { get; }

		/// <summary>The tab shown now: 0 Import automatically, 1 Import from config file, 2 Enter manually.</summary>
		internal int Tab { get; private set; }

		/// <summary>The states of the tab shown now (its one drawn view; 4b ticked: the import preview's tabs).</summary>
		internal ViewStates States { get; private set; }

		internal Canvas Canvas => this.Dialog.DialogCanvas;

		/// <summary>4a's Scan EVE folder.</summary>
		internal Action ScanClicked { get; set; }

		/// <summary>4a's ticked rows after a tick changed: every ticked key.</summary>
		internal Action<IReadOnlyList<ImportedCharacterEntry>> AutomaticTicksChanged { get; set; }

		/// <summary>4a: (id, tenant, name) typed into a nameless row.</summary>
		internal Action<long, string, string> NameTyped { get; set; }

		/// <summary>4a's Import.</summary>
		internal Action AutomaticBringInClicked { get; set; }

		/// <summary>4b's Browse… clicked, or a path typed and Enter pressed (null: ask for the file).</summary>
		internal Action<string> FileChosen { get; set; }

		/// <summary>4b's Import: the ticked titles, and whether the whole file comes in with them.</summary>
		internal Action<IReadOnlyList<string>, bool> FileBringInClicked { get; set; }

		/// <summary>4c's Add (or Enter in its box): the name typed.</summary>
		internal Action<string> NameAdded { get; set; }

		/// <summary>A tab was chosen.</summary>
		internal Action<int> TabChosen { get; set; }

		/// <summary>The dialog's table (the shown tab's), or null on 4c.</summary>
		internal TableRows Table => this.Tab == 2 ? null : this.States.Table("tbox");

		internal string Row(string key, params string[] args) => ProfilesPage.PlainRow(key, this._language, args);

		/// <summary>Shows a tab: its drawn view as the dialog's state, what the dialog keeps for it given back.</summary>
		internal void ShowTab(int tab)
		{
			this.Tab = Math.Max(0, Math.Min(TabViews.Length - 1, tab));
			// The control with the keyboard goes with the old tab's view: the same one of the new view takes it, else its strip
			Element focused = this.Canvas.FocusedElement;
			this._wired.Clear();
			this.States = this.ShowsWholeProfile
				? this.Dialog.HostStates(FullProfileViews.Select(LayoutData.Load(FullProfileDataName).View).ToList(), this.FullProfileView, this._texts, FullProfileDataName)
				: this.Dialog.HostStates(new[] { CharactersPage.Data.View(TabViews[this.Tab]) }, TabViews[this.Tab], this._texts, CharactersPage.DataName);
			ButtonElement close = this.ButtonOf(CloseRow);
			ButtonElement closeX = (ButtonElement)this.States.Built.Elements.Values.First(e => e is ButtonElement && e.Name.StartsWith("ms-x", StringComparison.Ordinal));
			closeX.ScreenReaderName = this.Row(CloseRow);
			this.Dialog.BindHostedButtons(close, close, closeX);
			TabStripElement tabs = this.States.Built.Elements.Values.OfType<TabStripElement>().First();
			this.Quietly(() => tabs.SelectedIndex = this.Tab);
			tabs.SelectionChanged += (sender, e) =>
			{
				if (!this._quiet && tabs.SelectedIndex != this.Tab)
				{
					// The tab is hosted again once the click that chose it is handled: its strip is the old state's
					int chosen = tabs.SelectedIndex;
					this.AfterClick(() =>
					{
						this.ShowTab(chosen);
						this.TabChosen?.Invoke(chosen);
					});
				}
			};

			switch (this.Tab)
			{
				case 0:
					this.WireClick(ScanRow, () => this.ScanClicked?.Invoke());
					this.WireClick(BringInRow, this.BringInAutomatic);
					this.ShowAutomatic(this._automatic);
					break;
				case 1:
					this.BindFile();
					this.ShowFile(this._path, this._fileRows, this._report);
					break;
				default:
					this.BindManual();
					break;
			}

			if (focused != null)
			{
				Element again = focused is TabStripElement ? null : this.Canvas.Find(focused.Name);
				this.Canvas.FocusElement(again != null && again.Focusable && again.IsLive ? again : tabs);
			}
		}

		// ------------------------------------------------------------------ 4a Import automatically (A2)

		/// <summary>4a's state, pushed whole by the host: the counts, the rows grouped by server and folder, the footer.</summary>
		internal void ShowAutomatic(CharacterImportState state)
		{
			this._automatic = state ?? new CharacterImportState();
			if (this.Tab != 0)
			{
				return;
			}

			List<TableRow> rows = new List<TableRow>();
			foreach (IGrouping<string, CharacterImportRowView> group in this._automatic.Rows.GroupBy(r => r.Tenant + "\n" + r.FoundIn))
			{
				CharacterImportRowView first = group.First();
				string title = this.Row(GroupCountRow, this.Row(GroupRow, first.Tenant, first.FoundIn), group.Count().ToString(CultureInfo.CurrentCulture));
				rows.Add(TableRow.Band("group:" + group.Key, title));
				foreach (CharacterImportRowView row in group)
				{
					// a nameless row's name cell is the box its name is typed in (FillAutomaticRows), no text
					string name = row.Status == CharacterImportRowStatus.NoName ? null : row.Name ?? string.Empty;
					rows.Add(new TableRow(AutomaticKey(row), null, name, this.Row(GroupRow, row.Tenant, row.FoundIn), null)
					{
						Statuses = new[] { StatusRow(row.Status) },
					});
				}
			}

			this.Quietly(() => this.Table.SetRows(rows));
			this.Canvas.FlushLayout();
			this.FillAutomaticRows();
			int named = this._automatic.NamedCount;
			int total = this._automatic.TotalCount;
			this.SetWords(FoundRow, this.FoundLine());
			this.SetWords(NamedRow, this.Row(NamedRow, Count(named), Count(Math.Max(0, total - named))));
			this.SetWords(AutomaticFooterRow, this.Row(AutomaticFooterRow, Count(named), Count(total), Count(this._automatic.Rows.Count(r => r.Ticked))));
			this.ShowBringIn();
			ButtonElement scan = this.ButtonOf(ScanRow);
			if (scan != null)
			{
				scan.Enabled = !this._automatic.Scanning;
			}
		}

		// 4a's Import: live while a ticked row can come in and none lacks a name
		private void ShowBringIn()
		{
			ButtonElement bringIn = this.ButtonOf(BringInRow);
			if (bringIn != null)
			{
				bringIn.Enabled = this._automatic.Rows.Any(r => r.Ticked && !r.IsLocked && this.HasNameToBringIn(r))
					&& !this._automatic.Rows.Any(r => r.Ticked && !this.HasNameToBringIn(r));
			}
		}

		private bool HasNameToBringIn(CharacterImportRowView row)
		{
			if (row.HasName)
			{
				return true;
			}

			string key = AutomaticKey(row);
			return this._typedNames.TryGetValue(key, out string typed) && LauncherIdentityStore.IsUsableName(typed)
				&& !this._refusedNames.Contains(key + "\n" + typed.Trim());
		}

		// The names typed for ticked rows go to the host first, then the ticked rows come in
		private void BringInAutomatic()
		{
			foreach (CharacterImportRowView row in this._automatic.Rows.Where(r => r.Ticked && !r.HasName).ToList())
			{
				if (this._typedNames.TryGetValue(AutomaticKey(row), out string typed))
				{
					this.CommitName(row, typed);
				}
			}

			this.AutomaticBringInClicked?.Invoke();
		}

		private void CommitName(CharacterImportRowView row, string typed)
		{
			string key = AutomaticKey(row);
			string name = typed.Trim();
			this.NameTyped?.Invoke(row.Id, row.Tenant, name);
			// a name the store refused (another character's) leaves the row nameless: Import greys for it
			if (this._automatic.Rows.Any(r => AutomaticKey(r) == key && !r.HasName))
			{
				this._refusedNames.Add(key + "\n" + name);
				this.ShowBringIn();
			}
		}

		internal static string AutomaticKey(CharacterImportRowView row) => row.Tenant + "/" + row.Id.ToString(CultureInfo.InvariantCulture);

		internal static string StatusRow(CharacterImportRowStatus status)
		{
			switch (status)
			{
				case CharacterImportRowStatus.OpenNow:
					return OpenNowRow;
				case CharacterImportRowStatus.OnThePage:
					return OnThePageRow;
				case CharacterImportRowStatus.NoName:
					return NoNameRow;
				default:
					return NewRow;
			}
		}

		// The count line with its bold part, in the form its numbers take (one file name, one folder)
		private string FoundLine()
		{
			int characters = this._automatic.CharacterCount;
			int form = (this._automatic.FileNameCount == 1 ? 4 : 0) + (this._automatic.FolderCount == 1 ? 2 : 0) + (characters == 1 ? 1 : 0);
			return this.Row(FoundRows[form], Count(this._automatic.FileNameCount), Count(this._automatic.FolderCount), Count(characters));
		}

		// Each folder band's tick (ticked while every row it holds is, greyed where all are locked; ticking it ticks its open rows that have a
		// name and clears them once none is left to tick), each row's tick (locked rows ticked and greyed) and a nameless row's typed-name box
		// (what is typed so far kept over a refill)
		private void FillAutomaticRows()
		{
			foreach (IGrouping<string, CharacterImportRowView> group in this._automatic.Rows.GroupBy(r => r.Tenant + "\n" + r.FoundIn))
			{
				List<CharacterImportRowView> held = group.ToList();
				string key = group.Key;
				CheckBoxElement band = this.Table.Cell<CheckBoxElement>("group:" + group.Key, 0);
				if (band != null)
				{
					this.Quietly(() => band.Checked = held.All(r => r.Ticked || r.IsLocked));
					band.Enabled = held.Any(r => !r.IsLocked);
					this.Wire(band, () => band.CheckedChanged += (sender, e) =>
					{
						if (this._quiet)
						{
							return;
						}

						// the rows of the state shown now: a refill keeps the band's elements, wired once
						List<CharacterImportRowView> open = this._automatic.Rows.Where(r => r.Tenant + "\n" + r.FoundIn == key && !r.IsLocked).ToList();
						// with a nameless row left unticked the band stays unticked, so its next click clears
						bool clear = !band.Checked || open.Where(this.HasNameToBringIn).All(r => r.Ticked);
						foreach (CharacterImportRowView one in open.Where(r => clear || this.HasNameToBringIn(r)))
						{
							one.Ticked = !clear;
						}

						this.AutomaticTicksChanged?.Invoke(this._automatic.Rows.Where(r => r.Ticked).Select(r => r.Key).ToList());
					});
				}
			}

			foreach (CharacterImportRowView row in this._automatic.Rows)
			{
				string key = AutomaticKey(row);
				if (row.HasName)
				{
					this._typedNames.Remove(key);
				}

				CheckBoxElement tick = this.Table.Cell<CheckBoxElement>(key, 0);
				if (tick != null)
				{
					this.Quietly(() => tick.Checked = row.Ticked || row.IsLocked);
					tick.Enabled = !row.IsLocked;
					this.Wire(tick, () => tick.CheckedChanged += (sender, e) =>
					{
						if (this._quiet)
						{
							return;
						}

						// the row of the state shown now: a refill keeps the row's elements, wired once
						CharacterImportRowView shown = this._automatic.Rows.FirstOrDefault(r => AutomaticKey(r) == key);
						if (shown != null)
						{
							shown.Ticked = tick.Checked;
						}

						this.AutomaticTicksChanged?.Invoke(this._automatic.Rows.Where(r => r.Ticked).Select(r => r.Key).ToList());
					});
				}

				TextFieldElement name = this.Table.Cell<TextFieldElement>(key, 1);
				if (name != null)
				{
					name.Placeholder = this.Row(TypeNameRow, row.Id.ToString(CultureInfo.InvariantCulture));
					// only a text that differs is written: a write puts the caret at the end
					if (this._typedNames.TryGetValue(key, out string typed) && name.TextValue != typed)
					{
						this.Quietly(() => name.TextValue = typed);
					}

					this.Wire(name, () =>
					{
						name.ValueChanged += (sender, e) =>
						{
							if (!this._quiet)
							{
								this._typedNames[key] = name.TextValue;
								this.ShowBringIn();
							}
						};
						// Enter with a name typed reads it (the canvas hands Enter to the field: Elements.TextField EnterPressed); with none it
						// goes on to the dialog. Leaving the box reads nothing: a half-typed name would be stored for good
						name.EnterPressed = () =>
						{
							if (this._quiet || string.IsNullOrWhiteSpace(name.TextValue))
							{
								return false;
							}

							this.CommitName(row, name.TextValue);
							return true;
						};
						name.Box.KeyDown += (sender, e) =>
						{
							if (e.KeyCode == Keys.Enter && !this._quiet && !string.IsNullOrWhiteSpace(name.TextValue))
							{
								this.CommitName(row, name.TextValue);
								e.SuppressKeyPress = true;
							}
						};
					});
				}
			}
		}

		// ------------------------------------------------------------------ 4b Import from config file (A4)

		/// <summary>4b's file and its characters (the path box keeps a typed path), the footer counted; report: what a whole import of it brings.</summary>
		internal void ShowFile(string path, IReadOnlyList<CharacterFileRow> rows, ProfileImportReport report)
		{
			this._path = path ?? string.Empty;
			this._fileRows = rows ?? Array.Empty<CharacterFileRow>();
			this._report = report;
			if (this.Tab != 1)
			{
				return;
			}

			TextFieldElement box = this.States.Built.Elements.Values.OfType<TextFieldElement>().FirstOrDefault(e => !(e is NumberBoxElement));
			if (box != null && box.TextValue != this._path)
			{
				this.Quietly(() => box.TextValue = this._path);
			}

			if (this.ShowsWholeProfile)
			{
				this.ShowWholeProfile();
				return;
			}

			this.Quietly(() => this.Table.SetRows(this._fileRows.Select(r => new TableRow(r.Title, null, r.Name, string.Join(", ", r.SavedIn), null)
			{
				Statuses = new[] { r.OnThePage ? OnThePageRow : NewRow },
			})));
			this.Canvas.FlushLayout();
			foreach (CharacterFileRow row in this._fileRows)
			{
				CheckBoxElement tick = this.Table.Cell<CheckBoxElement>(row.Title, 0);
				if (tick == null)
				{
					continue;
				}

				this.Quietly(() => tick.Checked = row.Ticked);
				// Wired once per tick, which a later ShowFile (the rows read again after Import) keeps for the same title: the row is
				// found by its title when the tick changes, never the first ShowFile's row
				string title = row.Title;
				this.Wire(tick, () => tick.CheckedChanged += (sender, e) =>
				{
					CharacterFileRow now = this._fileRows.FirstOrDefault(r => r.Title == title);
					if (now != null)
					{
						now.Ticked = tick.Checked;
					}

					this.ShowFileFooter();
				});
			}

			this.ShowFileFooter();
		}

		/// <summary>The titles 4b has ticked.</summary>
		internal IReadOnlyList<string> FileTicked => this._fileRows.Where(r => r.Ticked).Select(r => r.Title).ToList();

		private void ShowFileFooter()
		{
			this.SetWords(FileFooterRow, this.Row(FileFooterRow, Count(this._fileRows.Count), Count(this._fileRows.Count(r => r.Ticked))));
			ButtonElement bringIn = this.ButtonOf(BringInRow);
			if (bringIn != null)
			{
				bringIn.Enabled = this._fileRows.Any(r => r.Ticked);
			}
		}

		private void BindFile()
		{
			TextFieldElement box = this.States.Built.Elements.Values.OfType<TextFieldElement>().FirstOrDefault(e => !(e is NumberBoxElement));
			if (box != null)
			{
				box.ValueChanged += (sender, e) => this.PathEdited(box);
				// Enter reads the typed path (the canvas hands Enter to the field: Elements.TextField EnterPressed), the dialog stays
				box.EnterPressed = () =>
				{
					this._path = box.TextValue ?? string.Empty;
					this.FileChosen?.Invoke(this._path);
					return true;
				};
				box.Box.KeyDown += (sender, e) =>
				{
					if (e.KeyCode == Keys.Enter)
					{
						this._path = box.TextValue ?? string.Empty;
						this.FileChosen?.Invoke(this._path);
						e.SuppressKeyPress = true;
					}
				};
			}

			this.BindWholeProfile();
			this.WireClick(BrowseRow, () => this.FileChosen?.Invoke(null));
			this.WireClick(BringInRow, () => this.FileBringInClicked?.Invoke(this.FileTicked, this._wholeProfile));
		}

		// The path edited and not read yet: the file read before is no longer the one named, so its characters and its preview go and Import waits
		// for a file (Enter reads the path, Browse… another)
		private void PathEdited(TextFieldElement box)
		{
			string typed = box.TextValue ?? string.Empty;
			if (this._quiet || typed == this._path)
			{
				return;
			}

			this._path = typed;
			if (this._fileRows.Count > 0 || this._report != null)
			{
				this.ShowFile(typed, null, null);
			}
		}

		// ------------------------------------------------------------------ 4c Enter manually (A5)

		private void BindManual()
		{
			TextFieldElement box = (TextFieldElement)this.States.Find(this.KeyOfWords(NameBoxRow));
			ButtonElement add = this.ButtonOf(AddRow);
			this.Quietly(() => box.TextValue = this._typedName);
			add.Enabled = !string.IsNullOrWhiteSpace(this._typedName);
			box.ValueChanged += (sender, e) =>
			{
				this._typedName = box.TextValue ?? string.Empty;
				add.Enabled = !string.IsNullOrWhiteSpace(this._typedName);
			};
			void Add()
			{
				string name = (box.TextValue ?? string.Empty).Trim();
				if (name.Length == 0)
				{
					return;
				}

				this.NameAdded?.Invoke(name);
				this._typedName = string.Empty;
				box.TextValue = string.Empty;
			}

			// Enter adds the typed name (the canvas hands Enter to the field: Elements.TextField EnterPressed), the dialog stays
			box.EnterPressed = () =>
			{
				Add();
				return true;
			};
			box.Box.KeyDown += (sender, e) =>
			{
				if (e.KeyCode == Keys.Enter)
				{
					Add();
					e.SuppressKeyPress = true;
				}
			};
			add.Clicked += (sender, e) => Add();
		}

		/// <summary>The manual tab's typed name (the test seam).</summary>
		internal string TypedName => this._typedName;

		// ------------------------------------------------------------------ helpers

		// Once the click that is handled now is over: what it hosts takes the place of the elements it came from
		private void AfterClick(Action act)
		{
			if (this.Dialog.IsHandleCreated)
			{
				this.Dialog.BeginInvoke(act);
			}
			else
			{
				act();
			}
		}

		private ButtonElement ButtonOf(string row)
		{
			string key = this.KeyOfWords(row);
			return key == null ? null : this.States.Find(key) as ButtonElement;
		}

		// The key of the element of the shown view whose words are a row's (the button itself, or the box whose placeholder it is)
		private string KeyOfWords(string row)
		{
			ElementData words = this.Canvas.LayoutView.Elements.FirstOrDefault(e => e.Text?.Key == row);
			for (ElementData walk = words; walk != null; walk = walk.Parent)
			{
				if (this.States.Built.Elements.TryGetValue(walk.Key, out Element made) && (made is ButtonElement || made is TextFieldElement))
				{
					return walk.Key;
				}
			}

			return null;
		}

		private void SetWords(string row, string text)
		{
			ElementData node = this.Canvas.LayoutView.Elements.FirstOrDefault(e => e.Text?.Key == row || (e.Text?.Key != null && IsTwinOf(e.Text.Key, row)));
			if (node != null)
			{
				this.Canvas.SetNodeRunText(node.Name, text);
			}
		}

		// The count line's four forms share its node
		private static bool IsTwinOf(string drawn, string row)
		{
			return FoundRows.Contains(drawn) && FoundRows.Contains(row);
		}

		private void WireClick(string row, Action act)
		{
			ButtonElement button = this.ButtonOf(row);
			this.Wire(button, () => button.Clicked += (sender, e) => act());
		}

		private void Wire(Element control, Action wire)
		{
			if (control != null && this._wired.Add(control))
			{
				wire();
			}
		}

		private void Quietly(Action change)
		{
			bool was = this._quiet;
			this._quiet = true;
			try
			{
				change();
			}
			finally
			{
				this._quiet = was;
			}
		}

		private static string Count(int value) => value.ToString(CultureInfo.CurrentCulture);

		public void Dispose()
		{
			this.Dialog.Dispose();
		}
	}
}
