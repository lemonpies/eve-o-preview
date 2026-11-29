using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// ("Wizard will end up having a version of this new character main page instead of its current cyclegroup page"): the setup wizard's
	// Characters page screen shows this page, not a copy of it. The page's content (its three columns with everything they are wired to) is
	// lent to the screen while it is shown and given back when the screen is left or the wizard closes (WizardForm.CycleGroups.cs), so the
	// presenter's pushes, the drag, New group and the settings column are one code for both, and a group made in the wizard is in the
	// settings window because it is the same page. While it is lent, the page in this window holds a line that says where it is, so the
	// window, under the wizard, never shows an empty page; the page comes back as it was here: its tab, its picked group, the subject of its
	// settings column and its filter
	public partial class MainForm
	{
		// The least width of the middle column in the wizard, in logical pixels, and the room beside its card's title (the group box's frame)
		private const int MinLentMiddleColumnWidth = 150;
		private const int LentCardTitleRoom = 24;

		// The wizard the page is lent to, or null while it is here
		private WizardForm _charactersLentTo;
		private Label _charactersLentLabel;
		// What the page showed here when it was lent
		private CharactersPageView _charactersViewBeforeLending;

		private sealed class CharactersPageView
		{
			public bool? TabChoice;
			public bool OtherProgramsTab;
			public int PickedGroup;
			public string SettingsCharacter;
			public int SettingsGroup;
			public string Filter;
			public bool ExcludeSelectedGroup;
		}

		// The page's content is in the wizard now
		internal bool CharactersPageLent => this._charactersLentTo != null;

		// The line the page holds while its content is in the wizard
		internal Label CharactersLentLabel => this._charactersLentLabel;

		// The page is where the player sees it: on the wizard's screen while it is lent, else in this window with the page in front. Rows
		// pushed then are shown at once (SetCharacters)
		private bool CharactersPageInFront => (this._charactersLentTo != null) || ((this._charactersPage != null) && (this.CurrentPage == this._charactersPage));

		// The page sizes this window only while it is here and in front: in the wizard, what the grid's columns lack it scrolls for
		private bool CharactersPageSizesWindow => (this._charactersLentTo == null) && (this._charactersPage != null) && (this.CurrentPage == this._charactersPage);

		// The wizard's screen is shown: the page's content goes into its host, built and styled as this window would show it, and opens as
		// the page does with no choice made (the tab the profile's groups give, no filter). false: it is lent already
		private bool LendCharactersPage(WizardForm wizard, Panel host)
		{
			if ((this._charactersLentTo != null) || (wizard == null) || (host == null))
			{
				return false;
			}

			this.EnsurePageBuilt("CharactersTabPage");
			this.EnsurePageStyled(this._charactersPage);
			this._charactersViewBeforeLending = new CharactersPageView
			{
				TabChoice = this._charactersGroupsChoice,
				OtherProgramsTab = this._otherProgramsTabShown,
				PickedGroup = this._selectedCycleGroupIndex,
				SettingsCharacter = this._settingsPanelCharacterTitle,
				SettingsGroup = this._settingsPanelGroupIndex,
				Filter = this._charactersFilterBox.Text,
				ExcludeSelectedGroup = this._excludeSelectedGroupCheckBox.Checked
			};

			this._charactersLentTo = wizard;
			// The content takes the font it has here: in the wizard it would take the wizard's, and its columns were measured in this one
			Font font = this._charactersPage.Font;
			this._charactersPage.SuspendLayout();
			this._charactersPage.Controls.Remove(this._charactersPanel);
			this._charactersPage.Controls.Add(this.BuildCharactersLentLabel());
			this._charactersPage.ResumeLayout(true);

			// The wizard's screen has its own intro line above the page, and the page's top row the wizard's configuration import
			this._charactersTopPanel.Visible = false;
			this.ShowImportConfigurationButton(true);
			this._charactersPanel.Font = font;
			host.Controls.Add(this._charactersPanel);
			this.MoveCharactersToolTips(FormToolTips.For(wizard));

			bool suppress = this._suppressCharacterEvents;
			this._suppressCharacterEvents = true;
			try
			{
				this._charactersGroupsChoice = null;
				this.LeaveOtherProgramsTab();
				this._charactersFilterBox.Text = string.Empty;
				this._excludeSelectedGroupCheckBox.Checked = false;
			}
			finally
			{
				this._suppressCharacterEvents = suppress;
			}

			// The rows as they are now, as when the page is shown here (OnCharactersPageShown)
			this.CharactersRefreshRequested?.Invoke();
			this._charactersDirty = true;
			this.RefreshCharactersIfDirty();
			this.SyncCharactersTabs();
			return true;
		}

		// What the page's middle column lacks in the wizard's host, as the host is laid out now: the outer columns take what their texts need in
		// this language, and the middle must still hold the "Known characters" card's title, which the wizard's narrower window cut short in
		// the pseudo-locale (the wizard widens by it, WizardForm.Layout.cs). 0: nothing lacks, or the page is not lent
		private int CharactersPageMissingWidth()
		{
			if ((this._charactersLentTo == null) || (this._charactersColumns == null))
			{
				return 0;
			}

			this.RefreshCharactersColumnWidths();
			this._charactersColumns.PerformLayout();
			int[] widths = this._charactersColumns.GetColumnWidths();
			if (widths.Length < 3)
			{
				return 0;
			}

			int title = TextRenderer.MeasureText(this._charactersGroupBox.Text, MainForm.SectionTitleFont, Size.Empty,
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
			int middle = Math.Max(this.LogicalToDeviceUnits(MainForm.MinLentMiddleColumnWidth),
				title + this.LogicalToDeviceUnits(MainForm.LentCardTitleRoom) + (2 * this.LogicalToDeviceUnits(Ui.GroupGap / 2)));
			// and the sample row of a page with no characters on one line, which the wizard's Import configuration… (the column's widest
			// button) left too narrow at 1024 pixels: the card's frame and padding are what the column has beside the card's inside
			Label row = this._charactersPlaceholderRowLabel;
			int rowText = TextRenderer.MeasureText(row.Text, row.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
			int cardRoom = Math.Max(0, widths[1] - this._charactersGroupBox.DisplayRectangle.Width);
			middle = Math.Max(middle, rowText + row.Padding.Horizontal + cardRoom);
			return Math.Max(0, middle - widths[1]);
		}

		// The wizard's screen is left or the wizard closes: the content comes back here, as the page showed it before it was lent
		private void ReturnCharactersPage()
		{
			if (this._charactersLentTo == null)
			{
				return;
			}

			this._charactersLentTo = null;
			this.MoveCharactersToolTips(FormToolTips.For(this));
			this._charactersPanel.Parent?.Controls.Remove(this._charactersPanel);
			this._charactersPanel.ResetFont();
			this._charactersTopPanel.Visible = true;
			this.ShowImportConfigurationButton(false);
			this._charactersPage.SuspendLayout();
			this._charactersPage.Controls.Remove(this._charactersLentLabel);
			this._charactersPage.Controls.Add(this._charactersPanel);
			this._charactersPage.ResumeLayout(true);
			this._charactersLentLabel?.Dispose();
			this._charactersLentLabel = null;

			CharactersPageView before = this._charactersViewBeforeLending;
			this._charactersViewBeforeLending = null;
			if (before != null)
			{
				this.RestoreCharactersPageView(before);
			}

			if (this.CurrentPage == this._charactersPage)
			{
				this.UpdatePageHostLayout();
			}
		}

		private void RestoreCharactersPageView(CharactersPageView before)
		{
			bool suppress = this._suppressCharacterEvents;
			this._suppressCharacterEvents = true;
			try
			{
				this._charactersFilterBox.Text = before.Filter ?? string.Empty;
				this._excludeSelectedGroupCheckBox.Checked = before.ExcludeSelectedGroup;
				this._charactersGroupsChoice = before.TabChoice;
			}
			finally
			{
				this._suppressCharacterEvents = suppress;
			}

			// The group picked here before, while the profile still has it; the presenter's selection follows (SelectCycleGroup). The settings
			// column's subject is put back just below
			if ((before.PickedGroup >= 0) && (before.PickedGroup < this._cycleGroupNames.Count))
			{
				this.SelectCycleGroup(before.PickedGroup);
			}

			this._settingsPanelCharacterTitle = before.SettingsCharacter;
			this._settingsPanelGroupIndex = before.SettingsGroup;
			this._charactersDirty = true;
			this.RefreshCharactersIfDirty();
			this.SyncCharactersTabs();
			if (before.OtherProgramsTab)
			{
				this.BringCharactersTabToFront(this._otherProgramsTabPage);
			}
		}

		// The page's tooltips go with it: a ToolTip shows only while its own window is the active one (it has no ShowAlways), so the tips this
		// window's ToolTip holds showed nothing in the wizard. Every tip on a control of the page moves to the given ToolTip, and the page's
		// own tips set while it is lent go there too (_charactersToolTip, the zoom anchor's cells)
		private void MoveCharactersToolTips(ToolTip to)
		{
			ToolTip from = this._charactersToolTip ?? FormToolTips.For(this);
			if (!ReferenceEquals(from, to))
			{
				foreach (Control control in MainForm.ControlsUnder(this._charactersPanel))
				{
					string text = from.GetToolTip(control);
					if (!string.IsNullOrEmpty(text))
					{
						to.SetToolTip(control, text);
						from.SetToolTip(control, null);
					}
				}
			}

			this._charactersToolTip = to;
			if (this._characterZoomAnchorPicker != null)
			{
				this._characterZoomAnchorPicker.CellToolTipHost = to;
			}
		}

		private static IEnumerable<Control> ControlsUnder(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				yield return child;
				foreach (Control below in MainForm.ControlsUnder(child))
				{
					yield return below;
				}
			}
		}

		// "This page is open in the setup wizard", in the middle of the page
		private Label BuildCharactersLentLabel()
		{
			this._charactersLentLabel = new Label
			{
				Name = "CharactersLentLabel",
				Dock = DockStyle.Fill,
				AutoSize = false,
				TextAlign = ContentAlignment.MiddleCenter,
				Text = this.CharactersText("LentToWizardLabel", "This page is open in the setup wizard, on its Characters step. It comes back here when you leave that step.")
			};
			return this._charactersLentLabel;
		}
	}
}
