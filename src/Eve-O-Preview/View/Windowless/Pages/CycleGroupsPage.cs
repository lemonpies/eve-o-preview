using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>A client the 04 page shows (a member or a candidate): its title (the key of its settings), the name shown, an application or not, online or not.</summary>
	internal sealed class CycleGroupClient
	{
		internal CycleGroupClient(string title, string name, bool application, bool online)
		{
			this.Title = title ?? throw new ArgumentNullException(nameof(title));
			this.Name = string.IsNullOrEmpty(name) ? title : name;
			this.Application = application;
			this.Online = online;
		}

		internal string Title { get; }

		internal string Name { get; }

		/// <summary>Another program's window (04's "Other applications" section; B47, B54).</summary>
		internal bool Application { get; }

		internal bool Online { get; }
	}

	/// <summary>A cycle group as the 04 page shows it: its name, each direction's first key, whether it is the priority group, its members' titles in cycle order.</summary>
	internal sealed class CycleGroupEntry
	{
		internal CycleGroupEntry(string name, Keys forward, Keys backward, bool priority, IReadOnlyList<string> members)
		{
			this.Name = name ?? throw new ArgumentNullException(nameof(name));
			this.Forward = forward;
			this.Backward = backward;
			this.Priority = priority;
			this.Members = members ?? Array.Empty<string>();
		}

		internal string Name { get; }

		internal Keys Forward { get; }

		internal Keys Backward { get; }

		internal bool Priority { get; }

		internal IReadOnlyList<string> Members { get; }
	}

	/// <summary>
	/// The 04 Cycle groups page's own rules (the hand half of page_code_gen.py's CycleGroupsPage, README 9.15), built from gl's page view (N2):
	/// the groups list's rows from its template (B3: name, priority star, member count, each direction's first key through
	/// HotkeyDisplay.Format), the selection driving Group settings, Members and Add to group (B4), the move pair and Duplicate and Delete
	/// greyed by the selection's place (B32, B69), the Name box renamed by Enter or leaving it and put back by Esc (B36), the key boxes'
	/// refusal lines (B39, as 01 draws them), the Members table (B42-B46, B60) with its move pair, remove cell and Alt+Up / Alt+Down (B72), and
	/// Add to group's sections, search and Hide already in group (B51-B56). The page keeps no setting: the window gives it the groups and the
	/// clients and hands its acts on
	/// </summary>
	internal sealed partial class CycleGroupsPage
	{
		// The rows of the page's own texts: a group with no key, the Add to group sections, a key box's refusal lines (01's, D44's family)
		internal const string NoHotkeysRow = "050de86c15";
		internal const string CharactersRow = "cb0d85f366";
		internal const string ApplicationsRow = "7a80692ecd";
		internal const string HeldRow = "d73c85b6a1";
		internal const string MouseRow = "fedf310e14";
		internal const string AlsoInRow = "e49966c42b";

		// A Members row's App pill (the members record's excerpt-1 and -2, rows tr#2 and sel: "App")
		internal const string AppPillRow = "fc4a695f02";

		// The empty states (B49, B50, B58, B69; L25, L46, L48): the shared sheet's empty lines (all-pages-ticked-greyed-check-box excerpt-1,
		// .3), each in its own box at its place: the groups list's, the Members table's, Add to group's
		internal const string SharedSheet = "all-pages-ticked-greyed-check-box";
		internal const string NoGroupsRow = "63fbf93d5b";
		internal const string NoGroupMembersRow = "6170512e70";
		internal const string NoMembersRow = "3a1b78ab4e";
		internal const string NoGroupSourcesRow = "93e5ac705a";

		// The shared sheet's excerpt-1, no group: the Members card's title and meta, Group settings' meta
		internal const string NoGroupMembersTitleRow = "671b32e5b1";
		internal const string NoGroupMembersMetaRow = "cc5ddd8d89";
		internal const string NoneSelectedRow = "5798946a63";

		// The generic name of a group made with no name (B6): "Cycle group {0}", the drawn row the New dialog's empty name stands for
		internal const string GenericNameRow = "b9ffcda579";

		/// <summary>The generic name of a new group in a language, with {0} for its number: the row b9ffcda579 (review F1).</summary>
		internal static string GenericNameFormat(string language)
		{
			return ProfilesPage.Row(CycleGroupsPage.GenericNameRow, language);
		}

		// The mark of a direction with no key in a groups row's key line ("F15 / —", rd:623-635; no row: the line is built from the keys)
		private const string NoKeyMark = "—";
		private const string KeySeparator = " / ";

		// The Members table's # cell, the one cell of its rows given with its runs' markers (TableRow.RunCells)
		private static readonly int[] OrderCell = { 0 };

		// The groups list's drawn variants (glist's rowVariants): a plain row (it draws the priority star) and the alternate row
		private const string PlainGroupRow = "grow@050de86c15#0";
		private const string AlternateGroupRow = "grow.alt@050de86c15";
		private const string StarPart = "gbody/gt/gn-wrap/gstar";
		private const string GroupBody = "gbody/";

		// Add to group's drawn variants (src-box's rowVariants): the section header, and a client's row by its place, its online state and
		// whether it is in the group (its - button) or not (its + button)
		private const string SectionRow = "src-div@7a80692ecd";
		private static readonly string[,] SourceRows =
		{
			// in the group: plain, alternate; each online, offline
			{ "src-row#0", "src-row.off#0", "src-row.alt#0", "src-row.alt.off#0" },
			// not in the group
			{ "src-row#2", "src-row.off#1", "src-row.alt#1", "src-row.alt.off#1" },
		};

		// With no group, Add to group's rows as the shared sheet draws them greyed (B58; its excerpt-1's src-row.dis-row): plain, alternate,
		// from the sheet's own row template (review F6, .1)
		private static readonly string[] GreyedSourceRows = { "src-row#0", "src-row.alt#0" };

		private readonly List<KeyLine> _keyLines = new List<KeyLine>();
		private readonly HashSet<ButtonElement> _wired = new HashSet<ButtonElement>();
		private ListBoxElement _groupsList;
		private (Element Box, string Text) _groupsEmpty;
		private (Element Box, string Text) _membersEmpty;
		private (Element Box, string Text) _sourcesEmpty;
		private ListBoxElement _sourcesList;
		private TextFieldElement _nameField;
		private RowTemplate _groupsTemplate;
		private RowTemplate _sourcesTemplate;
		private RowTemplate _greyedSourcesTemplate;

		// Add to group's section header with its title's room up to its count (Sections)
		private RowTemplate _sectionsTemplate;
		// Hide already in group as the player left it: with no group the box is greyed and shown ticked (B58), with a group it is live again
		// with this choice (unticked at the start; review F6)
		private bool _hideChosen;
		private List<string> _groupKeys = new List<string>();
		private List<string> _sourceKeys = new List<string>();
		private Dictionary<string, CycleGroupClient> _clients = new Dictionary<string, CycleGroupClient>(StringComparer.Ordinal);
		private string _shownName;
		// The group (its index and name) the key boxes' refusal lines were shown for
		private string _linesFor;
		// The player typed in the Name box since the shown name was put in it; the group index the box shows the name of
		private bool _nameTyped;
		private int _nameFor = -1;

		/// <summary>The groups the list shows, in its order; null until the page is given them (it shows its drawn sample until then: the pictures).</summary>
		internal IReadOnlyList<CycleGroupEntry> Entries { get; private set; }

		/// <summary>The index of the group selected in the list, or -1.</summary>
		internal int SelectedIndex => this._groupsList.SelectedIndex;

		/// <summary>The group selected in the list, or null.</summary>
		internal CycleGroupEntry Selected => this.Entries != null && this.SelectedIndex >= 0 && this.SelectedIndex < this.Entries.Count ? this.Entries[this.SelectedIndex] : null;

		/// <summary>A group row was selected by the player: its index.</summary>
		internal Action<int> GroupChosen { get; set; }

		/// <summary>A group row was dragged to another place (B33): its index and the index it takes.</summary>
		internal Action<int, int> GroupDragged { get; set; }

		/// <summary>The Name box's text was committed by Enter or by leaving the box (B36): the group's index and the text.</summary>
		internal Action<int, string> GroupRenamed { get; set; }

		/// <summary>A member was moved one place up (-1) or down (+1) in the selected group's cycle (B44, B72): its title and the offset.</summary>
		internal Action<string, int> MemberMoved { get; set; }

		/// <summary>A member was taken out of the selected group (its x cell, B46; its - in Add to group, B52): its title.</summary>
		internal Action<string> MemberRemoved { get; set; }

		/// <summary>A client was added at the end of the selected group's cycle (its + in Add to group, B52): its title.</summary>
		internal Action<string> MemberAdded { get; set; }

		/// <summary>An Add to group row was selected (a click or the arrow keys): its key, or null.</summary>
		internal Action<string> SourceSelected { get; set; }

		/// <summary>The key of Add to group's selected row, or null.</summary>
		internal string SelectedSource => this._sourcesList.SelectedIndex >= 0 && this._sourcesList.SelectedIndex < this._sourceKeys.Count ? this._sourceKeys[this._sourcesList.SelectedIndex] : null;

		/// <summary>A line under a key box came, went or took another text.</summary>
		internal Action LinesChanged { get; set; }

		/// <summary>An approved row in the canvas's language, its slots filled (ProfilesPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return ProfilesPage.Row(key, this.Canvas.Language, args);
		}

		/// <summary>A groups row's key line (B3): each direction's first key, "—" for a direction with none; "No hotkeys set" with none.</summary>
		internal string GroupKeyText(Keys forward, Keys backward)
		{
			if (forward == Keys.None && backward == Keys.None)
			{
				return this.Row(CycleGroupsPage.NoHotkeysRow);
			}

			string Of(Keys key) => key == Keys.None ? CycleGroupsPage.NoKeyMark : HotkeyDisplay.Format(key);
			return Of(forward) + CycleGroupsPage.KeySeparator + Of(backward);
		}

		/// <summary>
		/// The groups and the clients: the list's rows (the selection on the group of selectedIndex), and Group settings, Members and Add to group
		/// for the selected group. clients holds every client the page can show, members and candidates, by title
		/// </summary>
		internal void SetGroups(IReadOnlyList<CycleGroupEntry> entries, IReadOnlyList<CycleGroupClient> clients, int selectedIndex)
		{
			// the Members row selected stays selected while its group stays selected and it stays a member (B72: Alt+Up / Alt+Down go on moving
			// it; the groups list made again passes through no selection, which empties the table; review F4)
			string group = this.Selected?.Name;
			string member = this.Members.SelectedKey;
			this.Entries = entries.ToList();
			this._clients = clients.GroupBy(c => c.Title, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
			this.ShowGroups(selectedIndex);
			this.ShowSelection();
			if (member != null && this.Selected?.Name == group && this.Members.Keys.Contains(member))
			{
				this.Quietly(() => this.Members.SelectedKey = member);
			}
		}

		/// <summary>Selects a group's row (-1: none) without raising the page's Actions; the rest of the page follows.</summary>
		internal void SelectGroup(int index)
		{
			this.Quietly(() => this._groupsList.SelectedIndex = this.Entries == null || index >= this.Entries.Count ? -1 : index);
			this.ShowSelection();
		}

		/// <summary>The members' titles in the Members table's order, as shown now.</summary>
		internal IReadOnlyList<string> MembersShown => this.Members.Keys;

		/// <summary>The keys (client titles, and the two section keys) of Add to group's rows, as shown now.</summary>
		internal IReadOnlyList<string> SourcesShown => this._sourceKeys;

		/// <summary>The groups list's row of a group's index, or null.</summary>
		internal TemplateRowElement GroupRow(int index)
		{
			return index >= 0 && index < this._groupsList.Rows.Count ? this._groupsList.Rows[index] as TemplateRowElement : null;
		}

		/// <summary>Add to group's row of a key, or null.</summary>
		internal TemplateRowElement SourceRow(string key)
		{
			int index = this._sourceKeys.IndexOf(key);
			return index < 0 ? null : this._sourcesList.Rows[index] as TemplateRowElement;
		}

		/// <summary>The Name box (B36).</summary>
		internal TextFieldElement NameField => this._nameField;

		/// <summary>A key box: the forward one or the backward one.</summary>
		internal KeyBoxElement KeyBoxOf(bool forward) => forward ? this._forwardKeyKeyBox : this._backwardKeyKeyBox;

		/// <summary>
		/// The page's control a settings search hit names (SettingControls' cycle group entries, review F10): the Forward or Backward key
		/// box, or the priority check box; null: none of the page's
		/// </summary>
		internal Element SearchTarget(string controlName)
		{
			switch (controlName)
			{
				case "CycleForwardKeysButton":
					return this._forwardKeyKeyBox;
				case "CycleBackwardKeysButton":
					return this._backwardKeyKeyBox;
				case "CycleGroupKeepPlaceCheckBox":
					return this._priorityCheckBox;
				default:
					return null;
			}
		}

		/// <summary>
		/// A key refused at its capture (B39): the reason line under its box, which keeps its old key. It stays until a capture starts on the
		/// box, another group is selected or the page is left (ClearRefusals)
		/// </summary>
		internal void ShowRefusal(bool forward, string text)
		{
			KeyLine line = this._keyLines[forward ? 0 : 1];
			line.Refusal = text;
			this.ShowLine(line);
		}

		/// <summary>Every capture refusal line goes; a held key's line stays while it is held.</summary>
		internal void ClearRefusals()
		{
			foreach (KeyLine line in this._keyLines)
			{
				line.Refusal = null;
				this.ShowLine(line);
			}
		}

		/// <summary>Whether another program holds the selected group's first key of each direction: the box's refused look and its line.</summary>
		internal void SetHeld(bool forward, bool backward)
		{
			this._keyLines[0].Held = forward;
			this._keyLines[1].Held = backward;
			foreach (KeyLine line in this._keyLines)
			{
				line.Key.Refused = line.Held;
				this.ShowLine(line);
			}
		}

		/// <summary>The text of the line under a key box shown now, or null.</summary>
		internal string LineShown(bool forward)
		{
			KeyLine line = this._keyLines[forward ? 0 : 1];
			return line.Element.Visible ? line.Shown : null;
		}

		/// <summary>Alt+Up or Alt+Down on the Members row selected by a click or the arrow keys (B72; C13 (a)): true where it moved.</summary>
		internal bool MoveSelectedMember(int offset)
		{
			string title = this.Members.SelectedKey;
			if (title == null)
			{
				return false;
			}

			int at = this.Members.Keys.ToList().IndexOf(title);
			int to = at + offset;
			if (at < 0 || to < 0 || to >= this.Members.Keys.Count)
			{
				return false;
			}

			this.Raise(() => this.MemberMoved?.Invoke(title, offset));
			return true;
		}

		private partial void Bound()
		{
			this._groupsList = this.Find<ListBoxElement>("glist");
			this._sourcesList = this.Find<ListBoxElement>("src-box");
			this._nameField = this.Find<TextFieldElement>("tb@709a23220f");
			this._groupsTemplate = this.Built.Templates["glist"];
			this._sourcesTemplate = this.Built.Templates["src-box"];

			// The groups list: a click or the arrow keys select (B4), a drag of a row moves the group (B33)
			this._groupsList.ReorderByDrag = true;
			this._groupsList.SelectionChanged += (sender, e) =>
			{
				if (!this._quiet)
				{
					this.ShowSelection();
				}

				this.Raise(() => this.GroupChosen?.Invoke(this._groupsList.SelectedIndex));
			};
			this._groupsList.RowMoved += (sender, moved) => this.Raise(() => this.GroupDragged?.Invoke(moved.From, moved.To));

			// The Name box (B36): Enter or leaving it renames, Esc puts the shown name back
			this._nameField.ValueChanged += (sender, e) => this._nameTyped = !this._quiet;
			// Enter reaches the field from the canvas, never the box's KeyDown (Elements.TextField EnterPressed)
			this._nameField.EnterPressed = () =>
			{
				this.CommitName();
				return true;
			};
			this._nameField.Box.KeyDown += (sender, e) =>
			{
				if (e.KeyCode == Keys.Enter)
				{
					this.CommitName();
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.Escape)
				{
					this.Quietly(() => this._nameField.TextValue = this._shownName ?? string.Empty);
					e.SuppressKeyPress = true;
				}
			};
			this._nameField.Box.LostFocus += (sender, e) => this.CommitName();

			// A card header's text at the right (.chdr-meta: Group settings' name, the Members counts) ends at the card's right edge whatever its
			// length, as .chdr draws it (justify: space-between)
			foreach (Element meta in new[] { this.Built.Elements["chdr-meta"], this._membersCountLabel })
			{
				if (meta is LabelElement label)
				{
					label.Align = TextAlign.Right;
				}
			}

			// The empty lines, hidden until a list or the table is empty (7.3)
			ViewData sheet = LayoutData.Load(CycleGroupsPage.SharedSheet).View("excerpt-1");
			// where the sheet draws them (laid out from round 2 on): the groups list's box in place of its rows (the sheet's glist holds only
			// it), the Members box under the table's header row (the sheet's tbox: the header, then it), Add to group's below its rows (the
			// sheet's src-list: the rows, then it)
			this._groupsEmpty = this.AttachEmpty(sheet, "empty-box#0", this.KeyOf("glist-rows"), null);
			this._membersEmpty = this.AttachEmpty(sheet, "empty-box#1", this.KeyOf("tscroll"), this.KeyOf("grid"), CycleGroupsPage.NoGroupsRow);
			this._sourcesEmpty = this.AttachEmpty(sheet, "empty-box#2", this.KeyOf("src-list"), this.View.Elements.First(e => e.Name == "src-list").Children.Last().Key);
			// the two lists lay their boxes in the room their run-time rows leave, as the sheet draws them: the groups list's in the middle of
			// the empty list, Add to group's in the middle of the room below its rows (ListBoxElement.RoomBox)
			this._groupsList.RoomBox = this._groupsEmpty.Box;
			this._sourcesList.RoomBox = this._sourcesEmpty.Box;
			this._greyedSourcesTemplate = RowTemplate.Of(sheet.Elements.First(e => e.Key == "src-box"));
			// Hide already in group's and Make this the priority group.'s text take the colour the sheet draws them in disabled (.cb.dis's span),
			// shown while the page disables them (LabelElement.DisabledInk, as 05 gives its rows' labels theirs; and D2). The sheet shows the
			// whole page (shows: "page 04"), so ExcerptPlaces pairs none of its elements: the two are taken by name
			foreach ((CheckBoxElement box, string drawn) in new[] { (this._priorityCheckBox, "cb.dis#0"), (this._hideMembersCheckBox, "cb.dis#1") })
			{
				ElementData span = sheet.Elements.First(e => e.Name == drawn).Children.First(c => c.Kind == nameof(ElementKind.Label) && c.Text != null);
				foreach (LabelElement text in box.Children.OfType<LabelElement>())
				{
					text.DisabledInk = span.Tokens.TryGetValue("text", out string ink) && Enum.TryParse(ink, out Token token) ? token : (Token?)null;
				}
			}
			this._sectionsTemplate = CycleGroupsPage.Sections(this.View.Elements.First(e => e.Key == "src-box"));

			// The key boxes' lines, put hidden under each box's row as 01 puts them (G30; 01's hk-err-row, 4 px under the box, in the field column)
			this.AttachKeyLine(this._forwardKeyKeyBox, "fpair#1");
			this.AttachKeyLine(this._backwardKeyKeyBox, "fpair#2");

			// Add to group: the rows a search or Hide already in group leaves (B55, B56); a row's + adds, its - takes out (B52)
			this._searchTextField.ValueChanged += (sender, e) => this.ShowSources();
			this._hideMembersCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._quiet && this._hideMembersCheckBox.Enabled)
				{
					this._hideChosen = this._hideMembersCheckBox.Checked;
				}

				this.ShowSources();
			};
			this._sourcesList.SelectionChanged += (sender, e) => this.Raise(() => this.SourceSelected?.Invoke(this.SelectedSource));

			// The Members rows move by drag inside the table (B45, L35), and take a row dragged from Add to group (B57, L45), which joins the
			// group as + adds it (00 draws the table as the target, no place in it: .tbox.drop-active); .1
			this.Members.ReorderByDrag = true;
			this.Members.TakesFrom = this._sourcesList;
			this.Members.RowMoved += (sender, moved) =>
			{
				string title = this.Members.Keys[moved.To];
				this.Raise(() => this.MemberMoved?.Invoke(title, moved.To - moved.From));
			};
			this.Members.RowTaken += (sender, taken) =>
			{
				string title = taken.Row.Name.StartsWith("src-box:", StringComparison.Ordinal) ? taken.Row.Name.Substring("src-box:".Length) : null;
				if (title != null)
				{
					this.Raise(() => this.MemberAdded?.Invoke(title));
				}
			};

			// The Members rows' controls, wired as the table makes them (a row made again is wired again), and Alt+Up / Alt+Down (B72)
			this.Canvas.LayoutDone += this.CanvasLaidOut;
			this.Canvas.KeyDown += this.CanvasKeyDown;
		}

		/// <summary>Takes the page's handlers off its canvas, before the window builds the page again on the same canvas (a language change).</summary>
		internal void Detach()
		{
			this.Canvas.LayoutDone -= this.CanvasLaidOut;
			this.Canvas.KeyDown -= this.CanvasKeyDown;
		}

		private void CanvasLaidOut(object sender, EventArgs e)
		{
			this.WireMemberRows();
		}

		private void CanvasKeyDown(object sender, KeyEventArgs e)
		{
			if (e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && this.MoveSelectedMember(e.KeyCode == Keys.Up ? -1 : 1))
			{
				e.Handled = true;
			}
		}

		// The groups list's rows, one per group (B3): the plain or alternate variant by the row's place, the star on the priority group's row
		private void ShowGroups(int selectedIndex)
		{
			this._groupKeys = this.Entries.Select((entry, index) => index.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
			this.Quietly(() =>
			{
				foreach (ListRowElement row in this._groupsList.Rows.ToList())
				{
					this._groupsList.Remove(row);
				}

				for (int i = 0; i < this.Entries.Count; i++)
				{
					this._groupsList.Add(this.MakeGroupRow(i));
				}

				this._groupsList.LayoutRows();
				this._groupsList.SelectedIndex = selectedIndex >= 0 && selectedIndex < this.Entries.Count ? selectedIndex : -1;
			});
		}

		private TemplateRowElement MakeGroupRow(int index)
		{
			CycleGroupEntry entry = this.Entries[index];
			bool alternate = index % 2 == 1;
			int variant = this._groupsTemplate.VariantOf(this.Key(alternate ? CycleGroupsPage.AlternateGroupRow : CycleGroupsPage.PlainGroupRow));
			TemplateRowElement row = new TemplateRowElement("glist:" + this._groupKeys[index], entry.Name, this._groupsTemplate, variant, this._texts, this.Canvas.Language)
			{
				Alternate = alternate,
				Draggable = true,
			};
			row.SetText(CycleGroupsPage.GroupPart(row, "gbody/gt/gn-wrap/gn"), entry.Name);
			row.SetText(CycleGroupsPage.GroupPart(row, "gbody/gt/cbadge"), entry.Members.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
			// the count in the middle of its pill, as the drawn pill centres it
			if (row.Part(CycleGroupsPage.GroupPart(row, "gbody/gt/cbadge")) is LabelElement badge)
			{
				badge.Align = TextAlign.Center;
				// one line, as the pill draws it: a wrapping text is painted from its box's top left, whatever its Align (the third cause of
				// the "0" above and left of its pill)
				badge.Wrap = false;
			}

			row.SetText(CycleGroupsPage.GroupPart(row, "gbody/gd"), this.GroupKeyText(entry.Forward, entry.Backward));
			// The star of the priority group (L9; rd:622 draws it on the selected row too): shown on that group's row whatever its variant, on no
			// other. The drawn star box (gstar) draws nothing, so it is no element and hands its icon to the row: the icon is the star (round 3,:
			// the star box looked up alone was never found, and a row drawn from the selected row showed its icon)
			Element star = CycleGroupsPage.StarOf(row);
			if (star != null)
			{
				star.Visible = entry.Priority;
				foreach (Element part in row.Parts.Where(p => IsUnder(p, star)))
				{
					part.Visible = entry.Priority;
				}
			}

			return row;
		}

		/// <summary>A groups row's priority star: the star box where it is an element, else its icon.</summary>
		internal static Element StarOf(TemplateRowElement row)
		{
			string unboxed = CycleGroupsPage.StarPart.Substring(CycleGroupsPage.GroupBody.Length);
			return row.Part(CycleGroupsPage.StarPart) ?? row.Part(CycleGroupsPage.StarPart + "/svg") ?? row.Part(unboxed) ?? row.Part(unboxed + "/svg");
		}

		// A groups row's part by its path in the page's row ("gbody/gt/cbadge"): the setup wizard's Step 3 row (BuildAlso) draws the same parts
		// with no body box round them. The body box draws nothing, so it is no part of its own: the path is asked for as it is first
		private static string GroupPart(TemplateRowElement row, string path)
		{
			bool inBody = path.StartsWith(CycleGroupsPage.GroupBody, StringComparison.Ordinal);
			return !inBody || row.Part(path) != null ? path : path.Substring(CycleGroupsPage.GroupBody.Length);
		}

		private static bool IsUnder(Element part, Element above)
		{
			for (Element walk = part.Parent; walk != null; walk = walk.Parent)
			{
				if (ReferenceEquals(walk, above))
				{
					return true;
				}
			}

			return false;
		}

		// Group settings, Members and Add to group follow the selected group, once the page was given its groups (the sample feed of the
		// pictures gives none: the page stays as drawn)
		private void ShowSelection()
		{
			if (this.Entries == null)
			{
				return;
			}

			CycleGroupEntry selected = this.Selected;
			bool none = selected == null;
			int index = this.SelectedIndex;
			// B32: the first row greys ▲, the last ▼, a single group both; B69: no group greys all four (the setup wizard's Step 3 draws neither:
			// its groups move by drag only)
			if (this._moveGroupUpButton != null && this._moveGroupDownButton != null)
			{
				this._moveGroupUpButton.Enabled = !none && index > 0;
				this._moveGroupDownButton.Enabled = !none && index < this.Entries.Count - 1;
			}

			this._duplicateButton.Enabled = !none;
			this._deleteButton.Enabled = !none;
			this._nameField.Enabled = !none;
			this._forwardKeyKeyBox.Enabled = !none;
			this._backwardKeyKeyBox.Enabled = !none;
			this._forwardKeysButton.Enabled = !none;
			this._backwardKeysButton.Enabled = !none;
			this._priorityCheckBox.Enabled = !none;
			// B58 (the shared sheet's excerpt-1): with no group, Add to group's search box greyed, Hide already in group greyed and shown ticked;
			// with a group, both live again, Hide with the player's choice (review F6)
			this._searchTextField.Enabled = !none;
			this._hideMembersCheckBox.Enabled = !none;
			this.Quietly(() => this._hideMembersCheckBox.Checked = none || this._hideChosen);
			this._shownName = selected?.Name ?? string.Empty;
			// the shared sheet's excerpt-1 (B50): with no group, Group settings' meta "None selected"
			this.Canvas.SetNodeText("chdr-meta", none ? this.Row(CycleGroupsPage.NoneSelectedRow) : this._shownName);
			// A push while the player has typed in the Name box keeps the typing, unless another group is selected now
			bool keepName = !none && index == this._nameFor && this._nameTyped;
			this._nameFor = index;
			this.Quietly(() =>
			{
				if (!keepName)
				{
					this._nameField.TextValue = this._shownName;
					this._nameTyped = false;
				}

				this._forwardKeyKeyBox.Hotkey = selected?.Forward ?? Keys.None;
				this._backwardKeyKeyBox.Hotkey = selected?.Backward ?? Keys.None;
				this._priorityCheckBox.Checked = selected?.Priority ?? false;
			});
			// A capture refusal line stays while its group stays selected (the window puts the box's old key back after it says why); another
			// group takes the lines away
			string shownGroup = none ? null : index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + selected.Name;
			if (!string.Equals(shownGroup, this._linesFor, StringComparison.Ordinal))
			{
				this._linesFor = shownGroup;
				this.ClearRefusals();
			}

			this.ShowMembers();
			this.ShowSources();
		}

		// The Name box's text as the group's name (B36): an unchanged name, or none selected, renames nothing; the window refuses a taken or empty one
		private void CommitName()
		{
			CycleGroupEntry selected = this.Selected;
			string typed = (this._nameField.TextValue ?? string.Empty).Trim();
			bool edited = this._nameTyped;
			this._nameTyped = false;
			if (selected == null || this._quiet || !edited || string.Equals(typed, selected.Name, StringComparison.Ordinal))
			{
				return;
			}

			if (typed.Length == 0)
			{
				// an empty name puts the old one back (B36)
				this.Quietly(() => this._nameField.TextValue = selected.Name);
				return;
			}

			int index = this.SelectedIndex;
			this.Raise(() => this.GroupRenamed?.Invoke(index, typed));
		}

		// The Members table (B42-B48, B60): one row per member in cycle order, an offline client's in the table's offline look; the title and
		// meta count the members and the online EVE characters (ma:803)
		/// <summary>The empty lines shown, the groups list's, the Members table's and Add to group's, in that order (7.3).</summary>
		internal IReadOnlyList<string> EmptyLinesShown => new[] { this._groupsEmpty, this._membersEmpty, this._sourcesEmpty }
			.Where(e => e.Box != null && e.Box.Visible).Select(e => e.Box.Descendants().OfType<LabelElement>().First().Text).ToList();

		// One of the sheet's empty boxes, put under the page's node of the key under, after its child of the key after (first where null), hidden
		// runsOf: a row of the sheet whose bold runs the line takes (the Members line's 3a1b78ab4e takes the runs b#0 and b#1 of 63fbf93d5b, the
		// groups list's line in the same sheet), its own drawn text unchanged
		private string KeyOf(string name) => this.View.Elements.First(e => e.Name == this.Key(name)).Key;

		private (Element Box, string Text) AttachEmpty(ViewData sheet, string box, string under, string after, string runsOf = null)
		{
			ElementData donor = sheet.Elements.First(e => e.Name == box);
			ElementData runs = runsOf == null ? null : sheet.Elements.First(e => e.Text?.Key == runsOf);
			if (runs != null)
			{
				donor = ViewStates.Copy(donor);
				ElementData line = donor.Descendants().First(e => e.Text != null);
				line.Text.Runs = new List<string>(runs.Text.Runs);
				line.Children.AddRange(runs.Children.Where(c => runs.Text.Runs.Contains(c.Name)).Select(c => ViewStates.Copy(c)));
				donor.Link(sheet.Elements.First(e => e.Name == box).Parent);
			}

			Element attached = PageFromData.Attach(this.Canvas, this.Built, donor, under, after);
			attached.Visible = false;
			string text = attached.Descendants().OfType<LabelElement>().First().Name;
			return (attached, text);
		}

		// An empty box shown (row null: hidden), with the line the sheet draws in it, or another row's words in that line's look (3a1b78ab4e in
		// 6170512e70's, 7.3), its {n} markers in the runs the line took (its bold names,: 63fbf93d5b's)
		private void ShowEmpty((Element Box, string Text) empty, string row, string drawn)
		{
			if (empty.Box == null)
			{
				return;
			}

			empty.Box.Visible = row != null;
			if (row == null || row == drawn)
			{
				this.Canvas.SetNodeText(empty.Text, null);
			}
			else
			{
				this.Canvas.SetNodeRunText(empty.Text, this.Row(row));
			}
		}

		private void ShowMembers()
		{
			CycleGroupEntry selected = this.Selected;
			// B49 a group with no member, B50 no group: the Members table's empty line (7.3: 3a1b78ab4e in 6170512e70's look)
			this.ShowEmpty(this._membersEmpty, selected == null ? CycleGroupsPage.NoGroupMembersRow : selected.Members.Count == 0 ? CycleGroupsPage.NoMembersRow : null, CycleGroupsPage.NoGroupMembersRow);
			// B69 no group at all: the groups list's line; B58 Add to group with no group selected: its line
			this.ShowEmpty(this._groupsEmpty, this.Entries.Count == 0 ? CycleGroupsPage.NoGroupsRow : null, CycleGroupsPage.NoGroupsRow);
			this.ShowEmpty(this._sourcesEmpty, selected == null ? CycleGroupsPage.NoGroupSourcesRow : null, CycleGroupsPage.NoGroupSourcesRow);
			List<CycleGroupClient> members = (selected?.Members ?? Array.Empty<string>()).Select(this.ClientOf).ToList();
			// the shared sheet's excerpt-1 (B50): with no group the Members card is "Group members", its meta "0 in group"
			this.Canvas.SetNodeText(this._membersNameLabel.Name, selected == null ? this.Row(CycleGroupsPage.NoGroupMembersTitleRow) : null);
			this.Canvas.SetNodeText(this._membersCountLabel.Name, selected == null ? this.Row(CycleGroupsPage.NoGroupMembersMetaRow) : null);
			this.SetMembersName(selected?.Name ?? string.Empty);
			this.SetMembersCount(members.Count);
			this.SetOnlineCount(members.Count(m => m.Online && !m.Application));
			// a member also in other groups is painted by the row that draws the "also in" tag (B48, L31; gl's stand-in, .2), an App member by the row
			// that draws the App pill (the members record's excerpts), both by the row that draws both
			this.Members.SetRows(members.Select((member, i) => new TableRow(member.Title, "{1}⋮⋮{/1}" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))
			{
				// the # cell: the grip in its run, then the place (its markers read, not shown)
				RunCells = CycleGroupsPage.OrderCell,
				// the name shown from the row's first layout (WireMemberRows keeps it)
				NameText = member.Name,
				Offline = !member.Online,
				Statuses = new[] { member.Application ? CycleGroupsPage.AppPillRow : null, this.OtherGroupsOf(member.Title).Count > 0 ? CycleGroupsPage.AlsoInRow : null }
					.Where(s => s != null).ToList(),
			}));
			this.Canvas.FlushLayout();
			this.WireMemberRows();
		}

		// The other groups a member is in, in the list's order (B48: the "also in" tag names them)
		private List<string> OtherGroupsOf(string title)
		{
			int selected = this.SelectedIndex;
			return this.Entries.Where((entry, index) => index != selected && entry.Members.Contains(title)).Select(entry => entry.Name).ToList();
		}

		private CycleGroupClient ClientOf(string title)
		{
			return this._clients.TryGetValue(title, out CycleGroupClient client) ? client : new CycleGroupClient(title, title, false, false);
		}

		// Each Members row: its name in its name cell, its ▲ and ▼ (the first row's ▲ and the last row's ▼ greyed, B44) and its x (B46)
		private void WireMemberRows()
		{
			IReadOnlyList<string> keys = this.Members.Keys;
			for (int i = 0; i < keys.Count; i++)
			{
				string title = keys[i];
				TableRowElement row = this.Members.RowOf(title);
				if (row == null)
				{
					continue;
				}

				// the name cell's name label (.tx), never its status badge (as the Characters page finds its rows' names)
				LabelElement name = row.Descendants().OfType<LabelElement>().FirstOrDefault(CycleGroupsPage.IsNameLabel);
				string shown = this.ClientOf(title).Name;
				if (name != null && name.Text != shown)
				{
					this.Canvas.SetNodeText(name.Name, shown);
				}

				// the "also in" tag (row e49966c42b, "· also in {0}"): the other groups, joined as the language joins a list
				LabelElement tag = row.Descendants().OfType<LabelElement>().FirstOrDefault(l => l.Name.Contains("/also-tag", StringComparison.Ordinal));
				if (tag != null)
				{
					string also = this.Row(CycleGroupsPage.AlsoInRow, ListText.JoinIn(this.OtherGroupsOf(title), this.Canvas.Language));
					if (tag.Text != also)
					{
						this.Canvas.SetNodeText(tag.Name, also);
					}
				}

				List<ButtonElement> buttons = row.Descendants().OfType<ButtonElement>().ToList();
				if (buttons.Count < 3)
				{
					continue;
				}

				buttons[0].Enabled = i > 0;
				buttons[1].Enabled = i < keys.Count - 1;
				this.WireOnce(buttons[0], () => this.Raise(() => this.MemberMoved?.Invoke(title, -1)));
				this.WireOnce(buttons[1], () => this.Raise(() => this.MemberMoved?.Invoke(title, 1)));
				this.WireOnce(buttons[2], () => this.Raise(() => this.MemberRemoved?.Invoke(title)));
			}
		}

		// A runtime row's name label: its node's own name without its row is tx ("tbox@…~title/tx#3")
		private static bool IsNameLabel(LabelElement label)
		{
			string own = label.Name.Substring(label.Name.LastIndexOf('/') + 1);
			return own == "tx" || own.StartsWith("tx#", StringComparison.Ordinal);
		}

		private void WireOnce(ButtonElement button, Action act)
		{
			if (this._wired.Add(button))
			{
				button.Clicked += (sender, e) => act();
			}
		}

		// Add to group (B51-B59): the EVE characters, then the other applications, each A to Z, members and others mixed; the search keeps
		// the rows whose name holds its text, Hide already in group the others; each section's header counts the rows it shows
		private void ShowSources()
		{
			if (this.Entries == null)
			{
				return;
			}

			CycleGroupEntry selected = this.Selected;
			HashSet<string> members = new HashSet<string>(selected?.Members ?? Array.Empty<string>(), StringComparer.Ordinal);
			string query = (this._searchTextField.TextValue ?? string.Empty).Trim();
			bool hide = this._hideMembersCheckBox.Checked;
			List<(string Key, TemplateRowElement Row)> rows = new List<(string Key, TemplateRowElement Row)>();
			foreach (bool applications in new[] { false, true })
			{
				List<CycleGroupClient> shown = this._clients.Values.Where(c => c.Application == applications)
					.Where(c => query.Length == 0 || c.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
					.Where(c => !hide || !members.Contains(c.Title))
					.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
				string section = applications ? CycleGroupsPage.ApplicationsRow : CycleGroupsPage.CharactersRow;
				rows.Add(("section:" + section, this.MakeSectionRow(section, shown.Count)));
				for (int i = 0; i < shown.Count; i++)
				{
					rows.Add((shown[i].Title, this.MakeSourceRow(shown[i], i, members.Contains(shown[i].Title), selected != null)));
				}
			}

			this._sourceKeys = rows.Select(r => r.Key).ToList();
			this.Quietly(() =>
			{
				// the record's scroll gutter while a group is selected and a row besides the two section headers is shown (the members excerpts 3,
				// 4 and 6); none with no group, as the shared sheet's excerpt-1 draws its rows the list's whole width, nor with no character or
				// application row (item 85, E2); a list that scrolls shows its bar either way
				this._sourcesList.DrawnGutter = selected != null && rows.Count > 2;
				foreach (ListRowElement row in this._sourcesList.Rows.ToList())
				{
					this._sourcesList.Remove(row);
				}

				foreach ((string _, TemplateRowElement row) in rows)
				{
					this._sourcesList.Add(row);
				}

				this._sourcesList.LayoutRows();
			});
		}

		/// <summary>
		/// Add to group's rows as drawn, each section header's title with the room up to its count ("EVE Characters" and "Other applications"
		/// whole at the default window, as the members record draws them at 216 px). The drawn title box is as wide as its words, so a row the
		/// list lays a little narrower than drawn (its rows' width) cut the longer one; the words are never shortened
		/// </summary>
		internal static RowTemplate Sections(ElementData list)
		{
			ElementData copy = ViewStates.Copy(list);
			copy.Link(null);
			foreach (ElementData header in copy.Descendants().Where(d => d.Name.StartsWith("src-div", StringComparison.Ordinal) && d.Children.Count > 1))
			{
				ElementData title = header.Children[0];
				ElementData count = header.Children[header.Children.Count - 1];
				title.BoxValues[2] = Math.Max(title.Box.Width, count.Box.X - title.Box.X);
			}

			return RowTemplate.Of(copy);
		}

		private TemplateRowElement MakeSectionRow(string section, int count)
		{
			string title = this.Row(section);
			TemplateRowElement row = new TemplateRowElement("src-box:section:" + section, title, this._sectionsTemplate, this._sectionsTemplate.VariantOf(CycleGroupsPage.SectionRow), this._texts, this.Canvas.Language);
			row.SetText("span", title);
			row.SetText("span#1", count.ToString(System.Globalization.CultureInfo.InvariantCulture));
			return row;
		}

		private TemplateRowElement MakeSourceRow(CycleGroupClient client, int place, bool member, bool groupSelected)
		{
			// with no group the row is greyed in the shared sheet's look (B58: src-row.dis-row, its + greyed); else by membership and online
			RowTemplate template = groupSelected ? this._sourcesTemplate : this._greyedSourcesTemplate;
			string drawn = groupSelected ? CycleGroupsPage.SourceRows[member ? 0 : 1, (place % 2 == 1 ? 2 : 0) + (client.Online ? 0 : 1)]
				: CycleGroupsPage.GreyedSourceRows[place % 2];
			TemplateRowElement row = new TemplateRowElement("src-box:" + client.Title, client.Name, template, template.VariantOf(drawn), this._texts, this.Canvas.Language)
			{
				Alternate = place % 2 == 1,
				// A row with a grip drags into Members (B57; a member's row has no grip: rd:788)
				Draggable = groupSelected && !member,
				Enabled = groupSelected,
			};
			row.SetText("stx", client.Name);
			if (row.Part(member ? "btn.ico-rem" : "btn.ico-add") is ButtonElement button)
			{
				// B58: with no group selected the rows are greyed and act on nothing
				button.Enabled = groupSelected;
				string title = client.Title;
				button.Clicked += (sender, e) => this.Raise(() => (member ? this.MemberRemoved : this.MemberAdded)?.Invoke(title));
				// Enter or a double click on the row acts as its button (B68: Space and Enter act)
				row.Activated += (sender, e) =>
				{
					if (button.Enabled)
					{
						this.Raise(() => (member ? this.MemberRemoved : this.MemberAdded)?.Invoke(title));
					}
				};
			}

			return row;
		}

		// A key box's line: 01's refusal line (hk-err-row) put hidden after the box's row, in this card's field column
		private void AttachKeyLine(KeyBoxElement box, string row)
		{
			ElementData donor = GeneralPage.Data.View("page-dark-930-560-px").Elements.First(e => e.Key == "hk-err-row");
			ElementData field = this.View.Elements.First(e => e.Key == row);
			ElementData value = field.Children.Last();
			ElementData line = CycleGroupsPage.LineIn(donor, field, value);
			Element attached = PageFromData.Attach(this.Canvas, this.Built, line, field.Parent.Key, row);
			attached.Visible = false;
			KeyLine keyLine = new KeyLine(box, attached);
			this._keyLines.Add(keyLine);
			box.Box.CaptureStarted += (sender, e) =>
			{
				if (keyLine.Refusal != null)
				{
					keyLine.Refusal = null;
					this.ShowLine(keyLine);
				}
			};
			box.Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(ReferenceEquals(box, this._forwardKeyKeyBox), this.Row(CycleGroupsPage.MouseRow));
		}

		/// <summary>
		/// 01's refusal line (hk-err-row and its kmsg.err text) for a row of field and value: as wide as the row, its text starting where the
		/// value does (01: 164 px in, its label column and gap; 04: the card's 58 px label and 6 px gap), its look, height and 4 px above as 01's
		/// </summary>
		internal static ElementData LineIn(ElementData donor, ElementData field, ElementData value)
		{
			ElementData line = ViewStates.Copy(donor);
			float inset = value.Box.X - field.Box.X;
			float dx = field.Box.X - line.Box.X;
			TableRows.Move(line, dx, 0f);
			line.BoxValues[2] = field.Box.Width;
			line.Pad = new[] { line.PadAt(0), line.PadAt(1), line.PadAt(2), inset };
			foreach (ElementData text in line.Children)
			{
				TableRows.Move(text, field.Box.X + inset - text.Box.X, 0f);
				text.BoxValues[2] = field.Box.Width - inset;
			}

			line.Link(null);
			return line;
		}

		// A line: its capture refusal, else its held key's reason, else hidden
		private void ShowLine(KeyLine line)
		{
			string text = line.Refusal ?? (line.Held ? this.Row(CycleGroupsPage.HeldRow, HotkeyDisplay.Format(line.Key.Hotkey)) : null);
			bool changed = text != line.Shown;
			if (text != null && changed)
			{
				this.Canvas.SetNodeText(line.Element.Children[0].Name, text);
			}

			line.Shown = text;
			line.Element.Visible = text != null;
			if (changed)
			{
				this.LinesChanged?.Invoke();
			}
		}

		// A key box and its line
		private sealed class KeyLine
		{
			internal KeyLine(KeyBoxElement key, Element element)
			{
				this.Key = key;
				this.Element = element;
			}

			internal KeyBoxElement Key { get; }

			internal Element Element { get; }

			internal bool Held { get; set; }

			internal string Refusal { get; set; }

			internal string Shown { get; set; }
		}
	}
}
