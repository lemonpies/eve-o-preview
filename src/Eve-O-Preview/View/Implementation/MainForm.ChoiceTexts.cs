using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The texts of the settings window that ApplyLocalization does not set by a control's name: the choices of the outline style box and
	// of the profile icon box, the choices of the two rule 11 rows of the General page, and the texts of the pages built in code under a
	// key that is not their control's name. Each is made from the locale text when its page is built and made again when the language
	// changes (InitializeLanguageControls calls RefreshBuiltPageTexts), so a window switched to another language shows no English left
	public partial class MainForm
	{
		private const string OverlayPage = "OverlayTabPage";
		private const string PreviewsPage = "ThumbnailTabPage";
		private const string ProfilesPage = "ProfilesTabPage";
		private const string AboutPage = "AboutTabPage";

		// A choice of the outline style box: the style, shown as the locale's word for it
		internal sealed class OutlineStyleChoice
		{
			public OutlineStyleChoice(OutlineStyle style, string text)
			{
				this.Style = style;
				this.Text = text;
			}

			public OutlineStyle Style { get; }

			public string Text { get; }

			public override string ToString() => this.Text;
		}

		// The English word of each outline style, in the order of the enum (which is also the order of the box); the key is
		// ActiveClientOutlineStyleCombo.<the style's name>
		private static readonly (OutlineStyle Style, string English)[] OutlineStyleWords =
		{
			(OutlineStyle.Solid, "Solid"),
			(OutlineStyle.Dash, "Dashed"),
			(OutlineStyle.Dot, "Dotted"),
			(OutlineStyle.DashDot, "Dash-dot"),
			(OutlineStyle.DashDotDot, "Dash-dot-dot")
		};

		// The English name of each profile icon: the key is IconCombo.<the id without its Icon prefix>. The Dal icon is named after a nation of
		// EVE, whose name is the one argument of every icon text ({0}) and is not translated
		private static readonly (string Id, string English)[] IconNames =
		{
			("IconDefault", "Default"),
			("IconAmber", "Amber"),
			("IconBlue", "Blue"),
			("IconCherry", "Cherry"),
			("IconDal", "Teal ({0})"),
			("IconDark", "Dark"),
			("IconMint", "Mint"),
			("IconPurple", "Purple"),
			("IconUrns", "Urns")
		};

		// The word of an outline style in the window's language: the text of the style box's choice, and the default the style tooltip and the
		// Reset menu name (SettingControlEntry.GetDefaultValueDisplayText)
		internal static string OutlineStyleText(OutlineStyle style)
		{
			string english = OutlineStyleWords.First(word => word.Style == style).English;
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{OverlayPage}.ActiveClientOutlineStyleCombo.{style}", english);
		}

		// The name of a profile icon (its id, "IconDefault") in the window's language: the text of the icon box's choice, and the default
		// the icon tooltip and the Reset menu name
		internal static string IconNameText(string id)
		{
			string english = IconNames.First(icon => icon.Id == id).English;
			return LocalizationExtensions.Format(
				LocalizationExtensions.GetString($"MainForm.ContentTabControl.{ProfilesPage}.IconCombo.{id.Substring("Icon".Length)}", english), english, "Dal");
		}

		private static readonly string[] CaptionBarChoiceNames = { "CaptionBarDoNothingRadioButton", "CaptionBarForceCaptionRadioButton", "CaptionBarForceNoCaptionRadioButton" };
		private static readonly string[] CaptionBarChoiceEnglish = { "Windows default", "Show caption bar", "Hide caption bar" };
		private static readonly string[] AnimationChoiceNames = { "AnimationOriginalRadioButton", "AnimationNoGlobalRadioButton", "AnimationNoEveRadioButton" };
		private static readonly string[] AnimationChoiceEnglish = { "Original animation", "No animation (all windows)", "No animation (EVE clients only)" };

		// The text of the intro line of each page built in code, and of the Scale label: the key is the page's and not the control's name
		private string OverlayIntroText() => this.TabText(OverlayPage, "IntroLabel", "Configure what shows on previews and how it should look.");

		private string PreviewsIntroText() => this.TabText(PreviewsPage, "IntroLabel", "Preview size, opacity, grid snapping and zoom on hover.");

		private string ProfilesIntroText() => this.TabText(ProfilesPage, "IntroLabel", "Manage profiles, assign hotkeys and icons, and view configuration files and logs.");

		private string AboutIntroText() => this.TabText(AboutPage, "IntroLabel", "Version, contributors, and documentation for EVE-O Preview.");

		// "<n> logs" line of the "EVE-O files and logs" window's card (its texts are the Setup page's), with the count of the log files
		private string LogFilesSummaryText()
		{
			return LocalizationExtensions.Format(
				this.TabText(FilesAndLogsPage, "LogFilesSummary", LogFilesListEnglish), LogFilesListEnglish, DiagnosticLogFileNames.Length);
		}

		// The choices of the outline style box in the window's language. The box is filled when its page is built; later it is
		// filled again with the selection kept, and no change event (the style did not change)
		private void FillOutlineStyleChoices()
		{
			ComboBox box = this.ActiveClientOutlineStyleCombo;
			int selected = Math.Max(0, box.SelectedIndex);
			bool suppress = this._suppressEvents;
			if (box.Items.Count > 0)
			{
				this._suppressEvents = true;
			}

			try
			{
				box.Items.Clear();
				foreach ((OutlineStyle style, _) in OutlineStyleWords)
				{
					box.Items.Add(new OutlineStyleChoice(style, OutlineStyleText(style)));
				}

				// The list is as wide as its longest word, also when that is wider than the box
				int widest = box.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), box.Font, new Size(int.MaxValue, int.MaxValue),
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
				box.DropDownWidth = Math.Max(this.LogicalToDeviceUnits(110), widest + this.LogicalToDeviceUnits(8));
				box.SelectedIndex = selected;
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The profile icons in the window's language, in the order of IconNames
		private IconChoiceItem[] BuildIconChoices()
		{
			return IconNames
				.Select(icon => new IconChoiceItem(icon.Id, IconNameText(icon.Id)))
				.ToArray();
		}

		// The icon box as wide as its longest name needs (at least 110), with room for the drop-down arrow
		private void FitIconComboWidth()
		{
			int widest = this.IconCombo.Items.Cast<object>()
				.Max(item => TextRenderer.MeasureText(item.ToString(), this.IconCombo.Font, new Size(int.MaxValue, int.MaxValue),
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
			this.IconCombo.Width = Math.Max(this.LogicalToDeviceUnits(110), widest + this.LogicalToDeviceUnits(30));
		}

		// The icon box's choices again, in the window's language, with the same icon selected and no change event (the icon did not change)
		private void RefreshIconChoices()
		{
			if (this.IconCombo == null)
			{
				return;
			}

			string selectedId = (this.IconCombo.SelectedItem as IconChoiceItem)?.Id;
			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				this.IconCombo.Items.Clear();
				this.IconCombo.Items.AddRange(this.BuildIconChoices());
				this.FitIconComboWidth();
				this.IconCombo.SelectedItem = selectedId ?? this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The words of the two rule 11 rows of the General page (the caption bar and the animation choices): a language change sets the
		// words and then fits the columns of the grid to them again, since the columns were sized to the old language's words
		private void RefreshEveWindowsChoiceTexts()
		{
			if (this.CaptionBarStylePanel == null)
			{
				return;
			}

			this.SetChoiceTexts(this._captionBarRadios, CaptionBarChoiceNames, CaptionBarChoiceEnglish);
			this.SetChoiceTexts(this._animationStyleRadios, AnimationChoiceNames, AnimationChoiceEnglish);
			SegmentedChoiceControl.FitRule11Options(new[] { this._captionBarRadios, this._animationStyleRadios });
		}

		private void SetChoiceTexts(RadioButton[] radios, string[] names, string[] english)
		{
			for (int i = 0; i < radios.Length; i++)
			{
				radios[i].Text = this.ProfileGeneralText(names[i], english[i]);
			}
		}

		// Everything of this file that shows text, in the window's language: called when the language changes. A page that is not built
		// yet has nothing to set, and is built in the new language
		private void RefreshBuiltPageTexts()
		{
			if (this.ActiveClientOutlineStyleCombo.Items.Count > 0)
			{
				this.FillOutlineStyleChoices();
			}

			this.RefreshIconChoices();
			this.RefreshEveWindowsChoiceTexts();
			if (this.OverlayIntroLabel != null)
			{
				this.OverlayIntroLabel.Text = this.OverlayIntroText();
			}

			if (this.IntelIntroLabel != null)
			{
				this.IntelIntroLabel.Text = this.IntelIntroText();
			}

			// The Dotlan button's page box and its two action boxes, once its page is built
			this.FillDotlanPageChoices();
			this.FillDotlanActionChoices();
			// The card was measured at each text change above, while the other texts and the boxes still held the old language: measured
			// again now that they all hold the new one, its height is the new language's (RoundTripTests)
			this.UpdateIntelLayout();

			if (this.PreviewsIntroLabel != null)
			{
				this.PreviewsIntroLabel.Text = this.PreviewsIntroText();
			}

			this.ThumbnailSizeEditor?.ApplyTexts();

			if (this.ProfilesIntroLabel != null)
			{
				this.ProfilesIntroLabel.Text = this.ProfilesIntroText();
			}

			if (this.AboutIntroLabel != null)
			{
				this.AboutIntroLabel.Text = this.AboutIntroText();
			}

			if (this._logFilesListLabel != null)
			{
				this._logFilesListLabel.Text = this.LogFilesSummaryText();
			}

			this.UpdateStorageDetailsText();
			if (this._pickersRow != null)
			{
				// The Overlay page's pickers wrap their labels to the new texts
				this.UpdateOverlayLayout();
			}
		}
	}
}
