using System;
using System.Collections.Generic;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 01 General page's own rules (the hand half of page_code_gen.py's GeneralPage, README 9.15): the three greyed rules of the Switching
	/// and Performance card (G5, G7, G10), the four key boxes' lines under them (G30 a key Windows refused, G31 a mouse button the box refuses,
	/// G32 a key another EVE-O hotkey holds), the rows' screen-reader names and the settings-search hit. The page keeps no setting: the window
	/// shows its values (the Value and Enabled members the generator writes) and hands the edits on as the window's own
	/// </summary>
	internal sealed partial class GeneralPage
	{
		// The rows of the lines under a key box: a key Windows refused (D44's family: 05 shares it), and a mouse button the box refuses
		internal const string HeldRow = "d73c85b6a1";
		internal const string MouseRow = "fedf310e14";

		// The four hotkey rows' labels, in the order of ViewHotkeyList (MinimizeAll, RefreshAll, HideAllPreviews, ToggleHotkeys; G18)
		internal static readonly string[] LabelRows = { "d5203c1894", "7cde0bb601", "9015c67f4b", "938a77d74b" };

		private GlobalKeyLines _keys;

		/// <summary>A line came, went or took another text.</summary>
		internal Action LinesChanged
		{
			get => this._keys.Changed;
			set => this._keys.Changed = value;
		}

		/// <summary>An approved row in the canvas's language, its slots filled (ProfilesPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return ProfilesPage.Row(key, this.Canvas.Language, args);
		}

		/// <summary>The label row's text of a global list in a language (the setup wizard's Step 4 draws the same rows beside its key boxes).</summary>
		internal static string LabelIn(ViewHotkeyList list, string language)
		{
			return ProfilesPage.Row(GeneralPage.LabelRows[(int)list], language);
		}

		/// <summary>The key box of a global list.</summary>
		internal KeyBoxElement KeyBoxOf(ViewHotkeyList list)
		{
			return this._keys.KeyBoxOf(list);
		}

		/// <summary>
		/// The greyed rules (the old page's, kept: G5, G7, G10): Keep the clients stacked is greyed while Minimize inactive clients is on, Prewarm
		/// and Minimize after switching while it is off, Also raise for next in cycle while Raise CPU priority of active client is off
		/// </summary>
		internal void ShowStates()
		{
			this.KeepStackedEnabled = !this.MinimizeInactiveValue;
			this.PrewarmEnabled = this.MinimizeInactiveValue;
			this.LazyMinimizeEnabled = this.MinimizeInactiveValue;
			this.RaiseNextEnabled = this.RaiseActiveValue;
		}

		/// <summary>
		/// A key refused at its capture (G32 another EVE-O hotkey holds it): the reason line under the box, which keeps its old key. It stays until
		/// a capture starts on the box, the page is left or the profile switches (ClearRefusals)
		/// </summary>
		internal void ShowRefusal(ViewHotkeyList list, string text)
		{
			this._keys.ShowRefusal(list, text);
		}

		/// <summary>Every capture refusal line goes (the page left, the profile switched); a held key's line stays while it is held.</summary>
		internal void ClearRefusals()
		{
			this._keys.ClearRefusals();
		}

		/// <summary>
		/// The lists whose first key another program holds at the last registration (G30): each box takes the refused look, and its line shows
		/// the reason under it while no capture refusal shows there
		/// </summary>
		internal void SetHeld(IReadOnlyCollection<ViewHotkeyList> held)
		{
			this._keys.SetHeld(held);
		}

		/// <summary>The text of the line under a list's key box shown now, or null.</summary>
		internal string LineShown(ViewHotkeyList list)
		{
			return this._keys.LineShown(list);
		}

		/// <summary>A settings-search hit: the control of the setting takes the keyboard focus.</summary>
		internal void FocusSearchHit(string controlName)
		{
			Element hit = this.Built.Elements.TryGetValue(controlName, out Element found) ? found : null;
			if (hit != null)
			{
				this.Canvas.FocusElement(hit);
			}
		}

		private partial void Bound()
		{
			this._keys = new GlobalKeyLines(this.Canvas, this.Built,
				new[] { this._minimizeAllHotkeyKeyBox, this._refreshAllHotkeyKeyBox, this._hideAllPreviewsHotkeyKeyBox, this._toggleHotkeysHotkeyKeyBox },
				new[] { this._minimizeAllKeysButton, this._refreshAllKeysButton, this._hideAllPreviewsKeysButton, this._toggleHotkeysKeysButton }, row => GlobalKeyLines.Drawn);

			this._minimizeInactiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			this._raiseActiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			this.ShowStates();
		}
	}
}
