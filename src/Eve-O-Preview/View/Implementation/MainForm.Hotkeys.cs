using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        // Hotkeys tab (issue #13): live per-client hotkey rows, keyed by client title.
        private FlowLayoutPanel _hotkeyRowsPanel;
        private readonly Dictionary<string, Panel> _clientHotkeyRows = new Dictionary<string, Panel>();
        // Cycle-group master/detail controls (issue: unlimited named cycle groups).
        private ListBox _cycleGroupsList;
        private HotkeyInputControl _cycleForwardControl;
        private HotkeyInputControl _cycleBackwardControl;
        private CheckedListBox _cycleMembersList;
        private CheckBox _cycleKeepPlaceCheckBox;
        private ToolTip _cycleKeepPlaceToolTip;
        private ToolTip _hotkeysOffToolTip;
		private bool _allowCycleMemberListCheckToggle;
		private HotkeyInputControl _minimizeAllControl;
		private HotkeyInputControl _refreshAllControl;
		private HotkeyInputControl _hideAllPreviewsControl;
		private HotkeyInputControl _toggleHotkeysControl;
		private CheckBox _contextualDisableCheckBox;
		private CheckBox _caretDisableCheckBox;
		private bool _suppressCycleEvents;
        private int _hotkeyTopOffset;
        // Builds the "Hotkeys" tab in code so the large generated designer file is left untouched.
        // The tab control is located by its Name because the designer declares it as a local.
        private void InitHotkeysTab()
        {
            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            if (tabControl == null)
            {
                return;
            }

            TabPage hotkeysTab = new TabPage
            {
                Name = "HotkeysTabPage",
                Text = "Hotkeys",
                UseVisualStyleBackColor = true,
                Padding = new Padding(6)
            };

            // Per-client switch hotkeys: scrollable area that fills the space below the cycle UI.
            // Rows are appended/removed by AddThumbnails / RemoveThumbnails.
            this._hotkeyRowsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true
            };
            this._hotkeyRowsPanel.Controls.Add(this.CreateSectionLabel("PerClientHotkeysLabel", "Per-Client Switch Hotkeys"));

            Panel minimizePanel = this.BuildMinimizeAllRow();
            Panel cyclePanel = this.BuildCycleGroupsPanel();

            // Add Fill first, then the docked-Top panels (last added sits on top).
            hotkeysTab.Controls.Add(this._hotkeyRowsPanel);
            hotkeysTab.Controls.Add(minimizePanel);
            hotkeysTab.Controls.Add(cyclePanel);

            tabControl.TabPages.Add(hotkeysTab);

            this._hotkeyTopOffset = this._hotkeyRowsPanel.Top;
		}

		private const string CycleKeepPlaceToolTipText = "When this group's key is pressed while a client outside the group is in front, it goes on after the group's client that was last in front (the next one, or the one before for the back key) instead of starting again at the first one. If that client is gone, it starts at the first one";
		private const string ToggleHotkeysToolTipText = "Turns all other hotkeys off and on again (they are on at launch)";
		private const string ContextualDisableToolTipText = "In other applications the keys of EVE-O Preview's hotkeys work as normal keys";
		private const string CaretDisableToolTipText = "While a text box with a blinking cursor has the focus in another application or in these settings, its keys are typed. EVE draws its own text cursor, so EVE's chat and other in-game text boxes can't be detected";

		private Label CreateSectionLabel(string name, string text)
        {
            return new Label
            {
                Name = name,
                Text = text,
                AutoSize = false,
                Width = 360,
                Height = 22,
                Padding = new Padding(3, 4, 3, 0),
                Font = new Font(this.Font, FontStyle.Bold)
            };
        }

        // Master/detail editor for unlimited named cycle groups.
        private Panel BuildCycleGroupsPanel()
        {
            Panel panel = new Panel { Dock = DockStyle.Top, Height = 234 };

            Label header = new Label
            {
                Name = "CycleGroupsLabel",
                Text = "Cycle Groups",
                Font = new Font(this.Font, FontStyle.Bold),
                Location = new Point(3, 3),
                AutoSize = true
            };

            this._cycleGroupsList = new ListBox
            {
                Location = new Point(6, 26),
                Size = new Size(150, 118),
                IntegralHeight = false
            };
            this._cycleGroupsList.SelectedIndexChanged += (sender, e) =>
            {
                if (!this._suppressCycleEvents)
                {
                    this.CycleGroupSelected?.Invoke(this._cycleGroupsList.SelectedIndex);
                }
            };

            Button addButton = new Button { Name = "CycleGroupAddButton", Text = "Add", Location = new Point(6, 148), Size = new Size(55, 32) };
            addButton.Click += (sender, e) =>
            {
                string name = this.ShowTextInputDialog(this.TabText("HotkeysTabPage", "AddCycleGroupPrompt", "Cycle group name:"),
                    this.TabText("HotkeysTabPage", "AddCycleGroupTitle", "Add Cycle Group"), "");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    this.CycleGroupAddRequested?.Invoke(name);
                }
            };

            Button removeButton = new Button { Name = "CycleGroupRemoveButton", Text = "Remove", Location = new Point(addButton.Right + 3, 148), Size = new Size(90, 32) };
            removeButton.Click += (sender, e) =>
            {
                if (this._cycleGroupsList.SelectedIndex >= 0)
                {
                    this.CycleGroupRemoveRequested?.Invoke(this._cycleGroupsList.SelectedIndex);
                }
            };

            Button renameButton = new Button { Name = "CycleGroupRenameButton", Text = "Rename", Location = new Point(addButton.Left, addButton.Bottom+3), Size = new Size(148, 32) };
            renameButton.Click += (sender, e) =>
            {
                if (this._cycleGroupsList.SelectedIndex >= 0)
                {
                    string name = this.ShowTextInputDialog(this.TabText("HotkeysTabPage", "RenameCycleGroupPrompt", "New name:"),
                        this.TabText("HotkeysTabPage", "RenameCycleGroupTitle", "Rename Cycle Group"), this._cycleGroupsList.Items[this._cycleGroupsList.SelectedIndex].ToString());
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        this.CycleGroupRenameRequested?.Invoke(this._cycleGroupsList.SelectedIndex, name);
                    }
                }
            };

            Label forwardLabel = new Label { Name = "CycleGroupForwardLabel", Text = "Forward:", Location = new Point(176, 28), AutoSize = true };
            this._cycleForwardControl = new HotkeyInputControl { Location = new Point(forwardLabel.Right + 3, 25), Size = new Size(200, 23) };
            this._cycleForwardControl.HotkeyChanged += (sender, e) =>
            {
                if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
                {
                    this.CycleGroupHotkeyChanged?.Invoke(this._cycleGroupsList.SelectedIndex, true, this._cycleForwardControl.Hotkey);
                }
            };

            Label backLabel = new Label { Name = "CycleGroupBackLabel", Text = "Back:", Location = new Point(176, 56), AutoSize = true };
            this._cycleBackwardControl = new HotkeyInputControl { Location = new Point(forwardLabel.Right+3, 53), Size = new Size(200, 23) };
            this._cycleBackwardControl.HotkeyChanged += (sender, e) =>
            {
                if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
                {
                    this.CycleGroupHotkeyChanged?.Invoke(this._cycleGroupsList.SelectedIndex, false, this._cycleBackwardControl.Hotkey);
                }
            };

            Label membersLabel = new Label { Name = "CycleGroupMembersLabel", Text = "Members:", Location = new Point(176, 84), AutoSize = true };
            this._cycleMembersList = new CheckedListBox
            {
                Location = new Point(176, 102),
                Size = new Size(262, 100),
                CheckOnClick = true,
                IntegralHeight = false
            };
			this._cycleMembersList.ItemCheck += (sender, e) =>
			{
				if (!this._allowCycleMemberListCheckToggle)
				{
					e.NewValue = e.CurrentValue; // cancel the click-driven toggle
					return;
				}

				if (this._suppressCycleEvents || (this._cycleGroupsList.SelectedIndex < 0))
				{
					return;
				}
				string title = MainForm.ClientKeyOf(this._cycleMembersList.Items[e.Index]);
				this.CycleGroupMembershipChanged?.Invoke(this._cycleGroupsList.SelectedIndex, title, e.NewValue == CheckState.Checked);
			};

			this._cycleMembersList.MouseDoubleClick += (sender, e) =>
			{
				int index = this._cycleMembersList.IndexFromPoint(e.Location);
				if (index < 0 || index >= this._cycleMembersList.Items.Count)
				{
					return;
				}

				this._allowCycleMemberListCheckToggle = true;
				try
				{
					CheckState current = this._cycleMembersList.GetItemCheckState(index);
					this._cycleMembersList.SetItemCheckState(
						index,
						current == CheckState.Checked ? CheckState.Unchecked : CheckState.Checked);
				}
				finally
				{
					this._allowCycleMemberListCheckToggle = false;
				}
			};


			Button upButton = new Button { Text = "↑", Location = new Point(this._cycleMembersList.Right + 6, this._cycleMembersList.Top), Size = new Size(32, 32) };
			upButton.Click += (sender, e) =>
			{
				int index = this._cycleMembersList.SelectedIndex;

				if (index > 0)
				{
					object item = this._cycleMembersList.Items[index];
					var itemChecked = this._cycleMembersList.GetItemChecked(index);
					this._cycleMembersList.Items.RemoveAt(index);
					this._cycleMembersList.Items.Insert(index - 1, item);
					this._cycleMembersList.SelectedIndex = index - 1;
					_allowCycleMemberListCheckToggle = true;
					this._cycleMembersList.SetItemChecked(index - 1, itemChecked);
					_allowCycleMemberListCheckToggle = false;
					List<string> _clientMembers = Enumerable.Range(0, this._cycleMembersList.Items.Count)
						.Where(i => this._cycleMembersList.GetItemChecked(i))
						.Select(i => MainForm.ClientKeyOf(this._cycleMembersList.Items[i]))
						.ToList(); 
                    this.CycleGroupMembershipRenumberRequested?.Invoke(this._cycleGroupsList.SelectedIndex, _clientMembers);
				}
			};

			Button downButton = new Button { Text = "↓", Location = new Point(this._cycleMembersList.Right + 6, this._cycleMembersList.Bottom - 32), Size = new Size(32, 32) };
			downButton.Click += (sender, e) =>
			{
				int index = this._cycleMembersList.SelectedIndex;

				if ((index >= 0) &&
					(index < (this._cycleMembersList.Items.Count - 1)))
				{
					object item = this._cycleMembersList.Items[index];
					var itemChecked = this._cycleMembersList.GetItemChecked(index);
					this._cycleMembersList.Items.RemoveAt(index);
					this._cycleMembersList.Items.Insert(index + 1, item);
					this._cycleMembersList.SelectedIndex = index + 1;
					_allowCycleMemberListCheckToggle = true;
					this._cycleMembersList.SetItemChecked(index + 1, itemChecked);
					_allowCycleMemberListCheckToggle = false;

					List<string> _clientMembers = Enumerable.Range(0, this._cycleMembersList.Items.Count)
						.Where(i => this._cycleMembersList.GetItemChecked(i))
						.Select(i => MainForm.ClientKeyOf(this._cycleMembersList.Items[i]))
						.ToList();
					this.CycleGroupMembershipRenumberRequested?.Invoke(this._cycleGroupsList.SelectedIndex, _clientMembers);
				}
			};

			// KeepPlace: from another group, the group's key continues after its member last in front (see CycleGroupResume)
			this._cycleKeepPlaceCheckBox = new CheckBox
			{
				Name = "CycleGroupKeepPlaceCheckBox",
				Text = "Keep place: resume after this group's last client",
				Location = new Point(176, this._cycleMembersList.Bottom + 6),
				AutoSize = true
			};
			this._cycleKeepPlaceCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
				{
					this.CycleGroupKeepPlaceChanged?.Invoke(this._cycleGroupsList.SelectedIndex, this._cycleKeepPlaceCheckBox.Checked);
				}
			};
			this._cycleKeepPlaceToolTip = new ToolTip();
			this._cycleKeepPlaceToolTip.SetToolTip(this._cycleKeepPlaceCheckBox, MainForm.CycleKeepPlaceToolTipText);

			panel.Controls.Add(header);
            panel.Controls.Add(this._cycleGroupsList);
            panel.Controls.Add(addButton);
            panel.Controls.Add(removeButton);
            panel.Controls.Add(renameButton);
            panel.Controls.Add(forwardLabel);
            panel.Controls.Add(this._cycleForwardControl);
            panel.Controls.Add(backLabel);
            panel.Controls.Add(this._cycleBackwardControl);
            panel.Controls.Add(membersLabel);
            panel.Controls.Add(this._cycleMembersList);
			panel.Controls.Add(upButton);
			panel.Controls.Add(downButton);
			panel.Controls.Add(this._cycleKeepPlaceCheckBox);
			return panel;
        }

        private Panel BuildMinimizeAllRow()
        {
            Panel panel = new Panel { Dock = DockStyle.Top, Height = 172 };

            Label minimizeAllLabel = new Label { Name = "MinimizeAllLabel", Text = "Minimize all clients:", Location = new Point(6, 9), AutoSize = true };
            this._minimizeAllControl = new HotkeyInputControl { Location = new Point(176, 6), Size = new Size(262, 23) };
            this._minimizeAllControl.HotkeyChanged += (sender, e) =>
            {
                if (!this._suppressCycleEvents)
                {
                    this.MinimizeAllHotkeyChanged?.Invoke(this._minimizeAllControl.Hotkey);
                }
            };

			Label refreshAllLabel = new Label { Name = "RefreshAllLabel", Text = "Refresh all clients:", Location = new Point(6, minimizeAllLabel.Bottom+3), AutoSize = true };
			this._refreshAllControl = new HotkeyInputControl { Location = new Point(176, minimizeAllLabel.Bottom+6), Size = new Size(262, 23) };
			this._refreshAllControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.RefreshAllHotkeyChanged?.Invoke(this._refreshAllControl.Hotkey);
				}
			};

			Label hideAllPreviewsLabel = new Label { Name = "HideAllPreviewsLabel", Text = "Hide all clients toggle :", Location = new Point(6, refreshAllLabel.Bottom + 3), AutoSize = true };
			this._hideAllPreviewsControl = new HotkeyInputControl { Location = new Point(176, refreshAllLabel.Bottom + 6), Size = new Size(262, 23) };
			this._hideAllPreviewsControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.HideAllPreviewsHotkeyChanged?.Invoke(this._hideAllPreviewsControl.Hotkey);
				}
			};

			Label toggleHotkeysLabel = new Label { Name = "ToggleHotkeysLabel", Text = "toggle hotkeys:", Location = new Point(6, hideAllPreviewsLabel.Bottom + 3), AutoSize = true };
			this._toggleHotkeysControl = new HotkeyInputControl { Location = new Point(176, hideAllPreviewsLabel.Bottom + 6), Size = new Size(262, 23) };
			this._toggleHotkeysControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.ToggleHotkeysHotkeyChanged?.Invoke(this._toggleHotkeysControl.Hotkey);
				}
			};

			// Hotkeys off outside EVE (ContextualDisable) and while typing in a text box outside EVE (CaretDisable)
			this._contextualDisableCheckBox = new CheckBox { Name = "ContextualDisableCheckBox", Text = "Hotkeys off unless an EVE client or EVE-O Preview is in front", Location = new Point(6, toggleHotkeysLabel.Bottom + 6), AutoSize = true };
			this._caretDisableCheckBox = new CheckBox { Name = "CaretDisableCheckBox", Text = "Hotkeys off while typing in a text box outside EVE (EVE's own chat isn't detected)", Location = new Point(6, toggleHotkeysLabel.Bottom + 32), AutoSize = true };

			EventHandler hotkeysOffChanged = (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisableCheckBox.Checked, this._contextualDisableCheckBox.Checked);
				}
			};
			this._contextualDisableCheckBox.CheckedChanged += hotkeysOffChanged;
			this._caretDisableCheckBox.CheckedChanged += hotkeysOffChanged;

			// English until InitializeLanguageControls puts them in the window's language
			this._hotkeysOffToolTip = new ToolTip();
			this._hotkeysOffToolTip.SetToolTip(this._toggleHotkeysControl, MainForm.ToggleHotkeysToolTipText);
			this._hotkeysOffToolTip.SetToolTip(this._contextualDisableCheckBox, MainForm.ContextualDisableToolTipText);
			this._hotkeysOffToolTip.SetToolTip(this._caretDisableCheckBox, MainForm.CaretDisableToolTipText);

			panel.Controls.Add(minimizeAllLabel);
			panel.Controls.Add(this._minimizeAllControl);

			panel.Controls.Add(refreshAllLabel);
			panel.Controls.Add(this._refreshAllControl);

			panel.Controls.Add(hideAllPreviewsLabel);
			panel.Controls.Add(this._hideAllPreviewsControl);

			panel.Controls.Add(toggleHotkeysLabel);
			panel.Controls.Add(this._toggleHotkeysControl);

			panel.Controls.Add(this._contextualDisableCheckBox);
			panel.Controls.Add(this._caretDisableCheckBox);
			return panel;
        }

        public void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex)
        {
            if (this._cycleGroupsList == null)
            {
                return;
            }

            this._suppressCycleEvents = true;
            this._cycleGroupsList.BeginUpdate();
            this._cycleGroupsList.Items.Clear();
            foreach (string name in groupNames)
            {
                this._cycleGroupsList.Items.Add(name);
            }
            if ((selectedIndex >= 0) && (selectedIndex < this._cycleGroupsList.Items.Count))
            {
                this._cycleGroupsList.SelectedIndex = selectedIndex;
            }
            this._cycleGroupsList.EndUpdate();
            this._suppressCycleEvents = false;
        }

        public void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace)
        {
            if (this._cycleForwardControl == null)
            {
                return;
            }

            this._suppressCycleEvents = true;

            this._cycleForwardControl.SetHotkeySilently(forward);
            this._cycleBackwardControl.SetHotkeySilently(backward);
            this._cycleKeepPlaceCheckBox.Checked = keepPlace;
            this._cycleKeepPlaceCheckBox.Enabled = this._cycleGroupsList.SelectedIndex >= 0;

            // Show every known client title (live rows + any members not currently running) and
            // tick the ones that belong to the selected group.
            HashSet<string> members = new HashSet<string>(memberClients ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            List<string> titles = new List<string>();
            titles.AddRange(memberClients);
			HashSet<string> existingTitles = new HashSet<string>(titles,StringComparer.OrdinalIgnoreCase);
            foreach (string member in this._clientHotkeyRows.Keys)
            {
                if (existingTitles.Add(member))
                {
                    titles.Add(member);
                }
            }
            this._cycleMembersList.BeginUpdate();
            this._cycleMembersList.Items.Clear();
            _allowCycleMemberListCheckToggle = true;
            foreach (string title in titles)
            {
                this._cycleMembersList.Items.Add(new ClientListItem(title, this.LabelOf(title)), members.Contains(title));
            }
			_allowCycleMemberListCheckToggle = false;
			this._cycleMembersList.EndUpdate();

            this._suppressCycleEvents = false;
        }

		public void SetMinimizeAllHotkey(Keys hotkey)
		{
			this._minimizeAllControl?.SetHotkeySilently(hotkey);
		}
		public void SetRefreshAllHotkey(Keys hotkey)
		{
			this._refreshAllControl?.SetHotkeySilently(hotkey);
		}
		public void SetToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			this._hideAllPreviewsControl?.SetHotkeySilently(hotkey);
		}
		public void SetToggleHotkeysHotkey(Keys hotkey)
		{
			this._toggleHotkeysControl?.SetHotkeySilently(hotkey);
		}
		public void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			if (this._caretDisableCheckBox == null)
			{
				return;
			}

			this._suppressCycleEvents = true;
			this._caretDisableCheckBox.Checked = caretDisable;
			this._contextualDisableCheckBox.Checked = contextualDisable;
			this._suppressCycleEvents = false;
		}

        // Shows a client's hotkey in its row without reporting it back (a key the presenter refused)
        public void SetClientHotkey(string title, Keys hotkey)
        {
            if (this._clientHotkeyRows.TryGetValue(title, out Panel row))
            {
                row.Controls.OfType<HotkeyInputControl>().FirstOrDefault()?.SetHotkeySilently(hotkey);
            }
        }

        // One row = client title (its label: another program's entry with the program in brackets) + a HotkeyInputControl
        // that reports changes back to the presenter.
        private Panel CreateHotkeyRow(string title, Keys hotkey, string label = null)
        {
            Panel row = new Panel
            {
                Width = 360,
                Height = 28,
                Margin = new Padding(2)
            };

            Label titleLabel = new Label
            {
                Text = label ?? this.LabelOf(title),
                AutoEllipsis = true,
                UseMnemonic = false,
                Location = new Point(3, 6),
                Size = new Size(170, 20)
            };

            HotkeyInputControl hotkeyControl = new HotkeyInputControl
            {
                Location = new Point(178, 3),
                Size = new Size(178, 23)
            };
            hotkeyControl.SetHotkeySilently(hotkey);
            hotkeyControl.HotkeyChanged += (sender, e) =>
                this.ClientHotkeyChanged?.Invoke(title, hotkeyControl.Hotkey);

            row.Controls.Add(titleLabel);
            row.Controls.Add(hotkeyControl);

            return row;
        }

        public Action<string, Keys> ClientHotkeyChanged { get; set; }

        public Action<int> CycleGroupSelected { get; set; }
        public Action<string> CycleGroupAddRequested { get; set; }
        public Action<int> CycleGroupRemoveRequested { get; set; }
        public Action<int, string> CycleGroupRenameRequested { get; set; }
        public Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }
        public Action<int, string, bool> CycleGroupMembershipChanged { get; set; }
		public Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; } 
		public Action<int, bool> CycleGroupKeepPlaceChanged { get; set; }
		public Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		public Action<Keys> RefreshAllHotkeyChanged { get; set; }
		public Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		public Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		public Action<bool, bool> HotkeysOffSettingsChanged { get; set; }
		public Action PushSelectedCycleGroupDetailRequested { get; set; }

	}
}
