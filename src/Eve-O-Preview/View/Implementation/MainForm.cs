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
    public partial class MainForm : Form, IMainFormView
    {
        #region Private fields
        private readonly ApplicationContext _context;
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _zoomAnchorMap;
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _overlayLabelMap;
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _cycleGroupIndicatorMap;
        private ViewZoomAnchor _cachedThumbnailZoomAnchor;
        private ViewZoomAnchor _cachedOverlayLabelAnchor;
        private ViewZoomAnchor _cachedCycleGroupIndicatorAnchor;
        private bool _suppressEvents;
        private Size _minimumSize;
        private Size _maximumSize;
        // EVE-O's own icon: applied only when it changes (see AppIcon.Set)
        private readonly AppIcon _appIcon = new AppIcon(name => Properties.Resources.ResourceManager.GetObject(name) != null);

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
        private string _activeProfileName;
		private bool _allowCycleMemberListCheckToggle;
		private HotkeyInputControl _minimizeAllControl;
		private HotkeyInputControl _refreshAllControl;
		private HotkeyInputControl _hideAllPreviewsControl;
		private HotkeyInputControl _toggleHotkeysControl;
		private CheckBox _contextualDisableCheckBox;
		private CheckBox _caretDisableCheckBox;
		private ToolTip _unminimizeNextInCycleToolTip;
		private ToolTip _keepCharacterToolTip;
		private bool _suppressCycleEvents;
        private int _hotkeyTopOffset;
        // Profiles tab + tray submenu.
        private ListBox _profilesList;
        private Label _activeProfileLabel;
        private ToolStripMenuItem _profilesTrayMenuItem;
        private HotkeyInputControl _profileHotkeyControl;
        // Base (smallest) client size that fits the standard tabs; the window auto-grows from here.
        private Size _baseClientSize;
        // Upper bound on auto-grow so a large client list can't push the window off-screen.
        private const int MAX_AUTO_GROW_WIDTH = 700;
        private const int MAX_AUTO_GROW_HEIGHT = 750;
        // Theme (light/dark) controls and owner-drawn tab colors.
        private CheckBox _darkModeCheckBox;
        private ToolStripMenuItem _darkModeTrayItem;
        private bool _suppressThemeEvents;
        private Color _tabSelectedBack = SystemColors.Control;
        private Color _tabUnselectedBack = SystemColors.ControlDark;
        private Color _tabTextColor = SystemColors.ActiveCaptionText;
        #endregion

        public MainForm(ApplicationContext context)
        {
            this._context = context;
            this._zoomAnchorMap = new Dictionary<ViewZoomAnchor, RadioButton>();
            this._overlayLabelMap = new Dictionary<ViewZoomAnchor, RadioButton>();
            this._cycleGroupIndicatorMap = new Dictionary<ViewZoomAnchor, RadioButton>();
            this._cachedThumbnailZoomAnchor = ViewZoomAnchor.NW;
            this._suppressEvents = false;
            this._minimumSize = new Size(20, 20);
            this._maximumSize = new Size(20, 20);

            InitializeComponent();

            // The row's text: the client's title, or "Wanderer (chrome)" for another program's entry
            this.ThumbnailsList.DisplayMember = "Label";

            this.InitZoomAnchorMap();
            this.InitOverlayLabelMap();
            this.InitCycleGroupIndicatorMap();
            this.InitFormSize();

			this.AnimationStyleCombo.DataSource = Enum.GetValues(typeof(AnimationStyle));
			this.CaptionOnClientsStyleCombo.DataSource = Enum.GetValues(typeof(CaptionBarStyle));
			this.ActiveClientOutlineStyleCombo.DataSource = Enum.GetValues(typeof(OutlineStyle));
			this.InitHotkeysTab();
			this.InitOtherProgramsTab();
			this.InitUnminimizeNextInCycle();
            this.InitProfilesTab();
            this.InitThemeControls();
			this.InitTabSeparator();
			this.InitTabAutoSizing();
        }

        public bool MinimizeToTray
        {
            get => this.MinimizeToTrayCheckBox.Checked;
            set => this.MinimizeToTrayCheckBox.Checked = value;
        }

        public string IconName
        {
            get => this._appIcon.Name;
            set
            {
                // The same icon as shown: nothing is loaded or applied (every profile switch sets it)
                if (!this._appIcon.Set(value))
                {
                    return;
                }

				// pull icon from resources
				try
				{
					var iconObject = Properties.Resources.ResourceManager.GetObject(this._appIcon.Name);
					if (iconObject is Icon icon)
					{
						this.Icon = icon;
						this.NotifyIcon.Icon = icon;
						this._appIcon.Applied();
					}
					else if (iconObject is byte[] iconBytes)
					{
						using var ms = new MemoryStream(iconBytes);
						this.Icon = new Icon(ms);
						this.NotifyIcon.Icon = this.Icon;
						this._appIcon.Applied();
					}
				}
				catch (Exception)
                {
                    // Log ?
                }
            }
        }

		public string Language
		{
			get => this.LanguageCombo.Text;
			set
			{
				this.LanguageCombo.Text = value;
			}
		}

		public double ThumbnailOpacity
		{
			get => Math.Min(this.ThumbnailOpacityTrackBar.Value / 100.00, 1.00);
			set
			{
				int barValue = (int)(100.0 * value);
				if (barValue > 100)
				{
					barValue = 100;
				}
				else if (barValue < 10)
				{
					barValue = 10;
				}

                this.ThumbnailOpacityTrackBar.Value = barValue;
            }
        }

        public bool EnableClientLayoutTracking
        {
            get => this.EnableClientLayoutTrackingCheckBox.Checked;
            set => this.EnableClientLayoutTrackingCheckBox.Checked = value;
        }

        public bool HideActiveClientThumbnail
        {
            get => this.HideActiveClientThumbnailCheckBox.Checked;
            set => this.HideActiveClientThumbnailCheckBox.Checked = value;
        }

		public bool MinimizeInactiveClients
		{
			get => this.MinimizeInactiveClientsCheckBox.Checked;
			set => this.MinimizeInactiveClientsCheckBox.Checked = value;
		}
		public bool UnminimizeNextInCycle
		{
			get => this.UnminimizeNextInCycleCheckBox.Checked;
			set => this.UnminimizeNextInCycleCheckBox.Checked = value;
		}
		public int UnminimizeNextInCycleDepth
		{
			get => (int)this.UnminimizeNextInCycleDepthNumericEdit.Value;
			set => this.UnminimizeNextInCycleDepthNumericEdit.Value = Math.Max(this.UnminimizeNextInCycleDepthNumericEdit.Minimum,
				Math.Min(this.UnminimizeNextInCycleDepthNumericEdit.Maximum, value));
		}
		public bool PriorityBoostFrontGpu
		{
			get => this.PriorityBoostFrontGpuCheckBox.Checked;
			set => this.PriorityBoostFrontGpuCheckBox.Checked = value;
		}

		// Unminimize next in cycle is part of minimize inactive clients: it can only be changed while that is on. The clients
		// to prepare ahead are part of it in turn: only while it is on (and can be changed)
		private void InitUnminimizeNextInCycle()
		{
			this._unminimizeNextInCycleToolTip = new ToolTip();
			this.MinimizeInactiveClientsCheckBox.CheckedChanged += (sender, e) => this.UpdateUnminimizeNextInCycleEnabled();
			this.UnminimizeNextInCycleCheckBox.CheckedChanged += (sender, e) => this.UpdateUnminimizeNextInCycleEnabled();
			this.UpdateUnminimizeNextInCycleEnabled();
		}

		private void UpdateUnminimizeNextInCycleEnabled()
		{
			this.UnminimizeNextInCycleCheckBox.Enabled = this.MinimizeInactiveClientsCheckBox.Checked;
			bool depthEnabled = this.UnminimizeNextInCycleCheckBox.Enabled && this.UnminimizeNextInCycleCheckBox.Checked;
			this.UnminimizeNextInCycleDepthNumericEdit.Enabled = depthEnabled;
			this.UnminimizeNextInCycleDepthLabel.Enabled = depthEnabled;
		}
		public ViewCaptionBarStyle CaptionOnClientsStyle
		{
			get => (ViewCaptionBarStyle)this.CaptionOnClientsStyleCombo.SelectedItem;
			set => this.CaptionOnClientsStyleCombo.SelectedIndex = (int)value;
		}
		public ViewAnimationStyle WindowsAnimationStyle
		{
			get => (ViewAnimationStyle)this.AnimationStyleCombo.SelectedItem;
			set
			{
				// Also set by the presenter while saving (the default style can switch itself), so no change event
				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				this.AnimationStyleCombo.SelectedIndex = (int)value;
				this._suppressEvents = suppress;
			}
		}
		public ViewOutlineStyle ActiveClientOutlineStyle
		{
			get => (ViewOutlineStyle)this.ActiveClientOutlineStyleCombo.SelectedItem;
			set => this.ActiveClientOutlineStyleCombo.SelectedIndex = (int)value;
		}

		public bool ShowThumbnailsAlwaysOnTop
		{
			get => this.ShowThumbnailsAlwaysOnTopCheckBox.Checked;
			set => this.ShowThumbnailsAlwaysOnTopCheckBox.Checked = value;
		}
		public bool UseLazyMinimize
		{
			get => this.UseLazyMinimizeCheckBox.Checked;
			set => this.UseLazyMinimizeCheckBox.Checked = value;
		}
		public bool PreventPreviews
        {
            get => this.PreventPreviewsCheckBox.Checked;
            set => this.PreventPreviewsCheckBox.Checked = value;
        }

        public bool HideThumbnailsOnLostFocus
        {
            get => this.HideThumbnailsOnLostFocusCheckBox.Checked;
            set => this.HideThumbnailsOnLostFocusCheckBox.Checked = value;
        }

        public bool EnablePerClientThumbnailLayouts
        {
            get => this.EnablePerClientThumbnailsLayoutsCheckBox.Checked;
            set => this.EnablePerClientThumbnailsLayoutsCheckBox.Checked = value;
        }

        public Size ThumbnailSize
        {
            get => new Size((int)this.ThumbnailsWidthNumericEdit.Value, (int)this.ThumbnailsHeightNumericEdit.Value);
            set
            {
                this.ThumbnailsWidthNumericEdit.Value = value.Width;
                this.ThumbnailsHeightNumericEdit.Value = value.Height;
            }
        }

        public bool EnableThumbnailZoom
        {
            get => this.EnableThumbnailZoomCheckBox.Checked;
            set
            {
                this.EnableThumbnailZoomCheckBox.Checked = value;
                this.RefreshZoomSettings();
            }
        }

        public int ThumbnailZoomFactor
        {
            get => (int)this.ThumbnailZoomFactorNumericEdit.Value;
            set => this.ThumbnailZoomFactorNumericEdit.Value = value;
        }

        public ViewZoomAnchor ThumbnailZoomAnchor
        {
            get
            {
                if (this._zoomAnchorMap[this._cachedThumbnailZoomAnchor].Checked)
                {
                    return this._cachedThumbnailZoomAnchor;
                }

                foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in this._zoomAnchorMap)
                {
                    if (!valuePair.Value.Checked)
                    {
                        continue;
                    }

                    this._cachedThumbnailZoomAnchor = valuePair.Key;
                    return this._cachedThumbnailZoomAnchor;
                }

                // Default value
                return ViewZoomAnchor.NW;
            }
            set
            {
                this._cachedThumbnailZoomAnchor = value;
                this._zoomAnchorMap[this._cachedThumbnailZoomAnchor].Checked = true;
            }
        }

        public ViewZoomAnchor OverlayLabelAnchor
        {
            get
            {
                if (this._overlayLabelMap[this._cachedOverlayLabelAnchor].Checked)
                {
                    return this._cachedOverlayLabelAnchor;
                }

                foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in this._overlayLabelMap)
                {
                    if (!valuePair.Value.Checked)
                    {
                        continue;
                    }

                    this._cachedOverlayLabelAnchor = valuePair.Key;
                    return this._cachedOverlayLabelAnchor;
                }

                // Default Value
                return ViewZoomAnchor.NW;
            }
            set
            {
                this._cachedOverlayLabelAnchor = value;
                this._overlayLabelMap[this._cachedOverlayLabelAnchor].Checked = true;
            }
        }

        public ViewZoomAnchor CycleGroupIndicatorAnchor
        {
            get
            {
                if (this._cycleGroupIndicatorMap[this._cachedCycleGroupIndicatorAnchor].Checked)
                {
                    return this._cachedCycleGroupIndicatorAnchor;
                }

                foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in this._cycleGroupIndicatorMap)
                {
                    if (!valuePair.Value.Checked)
                    {
                        continue;
                    }

                    this._cachedCycleGroupIndicatorAnchor = valuePair.Key;
                    return this._cachedCycleGroupIndicatorAnchor;
                }

                // Default Value
                return ViewZoomAnchor.NW;
            }
            set
            {
                this._cachedCycleGroupIndicatorAnchor = value;
                this._cycleGroupIndicatorMap[this._cachedCycleGroupIndicatorAnchor].Checked = true;
            }
        }

        public bool ExcludeLoginScreensTogether
        {
            get => this.ExcludeLoginScreensTogetherCheckBox.Checked;
            set => this.ExcludeLoginScreensTogetherCheckBox.Checked = value;
        }

        public bool KeepCharacterAfterLogOff
        {
            get => this.KeepCharacterAfterLogOffCheckBox.Checked;
            set => this.KeepCharacterAfterLogOffCheckBox.Checked = value;
        }

        public bool TellLoginScreensApart
        {
            get => this.TellLoginScreensApartCheckBox.Checked;
            set => this.TellLoginScreensApartCheckBox.Checked = value;
        }

        public Action LoginScreensRequested { get; set; }

        public bool LookUpCharacterNames
        {
            get => this.LookUpCharacterNamesCheckBox.Checked;
            set => this.LookUpCharacterNamesCheckBox.Checked = value;
        }

        // The launcher-log setting needs the keep-character one: it is greyed out (and keeps its value) while that is off, and a
        // small hint says why (a disabled control shows no tooltip)
        private void KeepCharacterAfterLogOffCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            this.TellLoginScreensApartCheckBox.Enabled = this.KeepCharacterAfterLogOffCheckBox.Checked;
            this.TellLoginScreensApartHintLabel.Visible = !this.KeepCharacterAfterLogOffCheckBox.Checked;
            this.UpdateLoginScreensButton();
        }

        private void TellLoginScreensApartCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            this.UpdateLoginScreensButton();
        }

        // The Login screens button works while the launcher-log setting is on (and so usable)
        private void UpdateLoginScreensButton()
        {
            this.LoginScreensButton.Enabled = this.TellLoginScreensApartCheckBox.Enabled && this.TellLoginScreensApartCheckBox.Checked;
            // The name lookup works on what the launcher-log setting learns: greyed out (and keeps its value) while that is off
            this.LookUpCharacterNamesCheckBox.Enabled = this.LoginScreensButton.Enabled;
        }

        private void LoginScreensButton_Click(object sender, EventArgs e)
        {
            this.LoginScreensRequested?.Invoke();
        }

        public bool ShowThumbnailOverlays
        {
            get => this.ShowThumbnailOverlaysCheckBox.Checked;
            set => this.ShowThumbnailOverlaysCheckBox.Checked = value;
        }

		public bool ShowThumbnailFrames
		{
			get => this.ShowThumbnailFramesCheckBox.Checked;
			set => this.ShowThumbnailFramesCheckBox.Checked = value;
		}
		public bool LockThumbnailLocation
		{
			get => this.LockThumbnailLocationCheckbox.Checked;
			set => this.LockThumbnailLocationCheckbox.Checked = value;
		}
		public bool ThumbnailSnapToGrid
		{
			get => this.ThumbnailSnapToGridCheckBox.Checked;
			set => this.ThumbnailSnapToGridCheckBox.Checked = value;
		}
		public bool CoreAffinity
		{
			get => this.CoreAffinityCheckBox.Checked;
			set => this.CoreAffinityCheckBox.Checked = value;
		}
		public int ThumbnailSnapToGridSizeX
		{
			get => (int)ThumbnailSnapToGridSizeXNumericEdit.Value;
			set => ThumbnailSnapToGridSizeXNumericEdit.Value = value;
		}
		public int ThumbnailSnapToGridSizeY
		{
			get => (int)ThumbnailSnapToGridSizeYNumericEdit.Value;
			set => ThumbnailSnapToGridSizeYNumericEdit.Value = value;
		}

        public bool EnableActiveClientHighlight
        {
            get => this.EnableActiveClientHighlightCheckBox.Checked;
            set => this.EnableActiveClientHighlightCheckBox.Checked = value;
        }

        public Color ActiveClientHighlightColor
        {
            get => this._activeClientHighlightColor;
            set
            {
                this._activeClientHighlightColor = value;
                this.ActiveClientHighlightColorButton.BackColor = value;
            }
        }
        private Color _activeClientHighlightColor;

        public Color PreventPreviewColor
        {
            get => this._preventPreviewColor;
            set
            {
                this._preventPreviewColor = value;
                this.PreventPreviewColorButton.BackColor = value;
            }
        }
        private Color _preventPreviewColor;

        public Color OverlayLabelColor
        {
            get => this._OverlayLabelColor;
            set
            {
                this._OverlayLabelColor = value;
                this.OverlayLabelColorButton.BackColor = value;
            }
        }
        private Color _OverlayLabelColor;

		public Color OverlayLabelOutlineColor
		{
			get => this._OverlayLabelOutlineColor;
			set
			{
				this._OverlayLabelOutlineColor = value;
				this.OverlayLabelOutlineColorButton.BackColor = value;
			}
		}
		private Color _OverlayLabelOutlineColor;
		public int OverlayLabelOutlineSize
		{
			get => (int)this.OverlayLabelOutlineSizeNumericEdit.Value;
			set => this.OverlayLabelOutlineSizeNumericEdit.Value = value;
		}

		public Font OverlayLabelFont
		{
			get => (Font)this._OverlayLabelFont;
			set
			{
				this._OverlayLabelFont = value;
				this.LabelOverlayLabelFont.Font = value;
			}
		}
		private Font _OverlayLabelFont;

        public new void Show()
        {
            // Registers the current instance as the application's Main Form
            this._context.MainForm = this;

            this._suppressEvents = true;
            this.FormActivated?.Invoke();
            this._suppressEvents = false;

            Application.Run(this._context);
        }

        public void SetThumbnailSizeLimitations(Size minimumSize, Size maximumSize)
        {
            this._minimumSize = minimumSize;
            this._maximumSize = maximumSize;
        }

        public void Minimize()
        {
            this.WindowState = FormWindowState.Minimized;
        }

        public void SetVersionInfo(string version)
        {
            this.VersionLabel.Text = version;
        }

        public void SetDocumentationUrl(string url)
        {
            this.DocumentationLink.Text = url;
        }

        public void AddThumbnails(IList<IThumbnailDescription> thumbnails)
        {
            this.ThumbnailsList.BeginUpdate();

            foreach (IThumbnailDescription view in thumbnails)
            {
                this.ThumbnailsList.SetItemChecked(this.ThumbnailsList.Items.Add(view), view.IsDisabled);
            }

            this.ThumbnailsList.EndUpdate();

            // Keep the Hotkeys tab (issue #13) in sync with the live client list.
            foreach (IThumbnailDescription view in thumbnails)
            {
                if (!this._clientHotkeyRows.ContainsKey(view.Title))
                {
                    Panel row = this.CreateHotkeyRow(view.Title, view.ClientHotkey, view.Label);
                    this._clientHotkeyRows[view.Title] = row;
                    this._hotkeyRowsPanel?.Controls.Add(row);
                }
            }
        }

        public void RemoveThumbnails(IList<IThumbnailDescription> thumbnails)
        {
            this.ThumbnailsList.BeginUpdate();

            foreach (IThumbnailDescription view in thumbnails)
            {
                this.ThumbnailsList.Items.Remove(view);
            }

            this.ThumbnailsList.EndUpdate();

            // Remove the matching Hotkeys-tab rows (issue #13).
            foreach (IThumbnailDescription view in thumbnails)
            {
                if (this._clientHotkeyRows.TryGetValue(view.Title, out Panel row))
                {
                    this._hotkeyRowsPanel?.Controls.Remove(row);
                    row.Dispose();
                    this._clientHotkeyRows.Remove(view.Title);
                }
            }
        }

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

		// A text of the tabs built in code, in the window's language. The key is the one ApplyLocalization looks up for a
		// control of that name on that tab page (<form>.ContentTabControl.<tab page>.<name>), so a text with no control of
		// its own (a tooltip, a dialog) gets a name of its own. english is what shows when EVE-O-Preview.locale has no text
		private string TabText(string tabPageName, string name, string english)
		{
			return LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.{tabPageName}.{name}", english);
		}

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

		public Action<bool> ThemeChanged { get; set; }

        // Adds the "Dark mode" checkbox to the General tab and a matching tray-menu toggle.
        private void InitThemeControls()
        {
            Panel panel = this.Controls.Find("GeneralSettingsPanel", true).FirstOrDefault() as Panel;
            if (panel != null)
            {
                int y = 8;
                foreach (Control existing in panel.Controls)
                {
                    y = Math.Max(y, existing.Bottom);
                }
                y += 10;

                this._darkModeCheckBox = new CheckBox
                {
                    Name = "DarkModeCheckBox",
                    Text = "Dark mode",
                    AutoSize = true,
                    Location = new Point(9, y)
                };
                this._darkModeCheckBox.CheckedChanged += (sender, e) =>
                {
                    if (!this._suppressThemeEvents)
                    {
                        this.ThemeChanged?.Invoke(this._darkModeCheckBox.Checked);
                    }
                };

                panel.AutoScroll = true;
                panel.Controls.Add(this._darkModeCheckBox);
            }

            if (this.NotifyIcon?.ContextMenuStrip != null)
            {
                this._darkModeTrayItem = new ToolStripMenuItem("Dark Mode") { Name = "DarkModeTrayMenuItem" };
                this._darkModeTrayItem.Click += (sender, e) =>
                {
                    if (!this._suppressThemeEvents)
                    {
                        this.ThemeChanged?.Invoke(!this._darkModeTrayItem.Checked);
                    }
                };
                this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._darkModeTrayItem);
            }
        }

        // Recolors the whole window for the chosen theme. WinForms has no built-in theming, so
        // this walks the control tree applying a light/dark palette.
        public void ApplyTheme(bool dark)
        {
            this._suppressThemeEvents = true;

            Color back = dark ? Color.FromArgb(37, 37, 38) : SystemColors.Control;
            Color fore = dark ? Color.Gainsboro : SystemColors.ControlText;
            Color inputBack = dark ? Color.FromArgb(51, 51, 55) : SystemColors.Window;
            Color inputFore = dark ? Color.Gainsboro : SystemColors.WindowText;

            this.SuspendLayout();
            this.BackColor = back;
            this.ForeColor = fore;
            foreach (Control child in this.Controls)
            {
                this.ApplyThemeToControl(child, back, fore, inputBack, inputFore, dark);
            }
            this.ResumeLayout();

            // Owner-drawn tab colors (used by ContentTabControl_DrawItem).
            this._tabSelectedBack = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Control;
            this._tabUnselectedBack = dark ? Color.FromArgb(28, 28, 30) : SystemColors.ControlDark;
            this._tabTextColor = dark ? Color.Gainsboro : SystemColors.ActiveCaptionText;
            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            tabControl?.Invalidate();

            if (this._darkModeCheckBox != null)
            {
                this._darkModeCheckBox.Checked = dark;
            }
            if (this._darkModeTrayItem != null)
            {
                this._darkModeTrayItem.Checked = dark;
            }

            this.ApplyTitleBarTheme(dark);

            this._suppressThemeEvents = false;
        }

        private void ApplyThemeToControl(Control control, Color back, Color fore, Color inputBack, Color inputFore, bool dark)
        {
            switch (control)
            {
                case TextBox _:
                case NumericUpDown _:
                case ListBox _: // also covers CheckedListBox (a ListBox subclass)
                case ComboBox _:
                    control.BackColor = inputBack;
                    control.ForeColor = inputFore;
                    break;
                case Button button:
                    button.BackColor = dark ? Color.FromArgb(62, 62, 66) : SystemColors.Control;
                    button.ForeColor = fore;
                    button.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                    break;
                case LinkLabel link:
                    link.BackColor = back;
                    link.ForeColor = fore;
                    link.LinkColor = dark ? Color.FromArgb(120, 170, 255) : Color.Blue;
                    break;
                case DataGridView grid:
                    // The Other programs tab's entries
                    grid.EnableHeadersVisualStyles = !dark;
                    grid.BackgroundColor = dark ? back : SystemColors.AppWorkspace;
                    grid.GridColor = dark ? Color.FromArgb(70, 70, 74) : SystemColors.ControlDark;
                    grid.DefaultCellStyle.BackColor = inputBack;
                    grid.DefaultCellStyle.ForeColor = inputFore;
                    grid.DefaultCellStyle.SelectionBackColor = dark ? Color.FromArgb(62, 62, 66) : SystemColors.Highlight;
                    grid.DefaultCellStyle.SelectionForeColor = dark ? Color.White : SystemColors.HighlightText;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Control;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = fore;
                    break;
                default:
                    control.BackColor = back;
                    control.ForeColor = fore;
                    break;
            }

            foreach (Control child in control.Controls)
            {
                this.ApplyThemeToControl(child, back, fore, inputBack, inputFore, dark);
            }
        }

        // Darkens/lightens the OS title bar on Windows 10+ (harmless no-op elsewhere).
        private void ApplyTitleBarTheme(bool dark)
        {
            try
            {
                int useDark = dark ? 1 : 0;
                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20 on Win10 2004+, 19 on older builds.
                if (DwmNativeMethods.DwmSetWindowAttribute(this.Handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmNativeMethods.DwmSetWindowAttribute(this.Handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
                // dwmapi is unavailable on Linux/Wine — ignore.
            }
        }

        // --- Window placement persistence ---
        // When minimized/maximized, Location is the minimized position, so use RestoreBounds.
        public Point CurrentWindowLocation =>
            (this.WindowState == FormWindowState.Normal) ? this.Location : this.RestoreBounds.Location;

        public bool IsCurrentlyMinimized => this.WindowState == FormWindowState.Minimized;

        public void RestoreWindowPlacement(Point location, bool minimized)
        {
            if (IsLocationVisible(location))
            {
                this.StartPosition = FormStartPosition.Manual;
                this.Location = location;
            }

            if (minimized)
            {
                this.WindowState = FormWindowState.Minimized;
            }
        }

        // True if a sliver of the title bar at this location lands on some monitor's work area.
        private static bool IsLocationVisible(Point location)
        {
            Rectangle titleBarSliver = new Rectangle(location, new Size(80, 30));
            foreach (Screen screen in Screen.AllScreens)
            {
                if (screen.WorkingArea.IntersectsWith(titleBarSliver))
                {
                    return true;
                }
            }
            return false;
        }

        // --- Profiles tab + tray submenu ---
        private void InitProfilesTab()
        {
            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            if (tabControl == null)
            {
                return;
            }

            this._activeProfileLabel = new Label
            {
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(3),
                Text = "Active profile:"
            };

            this._profilesList = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            this._profilesList.DoubleClick += (sender, e) => this.RaiseActivateSelected();
            this._profilesList.SelectedIndexChanged += (sender, e) =>
            {
                string selected = this._profilesList.SelectedItem?.ToString();
                if (!string.IsNullOrEmpty(selected))
                {
                    this._profileHotkeyControl.Enabled = true;
                    this.ProfileSelected?.Invoke(selected);
                }
                else
                {
                    this._profileHotkeyControl.Enabled = false;
                    this._profileHotkeyControl.SetHotkeySilently(Keys.None);
                }
            };

            Panel hotkeyPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 32,
                Padding = new Padding(3)
            };

            Label hotkeyLabel = new Label
            {
                Name = "ProfileHotkeyLabel",
                Text = "Profile hotkey:",
                Location = new Point(3, 7),
                Size = new Size(110, 20),
                TextAlign = ContentAlignment.MiddleLeft
            };

            this._profileHotkeyControl = new HotkeyInputControl
            {
                Name = "ProfileHotkeyInputControl",
                Location = new Point(116, 5),
                Size = new Size(200, 23),
                Enabled = false
            };
            this._profileHotkeyControl.HotkeyChanged += (sender, e) =>
            {
                string selected = this._profilesList.SelectedItem?.ToString();
                if (!string.IsNullOrEmpty(selected))
                {
                    this.ProfileHotkeyChanged?.Invoke(selected, this._profileHotkeyControl.Hotkey);
                }
            };

            hotkeyPanel.Controls.Add(hotkeyLabel);
            hotkeyPanel.Controls.Add(this._profileHotkeyControl);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };

            Button activateButton = new Button { Name = "ProfileActivateButton", Text = "Activate", Width = 90, Height = 32, Margin = new Padding(3) };
            activateButton.Click += (sender, e) => this.RaiseActivateSelected();

            Button newButton = new Button { Name = "ProfileNewButton", Text = "New", Width = 70, Height = 32, Margin = new Padding(3) };
            newButton.Click += (sender, e) => this.ProfileNewRequested?.Invoke();

            Button deleteButton = new Button { Name = "ProfileDeleteButton", Text = "Delete", Width = 70, Height = 32, Margin = new Padding(3) };
            deleteButton.Click += (sender, e) =>
            {
                if (this._profilesList.SelectedItem != null)
                {
                    this.ProfileDeleteRequested?.Invoke(this._profilesList.SelectedItem.ToString());
                }
            };

            Button exportButton = new Button { Name = "ProfileExportButton", Text = "Export", Width = 80, Height = 32, Margin = new Padding(3) };
            exportButton.Click += (sender, e) => this.ProfileExportRequested?.Invoke();

            Button importButton = new Button { Name = "ProfileImportButton", Text = "Import", Width = 80, Height = 32, Margin = new Padding(3) };
            importButton.Click += (sender, e) => this.ProfileImportRequested?.Invoke();

			Button resetButton = new Button { Name = "ProfileResetButton", Text = "Reset to Defaults", Width = 180, Height = 32, Margin = new Padding(3) };
			resetButton.Click += (sender, e) => this.ProfileResetRequested?.Invoke();

			buttons.Controls.Add(activateButton);
            buttons.Controls.Add(newButton);
            buttons.Controls.Add(deleteButton);
            buttons.Controls.Add(exportButton);
            buttons.Controls.Add(importButton);
			buttons.Controls.Add(resetButton);

			TabPage profilesTab = new TabPage
            {
                Name = "ProfilesTabPage",
                Text = "Profiles",
                UseVisualStyleBackColor = true,
                Padding = new Padding(6)
            };

            // Add Fill first so it claims the remaining space after the docked edges.
            profilesTab.Controls.Add(this._profilesList);
            profilesTab.Controls.Add(buttons);
            profilesTab.Controls.Add(hotkeyPanel);
            profilesTab.Controls.Add(this._activeProfileLabel);

            tabControl.TabPages.Add(profilesTab);
        }

        // Re-runs the form sizing now that the Hotkeys/Profiles tabs exist, then makes the window
        // auto-grow to fit each tab's content as the user switches tabs.
        private void InitTabAutoSizing()
        {
            // InitFormSize ran in the constructor before the extra tabs were added, so the left
            // tab strip was sized for fewer tabs. Re-run it now that all tabs are present.
            this.InitFormSize();
            this._baseClientSize = this.ClientSize;

            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            if (tabControl != null)
            {
                tabControl.SelectedIndexChanged += (sender, e) =>
                {
                    this.ResizeToActiveTab();
                    if ((tabControl.SelectedTab.Name == "HotkeysTabPage") && (this._hotkeyRowsPanel != null))
                    {
                        this.PushSelectedCycleGroupDetailRequested?.Invoke();
                    }
                };
			}

			this.ResizeToActiveTab();
        }

        // Grows the window to fit the active tab's content (the scrollable Hotkeys tab can exceed
        // the base size) and shrinks back to the base size for tabs that fit. Never smaller than
        // the base size, never larger than the screen's working area.
        private void ResizeToActiveTab()
        {
            if (this._baseClientSize.IsEmpty)
            {
                return;
            }

            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            if ((tabControl == null) || (tabControl.SelectedTab == null))
            {
                return;
            }

            Size target = this._baseClientSize;

            // The Hotkeys tab is the one whose content can grow beyond the base size.
            if ((tabControl.SelectedTab.Name == "HotkeysTabPage") && (this._hotkeyRowsPanel != null))
            {
                Size content = this._hotkeyRowsPanel.PreferredSize;
                // The per-client list scrolls below the fixed cycle-group + minimize-all panels,
                // so reserve their height and ensure the width fits the cycle detail (~366px).
                int neededWidth = Math.Max(content.Width, 460);
                int neededHeight = content.Height + this._hotkeyTopOffset;
                int extraWidth = this.ClientSize.Width - tabControl.DisplayRectangle.Width + 20;
                int extraHeight = this.ClientSize.Height - tabControl.DisplayRectangle.Height + 20;

                target = new Size(
                    Math.Max(this._baseClientSize.Width, neededWidth + extraWidth),
                    Math.Max(this._baseClientSize.Height, neededHeight + extraHeight));
			}

			// The Other programs tab's entries grid wants room for its columns and a few rows
			if (tabControl.SelectedTab.Name == MainForm.OtherProgramsTab)
			{
				int extraWidth = this.ClientSize.Width - tabControl.DisplayRectangle.Width + 20;
				int extraHeight = this.ClientSize.Height - tabControl.DisplayRectangle.Height + 20;
				target = new Size(Math.Max(target.Width, MainForm.OTHER_PROGRAMS_TAB_WIDTH + extraWidth),
					Math.Max(target.Height, MainForm.OTHER_PROGRAMS_TAB_HEIGHT + extraHeight));
			}

			// Cap growth so a large number of clients can't push the window off-screen.
			// Beyond this the Hotkeys panel scrolls (it is AutoScroll).
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int maxWidth = Math.Min(MAX_AUTO_GROW_WIDTH, workingArea.Width - 40);
            int maxHeight = Math.Min(MAX_AUTO_GROW_HEIGHT, workingArea.Height - 60);
            target.Width = Math.Min(target.Width, maxWidth);
            target.Height = Math.Min(target.Height, maxHeight);

            if (this.ClientSize != target)
            {
                this.ClientSize = target;
            }
        }

        private void RaiseActivateSelected()
        {
            if (this._profilesList?.SelectedItem != null)
            {
                this.ProfileActivateRequested?.Invoke(this._profilesList.SelectedItem.ToString());
            }
        }

        public void SetProfiles(IReadOnlyList<string> names, string activeName)
        {
            if (this._profilesList != null)
            {
                this._profilesList.BeginUpdate();
                this._profilesList.Items.Clear();
                foreach (string name in names)
                {
                    this._profilesList.Items.Add(name);
                }
                this._profilesList.SelectedItem = activeName;
                this._profilesList.EndUpdate();
            }

            this._activeProfileName = activeName;
            this.RefreshActiveProfileLabel();

            this.RebuildProfilesTrayMenu(names, activeName);
        }

        // "Active profile: <name>", in the window's language. The label has no name of its own: ApplyLocalization would
        // replace its text with the text without the profile's name
        private void RefreshActiveProfileLabel()
        {
            if (this._activeProfileLabel != null)
            {
                this._activeProfileLabel.Text = string.Format(this.TabText("ProfilesTabPage", "ActiveProfileText", "Active profile: {0}"), this._activeProfileName);
            }
        }

        private void RebuildProfilesTrayMenu(IReadOnlyList<string> names, string activeName)
        {
            if (this.NotifyIcon?.ContextMenuStrip == null)
            {
                return;
            }

            if (this._profilesTrayMenuItem == null)
            {
                this._profilesTrayMenuItem = new ToolStripMenuItem(LocalizationExtensions.GetString($"{this.Name}.ProfilesTrayMenuItem", "Profiles")) { Name = "ProfilesTrayMenuItem" };
                this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._profilesTrayMenuItem);
            }

            this._profilesTrayMenuItem.DropDownItems.Clear();
            foreach (string name in names)
            {
                string captured = name;
                ToolStripMenuItem item = new ToolStripMenuItem(name)
                {
                    Checked = string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += (sender, e) => this.ProfileActivateRequested?.Invoke(captured);
                this._profilesTrayMenuItem.DropDownItems.Add(item);
            }
        }

        public string PromptForProfileName()
        {
            return this.ShowTextInputDialog(this.TabText("ProfilesTabPage", "NewProfilePrompt", "Profile name:"),
                this.TabText("ProfilesTabPage", "NewProfileTitle", "New Profile"), "");
        }

        public void ShowMessage(string message)
        {
            MessageBox.Show(this, message, "EVE-O Preview", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void SetProfileHotkey(string profileName, Keys hotkey)
        {
            if (string.Equals(this._profilesList?.SelectedItem?.ToString(), profileName, StringComparison.OrdinalIgnoreCase))
            {
                this._profileHotkeyControl?.SetHotkeySilently(hotkey);
            }
        }

        public void ShowNotice(string message)
        {
            if (this.NotifyIcon != null && this.NotifyIcon.Visible)
            {
                this.NotifyIcon.ShowBalloonTip(4000, "EVE-O Preview", message, ToolTipIcon.Info);
            }
        }

        public bool PromptResetToDefaults()
        {
            return MessageBox.Show(this,
                this.TabText("ProfilesTabPage", "ResetPrompt", "Reset the current profile to default settings? This cannot be undone."),
                this.TabText("ProfilesTabPage", "ResetTitle", "Reset to Defaults"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        public string PromptExportPath()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = this.TabText("ProfilesTabPage", "ExportTitle", "Export Configuration");
                dialog.Filter = "EVE-O Preview config (*.json)|*.json|All files (*.*)|*.*";
                dialog.FileName = "eve-o-preview-config.json";
                return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.FileName : null;
            }
        }

        public string PromptImportPath()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = this.TabText("ProfilesTabPage", "ImportTitle", "Import Configuration");
                dialog.Filter = "EVE-O Preview config (*.json)|*.json|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                return (dialog.ShowDialog(this) == DialogResult.OK) ? dialog.FileName : null;
            }
        }

        // Minimal modal text-input dialog (WinForms has no built-in InputBox).
        private string ShowTextInputDialog(string prompt, string title, string currentValue)
        {
            using (Form dialog = new Form())
            {
                dialog.Text = title;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(320, 110);
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ShowInTaskbar = false;

                Label label = new Label { Text = prompt, AutoSize = true };
                label.SetBounds(9, 14, 300, 16);

                TextBox textBox = new TextBox();
                textBox.SetBounds(12, 34, 296, 23);
                textBox.Text = currentValue;

                Button okButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogOkButton", "OK"), DialogResult = DialogResult.OK };
                okButton.SetBounds(150, 70, 75, 26);

                Button cancelButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogCancelButton", "Cancel"), DialogResult = DialogResult.Cancel };
                cancelButton.SetBounds(233, 70, 75, 26);

                dialog.Controls.Add(label);
                dialog.Controls.Add(textBox);
                dialog.Controls.Add(okButton);
                dialog.Controls.Add(cancelButton);
                dialog.AcceptButton = okButton;
                dialog.CancelButton = cancelButton;

				// Force the dialog to the front and give it real focus once shown
				dialog.Shown += (s, e) =>
				{
					dialog.TopMost = true;
					dialog.TopMost = false;
					dialog.Activate();
					textBox.Focus();
				};

				return dialog.ShowDialog(this) == DialogResult.OK ? textBox.Text.Trim() : null;
            }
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

        public void RefreshZoomSettings()
        {
            bool enableControls = this.EnableThumbnailZoom;
            this.ThumbnailZoomFactorNumericEdit.Enabled = enableControls;
            this.ZoomAnchorPanel.Enabled = enableControls;
        }

        public Action ApplicationExitRequested { get; set; }

        public Action FormActivated { get; set; }

        public Action FormMinimized { get; set; }

        public Action<ViewCloseRequest> FormCloseRequested { get; set; }

        public Action ApplicationSettingsChanged { get; set; }

        public Action ThumbnailsSizeChanged { get; set; }

        public Action<string> ThumbnailStateChanged { get; set; }

        public Action DocumentationLinkActivated { get; set; }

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

		public Action<string> ProfileActivateRequested { get; set; }
        public Action ProfileNewRequested { get; set; }
        public Action<string> ProfileDeleteRequested { get; set; }
        public Action ProfileResetRequested { get; set; }
        public Action ProfileExportRequested { get; set; }
        public Action ProfileImportRequested { get; set; }
        public Action<string> ProfileSelected { get; set; }
        public Action<string, Keys> ProfileHotkeyChanged { get; set; }

        #region UI events

		private void ContentTabControl_DrawItem(object sender, DrawItemEventArgs e)
		{
			TabControl control = (TabControl)sender;
			TabPage page = control.TabPages[e.Index];
			Rectangle bounds = control.GetTabRect(e.Index);

			Graphics graphics = e.Graphics;
			bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

			// Flat look: unselected tabs blend with the form, the selected one
			// is highlighted with a lighter background and an accent bar
			using (
			//Brush backgroundBrush = new SolidBrush(isSelected ? SystemColors.Window : SystemColors.Control)
			Brush backgroundBrush = (e.State == DrawItemState.Selected)
										? new SolidBrush(this._tabSelectedBack)
										: new SolidBrush(this._tabUnselectedBack)
                )
			{
				graphics.FillRectangle(backgroundBrush, bounds);
			}

			if (isSelected)
			{
				using (Brush accentBrush = new SolidBrush(SystemColors.Highlight))
				{
					graphics.FillRectangle(accentBrush, new Rectangle(bounds.X, bounds.Y, this.LogicalToDeviceUnits(4), bounds.Height));
				}
			}

			using (Font font = new Font(this.Font.FontFamily, this.Font.Size * 1.5f, isSelected ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			using (
                // Brush textBrush = new SolidBrush(SystemColors.ControlText)
                Brush textBrush = new SolidBrush(this._tabTextColor)
                )
			using (StringFormat stringFormat = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
			{
				Rectangle textBounds = new Rectangle(bounds.X + this.LogicalToDeviceUnits(12), bounds.Y, bounds.Width - this.LogicalToDeviceUnits(14), bounds.Height);
				graphics.DrawString(page.Text, font, textBrush, textBounds, stringFormat);
			}
		}

		private void OptionChanged_Handler(object sender, EventArgs e)
        {
            if (this._suppressEvents)
            {
                return;
            }

            this.ApplicationSettingsChanged?.Invoke();
        }

        private void ThumbnailSizeChanged_Handler(object sender, EventArgs e)
        {
            if (this._suppressEvents)
            {
                return;
            }

            // Perform some View work that is not properly done in the Control
            this._suppressEvents = true;
            Size thumbnailSize = this.ThumbnailSize;
            thumbnailSize.Width = Math.Min(Math.Max(thumbnailSize.Width, this._minimumSize.Width), this._maximumSize.Width);
            thumbnailSize.Height = Math.Min(Math.Max(thumbnailSize.Height, this._minimumSize.Height), this._maximumSize.Height);
            this.ThumbnailSize = thumbnailSize;
            this._suppressEvents = false;

            this.ThumbnailsSizeChanged?.Invoke();
        }

        private void ActiveClientHighlightColorButton_Click(object sender, EventArgs e)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = this.ActiveClientHighlightColor;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                this.ActiveClientHighlightColor = dialog.Color;
            }

            this.OptionChanged_Handler(sender, e);
        }

        private void OverlayLabelColorButton_Click(object sender, EventArgs e)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = this.OverlayLabelColor;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                this.OverlayLabelColor = dialog.Color;
            }

            this.OptionChanged_Handler(sender, e);
        }

        private void ThumbnailsList_ItemCheck_Handler(object sender, ItemCheckEventArgs e)
        {
            if (!(this.ThumbnailsList.Items[e.Index] is IThumbnailDescription selectedItem))
            {
                return;
            }

            selectedItem.IsDisabled = (e.NewValue == CheckState.Checked);

            this.ThumbnailStateChanged?.Invoke(selectedItem.Title);
        }

        private void DocumentationLinkClicked_Handler(object sender, LinkLabelLinkClickedEventArgs e)
        {
            this.DocumentationLinkActivated?.Invoke();
        }

        private void MainFormResize_Handler(object sender, EventArgs e)
        {
            if (this.WindowState != FormWindowState.Minimized)
            {
                return;
            }

            this.FormMinimized?.Invoke();
        }

        private void MainFormClosing_Handler(object sender, FormClosingEventArgs e)
        {
            ViewCloseRequest request = new ViewCloseRequest(e.CloseReason);

            this.FormCloseRequested?.Invoke(request);

            e.Cancel = !request.Allow;
        }

        private void RestoreMainForm_Handler(object sender, EventArgs e)
        {
            // This is form's GUI lifecycle event that is invariant to the Form data
            base.Show();
            this.WindowState = FormWindowState.Normal;
            this.BringToFront();
            this.Activate();
            User32NativeMethods.SetForegroundWindow(this.Handle);
        }

		private static readonly uint RESTORE_INSTANCE_MESSAGE =
			User32NativeMethods.RegisterWindowMessage(Program.RESTORE_INSTANCE_MESSAGE_NAME);

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == RESTORE_INSTANCE_MESSAGE && RESTORE_INSTANCE_MESSAGE != 0)
			{
				this.RestoreMainForm_Handler(this, EventArgs.Empty);
			}

			base.WndProc(ref m);
		}

		private void ExitMenuItemClick_Handler(object sender, EventArgs e)
        {
            this.ApplicationExitRequested?.Invoke();
        }
        #endregion

        private void InitZoomAnchorMap()
        {
            this._zoomAnchorMap[ViewZoomAnchor.NW] = this.ZoomAanchorNWRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.N] = this.ZoomAanchorNRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.NE] = this.ZoomAanchorNERadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.W] = this.ZoomAanchorWRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.C] = this.ZoomAanchorCRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.E] = this.ZoomAanchorERadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.SW] = this.ZoomAanchorSWRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.S] = this.ZoomAanchorSRadioButton;
            this._zoomAnchorMap[ViewZoomAnchor.SE] = this.ZoomAanchorSERadioButton;
        }
        private void InitOverlayLabelMap()
        {
            this._overlayLabelMap[ViewZoomAnchor.NW] = this.OverlayLabelNWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.N] = this.OverlayLabelNRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.NE] = this.OverlayLabelNERadioButton;
            this._overlayLabelMap[ViewZoomAnchor.W] = this.OverlayLabelWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.C] = this.OverlayLabelCRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.E] = this.OverlayLabelERadioButton;
            this._overlayLabelMap[ViewZoomAnchor.SW] = this.OverlayLabelSWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.S] = this.OverlayLabelSRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.SE] = this.OverlayLabelSERadioButton;
        }
        private void InitCycleGroupIndicatorMap()
        {
            this._cycleGroupIndicatorMap[ViewZoomAnchor.NW] = this.CycleGroupIndicatorNWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.N] = this.CycleGroupIndicatorNRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.NE] = this.CycleGroupIndicatorNERadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.W] = this.CycleGroupIndicatorWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.C] = this.CycleGroupIndicatorCRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.E] = this.CycleGroupIndicatorERadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.SW] = this.CycleGroupIndicatorSWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.S] = this.CycleGroupIndicatorSRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.SE] = this.CycleGroupIndicatorSERadioButton;
        }

		// The content area has no frame of its own; a single line separates it from the tab strip
		private void InitTabSeparator()
		{
			TabControl tabControl = (TabControl)this.Controls.Find("ContentTabControl", false).First();

			foreach (TabPage page in tabControl.TabPages)
			{
				page.Paint += this.TabPage_Paint_Handler;
			}
		}

		private void TabPage_Paint_Handler(object sender, PaintEventArgs e)
		{
			TabPage page = (TabPage)sender;

			bool dark = this._darkModeCheckBox?.Checked == true;

			Color borderColor = dark
				? Color.FromArgb(70, 70, 74)
				: Color.FromArgb(220, 220, 220);

			Color background = dark
				? Color.FromArgb(45, 45, 48)
				: Color.White;

			Rectangle rect = new Rectangle(
				0,
				0,
				page.Width - 1,
				page.Height - 1);

			using (SolidBrush brush = new SolidBrush(background))
				e.Graphics.FillRectangle(brush, rect);

			using (Pen pen = new Pen(borderColor))
				e.Graphics.DrawRectangle(pen, rect);
		}

		private void InitFormSize()
        {
            const int BUFFER_PIXEL_AMOUNT = 8;
            // resize form height based on tabbed control item height
            var tabControl = (System.Windows.Forms.TabControl)this.Controls.Find("ContentTabControl", false).First();
            if (tabControl != null)
            {
                var furnitureSize = this.Height - tabControl.Height;
                var calculatedHeight = (tabControl.ItemSize.Width * tabControl.Controls.Count) + furnitureSize + BUFFER_PIXEL_AMOUNT;
                if (this.Height < calculatedHeight)
                {
                    this.Height = calculatedHeight;
                }
            }
        }

        private void btnLabelFont_Click(object sender, EventArgs e)
        {
            FontDialog fontSelector = new FontDialog();
            fontSelector.Font = OverlayLabelFont;
            fontSelector.ShowColor = false;
            fontSelector.ShowApply = false;
            fontSelector.ShowHelp = false;
            if (fontSelector.ShowDialog() != DialogResult.Cancel)
            {
                OverlayLabelFont = fontSelector.Font;
                LabelOverlayLabelFont.Font = fontSelector.Font;
                this.OptionChanged_Handler(sender, e);
            }
        }

        private void PreventPreviewColorButton_Click(object sender, EventArgs e)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = this.PreventPreviewColor;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                this.PreventPreviewColor = dialog.Color;
            }

            this.OptionChanged_Handler(sender, e);

		}

		public void InitializeLanguageControls()
		{
			if (LanguageCombo.Items.Count == 0)
			{
				foreach (var l in LocalizationExtensions.GetLanguages())
				{
					LanguageCombo.Items.Add(l);
				}
			}

			LocalizationExtensions.ApplyLocalization(this);
			this._unminimizeNextInCycleToolTip.SetToolTip(this.UnminimizeNextInCycleCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.UnminimizeNextInCycleCheckBox.Name}.ToolTip",
				"With Minimize inactive EVE clients: shortly after each switch, the client the cycle key will most likely switch to next is restored in the background, under the client in front (same screen only), so the next switch to it doesn't wait for EVE's first frame. One client at a time; it is minimized again when the prediction moves on"));
			this._unminimizeNextInCycleToolTip.SetToolTip(this.PriorityBoostFrontGpuCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.PriorityBoostFrontGpuCheckBox.Name}.ToolTip",
				"Also raises the GPU scheduling priority of the client in front to Above Normal (its CPU priority is raised either way). Only for a client on the primary monitor: on a PC with 14 clients, raising the one client on a second monitor froze that client for up to 5 seconds. Experimental and off by default: whether it helps depends on the setup"));
			string depthToolTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.UnminimizeNextInCycleDepthLabel.Name}.ToolTip",
				"How many clients along the cycle are restored ahead: 1 is the next one only; 2 and 3 also the ones after it, for fast cycling. Each step keeps one more EVE client restored and drawing behind the one in front, which uses more GPU and CPU");
			this._keepCharacterToolTip = this._keepCharacterToolTip ?? new ToolTip();
			this._keepCharacterToolTip.SetToolTip(this.KeepCharacterAfterLogOffCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.KeepCharacterAfterLogOffCheckBox.Name}.ToolTip",
				"A client that logs off to character selection keeps its character's place in cycle groups, its own hotkey, priority, thumbnail place and colours, and shows as \"EVE (Name)\", until another character logs in on it or the client closes. Login screens with no character go in the order they were opened"));
			this._keepCharacterToolTip.SetToolTip(this.TellLoginScreensApartCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.TellLoginScreensApartCheckBox.Name}.ToolTip",
				"For clients started by the EVE launcher. EVE-O reads the launcher's log (read only) and each client's start time, to see which account, and which character, a client was started for. It learns which characters belong to which account as you log in, and keeps that on this PC. Start accounts one by one, or with at least 1 second between clients in the launcher's groups: clients started within a few hundredths of a second of each other are told apart only once they log in. Needs the setting above (clients keep their character) to be on"));
			this._keepCharacterToolTip.SetToolTip(this.LoginScreensButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.LoginScreensButton.Name}.ToolTip",
				"Pick the character a login screen goes as for each account EVE-O knows, or forget an account. Without a pick, the login screen of an account with one known character goes by that character, and one with several stays plain EVE"));
			this._keepCharacterToolTip.SetToolTip(this.LookUpCharacterNamesCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.{this.LookUpCharacterNamesCheckBox.Name}.ToolTip",
				"For characters EVE-O knows only by their id (from the launcher's log), so it can show their names without waiting for them to log in. EVE-O asks CCP's public ESI (esi.evetech.net, POST /universe/names/) for the names of those ids, over the internet. Only character ids are sent: no account, no name, no token, nothing from the logs. Off by default"));
			this._unminimizeNextInCycleToolTip.SetToolTip(this.UnminimizeNextInCycleDepthLabel, depthToolTip);
			this._unminimizeNextInCycleToolTip.SetToolTip(this.UnminimizeNextInCycleDepthNumericEdit, depthToolTip);
			if (this._cycleKeepPlaceCheckBox != null)
			{
				this._cycleKeepPlaceToolTip.SetToolTip(this._cycleKeepPlaceCheckBox, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.HotkeysTabPage.{this._cycleKeepPlaceCheckBox.Name}.ToolTip", MainForm.CycleKeepPlaceToolTipText));
			}
			if (this._hotkeysOffToolTip != null)
			{
				this._hotkeysOffToolTip.SetToolTip(this._toggleHotkeysControl, this.TabText("HotkeysTabPage", "ToggleHotkeysInputControl.ToolTip", MainForm.ToggleHotkeysToolTipText));
				this._hotkeysOffToolTip.SetToolTip(this._contextualDisableCheckBox, this.TabText("HotkeysTabPage", $"{this._contextualDisableCheckBox.Name}.ToolTip", MainForm.ContextualDisableToolTipText));
				this._hotkeysOffToolTip.SetToolTip(this._caretDisableCheckBox, this.TabText("HotkeysTabPage", $"{this._caretDisableCheckBox.Name}.ToolTip", MainForm.CaretDisableToolTipText));
			}
			this.RefreshActiveProfileLabel();
			this.RefreshOtherProgramsTexts();
			foreach (HotkeyInputControl hotkeyBox in MainForm.HotkeyBoxes(this))
			{
				hotkeyBox.RefreshText();
			}
			this.NotifyIcon.Text = LocalizationExtensions.GetString($"{this.Name}.NotifyIcon", this.NotifyIcon.Text);
			foreach (var v in this.TrayMenu.Items)
			{
				try
				{
					ToolStripMenuItem f = (ToolStripMenuItem)v;
					f.Text = LocalizationExtensions.GetString($"{this.Name}.{f.Name}", f.Text);
				}
				catch
				{
				}
			}
		}

		// Every hotkey box in the window, the ones of the client rows too
		private static IEnumerable<HotkeyInputControl> HotkeyBoxes(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				if (child is HotkeyInputControl hotkeyBox)
				{
					yield return hotkeyBox;
				}

				foreach (HotkeyInputControl inner in MainForm.HotkeyBoxes(child))
				{
					yield return inner;
				}
			}
		}

		private void GeneralSettingsPanel_Paint(object sender, PaintEventArgs e)
		{

		}

		private void LanguageCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}
			this.ApplicationSettingsChanged?.Invoke();
			LocalizationExtensions.SetLanguage(Language);
			InitializeLanguageControls();
		}

		private void LanguageTabPage_Click(object sender, EventArgs e)
		{

		}
		private void OverlayLabelOutlineColorButton_Click(object sender, EventArgs e)
		{
			using (ColorDialog dialog = new ColorDialog())
			{
				dialog.Color = this.OverlayLabelOutlineColor;

				if (dialog.ShowDialog() != DialogResult.OK)
				{
					return;
				}
				this.OverlayLabelOutlineColor = dialog.Color;
			}

			this.OptionChanged_Handler(sender, e);

		}
	}
}