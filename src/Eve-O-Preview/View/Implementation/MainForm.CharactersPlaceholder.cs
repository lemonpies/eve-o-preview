using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, part 6: with no characters at all, the page shows one greyed row as text (what a row looks like) and a
	// line on how characters arrive (plan A5). Nothing is recorded for it: it is two labels above the grid, not a row, so it can't
	// be selected, edited or saved. It is hidden once a row exists and shown again when the last one goes.
	public partial class MainForm
	{
		private Panel _charactersPlaceholderPanel;
		private Label _charactersPlaceholderRowLabel;
		private Label _charactersPlaceholderHintLabel;

		public Panel CharactersPlaceholderPanel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersPlaceholderPanel;
			}
		}

		public Label CharactersPlaceholderRowLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersPlaceholderRowLabel;
			}
		}

		public Label CharactersPlaceholderHintLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersPlaceholderHintLabel;
			}
		}

		private Panel BuildCharactersPlaceholder()
		{
			this._charactersPlaceholderRowLabel = new Label
			{
				Name = "CharactersPlaceholderRowLabel",
				Dock = DockStyle.Top,
				AutoSize = false,
				AutoEllipsis = true,
				Height = this.LogicalToDeviceUnits(24),
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = new Padding(4, 0, 0, 0),
				ForeColor = SystemColors.GrayText,
				Font = new Font(this.Font, FontStyle.Italic)
			};
			this._charactersPlaceholderHintLabel = new Label
			{
				Name = "CharactersPlaceholderHintLabel",
				Dock = DockStyle.Top,
				AutoSize = false,
				Height = this.LogicalToDeviceUnits(40),
				TextAlign = ContentAlignment.TopLeft,
				Padding = new Padding(4, 2, 0, 0),
				ForeColor = SystemColors.GrayText
			};
			this._charactersPlaceholderPanel = new Panel
			{
				Name = "CharactersPlaceholderPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(68),
				Visible = false
			};
			this._charactersPlaceholderPanel.Controls.Add(this._charactersPlaceholderHintLabel);
			this._charactersPlaceholderPanel.Controls.Add(this._charactersPlaceholderRowLabel);
			return this._charactersPlaceholderPanel;
		}

		private void RefreshCharactersPlaceholderTexts()
		{
			this._charactersPlaceholderRowLabel.Text = this.CharactersText("PlaceholderRow",
				"EVE - Example Pilot      Show name: yes      Label: Main      Hotkey: F5      Cycle group 1: #1");
			this._charactersPlaceholderHintLabel.Text = this.CharactersText("PlaceholderHint",
				"No characters yet. A character gets a row here when its client opens, or when you add or import one with the buttons above.");
		}

		// Shown while the rows the presenter pushed are none (the filter and the Show choice don't count: a filter that hides every row is not "no characters")
		private void UpdateCharactersPlaceholder()
		{
			this._charactersPlaceholderPanel.Visible = this._characterRows.Count == 0;
		}
	}
}
