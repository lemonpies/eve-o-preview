using System;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard's Step 1's own rules (the hand half of page_code_gen.py's SetupWizardWelcomePage, README 9.15): Language lists the
	/// Setup page's languages in their own names, Theme its three choices and Animation its two (SetupPage's lists); the two opt-out boxes show what is stored, the update box inverted
	/// from Check for updates (C6), so opening the wizard again never unticks a stored opt-out
	/// </summary>
	internal sealed partial class SetupWizardWelcomePage
	{
		/// <summary>The stored values, shown without raising the step's Actions.</summary>
		internal void ShowValues(string language, AppTheme theme, ViewAnimationStyle animation, bool checkForUpdates, bool gameLogDisabled)
		{
			this.Quietly(() =>
			{
				int index = SetupPage.Languages.ToList().FindIndex(code => string.Equals(code, language, StringComparison.OrdinalIgnoreCase));
				if (index >= 0)
				{
					this._languageDropDown.SelectedIndex = index;
				}

				this._themeSegmented.SelectedIndex = SetupPage.Themes.ToList().IndexOf(theme);
				this._animationSegmented.SelectedIndex = SetupPage.AnimationStyles.ToList().IndexOf(animation);
				this._disableUpdatesCheckBox.Checked = !checkForUpdates;
				this._disableGameLogCheckBox.Checked = gameLogDisabled;
			});
		}

		/// <summary>The opt-out box of the game-log features (a refusal lifted or set behind it: the box follows).</summary>
		internal void ShowGameLogDisabled(bool disabled)
		{
			this.Quietly(() => this._disableGameLogCheckBox.Checked = disabled);
		}

		private partial void Bound()
		{
			this.Quietly(() => this._languageDropDown.SetItems(SetupPage.LanguageNames.Select(name => new DropDownItem(name))));
			// As the Setup page's Language: a language chosen builds the wizard again, so an arrow on the closed list opens it
			this._languageDropDown.ArrowOpensList = true;
			// The list and the two bars, named for a screen reader by the labels beside them (README 6)
			this._languageDropDown.ScreenReaderName = SetupPage.Plain("89b86ab0e6", this.Canvas.Language);
			this._themeSegmented.ScreenReaderName = SetupPage.Plain("a797e30923", this.Canvas.Language);
			this._animationSegmented.ScreenReaderName = SetupPage.Plain("62afd21e88", this.Canvas.Language);
		}

		/// <summary>The element of an id takes the keyboard focus (the step built again after a pick keeps the player's place); none: nothing.</summary>
		internal void FocusElement(string id)
		{
			if (id != null && this.Built.Elements.TryGetValue(id, out Element element))
			{
				this.Canvas.FocusElement(element);
			}
		}
	}
}
