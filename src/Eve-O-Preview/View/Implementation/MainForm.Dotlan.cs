using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// the Dotlan button as the settings window shows it. The Intel page's card "Dotlan button", under the intel button's, holds the
	// on/off box, the page box, a line that says what a press opens and what it needs, and a button that puts the window back where a
	// button never placed goes. The button's window is a second IntelButtonForm with its own face, made the first time it is shown and
	// kept until EVE-O closes; the presenter shows it only once EVE-O's message loop runs (MainFormPresenter.Dotlan.cs)
	public partial class MainForm
	{
		// The English name of each page, in the order of the box (DotlanTargets.Pages); the key is DotlanPageCombo.<the page's name>
		private static readonly Dictionary<DotlanPage, string> DotlanPageWords = new Dictionary<DotlanPage, string>
		{
			[DotlanPage.System] = "System page",
			[DotlanPage.RegionMap] = "Region map",
			[DotlanPage.Jumps] = "Map: jumps",
			[DotlanPage.ShipKills] = "Map: ship kills",
			[DotlanPage.PodKills] = "Map: pod kills",
			[DotlanPage.NpcKills] = "Map: NPC kills",
			[DotlanPage.NpcDelta] = "Map: NPC kill delta"
		};

		private bool _dotlanButtonEnabled;
		private DotlanPage _dotlanButtonPage;
		private IntelButtonForm _dotlanButtonWindow;
		private FlowLayoutPanel _dotlanPageRow;

		public GroupBox DotlanGroupBox { get; private set; }
		public CheckBox DotlanButtonCheckBox { get; private set; }
		public Label DotlanPageLabel { get; private set; }
		public ComboBox DotlanPageCombo { get; private set; }
		public Label DotlanButtonHintLabel { get; private set; }
		public Button DotlanButtonResetButton { get; private set; }

		public Action<bool> DotlanButtonEnabledChanged { get; set; }
		public Action<DotlanPage> DotlanButtonPageChanged { get; set; }
		public Action DotlanButtonPositionResetRequested { get; set; }
		public Action DotlanButtonPressed { get; set; }
		public Action<Point> DotlanButtonMoved { get; set; }

		// The button's window, or null while it was never shown
		internal IntelButtonForm DotlanButtonWindow => this._dotlanButtonWindow;

		// A choice of the page box: the page, shown as the locale's words for it
		internal sealed class DotlanPageChoice
		{
			public DotlanPageChoice(DotlanPage page, string text)
			{
				this.Page = page;
				this.Text = text;
			}

			public DotlanPage Page { get; }

			public string Text { get; }

			public override string ToString() => this.Text;
		}

		public bool DotlanButtonEnabled
		{
			get => this._dotlanButtonEnabled;
			set
			{
				this._dotlanButtonEnabled = value;
				if ((this.DotlanButtonCheckBox == null) || (this.DotlanButtonCheckBox.Checked == value))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.DotlanButtonCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public DotlanPage DotlanButtonPage
		{
			get => this._dotlanButtonPage;
			set
			{
				this._dotlanButtonPage = value;
				this.SelectDotlanPageChoice();
			}
		}

		// The card's box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void DotlanButtonEnabledEdited(bool value)
		{
			this.DotlanButtonEnabled = value;
			this.DotlanButtonEnabledChanged?.Invoke(value);
		}

		// The page box was changed, or its reset menu put the default back
		internal void DotlanButtonPageEdited(DotlanPage page)
		{
			this.DotlanButtonPage = page;
			this.DotlanButtonPageChanged?.Invoke(page);
		}

		// The words of a page in the window's language: the page box's choice, and the default the Reset menu and the tooltip name
		internal static string DotlanPageText(DotlanPage page)
		{
			string english = MainForm.DotlanPageWords.TryGetValue(page, out string word) ? word : page.ToString();
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.DotlanPageCombo.{page}", english);
		}

		internal static string DotlanButtonText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.DotlanButton.{key}", fallback);
		}

		// The card, built with the Intel page under the intel button's
		private GroupBox BuildDotlanButtonCard()
		{
			this.DotlanGroupBox = new GroupBox
			{
				Name = "DotlanGroupBox",
				Text = MainForm.IntelCardText("DotlanGroupBox", "Dotlan button"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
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

			this.DotlanButtonCheckBox = new CheckBox
			{
				Name = "DotlanButtonCheckBox",
				Text = MainForm.IntelCardText("DotlanButtonCheckBox", "Show the button that opens Dotlan for your system"),
				Checked = this._dotlanButtonEnabled,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.DotlanButtonCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.DotlanButtonEnabledEdited(this.DotlanButtonCheckBox.Checked);
				}
			};

			// The page: its label and its box on one row, the box under the label where the card's line has no room for both (FitDotlanPageRow)
			FlowLayoutPanel pageRow = new FlowLayoutPanel
			{
				Name = "DotlanPageRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0, 1, 0, 1)
			};
			this.DotlanPageLabel = new Label
			{
				Name = "DotlanPageLabel",
				Text = MainForm.IntelCardText("DotlanPageLabel", "Page:"),
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				Margin = new Padding(2, 5, 4, 1)
			};
			this.DotlanPageCombo = new ComboBox
			{
				Name = "DotlanPageCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Margin = new Padding(0, 1, 2, 1)
			};
			this.FillDotlanPageChoices();
			this.DotlanPageCombo.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressEvents && (this.DotlanPageCombo.SelectedItem is DotlanPageChoice choice))
				{
					this.DotlanButtonPageEdited(choice.Page);
				}
			};
			pageRow.Controls.Add(this.DotlanPageLabel);
			pageRow.Controls.Add(this.DotlanPageCombo);
			this._dotlanPageRow = pageRow;

			this.DotlanButtonHintLabel = new Label
			{
				Name = "DotlanButtonHintLabel",
				Text = MainForm.IntelCardText("DotlanButtonHintLabel",
					"A click opens Dotlan (evemaps.dotlan.net) in your browser for the system of the client last in front. It needs the game log's System name on for that character. A map page asks CCP's ESI once for the system's region; nothing else is sent."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 2)
			};

			this.DotlanButtonResetButton = new Button
			{
				Name = "DotlanButtonResetButton",
				Text = MainForm.IntelCardText("DotlanButtonResetButton", "Reset its position"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			this.DotlanButtonResetButton.Click += (s, e) => this.DotlanButtonPositionResetRequested?.Invoke();

			flow.Controls.Add(this.DotlanButtonCheckBox);
			flow.Controls.Add(pageRow);
			flow.Controls.Add(this.DotlanButtonHintLabel);
			flow.Controls.Add(this.DotlanButtonResetButton);
			this.DotlanGroupBox.Controls.Add(flow);
			return this.DotlanGroupBox;
		}

		// The page box's choices in the window's language, in DotlanTargets.Pages' order, the profile's page selected, and no change event
		// (the page did not change)
		private void FillDotlanPageChoices()
		{
			ComboBox box = this.DotlanPageCombo;
			if (box == null)
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				box.Items.Clear();
				foreach (DotlanPage page in DotlanTargets.Pages)
				{
					box.Items.Add(new DotlanPageChoice(page, MainForm.DotlanPageText(page)));
				}

				this.FitDotlanPageCombo();
				this.SelectDotlanPageChoice();
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The page row no wider than the card's line (UpdateIntelLayout): it wraps the box under its label, and the box is never wider than
		// the line. A long language at 150 % left the row and the box past the card's right edge (WindowWalkerTests, sv-SE and nl-NL)
		private void FitDotlanPageRow(int width)
		{
			Size max = new Size(width, 0);
			if (this._dotlanPageRow.MaximumSize != max)
			{
				this._dotlanPageRow.MaximumSize = max;
			}

			this.FitDotlanPageCombo();
		}

		// The box as wide as its longest words need (at least 160), with room for the drop-down arrow, as the icon box is, and no wider than
		// its row may be; its list keeps the whole words
		private void FitDotlanPageCombo()
		{
			ComboBox box = this.DotlanPageCombo;
			if ((box == null) || (box.Items.Count == 0))
			{
				return;
			}

			int widest = box.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), box.Font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
			int wanted = Math.Max(this.LogicalToDeviceUnits(160), widest + this.LogicalToDeviceUnits(30));
			int room = this._dotlanPageRow?.MaximumSize.Width ?? 0;
			int width = room > 0 ? Math.Min(wanted, Math.Max(1, room - box.Margin.Horizontal)) : wanted;
			if (box.Width != width)
			{
				box.Width = width;
			}

			if (box.DropDownWidth != wanted)
			{
				box.DropDownWidth = wanted;
			}
		}

		private void SelectDotlanPageChoice()
		{
			ComboBox box = this.DotlanPageCombo;
			if (box == null)
			{
				return;
			}

			int index = box.Items.Cast<DotlanPageChoice>().ToList().FindIndex(choice => choice.Page == this._dotlanButtonPage);
			if (box.SelectedIndex == index)
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				box.SelectedIndex = index;
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		private void InitDotlanButtonToolTips(ToolTip toolTip)
		{
			toolTip.SetToolTip(this.DotlanButtonCheckBox, MainForm.IntelCardText("DotlanButtonCheckBox.ToolTip",
				"A second small button, always on top, that you drag where you like. Click it to open Dotlan in your browser for the system your character in front is in. Default: Off"));
			toolTip.SetToolTip(this.DotlanPageCombo, MainForm.IntelCardText("DotlanPageCombo.ToolTip",
				"Which Dotlan page a click opens: the system's own page, or its region's map with the system marked, plain or with one of the map's overlays. Default: System page"));
			toolTip.SetToolTip(this.DotlanButtonResetButton, MainForm.IntelCardText("DotlanButtonResetButton.ToolTip",
				"Moves the button back to the top of the main monitor, for when it ends up off screen. Default: none"));
		}

		// Shown: made the first time, placed where the profile has it (moved onto the nearest monitor when it is on none; never placed, just
		// right of where the intel button starts), and shown without taking the foreground. Not shown: hidden, and kept for the next time
		public void SetDotlanButton(bool shown, Point location)
		{
			if (!shown)
			{
				this._dotlanButtonWindow?.Hide();
				return;
			}

			if (this._dotlanButtonWindow == null)
			{
				this._dotlanButtonWindow = new IntelButtonForm
				{
					DrawFace = MarkerIcon.DrawDotlanButton,
					Pressed = () => this.DotlanButtonPressed?.Invoke(),
					Moved = place => this.DotlanButtonMoved?.Invoke(place)
				};
				this.Disposed += (s, e) => this._dotlanButtonWindow?.Dispose();
			}

			this._dotlanButtonWindow.SetHint(MainForm.DotlanButtonText("Hint", "Dotlan: click to open the system of the client in front. Drag to move."));
			List<Rectangle> workAreas = Screen.AllScreens.Select(screen => screen.WorkingArea).ToList();
			Rectangle primary = Screen.PrimaryScreen?.WorkingArea ?? workAreas.FirstOrDefault();
			this._dotlanButtonWindow.Location = IntelButtonPlacement.Place(location, this._dotlanButtonWindow.Size, workAreas, primary, slot: 1);
			this._dotlanButtonWindow.Invalidate();
			if (!this._dotlanButtonWindow.Visible)
			{
				this._dotlanButtonWindow.Show();
			}
		}

		public void ShowDotlanMessage(DotlanOutcome outcome)
		{
			string text = MainForm.DotlanMessage(outcome);
			if (text != null)
			{
				this._dotlanButtonWindow?.ShowMessage(text);
			}
		}

		// The one line a press that opened nothing shows, in the settings window's language; null for a press that needs none
		internal static string DotlanMessage(DotlanOutcome outcome)
		{
			switch (outcome.Kind)
			{
				case DotlanOutcomeKind.NoSystem:
					return MainForm.DotlanRefusalMessage(outcome.Refusal);
				case DotlanOutcomeKind.UnknownSystem:
					return MainForm.DotlanButtonText("UnknownSystem", "ESI knows no region for this system; nothing was opened.");
				case DotlanOutcomeKind.Waiting:
					const string waiting = "ESI asks EVE-O to wait: try again in {0} s.";
					return LocalizationExtensions.Format(MainForm.DotlanButtonText("Waiting", waiting), waiting, outcome.WaitSeconds);
				case DotlanOutcomeKind.SiteError:
					const string error = "ESI answered with an error ({0}); nothing was opened.";
					return LocalizationExtensions.Format(MainForm.DotlanButtonText("SiteError", error), error, outcome.Status);
				case DotlanOutcomeKind.NoAnswer:
					return MainForm.DotlanButtonText("NoAnswer", "No answer from ESI; nothing was opened.");
				case DotlanOutcomeKind.NoLink:
					return MainForm.DotlanButtonText("NoLink", "That page is not on Dotlan; nothing was opened.");
				case DotlanOutcomeKind.Unavailable:
					return MainForm.DotlanButtonText("Unavailable", "This build for the test suite opens nothing.");
				default:
					return null;
			}
		}

		private static string DotlanRefusalMessage(DotlanRefusal refusal)
		{
			switch (refusal)
			{
				case DotlanRefusal.NoClient:
					return MainForm.DotlanButtonText("NoClient", "No EVE client has been in front yet, so there is no system to open.");
				case DotlanRefusal.FeatureOff:
					return MainForm.DotlanButtonText("FeatureOff", "No system: turn on the game log's System name for this character.");
				default:
					return MainForm.DotlanButtonText("NoName", "EVE-O knows no system for the client in front yet (it needs the game log's System name).");
			}
		}
	}
}
