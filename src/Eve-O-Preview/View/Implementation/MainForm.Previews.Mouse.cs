using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Previews" page: the card "Mouse on previews" ("There is no guidance telling people they can Shift+Click preview to exclude them not any of the other key+click combinations on previews"). One
	// line names the three gestures a player needs first (a click, Shift + click, a right-button drag) and "Mouse action list…" opens the list of every gesture (MouseActionsForm). (walkthrough item 7: the
	// old "All mouse actions…" read as a settings page): the button is named for what it opens, a reference list. The window stays reachable from the main window after setup, from this card and through
	// the settings search; the setup wizard's Done screen already names the three main gestures. The list is a window and not a card of its own: eight gestures with what each does take two or three lines
	// each in the longer languages, more than the page has left at the default size and at 150 % (plan 3.11 rule 10: no page scrolls), and a list on demand is made when it is opened and gone when it
	// closes (plan 9.2 rules 1 and 8), as the Setup page's "Preferences and look…" window is. The settings search finds the button (SettingControls.HelpEntries)
	public partial class MainForm
	{
		public GroupBox MouseGroupBox { get; private set; }
		public Label MouseGesturesLabel { get; private set; }
		public Button MouseActionsButton { get; private set; }

		private void BuildMouseCard(FlowLayoutPanel column)
		{
			string prefix = $"{this.Name}.ContentTabControl.ThumbnailTabPage.";
			this.MouseGroupBox = new GroupBox
			{
				Name = "MouseGroupBox",
				Text = LocalizationExtensions.GetString(prefix + "MouseGroupBox", "Mouse on previews"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Body text, not a grey hint: the line is the guidance itself, not a description of the button under it
			this.MouseGesturesLabel = new Label
			{
				Name = "MouseGesturesLabel",
				Text = LocalizationExtensions.GetString(prefix + "MouseGesturesLabel",
					"Click: brings that client to the front. Shift + click: leaves the client out of cycling, or takes it back in. Right-button drag: moves the preview."),
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 4)
			};

			// 26 px high and as wide as its text, as the Setup page's launcher buttons
			this.MouseActionsButton = new Button
			{
				Name = "MouseActionsButton",
				Text = LocalizationExtensions.GetString(prefix + "MouseActionsButton", "Mouse action list…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 2)
			};
			this.MouseActionsButton.Click += (sender, e) => this.ShowMouseActionsWindow();
			this._previewsToolTip.SetToolTip(this.MouseActionsButton, LocalizationExtensions.GetString(prefix + "MouseActionsButton.ToolTip",
				"Opens the list of what the mouse does on a preview: a click, Ctrl + click, Shift + click, Ctrl + Shift + click, the drags with the right button or both buttons, and the pointer over it"));

			flow.Controls.Add(this.MouseGesturesLabel);
			flow.Controls.Add(this.MouseActionsButton);
			this.MouseGroupBox.Controls.Add(flow);
			column.Controls.Add(this.MouseGroupBox);
		}

		// Wraps the card's line inside the card's widest line instead of widening it (the width itself: FitAndBalanceCards)
		private void UpdateMouseCard(int contentW)
		{
			this.UpdateHintLabel(this.MouseGesturesLabel, contentW);
		}

		// The window as the button makes it: built in the settings window's look
		internal MouseActionsForm BuildMouseActionsWindow()
		{
			MouseActionsForm window = new MouseActionsForm(this);
			this.ThemeSettingsPopup(window);
			return window;
		}

		// "Mouse action list…" was clicked: the list, modal over the settings window until it is closed, then disposed. A test answers it
		// through ModalDialogSeam and nothing is shown
		internal void ShowMouseActionsWindow()
		{
			this.RunPopup(this.BuildMouseActionsWindow(), null, null);
		}
	}
}
