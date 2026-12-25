using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The four global hotkey rows of 01 General and of the setup wizard's Step 4, which draws them again (hk-list's hk-row#0 to #3): the lines
	/// under their key boxes (G30 a key Windows refused, G31 a mouse button the box refuses, G32 a key another EVE-O hotkey holds), and the
	/// boxes' and Keys… buttons' screen-reader names
	/// </summary>
	internal sealed class GlobalKeyLines
	{
		/// <summary>
		/// The room between a message line and the box above it, on every page and in every dialog; as much under the line where another box
		/// follows, so the line stands with its own box
		/// </summary>
		internal const float LineGap = 8f;

		private readonly Canvas _canvas;
		private readonly List<KeyRow> _keys = new List<KeyRow>();

		/// <summary>
		/// The rows' boxes and Keys… buttons in the order of ViewHotkeyList, each row's line (lineOf, by the row's key) put hidden after the row
		/// (G30: LineGap under the box, in the row's own column)
		/// </summary>
		internal GlobalKeyLines(Canvas canvas, PageFromData.Built built, KeyBoxElement[] boxes, ButtonElement[] keysButtons, Func<string, ElementData> lineOf)
		{
			this._canvas = canvas;
			for (int i = 0; i < boxes.Length; i++)
			{
				ViewHotkeyList list = (ViewHotkeyList)i;
				string rowKey = "hk-row#" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
				Element attached = PageFromData.Attach(canvas, built, lineOf(rowKey), "hk-list", rowKey);
				attached.Visible = false;
				// the box is named for a screen reader by its label (README 6), its Keys… button by the title of the window it opens (D6), so a
				// screen reader tells the four rows' buttons apart
				boxes[i].ScreenReaderName = GeneralPage.LabelIn(list, canvas.Language);
				keysButtons[i].ScreenReaderName = KeysWindow.TitleOf(list, null, canvas.Language);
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
				boxes[i].Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(row.List, ProfilesPage.Row(GeneralPage.MouseRow, canvas.Language));
			}
		}

		/// <summary>The line as 01 draws it under a refused key box (hk-err-row).</summary>
		internal static ElementData Drawn => GeneralPage.Data.View("page-dark-930-560-px").Elements.First(e => e.Key == "hk-err-row");

		/// <summary>The margins of a line put in a column after one of its boxes, whatever the column's own gap and the box's margin: LineGap above and under it.</summary>
		internal static float[] MarginsAfter(ElementData box, ElementData column)
		{
			float gap = column.Gap?[0] ?? 0f;
			return new[] { GlobalKeyLines.LineGap - gap - box.MarginAt(2), 0f, GlobalKeyLines.LineGap - gap, 0f };
		}

		/// <summary>A line came, went or took another text.</summary>
		internal Action Changed { get; set; }

		/// <summary>The key box of a global list.</summary>
		internal KeyBoxElement KeyBoxOf(ViewHotkeyList list) => this._keys[(int)list].Key;

		/// <summary>A key refused at its capture: the reason line under the box, until a capture starts on it or ClearRefusals.</summary>
		internal void ShowRefusal(ViewHotkeyList list, string text)
		{
			KeyRow row = this._keys[(int)list];
			row.Refusal = text;
			this.ShowLine(row);
		}

		/// <summary>Every capture refusal line goes; a held key's line stays while it is held.</summary>
		internal void ClearRefusals()
		{
			foreach (KeyRow row in this._keys)
			{
				row.Refusal = null;
				this.ShowLine(row);
			}
		}

		/// <summary>
		/// The lists whose first key another program holds: each box takes the refused look, and its line shows the reason while no capture
		/// refusal shows there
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

		// A row's line: its capture refusal, else its held key's reason, else hidden
		private void ShowLine(KeyRow row)
		{
			string text = row.Refusal ?? (row.Held ? ProfilesPage.Row(GeneralPage.HeldRow, this._canvas.Language, HotkeyDisplay.Format(row.Key.Hotkey)) : null);
			bool changed = text != row.Shown;
			if (text != null && changed)
			{
				this._canvas.SetNodeText(row.Line.Children[0].Name, text);
			}

			row.Shown = text;
			row.Line.Visible = text != null;
			if (changed)
			{
				this.Changed?.Invoke();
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
