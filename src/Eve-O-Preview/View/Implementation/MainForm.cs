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
        private bool _suppressEvents;
        private Size _minimumSize;
        private Size _maximumSize;
        // Base (smallest) client size that fits the standard tabs; the window auto-grows from here.
        private Size _baseClientSize;
        // Upper bound on auto-grow so a large client list can't push the window off-screen.
        private const int MAX_AUTO_GROW_WIDTH = 700;
        private const int MAX_AUTO_GROW_HEIGHT = 750;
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

		public string Language
		{
			get => this.LanguageCombo.Text;
			set
			{
				this.LanguageCombo.Text = value;
			}
		}

        public new void Show()
        {
            // Registers the current instance as the application's Main Form
            this._context.MainForm = this;

            this._suppressEvents = true;
            this.FormActivated?.Invoke();
            this._suppressEvents = false;

            Application.Run(this._context);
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

		// A text of the tabs built in code, in the window's language. The key is the one ApplyLocalization looks up for a
		// control of that name on that tab page (<form>.ContentTabControl.<tab page>.<name>), so a text with no control of
		// its own (a tooltip, a dialog) gets a name of its own. english is what shows when EVE-O-Preview.locale has no text
		private string TabText(string tabPageName, string name, string english)
		{
			return LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.{tabPageName}.{name}", english);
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

        public void ShowMessage(string message)
        {
            MessageBox.Show(this, message, "EVE-O Preview", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

        public Action ApplicationExitRequested { get; set; }

        public Action FormActivated { get; set; }

        public Action FormMinimized { get; set; }

        public Action<ViewCloseRequest> FormCloseRequested { get; set; }

        public Action ApplicationSettingsChanged { get; set; }

        public Action DocumentationLinkActivated { get; set; }

        #region UI events

		private void OptionChanged_Handler(object sender, EventArgs e)
        {
            if (this._suppressEvents)
            {
                return;
            }

            this.ApplicationSettingsChanged?.Invoke();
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
	}
}
