using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Which events…" window of the game log (game-log design 4.1), which the Overlay page's card opens: the language
	// note, one tick box per feature with what the reader matched for it, the icon row's corner and size, the counts that show a wrong folder
	// or a client in another language, and the folder override. The window is made when a button is clicked and disposed when it closes (plan
	// 9.2 rule 1), so it holds no state: the main window keeps the values (MainForm.GameLog.cs) and the window shows them
	internal sealed class GameLogEventsForm : SettingsPopup
	{
		private sealed class FeatureRow
		{
			// feature is null for a box that is no feature of the hub (the colour bleed): it has no count of matched lines
			public FeatureRow(GameLogFeature? feature, string name, string english, string tip, Func<GameLogChoices, bool> get, Action<GameLogChoices, bool> set, bool statusEffect = false)
			{
				this.Feature = feature;
				this.Name = name;
				this.English = english;
				this.Tip = tip;
				this.Get = get;
				this.Set = set;
				this.StatusEffect = statusEffect;
			}

			public GameLogFeature? Feature { get; }
			// The row belongs to the "Status effects" block
			public bool StatusEffect { get; }
			public string Name { get; }
			public string English { get; }
			public string Tip { get; }
			public Func<GameLogChoices, bool> Get { get; }
			public Action<GameLogChoices, bool> Set { get; }
			public CheckBox Box { get; set; }
			public Label Count { get; set; }
		}

		// The corners the row can sit in (OverlayLayout.IconRow): a choice of the box each
		private static readonly ZoomAnchor[] Corners = { ZoomAnchor.NW, ZoomAnchor.NE, ZoomAnchor.SW, ZoomAnchor.SE };

		private readonly MainForm _owner;
		private readonly ToolTip _toolTip;
		private readonly List<FeatureRow> _features;
		// Above zero while the controls are filled from the main window's values: their events then report nothing
		private int _filling;

		public GameLogEventsForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._toolTip = FormToolTips.For(this);
			this._filling = 1;
			this.Name = "GameLogEventsForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));
			this._features = GameLogEventsForm.NewFeatureRows();

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "GameLogEventsRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.NoteLabel = new Label
			{
				Name = "GameLogNoteLabel",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				MaximumSize = new Size(this.U(340), 0),
				Margin = new Padding(0, 0, 0, this.U(10))
			};
			root.Controls.Add(this.NoteLabel);
			root.Controls.Add(this.BuildFeatures());
			root.Controls.Add(this.BuildIconRow());
			root.Controls.Add(this.BuildCounts());
			root.Controls.Add(this.BuildFolder());
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.PerformLayout();
			this._filling = 0;
			this.ShowValues();
			this.ShowReport();
		}

		public Label NoteLabel { get; private set; }
		public Label FeaturesHeaderLabel { get; private set; }
		public Label MatchedHeaderLabel { get; private set; }
		public Label StatusEffectsHeaderLabel { get; private set; }
		public Label StatusMatchedHeaderLabel { get; private set; }
		public Label IconAnchorLabel { get; private set; }
		public ComboBox IconAnchorCombo { get; private set; }
		public Label IconSizeLabel { get; private set; }
		public NumericUpDown IconSizeNumeric { get; private set; }
		public Label FolderFoundLabel { get; private set; }
		public Label RecentFilesLabel { get; private set; }
		public Label NoClientLabel { get; private set; }
		public Label LinesReadLabel { get; private set; }
		public Label FolderLabel { get; private set; }
		public TextBox FolderTextBox { get; private set; }
		public Label FolderHintLabel { get; private set; }
		public Button CloseButton { get; private set; }

		// The tick box of a feature
		public CheckBox FeatureBox(GameLogFeature feature)
		{
			return this._features.Single(row => row.Feature == feature).Box;
		}

		// The tick box of the colour bleed, which is no feature of the hub
		public CheckBox StatusBleedBox => this._features.Single(row => row.Feature == null).Box;

		// What the reader matched for a feature, as the window shows it
		public string MatchedText(GameLogFeature feature)
		{
			return this._features.Single(row => row.Feature == feature).Count.Text;
		}

		// In the order of design 4.1
		private static List<FeatureRow> NewFeatureRows()
		{
			return new List<FeatureRow>
			{
				new FeatureRow(GameLogFeature.SystemName, "GameLogSystemNameCheckBox", "System name", "The system name on the preview comes from the game log as well as from outside tools; the newest wins. Default: On",
					c => c.SystemName, (c, on) => c.SystemName = on),
				new FeatureRow(GameLogFeature.Disconnected, "GameLogDisconnectedCheckBox", "Disconnected", "A marker while the client has lost its connection to the server. Default: On",
					c => c.Disconnected, (c, on) => c.Disconnected = on),
				new FeatureRow(GameLogFeature.Decloak, "GameLogDecloakCheckBox", "Decloak", "A marker and the alert border when something near the client decloaks it. Default: On",
					c => c.Decloak, (c, on) => c.Decloak = on),
				new FeatureRow(GameLogFeature.AutopilotArrived, "GameLogAutopilotArrivedCheckBox", "Autopilot arrived", "A marker when the autopilot reaches its waypoint. Default: On",
					c => c.AutopilotArrived, (c, on) => c.AutopilotArrived = on),
				new FeatureRow(GameLogFeature.OutOfAmmo, "GameLogOutOfAmmoCheckBox", "Out of ammo", "A marker when a module runs out of charges; a normal reload gives none. Default: On",
					c => c.OutOfAmmo, (c, on) => c.OutOfAmmo = on),
				new FeatureRow(GameLogFeature.Invites, "GameLogInvitesCheckBox", "Invites", "A marker for a fleet or conversation invite. It never says who asked. Default: On",
					c => c.Invites, (c, on) => c.Invites = on),
				new FeatureRow(GameLogFeature.Aggression, "GameLogAggressionCheckBox", "Aggression (stargate denies)", "A marker when a stargate refuses the client because of its recent aggression. Default: Off",
					c => c.Aggression, (c, on) => c.Aggression = on),
				new FeatureRow(GameLogFeature.UnderFire, "GameLogUnderFireCheckBox", "Under fire (players only)", "A red color bleed for 10 seconds after another player last hit the client; NPC fire gives none. Default: On",
					c => c.UnderFire, (c, on) => c.UnderFire = on),
				new FeatureRow(GameLogFeature.BountyTicks, "GameLogBountyTicksCheckBox", "Bounty ticks", "A marker for a few seconds after each bounty payout line. Default: Off",
					c => c.BountyTicks, (c, on) => c.BountyTicks = on),
				new FeatureRow(GameLogFeature.IskCounter, "GameLogIskCounterCheckBox", "ISK counter", "The ISK of the bounty payout lines added up, as text at the bottom left of the preview. It starts again when the character changes. Default: Off",
					c => c.IskCounter, (c, on) => c.IskCounter = on),
				new FeatureRow(GameLogFeature.RattingIdle, "GameLogRattingIdleCheckBox", "Ratting idle", "An hourglass when a client that was getting bounty payout lines has had none for 3 minutes; the next one ends it. Default: Off",
					c => c.RattingIdle, (c, on) => c.RattingIdle = on),
				// The block "Status effects" (status-effects design 3.3)
				new FeatureRow(GameLogFeature.WarpScramble, "GameLogWarpScrambleCheckBox", "Warp scramble", "A marker while a ship is warp scrambling the client. Default: On",
					c => c.WarpScramble, (c, on) => c.WarpScramble = on, true),
				new FeatureRow(GameLogFeature.WarpDisruption, "GameLogWarpDisruptionCheckBox", "Warp disruption", "A marker while a ship is warp disrupting the client. Default: On",
					c => c.WarpDisruption, (c, on) => c.WarpDisruption = on, true),
				new FeatureRow(GameLogFeature.DidntWarp, "GameLogDidntWarpCheckBox", "Didn't warp (fleet warp)", "A marker for a few seconds when the client followed a fleet warp but a bubble held it back. Default: On",
					c => c.DidntWarp, (c, on) => c.DidntWarp = on, true),
				new FeatureRow(GameLogFeature.NeutralizerOnYou, "GameLogEnergyOnYouCheckBox", "Neuts", "A marker while an energy neutralizer is draining the client's capacitor. Default: On",
					c => c.NeutralizerOnYou, (c, on) => c.NeutralizerOnYou = on, true),
				new FeatureRow(GameLogFeature.NosferatuOnYou, "GameLogNosferatuOnYouCheckBox", "Nosferatu", "A marker while a nosferatu is draining the client's capacitor. Default: On",
					c => c.NosferatuOnYou, (c, on) => c.NosferatuOnYou = on, true),
				new FeatureRow(GameLogFeature.DecloakEffect, "GameLogDecloakEffectCheckBox", "Decloak", "A blue color bleed when something near the client decloaks it, until the client is brought to the front. Default: Off",
					c => c.DecloakEffect, (c, on) => c.DecloakEffect = on, true),
				new FeatureRow(null, "GameLogStatusBleedCheckBox", "Color bleed for status effects", "Tints the preview in the color of the strongest status effect on the client, as long as it lasts. Default: On",
					c => c.StatusBleed, (c, on) => c.StatusBleed = on, true)
			};
		}

		private Control BuildFeatures()
		{
			// The events and the status effects side by side: stacked, the window grew past the work area of a small screen
			FlowLayoutPanel columns = new FlowLayoutPanel
			{
				Name = "GameLogFeaturesColumns",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(10))
			};
			List<FeatureRow> events = this._features.Where(row => !row.StatusEffect).ToList();
			List<FeatureRow> statusEffects = this._features.Where(row => row.StatusEffect).ToList();
			this.FeaturesHeaderLabel = new Label { Name = "GameLogFeaturesHeaderLabel", AutoSize = true, Margin = new Padding(0, 0, this.U(16), this.U(4)) };
			this.MatchedHeaderLabel = new Label { Name = "GameLogMatchedHeaderLabel", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 0, 0, this.U(4)) };
			this.StatusEffectsHeaderLabel = new Label { Name = "GameLogStatusEffectsHeaderLabel", AutoSize = true, Margin = new Padding(0, 0, this.U(16), this.U(4)) };
			this.StatusMatchedHeaderLabel = new Label { Name = "GameLogStatusMatchedHeaderLabel", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 0, 0, this.U(4)) };
			columns.Controls.Add(this.BuildFeatureGrid("GameLogFeaturesGrid", this.FeaturesHeaderLabel, this.MatchedHeaderLabel, events, new Padding(0, 0, this.U(24), 0)));
			columns.Controls.Add(this.BuildFeatureGrid("GameLogStatusEffectsGrid", this.StatusEffectsHeaderLabel, this.StatusMatchedHeaderLabel, statusEffects, Padding.Empty));
			return columns;
		}

		// A header row and one row per feature: its tick box and, for a feature of the hub, the lines matched
		private TableLayoutPanel BuildFeatureGrid(string name, Label header, Label matchedHeader, List<FeatureRow> rows, Padding margin)
		{
			TableLayoutPanel grid = new TableLayoutPanel
			{
				Name = name,
				ColumnCount = 2,
				RowCount = rows.Count + 1,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = margin
			};
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			for (int row = 0; row < grid.RowCount; row++)
			{
				grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			}

			grid.Controls.Add(header, 0, 0);
			grid.Controls.Add(matchedHeader, 1, 0);
			for (int i = 0; i < rows.Count; i++)
			{
				FeatureRow row = rows[i];
				row.Box = new CheckBox { Name = row.Name, AutoSize = true, Margin = new Padding(0, this.U(1), this.U(16), this.U(1)) };
				row.Box.CheckedChanged += (sender, e) => this.Report(choices => row.Set(choices, row.Box.Checked));
				grid.Controls.Add(row.Box, 0, i + 1);
				if (row.Feature != null)
				{
					row.Count = new Label { Name = row.Name + "Matched", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, this.U(3), 0, 0) };
					grid.Controls.Add(row.Count, 1, i + 1);
				}
			}

			return grid;
		}

		private Control BuildIconRow()
		{
			TableLayoutPanel grid = new TableLayoutPanel
			{
				Name = "GameLogIconRowGrid",
				ColumnCount = 2,
				RowCount = 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(10))
			};
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			this.IconAnchorLabel = new Label { Name = "GameLogIconAnchorLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(12), this.U(4)) };
			this.IconAnchorCombo = new ComboBox
			{
				Name = "GameLogIconAnchorPicker",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.U(140),
				Margin = new Padding(0, 0, 0, this.U(4))
			};
			this.IconAnchorCombo.SelectedIndexChanged += (sender, e) =>
			{
				int index = this.IconAnchorCombo.SelectedIndex;
				if (index >= 0)
				{
					this.Report(choices => choices.IconAnchor = GameLogEventsForm.Corners[index]);
				}
			};

			this.IconSizeLabel = new Label { Name = "GameLogIconSizeLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(12), 0) };
			this.IconSizeNumeric = new NumericUpDown
			{
				Name = "GameLogIconSizeNumericEdit",
				Minimum = ThumbnailLimits.GameLogIconSizePercentMin,
				Maximum = ThumbnailLimits.GameLogIconSizePercentMax,
				Increment = 10,
				Value = ThumbnailLimits.GameLogIconSizePercentDefault,
				Width = this.U(64),
				Margin = Padding.Empty
			};
			this.IconSizeNumeric.ValueChanged += (sender, e) => this.Report(choices => choices.IconSizePercent = (int)this.IconSizeNumeric.Value);

			grid.Controls.Add(this.IconAnchorLabel, 0, 0);
			grid.Controls.Add(this.IconAnchorCombo, 1, 0);
			grid.Controls.Add(this.IconSizeLabel, 0, 1);
			grid.Controls.Add(this.IconSizeNumeric, 1, 1);
			return grid;
		}

		private Control BuildCounts()
		{
			FlowLayoutPanel column = new FlowLayoutPanel
			{
				Name = "GameLogCounts",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(10))
			};
			this.FolderFoundLabel = this.NewCountLabel("GameLogFolderFoundLabel");
			this.RecentFilesLabel = this.NewCountLabel("GameLogRecentFilesLabel");
			this.NoClientLabel = this.NewCountLabel("GameLogNoClientLabel");
			this.LinesReadLabel = this.NewCountLabel("GameLogLinesReadLabel");
			column.Controls.AddRange(new Control[] { this.FolderFoundLabel, this.RecentFilesLabel, this.NoClientLabel, this.LinesReadLabel });
			return column;
		}

		private Label NewCountLabel(string name)
		{
			return new Label { Name = name, AutoSize = true, Margin = new Padding(0, 0, 0, this.U(2)) };
		}

		private Control BuildFolder()
		{
			FlowLayoutPanel column = new FlowLayoutPanel
			{
				Name = "GameLogFolderColumn",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(12))
			};
			this.FolderLabel = new Label { Name = "GameLogFolderLabel", AutoSize = true, Margin = new Padding(0, 0, 0, this.U(2)) };
			this.FolderTextBox = new TextBox { Name = "GameLogFolderTextBox", Width = this.U(340), Margin = new Padding(0, 0, 0, this.U(2)) };
			// Taken when the box is left, not per key: every other text would make the reader start over on a half-typed path
			this.FolderTextBox.Leave += (sender, e) => this.TakeTypedFolder();
			this.FolderHintLabel = new Label { Name = "GameLogFolderHintLabel", AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(this.U(340), 0), Margin = Padding.Empty };
			column.Controls.AddRange(new Control[] { this.FolderLabel, this.FolderTextBox, this.FolderHintLabel });
			return column;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "GameLogEventsButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "GameLogEventsCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		// An edit: to the main window, unless the controls are being filled
		private void Report(Action<GameLogChoices> edit)
		{
			if (this._filling == 0)
			{
				this._owner.GameLogChoicesEdited(edit);
			}
		}

		// The folder typed in the box, if it differs from the one in use
		internal void TakeTypedFolder()
		{
			string typed = this.FolderTextBox.Text.Trim();
			if (typed != this._owner.GameLogChoices.Folder)
			{
				this.Report(choices => choices.Folder = typed);
			}
		}

		private static string T(string key, string fallback)
		{
			return MainForm.GameLogText(key, fallback);
		}

		// The texts of the window in the language of the settings window
		private void ApplyTexts()
		{
			this.Text = GameLogEventsForm.T("GameLogEventsWindowTitle", "Game log events");
			this.NoteLabel.Text = GameLogEventsForm.T("GameLogNoteLabel", "Game log markers read EVE's English log text. In another language of the game client some or all markers may not show.");
			this.FeaturesHeaderLabel.Text = GameLogEventsForm.T("GameLogFeaturesHeaderLabel", "Show on the previews");
			this.MatchedHeaderLabel.Text = GameLogEventsForm.T("GameLogMatchedHeaderLabel", "Lines matched");
			this.StatusEffectsHeaderLabel.Text = GameLogEventsForm.T("GameLogStatusEffectsHeaderLabel", "Status effects");
			this.StatusMatchedHeaderLabel.Text = this.MatchedHeaderLabel.Text;
			foreach (FeatureRow row in this._features)
			{
				row.Box.Text = GameLogEventsForm.T(row.Name, row.English);
				this._toolTip.SetToolTip(row.Box, GameLogEventsForm.T(row.Name + ".ToolTip", row.Tip));
			}

			this.IconAnchorLabel.Text = GameLogEventsForm.T("GameLogIconAnchorLabel", "Icon row position:");
			this._toolTip.SetToolTip(this.IconAnchorCombo, GameLogEventsForm.T("GameLogIconAnchorPicker.ToolTip", "The corner of the preview where the row of markers starts. Default: Bottom right"));
			this.FillCorners();
			this.IconSizeLabel.Text = GameLogEventsForm.T("GameLogIconSizeLabel", "Icon size (%):");
			this._toolTip.SetToolTip(this.IconSizeNumeric, GameLogEventsForm.T("GameLogIconSizeNumericEdit.ToolTip",
				"The size of the markers in percent of the size that follows the preview (50 to 200). Default: 100"));
			this.FolderLabel.Text = GameLogEventsForm.T("GameLogFolderLabel", "Log folder:");
			this._toolTip.SetToolTip(this.FolderTextBox, GameLogEventsForm.T("GameLogFolderTextBox.ToolTip",
				"The folder that holds Gamelogs and Chatlogs, for EVE under Wine or Proton in another prefix than EVE-O's. Default: none"));
			this.FolderHintLabel.Text = GameLogEventsForm.T("GameLogFolderHintLabel", "Leave it empty for EVE\\logs under Documents.");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
		}

		// The corners' names in the language of the window; the choice stays
		private void FillCorners()
		{
			int shown = this.IconAnchorCombo.SelectedIndex;
			this._filling++;
			try
			{
				this.IconAnchorCombo.Items.Clear();
				foreach (ZoomAnchor corner in GameLogEventsForm.Corners)
				{
					this.IconAnchorCombo.Items.Add(AnchorCellNames.Of(corner));
				}

				this.IconAnchorCombo.SelectedIndex = shown;
			}
			finally
			{
				this._filling--;
			}
		}

		// The settings window's language or theme changed while this window is open: the texts and the look are applied again
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			// The look rule marks a hint label by the system grey it is made with, which the first pass replaced: set again, so they stay muted
			this.NoteLabel.ForeColor = SystemColors.GrayText;
			this.FolderHintLabel.ForeColor = SystemColors.GrayText;
			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.ApplyCaptionTheme();
			this.PerformLayout();
			this.ShowValues();
			this.ShowReport();
		}

		// The main window's values into the controls; nothing is reported while it does. A control is set only when it differs
		internal void ShowValues()
		{
			GameLogChoices choices = this._owner.GameLogChoices;
			this._filling++;
			try
			{
				foreach (FeatureRow row in this._features)
				{
					if (row.Box.Checked != row.Get(choices))
					{
						row.Box.Checked = row.Get(choices);
					}
				}

				int corner = Array.IndexOf(GameLogEventsForm.Corners, OverlayLayout.IconCorner(choices.IconAnchor));
				if (this.IconAnchorCombo.SelectedIndex != corner)
				{
					this.IconAnchorCombo.SelectedIndex = corner;
				}

				decimal size = Math.Max(this.IconSizeNumeric.Minimum, Math.Min(this.IconSizeNumeric.Maximum, choices.IconSizePercent));
				if (this.IconSizeNumeric.Value != size)
				{
					this.IconSizeNumeric.Value = size;
				}

				if (this.FolderTextBox.Text != choices.Folder)
				{
					this.FolderTextBox.Text = choices.Folder;
				}
			}
			finally
			{
				this._filling--;
			}
		}

		// What the reader reported last
		internal void ShowReport()
		{
			GameLogReport report = this._owner.GameLogReportShown;
			foreach (FeatureRow row in this._features)
			{
				if (row.Feature != null)
				{
					row.Count.Text = report.MatchedOf(row.Feature.Value).ToString();
				}
			}

			this.FolderFoundLabel.Text = report.Reading
				? GameLogEventsForm.Counted("GameLogFolderFound", "Log folder found: {0}", MainForm.GameLogYesNo(report.FolderFound))
				: GameLogEventsForm.T("GameLogStatusOff", "The game logs are not read.");
			this.RecentFilesLabel.Text = GameLogEventsForm.Counted("GameLogRecentFiles", "Recent files: {0}", report.RecentFiles);
			this.NoClientLabel.Text = GameLogEventsForm.Counted("GameLogNoClient", "Recent files with no client: {0}", report.RecentWithoutClient);
			this.LinesReadLabel.Text = GameLogEventsForm.Counted("GameLogLinesRead", "Lines read: {0}", report.LinesRead);
		}

		private static string Counted(string key, string english, object value)
		{
			return LocalizationExtensions.Format(GameLogEventsForm.T(key, english), english, value);
		}

		// Typed texts are taken whichever way the window closes: Esc and the title bar's X skip the validation that Close causes, and a
		// typed number reaches ValueChanged only when it is taken in, which reading Value does
		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			_ = this.IconSizeNumeric.Value;
			this.TakeTypedFolder();
			base.OnFormClosing(e);
		}
	}
}
