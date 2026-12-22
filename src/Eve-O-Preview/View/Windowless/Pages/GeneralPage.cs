using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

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

		private readonly List<KeyRow> _keys = new List<KeyRow>();

		/// <summary>A line came, went or took another text.</summary>
		internal Action LinesChanged { get; set; }

		/// <summary>An approved row in the canvas's language, its slots filled (ProfilesPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return ProfilesPage.Row(key, this.Canvas.Language, args);
		}

		/// <summary>The label row's text of a global list in the canvas's language (the row beside its key box).</summary>
		internal string LabelOf(ViewHotkeyList list)
		{
			return GeneralPage.LabelIn(list, this.Canvas.Language);
		}

		/// <summary>The label row's text of a global list in a language (the setup wizard's Step 4 draws the same rows beside its key boxes).</summary>
		internal static string LabelIn(ViewHotkeyList list, string language)
		{
			return ProfilesPage.Row(GeneralPage.LabelRows[(int)list], language);
		}

		/// <summary>The key box of a global list.</summary>
		internal KeyBoxElement KeyBoxOf(ViewHotkeyList list)
		{
			return this._keys[(int)list].Key;
		}

		/// <summary>
		/// The greyed rules (the old page's, kept: G5, G7, G10): Keep the clients stacked is greyed while Minimize inactive clients is on, Prewarm
		/// while it is off, Also raise for next in cycle while Raise CPU priority of active client is off
		/// </summary>
		internal void ShowStates()
		{
			this.KeepStackedEnabled = !this.MinimizeInactiveValue;
			this.PrewarmEnabled = this.MinimizeInactiveValue;
			this.RaiseNextEnabled = this.RaiseActiveValue;
		}

		/// <summary>
		/// A key refused at its capture (G32 another EVE-O hotkey holds it): the reason line under the box, which keeps its old key. It stays until
		/// a capture starts on the box, the page is left or the profile switches (ClearRefusals)
		/// </summary>
		internal void ShowRefusal(ViewHotkeyList list, string text)
		{
			KeyRow row = this._keys[(int)list];
			row.Refusal = text;
			this.ShowLine(row);
		}

		/// <summary>Every capture refusal line goes (the page left, the profile switched); a held key's line stays while it is held.</summary>
		internal void ClearRefusals()
		{
			foreach (KeyRow row in this._keys)
			{
				row.Refusal = null;
				this.ShowLine(row);
			}
		}

		/// <summary>
		/// The lists whose first key another program holds at the last registration (G30): each box takes the refused look, and its line shows
		/// the reason under it while no capture refusal shows there
		/// </summary>
		internal void SetHeld(IReadOnlyCollection<ViewHotkeyList> held)
		{
			foreach (KeyRow row in this._keys)
			{
				row.Held = held.Contains(row.List);
				row.Key.Refused = row.Held;
				this.ShowLine(row);
			}
		}

		/// <summary>The text of the line under a list's key box shown now, or null.</summary>
		internal string LineShown(ViewHotkeyList list)
		{
			KeyRow row = this._keys[(int)list];
			return row.Line.Visible ? row.Shown : null;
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
			KeyBoxElement[] boxes = { this._minimizeAllHotkeyKeyBox, this._refreshAllHotkeyKeyBox, this._hideAllPreviewsHotkeyKeyBox, this._toggleHotkeysHotkeyKeyBox };
			ButtonElement[] keysButtons = { this._minimizeAllKeysButton, this._refreshAllKeysButton, this._hideAllPreviewsKeysButton, this._toggleHotkeysKeysButton };
			ElementData line = GeneralPage.Data.View("page-dark-930-560-px").Elements.First(e => e.Key == "hk-err-row");
			for (int i = 0; i < boxes.Length; i++)
			{
				ViewHotkeyList list = (ViewHotkeyList)i;
				// a row's line is put hidden after the row (G30: 4 px under the box, in the row's own column); the box is named for a screen
				// reader by its label (README 6)
				Element attached = PageFromData.Attach(this.Canvas, this.Built, line, "hk-list", "hk-row#" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
				attached.Visible = false;
				boxes[i].ScreenReaderName = this.LabelOf(list);
				// its Keys… button by the title of the window it opens (D6), so a screen reader tells the four rows' buttons apart
				keysButtons[i].ScreenReaderName = KeysWindow.TitleOf(list, null, this.Canvas.Language);
				KeyRow row = new KeyRow(list, boxes[i], attached);
				this._keys.Add(row);
				EventHandler dropRefusal = (sender, e) =>
				{
					if (row.Refusal != null)
					{
						row.Refusal = null;
						this.ShowLine(row);
					}
				};
				boxes[i].Box.CaptureStarted += dropRefusal;
				boxes[i].KeyTaken += dropRefusal;
				boxes[i].Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(row.List, this.Row(GeneralPage.MouseRow));
			}

			this._minimizeInactiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			this._raiseActiveCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			this.ShowStates();
		}

		// A row's line: its capture refusal, else its held key's reason, else hidden
		private void ShowLine(KeyRow row)
		{
			string text = row.Refusal ?? (row.Held ? this.Row(GeneralPage.HeldRow, HotkeyDisplay.Format(row.Key.Hotkey)) : null);
			bool changed = text != row.Shown;
			if (text != null && changed)
			{
				this.Canvas.SetNodeText(row.Line.Children[0].Name, text);
			}

			row.Shown = text;
			row.Line.Visible = text != null;
			if (changed)
			{
				this.LinesChanged?.Invoke();
			}
		}

		// A key box, its line and whether another program holds its key or its refusal shows
		private sealed class KeyRow
		{
			internal KeyRow(ViewHotkeyList list, KeyBoxElement key, Element line)
			{
				this.List = list;
				this.Key = key;
				this.Line = line;
			}

			internal ViewHotkeyList List { get; }

			internal KeyBoxElement Key { get; }

			internal Element Line { get; }

			internal bool Held { get; set; }

			internal string Refusal { get; set; }

			internal string Shown { get; set; }
		}
	}
}
