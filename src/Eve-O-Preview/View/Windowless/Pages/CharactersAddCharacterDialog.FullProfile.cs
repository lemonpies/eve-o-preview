using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// 4b with "Also import the rest of my profile besides my characters" ticked (03-characters-import-full-profile.html): the character table
	/// gives way to the import preview of Profiles, Import (its tabs, tables and rows: ProfilesImportPreviewRows), in a window of its own drawn
	/// size. The box switches between the two, the file read and the ticked characters kept
	/// </summary>
	internal sealed partial class CharactersAddCharacterDialog
	{
		internal const string FullProfileDataName = "03-characters-import-full-profile";

		// The tabs' views, in the preview's order: Summary, Unchanged, Changed, Not imported; and Not imported with nothing in it
		private const string EmptyTabView = CharactersImportFullProfileNames.Views.DialogAddCharacter5ATabWithNoEntriesNotImported0Dark660546Px;
		internal static readonly string[] FullProfileViews =
		{
			CharactersImportFullProfileNames.Views.DialogAddCharacter, CharactersImportFullProfileNames.Views.DialogAddCharacterDark660546Px,
			CharactersImportFullProfileNames.Views.DialogAddCharacter3ChangedTabSelectedDark660546Px,
			CharactersImportFullProfileNames.Views.DialogAddCharacter4NotImportedTabSelectedDark660546Px, EmptyTabView
		};

		// The box of both drawings
		private const string AlsoBox = CharactersImportFullProfileNames.Elements.Cb;
		private const string PreviewStrip = CharactersImportFullProfileNames.Elements.Tabs1;

		private bool _wholeProfile;
		private int _previewTab;
		private ProfileImportReport _report;

		// 4b shows the import preview: its box is ticked
		private bool ShowsWholeProfile => this.Tab == 1 && this._wholeProfile;

		private string FullProfileView => this._previewTab == NotImportedTab && (this._report?.DroppedCount ?? 0) == 0 ? EmptyTabView : FullProfileViews[this._previewTab];

		private const int NotImportedTab = 3;

		private void BindWholeProfile()
		{
			CheckBoxElement also = (CheckBoxElement)this.States.Find(AlsoBox);
			this.Quietly(() => also.Checked = this._wholeProfile);
			also.CheckedChanged += (sender, e) =>
			{
				if (!this._quiet)
				{
					this._wholeProfile = also.Checked;
					this.AfterClick(this.ShowFileAgain);
				}
			};

			if (this._wholeProfile)
			{
				TabStripElement strip = (TabStripElement)this.States.Find(PreviewStrip);
				strip.SelectionChanged += (sender, e) =>
				{
					if (!this._quiet)
					{
						this._previewTab = strip.SelectedIndex;
						this.ShowWholeProfile();
					}
				};
			}
		}

		// 4b hosted again for its box, a path typed and not read yet kept, inside the screen it is on: the preview is the wider and taller window
		private void ShowFileAgain()
		{
			this._path = this.States.Built.Elements.Values.OfType<TextFieldElement>().First().TextValue ?? string.Empty;
			// the screen it stands on now: grown at a screen's edge, it can lie for the larger part on the next one
			Rectangle area = Screen.FromRectangle(this.Dialog.Bounds).WorkingArea;
			this.ShowTab(this.Tab);
			if (this.Dialog.Visible)
			{
				this.Dialog.Location = new Point(Math.Max(area.Left, Math.Min(this.Dialog.Left, area.Right - this.Dialog.Width)),
					Math.Max(area.Top, Math.Min(this.Dialog.Top, area.Bottom - this.Dialog.Height)));
			}
		}

		// The preview's tab shown: its labels with the file's counts, its view and its rows (none before a file is read)
		private void ShowWholeProfile()
		{
			using (this.States.Hold())
			{
				ProfilesImportPreviewRows.SetTabTexts(this.Canvas, this._report, this._language);
				this.States.ShowView(this.FullProfileView);
				this.Quietly(() => ((TabStripElement)this.States.Find(PreviewStrip)).SelectedIndex = this._previewTab);
				this.Table.SetRows(this._report == null ? Enumerable.Empty<TableRow>() : ProfilesImportPreviewRows.RowsOfTab(this._previewTab, this._report, null, this._language));
			}

			this.ButtonOf(BringInRow).Enabled = this._report != null;
		}

		/// <summary>The dialog in another language (a file brought in may set the profile's), what its tabs hold kept.</summary>
		internal void SetLanguage(string language)
		{
			this._language = language;
			this.Canvas.Language = language;
			this.Dialog.Text = this.Row(TitleRow);
			this.ShowTab(this.Tab);
		}
	}
}
