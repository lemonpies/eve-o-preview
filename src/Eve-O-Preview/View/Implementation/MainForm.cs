using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm : Form, IMainFormView
	{
		#region Private fields
		private readonly ApplicationContext _context;
		private readonly HashSet<string> _builtPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private bool _suppressEvents;
		private Size _minimumSize;
		private Size _maximumSize;
		#endregion

		public bool IsPageBuilt(string pageName) => this._builtPages.Contains(pageName);
		public Action<string> PageShown { get; set; }

		public MainForm()
			: this(new ApplicationContext())
		{
		}

		public MainForm(ApplicationContext context)
		{
			this._context = context;
			this._suppressEvents = false;
			this._minimumSize = new Size(20, 20);
			this._maximumSize = new Size(20, 20);

			InitializeComponent();
			this.WireColorSwatches();

			this.InitUnminimizeNextInCycle();
			this.InitStartPage();
			this.InitShell();
			this.RegisterAllPages();
			this.InitThemeControls();
			// A hotkey box's "no key was detected" message
			HotkeyInputControl.SetNoKeyMessageHost(this, this.ShowHotkeyNoKeyDetected);
			this._builtPages.Add("GeneralTabPage");
			this._initialized = true;
		}

		// The locale code of the window's language (the "Preferences and look…" window shows its name, MainForm.Preferences.cs)
		public string Language
		{
			get => this._language;
			set
			{
				// A code that is not in the language list in any case is not taken (as before, when the combo kept its selection). The list's
				// own code is stored, as SetLanguage matches ignoring case and keeps it: "de-de" in a profile shows as "de-DE"
				string canonical = (value == null) ? null : LocalizationExtensions.GetLanguages().Find(code => string.Equals(code, value, StringComparison.OrdinalIgnoreCase));
				if ((canonical == null) || (canonical == this._language))
				{
					return;
				}

				this._language = canonical;
				this.LanguageChanged();
			}
		}

		public void SetLanguage(string language)
		{
			this.Language = language;
			LocalizationExtensions.SetLanguage(language);
			this.InitializeLanguageControls();
			foreach (KeptOpenWindow kept in this.KeptOpenWindows)
			{
				if (kept.ReapplyLookOnLanguage == KeptOpenWindow.LanguageLook.AfterLanguageControls)
				{
					kept.ReapplyLook?.Invoke();
				}
			}
		}

		public new void Show()
		{
			// Registers the current instance as the application's Main Form
			this._context.MainForm = this;

			if (this.NotifyIcon != null)
			{
				this.NotifyIcon.Visible = true;
			}

			// The start's update check: from here, and only here, which no test reaches
			this.RunStarting?.Invoke();

			this._suppressEvents = true;
			this.FormActivated?.Invoke();
			this._suppressEvents = false;

			Application.Run(this._context);
		}

		public void Minimize()
		{
			this.CommitActiveNumericUpDown();
			this.WindowState = FormWindowState.Minimized;
		}

		public void CommitActiveNumericUpDown()
		{
			Control active = this;
			while ((active is ContainerControl container) && (container.ActiveControl != null) && !ReferenceEquals(container.ActiveControl, active))
			{
				active = container.ActiveControl;
			}

			for (Control control = active; control != null; control = control.Parent)
			{
				if (control is NumericUpDown numeric)
				{
					_ = numeric.Value;
					break;
				}
			}
		}

		public void SetVersionInfo(string version)
		{
			this.VersionLabel.Text = version;
		}

		public void SetDocumentationUrl(string url)
		{
			this.DocumentationLink.Text = url;
		}

		// A text of the tabs built in code, in the window's language. The key is the one ApplyLocalization looks up for a
		// control of that name on that tab page (<form>.ContentTabControl.<tab page>.<name>), so a text with no control of
		// its own (a tooltip, a dialog) gets a name of its own. english is what shows when EVE-O-Preview.locale has no text
		internal string TabText(string tabPageName, string name, string english)
		{
			return LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.{tabPageName}.{name}", english);
		}

		// --- Window placement persistence ---
		// When minimized/maximized, Location is the minimized position, so use RestoreBounds.
		public Point CurrentWindowLocation =>
			(this.WindowState == FormWindowState.Normal) ? this.Location : this.RestoreBounds.Location;

		public bool IsCurrentlyMinimized => this.WindowState == FormWindowState.Minimized;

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



		public void ShowMessage(string message)
		{
			DialogBase dialog = this.BuildMessageDialog(message, "EVE-O Preview");
			this.RunPopup(dialog, null, null);
		}

		internal DialogBase BuildTextInputDialog(string prompt, string title, string currentValue, out TextBox textBox)
		{
			DialogBase dialog = this.CreateDialog(title, new Size(320, 120));
			// A long prompt (a translation, or the new profile's) wraps within the box's width
			Label label = new Label { Text = prompt, AutoSize = true, MaximumSize = new Size(296, 0) };
			label.SetBounds(12, 14, 296, 16);

			TextBox input = new TextBox
			{
				Name = "PromptTextBox"
			};
			input.SetBounds(12, 36, 296, 23);
			input.Text = currentValue;

			dialog.Controls.Add(label);
			dialog.Controls.Add(input);

			dialog.AddDialogButtons(76);

			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			// The lines the prompt needs beyond the one the layout was drawn for: the box, the buttons and the window's bottom move down
			int extra = Math.Max(0, label.GetPreferredSize(label.MaximumSize).Height - Math.Max(16, label.Font.Height));
			if (extra > 0)
			{
				input.Top += extra;
				foreach (Control button in dialog.Controls.OfType<Button>())
				{
					button.Top += extra;
				}

				dialog.ClientSize = new Size(dialog.ClientSize.Width, dialog.ClientSize.Height + extra);
			}

			textBox = input;
			return dialog;
		}

		// Test seam: runs in place of ShowTextInputDialog (null: shown modally). Field seam, never a property.
		internal Func<string, string, string, string> TextInputDialogSeam = null;

		// Minimal modal text-input dialog (WinForms has no built-in InputBox).
		// In the window's theme, as every dialog CreateDialog makes
		internal string ShowTextInputDialog(string prompt, string title, string currentValue)
		{
			if (this.TextInputDialogSeam != null)
			{
				return this.TextInputDialogSeam(prompt, title, currentValue);
			}

			using (DialogBase dialog = this.BuildTextInputDialog(prompt, title, currentValue, out TextBox textBox))
			{
				// CreateDialog brings the dialog to the front once shown; then the text box gets the focus
				dialog.Shown += (s, e) => textBox.Focus();

				return this.ShowModalDialog(dialog) == DialogResult.OK ? textBox.Text.Trim() : null;
			}
		}

		public Action ApplicationExitRequested { get; set; }

		public Action FormActivated { get; set; }

		public Action FormMinimized { get; set; }

		public Action<ViewCloseRequest> FormCloseRequested { get; set; }

		public Action ApplicationSettingsChanged { get; set; }

		public Action ApplicationSettingsCoalescedChanged { get; set; }

		public Action DocumentationLinkActivated { get; set; }

		#region UI events

		private void OptionChanged_Handler(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			if (sender is NumericUpDown || sender is TrackBar)
			{
				this.ApplicationSettingsCoalescedChanged?.Invoke();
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

			this.CommitActiveNumericUpDown();
			this.FormMinimized?.Invoke();
		}

		private void MainFormClosing_Handler(object sender, FormClosingEventArgs e)
		{
			this.CloseOpenPopups();
			this.CommitActiveNumericUpDown();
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

			if (this.HandleChromeWndProc(ref m))
			{
				return;
			}

			base.WndProc(ref m);
		}

		private void ExitMenuItemClick_Handler(object sender, EventArgs e)
		{
			this.ApplicationExitRequested?.Invoke();
		}
		#endregion

		public void InitializeLanguageControls()
		{
			LocalizationExtensions.ApplyLocalization(this);
			this.LocalizePages();
			this.RefreshBuiltPageTexts();
			this.RefreshNavListTitles();
			this.RefreshChromeLocalization();
			this.RefreshStartToolTips();
			foreach (KeptOpenWindow kept in this.KeptOpenWindows)
			{
				if (kept.ReapplyLookOnLanguage == KeptOpenWindow.LanguageLook.WithLanguageHook)
				{
					kept.ReapplyLook?.Invoke();
				}
			}

			this.RefreshOverlayPageTexts();
			if (this.IsPageBuilt(PreviewsPage))
			{
				this.InitPreviewsToolTips();
			}
			if (this.IsPageBuilt(OverlayPage))
			{
				this.InitOverlayToolTips();
			}
			if (this.IsPageBuilt(MainForm.ProfileGeneralTab))
			{
				this.InitProfileGeneralToolTips();
			}
			this._unminimizeNextInCycleToolTip.SetToolTip(this.UnminimizeNextInCycleCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfileGeneralTabPage.{this.UnminimizeNextInCycleCheckBox.Name}.ToolTip",
				"With Minimize inactive EVE clients: shortly after each switch, the client the cycle key will most likely switch to next is restored in the background, under the client in front (same screen only), so the next switch to it doesn't wait for EVE's first frame. Each is minimized again when the prediction moves on. Default: Off"));
			// The Profiles page's list (its Active pill and "No hotkey set") and the texts of its cards that name a profile
			this.FillProfilesList();
			this.RefreshProfilesCardTexts();
			if (this.IsPageBuilt("CharactersTabPage"))
			{
				this.RefreshCharactersTexts();
			}
			if (this.IsPageBuilt(ProfileGeneralTab))
			{
				this.RefreshHotkeyListButtons();
			}
			foreach (HotkeyInputControl hotkeyBox in this.AllHotkeyBoxes())
			{
				hotkeyBox.RefreshText();
			}
			if (this.IsPageBuilt(ProfileGeneralTab))
			{
				// The texts of the cards changed their size: the hotkey rows and the cards are laid out again for the new language
				this.UpdateProfileGeneralLayout();
			}
			this.NotifyIcon.Text = LocalizationExtensions.GetString($"{this.Name}.NotifyIcon", this.NotifyIcon.Text);
			foreach (var v in this.TrayMenu.Items)
			{
				if (v is ToolStripMenuItem f)
				{
					f.Text = LocalizationExtensions.GetString($"{this.Name}.{f.Name}", f.Text);
				}
			}
		}

		private void LocalizePages()
		{
			for (int i = 0; i < this._pages.Count; i++)
			{
				string keySuffix = this._pageLocaleKeys[i];
				if (this.IsPageBuilt(keySuffix))
				{
					UserControl page = this._pages[i];
					LocalizationExtensions.ApplyLocalization(page, $"{this.Name}.ContentTabControl.{keySuffix}");
				}
			}
		}

		private IEnumerable<HotkeyInputControl> AllHotkeyBoxes()
		{
			foreach (HotkeyInputControl box in MainForm.HotkeyBoxes(this))
			{
				yield return box;
			}
			foreach (UserControl page in this._pages)
			{
				if (page.Parent != this._pageHost)
				{
					foreach (HotkeyInputControl box in MainForm.HotkeyBoxes(page))
					{
						yield return box;
					}
				}
			}
		}

		// Every hotkey box in the window, the Characters grid's one too (a child of the grid)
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
	}
}
