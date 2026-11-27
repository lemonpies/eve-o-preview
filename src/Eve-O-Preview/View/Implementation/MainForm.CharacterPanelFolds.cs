using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's character part: its folding sections. A character's whole panel is taller than the page at its
	// default size, and no page scrolls there, so the overrides, the core mask and the saved places are a header button with a body under it,
	// closed until the player opens one, and the preview mode too since the row's tick boxes stand above it, its header naming the mode. The
	// not-shown list folds the same way by its own button (MainForm.CharacterPanelSections.cs). The column's flow keeps its scroll bar for
	// what the player opens past the page, never at the start
	public partial class MainForm
	{
		private sealed class CharacterPanelFold
		{
			public Button Header;
			public Control Body;
			public string TextKey;
			public string English;
			// The section's value the header names after its name, so a closed section still says it (the preview mode's), or null
			public Func<string> Value;
			// Whether the body is open is kept here: Visible answers false for every control of a window not shown yet
			public bool Open;
		}

		private readonly List<CharacterPanelFold> _characterFolds = new List<CharacterPanelFold>();

		// A header button for a body that is closed at first; clicking the button opens and closes it
		private Button NewCharacterPanelFold(string name, string textKey, string english, Control body, Func<string> value = null)
		{
			Button header = this.NewCharactersWindowButton(name, english);
			header.TextAlign = ContentAlignment.MiddleLeft;
			header.AutoEllipsis = true;
			header.Margin = new Padding(0, this.LogicalToDeviceUnits(8), 0, this.LogicalToDeviceUnits(4));
			body.Visible = false;
			CharacterPanelFold fold = new CharacterPanelFold { Header = header, Body = body, TextKey = textKey, English = english, Value = value };
			header.Click += (sender, e) =>
			{
				fold.Open = !fold.Open;
				fold.Body.Visible = fold.Open;
				this.RefreshCharacterFoldTexts();
				this.FitSettingsPanelWidths();
			};
			this._characterFolds.Add(fold);
			return header;
		}

		// The header's text is the section's name, with an arrow for whether it is open, and its value when it names one
		private void RefreshCharacterFoldTexts()
		{
			foreach (CharacterPanelFold fold in this._characterFolds)
			{
				string text = (fold.Open ? "▾ " : "▸ ") + this.CharactersText(fold.TextKey, fold.English);
				fold.Header.Text = (fold.Value == null) ? text : LocalizationExtensions.Format(this.CharactersText("FoldValueText", "{0}: {1}"), "{0}: {1}", text, fold.Value());
			}
		}

		// The headers as wide as the column, their long names cut short by an ellipsis
		private void FitCharacterFoldWidths(int inner)
		{
			foreach (CharacterPanelFold fold in this._characterFolds)
			{
				fold.Header.AutoSize = false;
				fold.Header.Size = new Size(inner, this.LogicalToDeviceUnits(26));
			}
		}
	}
}
