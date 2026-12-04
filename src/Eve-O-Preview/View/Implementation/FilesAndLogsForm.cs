using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "EVE-O files and logs" window of the Setup page (the design rule of 2026-11-26): the Files and logs card that was on the Profiles
	// page, with its controls, names and order, and a Close button. The window is made when the button is clicked (the search chooses debug
	// mode) and disposed when it closes (plan 9.2 rule 1); the main window makes the card into it and keeps what the presenter shows
	// (MainForm.FilesAndLogs.cs), so an edit goes through the same actions the page's card had
	internal sealed class FilesAndLogsForm : SettingsPopup
	{
		private readonly MainForm _owner;

		public FilesAndLogsForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout. The card comes built in the device units: nothing here is scaled again
			this.BuildInDeviceUnits();
			this._owner = owner;
			this.Name = "FilesAndLogsForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this._owner.LogicalToDeviceUnits(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "FilesAndLogsRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.Card = owner.BuildFilesAndLogsCard(this);
			root.Controls.Add(this.Card);
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the card's width for its font
			this._owner.StyleSettingsPopup(this);
			this._owner.FitFilesAndLogsCard();
			this.ResumeLayout(true);
			this.PerformLayout();
			this._built = true;
		}

		// Set at the end of the constructor: a font change before it is the window's own look (StyleSettingsPopup), which the constructor fits
		private bool _built;

		// The card, the main window's FilesAndLogsGroupBox while this window is open
		public GroupBox Card { get; }
		public Button CloseButton { get; private set; }

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "FilesAndLogsButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = new Padding(0, this._owner.LogicalToDeviceUnits(8), 0, 0)
			};
			this.CloseButton = new Button
			{
				Name = "FilesAndLogsCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this._owner.LogicalToDeviceUnits(84), Math.Max(this._owner.LogicalToDeviceUnits(26), this.Font.Height + this._owner.LogicalToDeviceUnits(10))),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		// The window's own texts in the language of the settings window: its title (the Setup page's key) and Close
		private void ApplyTexts()
		{
			this.Text = LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.FilesAndLogsWindowTitle", "EVE-O files and logs");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
		}

		// The settings window's language or theme changed while this window is open: the texts and the look are applied again
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			this._owner.ApplyFilesAndLogsTexts();
			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.ApplyCaptionTheme();
			this._owner.FitFilesAndLogsCard();
			this.PerformLayout();
		}

		// The window's font changed after it was built: opened on a monitor of another scale, Windows gives it that DPI and its font grows
		// with it (1.5 times at 150 %), and AutoScaleMode.None scales nothing else. The buttons have widened for the new font (KeepButtonWide)
		// by the time the base returns, so the card is fitted again at the window's DPI (rule R6: the limits are measured at the current DPI,
		// never kept from build time; D2 and REG-1). The card's limits were measured with the font of the window's build
		protected override void OnFontChanged(EventArgs e)
		{
			base.OnFontChanged(e);
			if (this._built)
			{
				this._owner.FitFilesAndLogsCard();
				this.PerformLayout();
			}
		}
	}
}
