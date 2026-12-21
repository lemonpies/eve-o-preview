using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard's Step 4's own rules (the hand half of page_code_gen.py's SetupWizardSwitchingPage, README 9.15): the two choice cards
	/// are Minimize inactive clients on and off, the Prewarm box under the first greyed while the second is chosen (W20); Also raise for next
	/// in cycle greyed while Raise CPU priority of active client is off (W21). The values are 01 General's own (the settings window shows them)
	/// </summary>
	internal sealed partial class SetupWizardSwitchingPage
	{
		// The two choice cards round the radios, and their looks as wizard-4 draws them: the chosen one's (.opt-box.sel) and the other's
		internal const string MinimizeCard = "opt-box#0";
		internal const string KeepOpenCard = "opt-box#1";

		private BoxElement _minimizeCard;
		private BoxElement _keepOpenCard;
		private (Token? Fill, Token? Border) _chosenLook;
		private (Token? Fill, Token? Border) _otherLook;

		/// <summary>The values the settings window keeps, shown without raising the step's Actions; the greyed rules follow.</summary>
		internal void ShowValues(bool minimizeInactive, bool prewarm, bool keepStacked, bool lazyMinimize, bool raiseActive, bool raiseNext, bool raiseEveO,
			Keys[] globalHotkeys, bool contextualDisable, bool caretDisable)
		{
			this.Quietly(() =>
			{
				this._minimizeRadio.Selected = minimizeInactive;
				this._keepOpenRadio.Selected = !minimizeInactive;
				this._prewarmCheckBox.Checked = prewarm;
				this._keepStackedCheckBox.Checked = keepStacked;
				this._lazyMinimizeCheckBox.Checked = lazyMinimize;
				this._raiseActiveCheckBox.Checked = raiseActive;
				this._raiseNextCheckBox.Checked = raiseNext;
				this._raiseEveOCheckBox.Checked = raiseEveO;
				this._minimizeAllHotkeyKeyBox.Hotkey = globalHotkeys[(int)ViewHotkeyList.MinimizeAll];
				this._refreshAllHotkeyKeyBox.Hotkey = globalHotkeys[(int)ViewHotkeyList.RefreshAll];
				this._hideAllPreviewsHotkeyKeyBox.Hotkey = globalHotkeys[(int)ViewHotkeyList.HideAllPreviews];
				this._toggleHotkeysHotkeyKeyBox.Hotkey = globalHotkeys[(int)ViewHotkeyList.ToggleHotkeys];
				this._contextualDisableCheckBox.Checked = contextualDisable;
				this._caretDisableCheckBox.Checked = caretDisable;
			});
			this.ShowStates();
		}

		// The greyed rules (W20, W21), and the chosen card in the chosen look
		private void ShowStates()
		{
			this._prewarmCheckBox.Enabled = this._minimizeRadio.Selected;
			this._raiseNextCheckBox.Enabled = this._raiseActiveCheckBox.Checked;
			(this._minimizeCard.Fill, this._minimizeCard.Border) = this._minimizeRadio.Selected ? this._chosenLook : this._otherLook;
			(this._keepOpenCard.Fill, this._keepOpenCard.Border) = this._keepOpenRadio.Selected ? this._chosenLook : this._otherLook;
			this.Canvas.Invalidate();
		}

		private partial void Bound()
		{
			// the looks as drawn: the card wizard-4 draws selected gives the chosen look, the other the other look
			this._minimizeCard = (BoxElement)this.Built.Elements[MinimizeCard];
			this._keepOpenCard = (BoxElement)this.Built.Elements[KeepOpenCard];
			bool minimizeDrawnChosen = this.View.Elements.First(e => e.Key == MinimizeCard).State == nameof(ElementStates.Selected);
			BoxElement chosen = minimizeDrawnChosen ? this._minimizeCard : this._keepOpenCard;
			BoxElement other = minimizeDrawnChosen ? this._keepOpenCard : this._minimizeCard;
			this._chosenLook = (chosen.Fill, chosen.Border);
			this._otherLook = (other.Fill, other.Border);

			// the two radios stand in two choice cards, so the engine makes each a group of its own (its parent box): the one chosen unselects
			// the other, as one group would (an unselected radio raises nothing)
			this._minimizeRadio.SelectedChanged += (sender, e) =>
			{
				this._keepOpenRadio.Selected = false;
				this.ShowStates();
			};
			this._keepOpenRadio.SelectedChanged += (sender, e) =>
			{
				this._minimizeRadio.Selected = false;
				this.ShowStates();
			};
			this._raiseActiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();

			// the four key boxes named for a screen reader by the labels beside them, 01's rows, as the General page names its own (README 6)
			KeyBoxElement[] boxes = { this._minimizeAllHotkeyKeyBox, this._refreshAllHotkeyKeyBox, this._hideAllPreviewsHotkeyKeyBox, this._toggleHotkeysHotkeyKeyBox };
			for (int i = 0; i < boxes.Length; i++)
			{
				boxes[i].ScreenReaderName = GeneralPage.LabelIn((ViewHotkeyList)i, this.Canvas.Language);
			}
		}
	}
}
