using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard's Step 4's own rules (the hand half of page_code_gen.py's SetupWizardSwitchingPage, README 9.15): the two choice cards
	/// are Minimize inactive clients on and off, the Prewarm box under the first greyed while the second is chosen (W20); Also raise for next
	/// in cycle greyed while Raise CPU priority of active client is off (W21), Keep the clients stacked while the first card is chosen (01's
	/// G5); the four key boxes' lines under them, as 01 shows them (GlobalKeyLines). The values are 01 General's own (the settings window
	/// shows them)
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
		private GlobalKeyLines _keys;

		/// <summary>The step's body: a scroll box in the wizard, which scrolls only where the window has no more room to grow (InWizard).</summary>
		internal const string Body = "wiz-body";

		/// <summary>
		/// The step as the wizard shows it: its body can scroll past the ceiling, for the lines under its four key boxes (all at once they need
		/// more than 672 px in some languages); until SetupWizardWindow.FitHeight asks for that, the window grows for them
		/// </summary>
		internal static SetupWizardSwitchingPage InWizard(Canvas canvas)
		{
			ViewData view = ViewStates.Copy(SetupWizardSwitchingPage.Data.View("wizard-4"));
			view.Elements.First(e => e.Key == Body).ScrollPastCeiling = true;
			SetupWizardSwitchingPage page = SetupWizardSwitchingPage.Build(canvas, view);
			canvas.ScrollPastCeiling(Body, false);
			return page;
		}

		/// <summary>A line under a key box came, went or took another text.</summary>
		internal Action LinesChanged
		{
			get => this._keys.Changed;
			set => this._keys.Changed = value;
		}

		/// <summary>A key refused at its capture: the reason line under its box, as on 01 (GlobalKeyLines.ShowRefusal).</summary>
		internal void ShowRefusal(ViewHotkeyList list, string text) => this._keys.ShowRefusal(list, text);

		/// <summary>The lists whose first key another program holds: their boxes' refused look and lines, as on 01 (GlobalKeyLines.SetHeld).</summary>
		internal void SetHeld(IReadOnlyCollection<ViewHotkeyList> held) => this._keys.SetHeld(held);

		/// <summary>The text of the line under a list's key box shown now, or null.</summary>
		internal string LineShown(ViewHotkeyList list) => this._keys.LineShown(list);

		/// <summary>The values the settings window keeps, shown without raising the step's Actions; the greyed rules follow.</summary>
		internal void ShowValues(bool minimizeInactive, bool prewarm, bool keepStacked, bool lazyMinimize, bool raiseActive, bool raiseNext, bool raiseEveO,
			Keys[] globalHotkeys, bool contextualDisable, bool caretDisable, bool switchKeysWithHeldModifiers)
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
				this._switchKeysWithHeldModifiersCheckBox.Checked = switchKeysWithHeldModifiers;
			});
			this.ShowStates();
		}

		// The greyed rules (W20, W21, and 01's G5; Minimize after switching with Prewarm), and the chosen card in the chosen look
		private void ShowStates()
		{
			this._prewarmCheckBox.Enabled = this._minimizeRadio.Selected;
			this._lazyMinimizeCheckBox.Enabled = this._minimizeRadio.Selected;
			this._keepStackedCheckBox.Enabled = !this._minimizeRadio.Selected;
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

			// the two radios stand in two choice cards, so the engine makes each a group of its own (its parent box): one group here, so the one
			// chosen unselects the other, the arrow keys go between them and they are one Tab stop
			this._keepOpenRadio.Group = this._minimizeRadio.Group;
			this._minimizeRadio.SelectedChanged += (sender, e) => this.ShowStates();
			this._keepOpenRadio.SelectedChanged += (sender, e) => this.ShowStates();
			this._raiseActiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();

			// the four key boxes and Keys… buttons named, and the boxes' lines put under their rows, as the General page's own
			this._keys = new GlobalKeyLines(this.Canvas, this.Built,
				new[] { this._minimizeAllHotkeyKeyBox, this._refreshAllHotkeyKeyBox, this._hideAllPreviewsHotkeyKeyBox, this._toggleHotkeysHotkeyKeyBox },
				new[] { this._minimizeAllKeysButton, this._refreshAllKeysButton, this._hideAllPreviewsKeysButton, this._toggleHotkeysKeysButton }, this.LineOf);
		}

		// 01's line for a row of this step: as wide as the row, its text starting under the row's key box (01's label column is narrower) where the
		// language's layout puts that: in a wider card the row's label takes the room before the box
		private ElementData LineOf(string row)
		{
			ElementData field = this.View.Elements.First(e => e.Key == row);
			Dictionary<string, RectangleF> laid = this.Canvas.LayoutResult.Bounds;
			return CycleGroupsPage.LineIn(GlobalKeyLines.Drawn, field, laid[field.Children.First(c => c.Kind == nameof(ElementKind.KeyBox)).Name].X - laid[field.Name].X);
		}
	}
}
