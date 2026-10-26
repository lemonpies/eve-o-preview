using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// Character import (settings GUI plan 4.7, 4.8, step 12c): the "Import characters…" dialog around the CharacterImportPanel,
	// opened from the Setup page's button and the Characters page's button, the page's "N characters added" line, and the view
	// methods the presenter drives it with. The dialog is created when opened and disposed when closed (plan 9.2 rule 8)
	public partial class MainForm
	{
		private DialogBase _characterImportDialog;
		private CharacterImportPanel _characterImportPanel;
		private Button _charactersImportButton;
		private Label _charactersImportedLabel;

		// Test seam: runs the import dialog in place of ShowDialog (null: shown modally). A test acts on the dialog while it is
		// open, and no window is shown
		internal Action<DialogBase> CharacterImportDialogRun { get; set; }

		// The panel of the open dialog, or null
		public CharacterImportPanel CharacterImportPanel => this._characterImportPanel;
		// The two "Import characters…" buttons: the Setup page's (MainForm.Start.cs) and the Characters page's
		public Button StartImportCharactersButton => this.ImportCharactersButton;
		public Button CharactersImportButton => this._charactersImportButton;
		public Label CharactersImportedLabel => this._charactersImportedLabel;

		public Action CharacterImportRequested { get; set; }
		public Action CharacterImportLookRequested { get; set; }
		public Action<bool> CharacterImportLookupChanged { get; set; }
		public Action<IReadOnlyList<ImportedCharacterEntry>> CharacterImportTicksChanged { get; set; }
		public Action<long, string, string> CharacterImportNameTyped { get; set; }
		public Action CharacterImportBringInRequested { get; set; }
		public Action CharacterImportContinueRequested { get; set; }
		public Action CharacterImportClosed { get; set; }

		// The dialog, shown by the presenter's request until the user closes it (or Bring in does)
		public void ShowCharacterImport(CharacterImportState state)
		{
			DialogBase dialog = this.BuildCharacterImportDialog(state, out _);
			dialog.Disposed += (sender, e) => this.EndCharacterImport();
			this.RunPopup(dialog, this.CharacterImportDialogRun, null);
		}

		// The dialog: the panel, and a Close button under it. Becomes the open dialog until EndCharacterImport
		internal DialogBase BuildCharacterImportDialog(CharacterImportState state, out CharacterImportPanel panel)
		{
			bool listed = state?.Listed ?? false;
			Size initialSize = listed ? new Size(600, 480) : new Size(600, 240);
			DialogBase dialog = this.CreateDialog(CharacterImportPanel.ImportText("Title", "Import characters"), initialSize);
			dialog.FormBorderStyle = FormBorderStyle.Sizable;
			dialog.MinimumSize = listed ? new Size(500, 440) : new Size(480, 220);

			CharacterImportPanel created = new CharacterImportPanel { Dock = DockStyle.Fill };
			created.LookRequested = () => this.CharacterImportLookRequested?.Invoke();
			created.LookupChanged = on => this.CharacterImportLookupChanged?.Invoke(on);
			created.TicksChanged = ticked => this.CharacterImportTicksChanged?.Invoke(ticked);
			created.NameTyped = (id, tenant, name) => this.CharacterImportNameTyped?.Invoke(id, tenant, name);
			created.BringInRequested = () => this.CharacterImportBringInRequested?.Invoke();
			created.ContinueRequested = () => this.CharacterImportContinueRequested?.Invoke();

			// As wide as the dialog before the button is placed: the button's right anchor then keeps it at the dialog's right edge
			Panel bottom = new Panel { Name = "ImportBottomPanel", Dock = DockStyle.Bottom, Size = new Size(dialog.ClientSize.Width, 40) };
			Button close = new Button
			{
				Name = "CloseButton",
				Text = CharacterImportPanel.ImportText("CloseButton", "Close"),
				DialogResult = DialogResult.Cancel,
				Anchor = AnchorStyles.Top | AnchorStyles.Right,
				Size = new Size(90, 26)
			};
			close.Location = new Point(dialog.ClientSize.Width - 8 - close.Width, 6);
			bottom.Controls.Add(close);

			// Fill first, then the docked bottom row (the last added docks outermost)
			dialog.Controls.Add(created);
			dialog.Controls.Add(bottom);
			dialog.CancelButton = close;
			dialog.AcceptButton = listed ? created.BringInButton : created.LookButton;
			created.ShowState(state);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			this._characterImportDialog = dialog;
			this._characterImportPanel = created;
			panel = created;
			return dialog;
		}

		// The dialog is gone: the presenter stops the lookup (CharacterImportClosed)
		internal void EndCharacterImport()
		{
			bool wasOpen = this._characterImportDialog != null;
			this._characterImportPanel = null;
			this._characterImportDialog = null;
			if (wasOpen)
			{
				this.CharacterImportClosed?.Invoke();
			}
		}

		public void SetCharacterImport(CharacterImportState state)
		{
			this._characterImportPanel?.ShowState(state);
		}

		public void CloseCharacterImport()
		{
			if (this._characterImportDialog != null)
			{
				this._characterImportDialog.DialogResult = DialogResult.OK;
			}
		}

		// After Bring in (plan 4.8 item 6): the Characters page, its first new row selected (the rows were pushed first), and a
		// line in place of the intro until the page is left
		public void ShowCharactersImported(int count, string firstTitle)
		{
			this._characterTitleToSelect = firstTitle;
			int index = this._pages.IndexOf(this._charactersPage);
			if ((index >= 0) && (this.SelectedPageIndex != index))
			{
				this.SelectedPageIndex = index;
			}
			else
			{
				this.RefreshShownCharacterRows();
			}

			this._charactersImportedLabel.Text = (count == 1)
				? this.CharactersText("ImportedNoticeOne", "1 character added: set its hotkey and groups below")
				: LocalizationExtensions.Format(this.CharactersText("ImportedNotice", "{0} characters added: set their hotkeys and groups below"), "{0} characters added: set their hotkeys and groups below", count);
			this._charactersImportedLabel.Visible = true;
			this.CharactersIntroLabel.Visible = false;
		}

		private void HideCharactersImportedNotice()
		{
			if ((this._charactersImportedLabel != null) && this._charactersImportedLabel.Visible)
			{
				this._charactersImportedLabel.Visible = false;
				this.CharactersIntroLabel.Visible = true;
			}
		}

		// The page's "Import characters…" button, in the Forget row (the filter row has no room for it at the default width)
		private Button BuildCharactersImportButton()
		{
			this._charactersImportButton = new Button
			{
				Name = "CharactersImportButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(8, 0, 2, 0)
			};
			this._charactersImportButton.Click += (sender, e) => this.CharacterImportRequested?.Invoke();
			return this._charactersImportButton;
		}

		// The "N characters added" line, shown in place of the intro after Bring in; hidden again when the page is left
		private Label BuildCharactersImportedLabel()
		{
			this._charactersImportedLabel = new Label
			{
				Name = "CharactersImportedLabel",
				AutoSize = true,
				Visible = false,
				ForeColor = SystemColors.HotTrack,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._charactersPage.ParentChanged += (sender, e) =>
			{
				if (this._charactersPage.Parent == null)
				{
					this.HideCharactersImportedNotice();
				}
			};
			return this._charactersImportedLabel;
		}

		private void RefreshCharacterImportTexts()
		{
			if (this._charactersImportButton == null)
			{
				return;
			}

			this._charactersImportButton.Text = this.CharactersText("ImportCharactersButton", "Import characters…");
			this._charactersToolTip.SetToolTip(this._charactersImportButton, this.CharactersText("ImportCharactersButton.ToolTip",
				"Lists the characters EVE knows on this PC (file names only, nothing is opened) and brings the ones you tick onto this page. Default: none"));
		}
	}
}
