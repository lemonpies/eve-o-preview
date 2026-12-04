using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// (HP-02): Delete and Activate are off for a selection they can't act on, with a tooltip that says why, so the user is never
	// asked "cannot be undone" before a refusal
	public partial class MainForm
	{
		private Label _profileButtonsHint;
		private bool _hintActivateActive;
		private string _hintDeleteKey;

		public Button ProfileActivateButton => this._profileActivateButton;
		public Button ProfileDeleteButton => this._profileDeleteButton;

		internal void UpdateProfileActionButtons()
		{
			if ((this._profileActivateButton == null) || (this._profileDeleteButton == null) || (this._profilesList == null))
			{
				return;
			}

			string selected = this._profilesList.SelectedItem?.ToString();
			bool hasSelection = !string.IsNullOrEmpty(selected);
			bool isActive = hasSelection && string.Equals(selected, this._activeProfileName, System.StringComparison.OrdinalIgnoreCase);
			bool isLast = this._profilesList.Items.Count <= 1;

			this._hintActivateActive = isActive;
			this._hintDeleteKey = isActive ? "DeleteDisabledActive" : (hasSelection && isLast ? "DeleteDisabledLast" : null);

			ToolTip tip = FormToolTips.For(this);
			this._profileActivateButton.Enabled = hasSelection && !isActive;
			tip.SetToolTip(this._profileActivateButton, this._hintActivateActive ? this.ProfileActivateReason() : null);

			this._profileDeleteButton.Enabled = hasSelection && !isActive && !isLast;
			tip.SetToolTip(this._profileDeleteButton, this.ProfileDeleteReason());

			this.ShowProfileButtonsHint();
		}

		private string ProfileActivateReason()
		{
			return this.TabText("ProfilesTabPage", "ActivateDisabledActive", "This profile is already the active one.");
		}

		private string ProfileDeleteReason()
		{
			switch (this._hintDeleteKey)
			{
				case "DeleteDisabledActive":
					return this.TabText("ProfilesTabPage", "DeleteDisabledActive", "The active profile can't be deleted. Activate another profile first.");
				case "DeleteDisabledLast":
					return this.TabText("ProfilesTabPage", "DeleteDisabledLast", "The last remaining profile can't be deleted.");
				default:
					return null;
			}
		}

		// The reasons, in the window's language as of now
		private string ProfileButtonsHintText()
		{
			string activate = this._hintActivateActive ? this.ProfileActivateReason() : null;
			string delete = this.ProfileDeleteReason();
			if (activate != null && delete != null)
			{
				return activate + "\n" + delete;
			}

			return activate ?? delete ?? string.Empty;
		}

		// a disabled button gets no mouse messages, so its tooltip never shows; the same reasons are also shown as a label under the
		// buttons, which a screen reader can read too
		private void ShowProfileButtonsHint()
		{
			string text = this.ProfileButtonsHintText();

			if (this._profileButtonsHint == null)
			{
				if (text.Length == 0 || !(this._profileActivateButton.Parent is FlowLayoutPanel buttons) || buttons.Controls.Count == 0)
				{
					return;
				}

				// Its own row after the last button. The page's styling pass (a name with "Hint": the hint font and the muted text)
				// has run by now, so it is given at once what every theme change gives it; otherwise the first theme change would
				// restyle it and the window would differ from the one before
				buttons.SetFlowBreak(buttons.Controls[buttons.Controls.Count - 1], true);
				this._profileButtonsHint = new ProfileButtonsHintLabel(this.ProfileButtonsHintText)
				{
					Name = "ProfileButtonsHintLabel",
					AutoSize = true,
					Margin = new Padding(0, 3, 6, 3),
					Visible = false
				};
				buttons.Controls.Add(this._profileButtonsHint);
				// It wraps at the card's inner width (R1x), set again when the card's width changes (FitProfilesCards)
				this.FitProfileButtonsHint(this.ProfilesGroupBox.DisplayRectangle.Width);
				this.StyleV6Control(this._profileButtonsHint);
			}

			this._profileButtonsHint.Text = text;
			this._profileButtonsHint.Visible = text.Length > 0;
		}

		// Its text is asked of the window each time it is read, so a live language switch (which sets every named label's text
		// from the locale file, and finds no text for this one) shows the reasons in the new language
		private sealed class ProfileButtonsHintLabel : Label
		{
			private readonly Func<string> _textSource;

			public ProfileButtonsHintLabel(Func<string> textSource)
			{
				this._textSource = textSource;
			}

			public override string Text
			{
				// The base constructor reads the text before the source is set
				get => this._textSource != null ? this._textSource() : base.Text;
				set => base.Text = value;
			}
		}
	}
}
