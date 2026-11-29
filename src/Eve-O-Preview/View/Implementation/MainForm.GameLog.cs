using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The game log's settings on the Overlay page (the page spec; game-log design 4.1 before it): the Status events and Status effects
	// rows of the components (the main switch and the colour bleed's box), the two lists of the events and the effects with their boxes
	// and each effect's bleed, and the alternative logs location. The main window keeps the values and what the reader reported last, and
	// the page shows them
	public partial class MainForm
	{
		// One box of the game log on the page: its control's name (its locale key), English text and tooltip, and the choice it holds
		internal class GameLogBoxRow
		{
			public GameLogBoxRow(string name, string english, string tip, Func<GameLogChoices, bool> get, Action<GameLogChoices, bool> set)
			{
				this.Name = name;
				this.English = english;
				this.Tip = tip;
				this.Get = get;
				this.Set = set;
			}

			public string Name { get; }
			public string English { get; }
			public string Tip { get; }
			public Func<GameLogChoices, bool> Get { get; }
			public Action<GameLogChoices, bool> Set { get; }
		}

		// A status effect's row: its box, and the effect whose bleed its sliders and colour set
		internal sealed class StatusEffectRow : GameLogBoxRow
		{
			public StatusEffectRow(GameLogMarkerKind kind, string name, string english, string tip, Func<GameLogChoices, bool> get, Action<GameLogChoices, bool> set)
				: base(name, english, tip, get, set)
			{
				this.Kind = kind;
			}

			public GameLogMarkerKind Kind { get; }
		}

		// The list "Status events (symbols)", in the mock-up's order
		internal static readonly IReadOnlyList<GameLogBoxRow> StatusEventRows = new[]
		{
			new GameLogBoxRow("GameLogDisconnectedCheckBox", "Disconnected", "A status event while the client has lost its connection to the server. Default: On",
				c => c.Disconnected, (c, on) => c.Disconnected = on),
			new GameLogBoxRow("GameLogDecloakCheckBox", "Decloaked", "A status event and the alert border when something near the client decloaks it. Default: On",
				c => c.Decloak, (c, on) => c.Decloak = on),
			new GameLogBoxRow("GameLogAutopilotArrivedCheckBox", "Autopilot complete", "A status event when the autopilot reaches its waypoint. Default: On",
				c => c.AutopilotArrived, (c, on) => c.AutopilotArrived = on),
			new GameLogBoxRow("GameLogOutOfAmmoCheckBox", "Out of ammo", "A status event when a module runs out of charges; a normal reload gives none. Default: On",
				c => c.OutOfAmmo, (c, on) => c.OutOfAmmo = on),
			new GameLogBoxRow("GameLogInvitesCheckBox", "Chat+fleet invites", "A status event for a fleet or conversation invite. It never says who asked. Default: On",
				c => c.Invites, (c, on) => c.Invites = on),
			new GameLogBoxRow("GameLogAggressionCheckBox", "Aggression+stargate denied", "A status event when a stargate refuses the client because of its recent aggression. Default: Off",
				c => c.Aggression, (c, on) => c.Aggression = on),
			new GameLogBoxRow("GameLogBountyTicksCheckBox", "Bounty ticks", "A status event for a few seconds after each bounty payout line. Default: Off",
				c => c.BountyTicks, (c, on) => c.BountyTicks = on),
			new GameLogBoxRow("GameLogIskCounterCheckBox", "ISK counter", "The ISK of the bounty payout lines added up, as text at the bottom left of the preview. It starts again when the character changes. Default: Off",
				c => c.IskCounter, (c, on) => c.IskCounter = on)
		};

		// Ratting idle: a status event the mock-up does not show, whose setting stays; its box follows the list's eight
		internal static readonly GameLogBoxRow RattingIdleRow = new GameLogBoxRow("GameLogRattingIdleCheckBox", "Ratting idle",
			"A status event, an hourglass, when a client that was getting bounty payout lines has had none for 3 minutes; the next one ends it. Default: Off",
			c => c.RattingIdle, (c, on) => c.RattingIdle = on);

		// The status effects of the list "Status effects (bleed effects)", in the default order of their bleeds (BleedOrder.DefaultNames). The
		// page shows their rows in the player's order (MainForm.OverlayBleedOrder.cs)
		internal static readonly IReadOnlyList<StatusEffectRow> StatusEffectRows = new[]
		{
			new StatusEffectRow(GameLogMarkerKind.WarpScramble, "GameLogWarpScrambleCheckBox", "Warp scrambled", "A status effect while a ship is warp scrambling the client. Default: On",
				c => c.WarpScramble, (c, on) => c.WarpScramble = on),
			new StatusEffectRow(GameLogMarkerKind.WarpDisruption, "GameLogWarpDisruptionCheckBox", "Warp disrupted", "A status effect while a ship is warp disrupting the client. Default: On",
				c => c.WarpDisruption, (c, on) => c.WarpDisruption = on),
			new StatusEffectRow(GameLogMarkerKind.DidntWarp, "GameLogDidntWarpCheckBox", "Failed warp", "A status effect for a few seconds when the client followed a fleet warp but a bubble held it back. Default: On",
				c => c.DidntWarp, (c, on) => c.DidntWarp = on),
			new StatusEffectRow(GameLogMarkerKind.UnderFire, "GameLogUnderFireCheckBox", "Under fire", "A red bleed for 10 seconds after another player last hit the client; NPC fire gives none. Default: On",
				c => c.UnderFire, (c, on) => c.UnderFire = on),
			new StatusEffectRow(GameLogMarkerKind.NeutralizerOnYou, "GameLogEnergyOnYouCheckBox", "Neuts", "A status effect while an energy neutralizer is draining the client's capacitor. Default: On",
				c => c.NeutralizerOnYou, (c, on) => c.NeutralizerOnYou = on),
			new StatusEffectRow(GameLogMarkerKind.NosferatuOnYou, "GameLogNosferatuOnYouCheckBox", "Nosferatu", "A status effect while a nosferatu is draining the client's capacitor. Default: On",
				c => c.NosferatuOnYou, (c, on) => c.NosferatuOnYou = on),
			new StatusEffectRow(GameLogMarkerKind.DecloakEffect, "GameLogDecloakEffectCheckBox", "Decloak", "A blue bleed when something near the client decloaks it, until the client is brought to the front. Default: Off",
				c => c.DecloakEffect, (c, on) => c.DecloakEffect = on)
		};

		private GameLogChoices _gameLogChoices = new GameLogChoices();
		private GameLogReport _gameLogReport = GameLogReport.NotReading;
		// The page's boxes of the game log, by their names
		private readonly Dictionary<string, CheckBox> _gameLogBoxes = new Dictionary<string, CheckBox>();
		// The alternative logs location's box was ticked while no folder is set yet: it stays ticked until a folder is picked or it is unticked
		private bool _alternativeFolderWanted;

		public CheckBox GameLogEnabledCheckBox { get; private set; }
		public CheckBox GameLogStatusBleedCheckBox { get; private set; }
		public CheckBox GameLogSystemNameCheckBox { get; private set; }
		public TrackBar GameLogIconSizeSlider { get; private set; }
		public Label StatusEventsTitleLabel { get; private set; }
		public Label StatusEffectsTitleLabel { get; private set; }
		public CheckBox GameLogFolderCheckBox { get; private set; }
		public TextBox GameLogFolderTextBox { get; private set; }
		public Button GameLogFolderBrowseButton { get; private set; }
		public Label GameLogStatusLabel { get; private set; }

		internal GameLogReport GameLogReportShown => this._gameLogReport;

		public Action<GameLogChoices> GameLogChoicesChanged { get; set; }
		public Action<string, bool> CharacterGameLogOptOutChanged { get; set; }

		public GameLogChoices GameLogChoices
		{
			get => this._gameLogChoices.Copy();
			set
			{
				this._gameLogChoices = (value ?? new GameLogChoices()).Copy();
				this.ShowGameLogChoices();
			}
		}

		// The page's box of the game log with this name (a component's or a list's), or null before the page is built
		internal CheckBox GameLogBox(string name)
		{
			return this._gameLogBoxes.TryGetValue(name, out CheckBox box) ? box : null;
		}

		// An edit of the page, or a reset: shown, and reported
		internal void GameLogChoicesEdited(Action<GameLogChoices> edit)
		{
			edit(this._gameLogChoices);
			this.ShowGameLogChoices();
			this.GameLogChoicesChanged?.Invoke(this._gameLogChoices.Copy());
		}

		// The choices into the page's controls (nothing is reported while they are set), the controls a switched off part makes moot
		// greyed, and the places and the Dummy preview window with them
		private void ShowGameLogChoices()
		{
			GameLogChoices choices = this._gameLogChoices;
			this.SetWithoutEvents(() =>
			{
				foreach (GameLogBoxRow row in MainForm.GameLogPageBoxes())
				{
					CheckBox box = this.GameLogBox(row.Name);
					if ((box != null) && (box.Checked != row.Get(choices)))
					{
						box.Checked = row.Get(choices);
					}
				}

				if (this.GameLogIconSizeSlider != null)
				{
					this.GameLogIconSizeSlider.Value = Math.Max(this.GameLogIconSizeSlider.Minimum, Math.Min(this.GameLogIconSizeSlider.Maximum, choices.IconSizePercent));
				}

				if (this.GameLogFolderTextBox != null)
				{
					if (this.GameLogFolderTextBox.Text != choices.Folder)
					{
						this.GameLogFolderTextBox.Text = choices.Folder;
					}

					this._alternativeFolderWanted &= choices.Folder.Length == 0;
					this.GameLogFolderCheckBox.Checked = (choices.Folder.Length > 0) || this._alternativeFolderWanted;
				}
			});

			this.UpdateGameLogEnabledState();
			this.RefreshPlaceLines();
		}

		// What a switched off part makes moot is greyed, each by its own switch: the icons' size and corner and the list of the events
		// without Status events, the list of the effects without Status effects, and an effect's bleed without the Status effects box or its
		// own. The System name and Status effects boxes are switches of their own, greyed by nothing
		private void UpdateGameLogEnabledState()
		{
			GameLogChoices choices = this._gameLogChoices;
			bool events = choices.Enabled;
			this.SetEnabled(this.GameLogIconSizeSlider, events);
			this.SetEnabled(this.GameLogIconAnchorPicker, events);
			foreach (GameLogBoxRow row in MainForm.StatusEventRows.Append(MainForm.RattingIdleRow))
			{
				this.SetEnabled(this.GameLogBox(row.Name), events);
			}

			foreach (StatusEffectRow row in MainForm.StatusEffectRows)
			{
				bool bleeds = choices.StatusBleed;
				this.SetEnabled(this.GameLogBox(row.Name), bleeds);
				if (this._bleedControls.TryGetValue(row.Kind, out BleedRowControls controls))
				{
					bool drawn = bleeds && row.Get(choices);
					controls.Reach.Enabled = drawn;
					controls.Strength.Enabled = drawn;
					controls.Colour.Enabled = drawn;
				}
			}

			this.SetEnabled(this.GameLogBox(MainForm.StatusBleedPulseRow.Name), choices.StatusBleed);
			this.UpdateStatusEffectMoveButtons();
		}

		private void SetEnabled(Control control, bool enabled)
		{
			if (control != null)
			{
				control.Enabled = enabled;
			}
		}

		// Every box of the game log on the page: the components' three and the two lists'
		private static IEnumerable<GameLogBoxRow> GameLogPageBoxes()
		{
			yield return MainForm.StatusEventsRow;
			yield return MainForm.StatusEffectsRow;
			yield return MainForm.SystemNameRow;
			foreach (GameLogBoxRow row in MainForm.StatusEventRows)
			{
				yield return row;
			}

			yield return MainForm.RattingIdleRow;
			foreach (StatusEffectRow row in MainForm.StatusEffectRows)
			{
				yield return row;
			}

			yield return MainForm.StatusBleedPulseRow;
		}

		// The component rows' boxes of the game log, each its own switch: Status events, System name and Status effects. EVE-O reads EVE's
		// log files while any of the three is on, and the setup wizard's refusal turns all three off
		private static readonly GameLogBoxRow StatusEventsRow = new GameLogBoxRow("GameLogEnabledCheckBox", "Status events",
			"Shows the status events of the list below as icons on the previews, with their alert border and the ISK counter. EVE-O reads EVE's log files, read only, while this, System name or Status effects is on; nothing leaves this PC. Default: On",
			c => c.Enabled, (c, on) => c.Enabled = on);

		private static readonly GameLogBoxRow StatusEffectsRow = new GameLogBoxRow("GameLogStatusBleedCheckBox", "Status effects",
			"Shows the status effects of the list below: the edge of the preview is tinted in the color of the strongest one on the client, as long as it lasts. Off, no effect is read or shown. Default: On",
			c => c.StatusBleed, (c, on) => c.StatusBleed = on);

		private static readonly GameLogBoxRow SystemNameRow = new GameLogBoxRow("GameLogSystemNameCheckBox", "System name",
			"Shows the solar system the character is in on its preview, from EVE's log files; the other components don't change it. Default: On",
			c => c.SystemName, (c, on) => c.SystemName = on);

		// The glow's pulse (the design rule of 2026-11-27), the box beside Status effects' own: on, the glow pulses about once a second
		// (shape E); off, it stands still, with a light tint over the whole preview (shape B). Greyed with Status effects off
		internal static readonly GameLogBoxRow StatusBleedPulseRow = new GameLogBoxRow("GameLogStatusBleedPulseCheckBox", "Pulse the glow",
			"The glow of a status effect pulses, about once a second. Off, it stands still, with a light tint over the whole preview. Default: On",
			c => c.StatusBleedPulse, (c, on) => c.StatusBleedPulse = on);

		// Whether the page has the glow pulse now (the Dummy preview's glow follows it)
		internal bool StatusBleedPulse => this._gameLogChoices.StatusBleedPulse;

		// A box of the game log, registered by its name, which reports its choice
		private CheckBox BuildGameLogBox(GameLogBoxRow row)
		{
			CheckBox box = new CheckBox
			{
				Name = row.Name,
				Text = MainForm.GameLogText(row.Name, row.English),
				Checked = row.Get(this._gameLogChoices),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 1)
			};
			box.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.GameLogChoicesEdited(choices => row.Set(choices, box.Checked));
				}
			};
			this._gameLogBoxes[row.Name] = box;
			return box;
		}

		public void ShowGameLogReport(GameLogReport report)
		{
			this._gameLogReport = report ?? GameLogReport.NotReading;
			this.RefreshGameLogStatus();
		}

		internal static string GameLogText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.OverlayTabPage.{key}", fallback);
		}

		// "Log folder found: Yes; clients bound: 3", or that nothing is read: beside the alternative logs location, where a wrong folder shows
		private void RefreshGameLogStatus()
		{
			if (this.GameLogStatusLabel == null)
			{
				return;
			}

			if (!this._gameLogReport.Reading)
			{
				this.GameLogStatusLabel.Text = MainForm.GameLogText("GameLogStatusOff", "The game logs are not read.");
				return;
			}

			const string english = "Log folder found: {0}; clients bound: {1}";
			this.GameLogStatusLabel.Text = LocalizationExtensions.Format(MainForm.GameLogText("GameLogStatus", english), english,
				MainForm.GameLogYesNo(this._gameLogReport.FolderFound), this._gameLogReport.ClientsBound);
		}

		internal static string GameLogYesNo(bool value)
		{
			return value ? MainForm.GameLogText("GameLogYes", "Yes") : MainForm.GameLogText("GameLogNo", "No");
		}

		// The page's last row: "Use alternative logs location" with its folder (the GameLogFolder setting: empty is EVE\logs under
		// Documents), a picker for it, and the reader's status
		private FlowLayoutPanel BuildGameLogFolderRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "GameLogFolderRow",
				Dock = DockStyle.Top,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(2, 4, 2, 0),
				Margin = Padding.Empty
			};
			this.GameLogFolderCheckBox = new CheckBox
			{
				Name = "GameLogFolderCheckBox",
				Text = MainForm.GameLogText("GameLogFolderCheckBox", "Use alternative logs location"),
				AutoSize = true,
				Margin = new Padding(2, 3, 4, 0)
			};
			this.GameLogFolderCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.AlternativeFolderTicked(this.GameLogFolderCheckBox.Checked);
				}
			};
			// 170 wide: the row's box, folder, button and status stay one line at the default window in every language
			this.GameLogFolderTextBox = new TextBox { Name = "GameLogFolderTextBox", Width = this.LogicalToDeviceUnits(170), Margin = new Padding(0, 1, 2, 0) };
			// Taken when the box is left, not per key: every other text would make the reader start over on a half-typed path
			this.GameLogFolderTextBox.Leave += (s, e) => this.TakeTypedGameLogFolder();
			this.GameLogFolderBrowseButton = new Button
			{
				Name = "GameLogFolderBrowseButton",
				Text = MainForm.GameLogText("GameLogFolderBrowseButton", "Browse…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 0, 8, 0)
			};
			this.GameLogFolderBrowseButton.Click += (s, e) => this.BrowseGameLogFolder();
			// In the hint's smaller font, so the row stays one line, and in the theme's body text: a fore colour set here is the theme's hint
			// mark only on its first pass, so a theme changed and back would give the line another colour
			this.GameLogStatusLabel = new Label { Name = "GameLogStatusLabel", AutoSize = true, Font = MainForm.HintFont, Margin = new Padding(0, 6, 2, 0) };
			this.RefreshGameLogStatus();
			row.Controls.AddRange(new Control[] { this.GameLogFolderCheckBox, this.GameLogFolderTextBox, this.GameLogFolderBrowseButton, this.GameLogStatusLabel });
			return row;
		}

		// Ticked: the folder is picked (a folder picked before stays); unticked: the default folder is read again
		private void AlternativeFolderTicked(bool ticked)
		{
			this._alternativeFolderWanted = ticked;
			if (!ticked)
			{
				if (this._gameLogChoices.Folder.Length > 0)
				{
					this.GameLogChoicesEdited(choices => choices.Folder = string.Empty);
				}
				else
				{
					this.ShowGameLogChoices();
				}

				return;
			}

			this.ShowGameLogChoices();
			if (this._gameLogChoices.Folder.Length == 0)
			{
				this.BrowseGameLogFolder();
			}
		}

		// The folder typed in the box, if it differs from the one in use
		internal void TakeTypedGameLogFolder()
		{
			string typed = this.GameLogFolderTextBox.Text.Trim();
			if (typed != this._gameLogChoices.Folder)
			{
				this.GameLogChoicesEdited(choices => choices.Folder = typed);
			}
		}

		// The folder picker over the settings window; a folder picked is the one read
		private void BrowseGameLogFolder()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog
			{
				Description = MainForm.GameLogText("GameLogFolderTextBox.ToolTip", "The folder that holds Gamelogs and Chatlogs."),
				UseDescriptionForTitle = true,
				SelectedPath = this._gameLogChoices.Folder
			})
			{
				if ((this.ShowCommonDialog(dialog, this) == DialogResult.OK) && !string.IsNullOrEmpty(dialog.SelectedPath))
				{
					string picked = dialog.SelectedPath;
					this.GameLogChoicesEdited(choices => choices.Folder = picked);
				}
			}
		}

		// The game log's texts that are not set by their control's name in the window's language
		private void RefreshGameLogTexts()
		{
			this.RefreshGameLogStatus();
			foreach (BleedRowControls controls in this._bleedControls.Values)
			{
				this.FillBleedColours(controls);
			}
		}

		// Each status effect's bleed (the Intensity X, Intensity Y and Color): its two sliders and its colour on the page. The reach slider
		// counts thousandths of the preview's shorter side, the strength slider 64ths (the cells of the dither earlier, 1 to 64); the glow
		// takes them as its depth and its alpha at the edge (OverlayLayout.GlowDepthFraction, GlowEdgeAlpha), so every value of either draws
		// as its own
		internal sealed class BleedRowControls
		{
			public BleedRowControls(GameLogMarkerKind kind, TrackBar reach, TrackBar strength, ComboBox colour)
			{
				this.Kind = kind;
				this.Reach = reach;
				this.Strength = strength;
				this.Colour = colour;
			}

			public GameLogMarkerKind Kind { get; }
			public TrackBar Reach { get; }
			public TrackBar Strength { get; }
			public ComboBox Colour { get; }
		}

		// A choice of the colour dropdown: the effect's own colour (null), a colour, or "Other…", which opens the colour picker
		internal sealed class BleedColourChoice
		{
			public BleedColourChoice(Color? colour, bool other, string text)
			{
				this.Colour = colour;
				this.Other = other;
				this.Text = text;
			}

			public Color? Colour { get; }
			public bool Other { get; }
			public string Text { get; }

			public override string ToString()
			{
				return this.Text;
			}
		}

		internal const int BleedReachScale = 1000;
		internal static int BleedReachMinimum => (int)Math.Ceiling(GameLogLayout.BleedReachMinFraction * MainForm.BleedReachScale);
		internal static int BleedReachMaximum => (int)Math.Round(GameLogLayout.BleedFadeCeilingFraction * MainForm.BleedReachScale);

		private readonly Dictionary<GameLogMarkerKind, StatusEffectBleed> _statusEffectBleeds = BleedLooks.Kinds.ToDictionary(kind => kind, kind => new StatusEffectBleed());
		private readonly Dictionary<GameLogMarkerKind, BleedRowControls> _bleedControls = new Dictionary<GameLogMarkerKind, BleedRowControls>();

		public Action<GameLogMarkerKind, StatusEffectBleed> StatusEffectBleedChanged { get; set; }

		// The profile's bleeds, pushed at every load whether or not the page is built
		public IReadOnlyDictionary<GameLogMarkerKind, StatusEffectBleed> StatusEffectBleeds
		{
			get => this._statusEffectBleeds.ToDictionary(pair => pair.Key, pair => pair.Value.Copy());
			set
			{
				foreach (GameLogMarkerKind kind in BleedLooks.Kinds)
				{
					this._statusEffectBleeds[kind] = ((value != null) && value.TryGetValue(kind, out StatusEffectBleed bleed) && (bleed != null)) ? bleed.Copy() : new StatusEffectBleed();
				}

				this.ShowStatusEffectBleeds();
			}
		}

		internal BleedRowControls BleedControlsOf(GameLogMarkerKind kind)
		{
			return this._bleedControls.TryGetValue(kind, out BleedRowControls controls) ? controls : null;
		}

		// The look the effect's settings give, as the overlay paints it (ThumbnailView.BleedLooksOf): what is unset is the default's
		internal BleedLook StatusEffectLook(GameLogMarkerKind kind)
		{
			StatusEffectBleed bleed = this._statusEffectBleeds[kind];
			int? rgb = (bleed.Colour.HasValue && !bleed.Colour.Value.IsEmpty) ? bleed.Colour.Value.ToArgb() & 0xFFFFFF : (int?)null;
			return BleedLooks.LookOf(kind, bleed.Reach, bleed.Strength, rgb).Value;
		}

		// The effect's name as its box on the page reads
		internal string StatusEffectName(GameLogMarkerKind kind)
		{
			StatusEffectRow row = MainForm.StatusEffectRows.Single(effect => effect.Kind == kind);
			return MainForm.GameLogText(row.Name, row.English);
		}

		internal static int ReachSliderValueOf(BleedLook look)
		{
			return Math.Max(MainForm.BleedReachMinimum, Math.Min(MainForm.BleedReachMaximum, (int)Math.Round(look.Reach * MainForm.BleedReachScale)));
		}

		// A strength from a count of cells: the default's own number for its count, so a slider moved back is the default again
		internal static double StrengthOfCells(int cells)
		{
			return OverlayLayout.BleedStrengthOf((double)cells / GameLogLayout.BleedDitherCells);
		}

		// The sliders and the colour dropdown of an effect's row
		private BleedRowControls BuildBleedControls(GameLogMarkerKind kind)
		{
			TrackBar reach = this.NewSlider($"GameLog{kind}BleedReachSlider", MainForm.BleedReachMinimum, MainForm.BleedReachMaximum, 88);
			TrackBar strength = this.NewSlider($"GameLog{kind}BleedStrengthSlider", 1, GameLogLayout.BleedDitherCells, 88);
			ComboBox colour = new ComboBox
			{
				Name = $"GameLog{kind}BleedColorPicker",
				DropDownStyle = ComboBoxStyle.DropDownList,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = this.LogicalToDeviceUnits(17),
				Width = this.LogicalToDeviceUnits(104),
				Margin = new Padding(2, 1, 2, 1)
			};
			BleedRowControls controls = new BleedRowControls(kind, reach, strength, colour);
			this._bleedControls[kind] = controls;
			colour.DrawItem += (s, e) => this.DrawBleedColour(colour, e);
			reach.ValueChanged += (s, e) => this.BleedEdited(kind, bleed => bleed.Reach = (double)reach.Value / MainForm.BleedReachScale);
			strength.ValueChanged += (s, e) => this.BleedEdited(kind, bleed => bleed.Strength = MainForm.StrengthOfCells(strength.Value));
			colour.SelectedIndexChanged += (s, e) => this.BleedColourPicked(controls);
			this.FillBleedColours(controls);
			this.ShowStatusEffectBleed(controls);
			return controls;
		}

		// An edit by the player: shown in the Dummy preview window at once, and reported
		private void BleedEdited(GameLogMarkerKind kind, Action<StatusEffectBleed> edit)
		{
			if (this._suppressEvents)
			{
				return;
			}

			edit(this._statusEffectBleeds[kind]);
			this.StatusEffectBleedChanged?.Invoke(kind, this._statusEffectBleeds[kind].Copy());
			this.RefreshDummyPreview();
		}

		private void BleedColourPicked(BleedRowControls controls)
		{
			if (this._suppressEvents || !(controls.Colour.SelectedItem is BleedColourChoice choice))
			{
				return;
			}

			if (!choice.Other)
			{
				this.BleedEdited(controls.Kind, bleed => bleed.Colour = choice.Colour);
				return;
			}

			using (ColorDialog dialog = new CenteredColorDialog { FullOpen = true, Color = Color.FromArgb(this.StatusEffectLook(controls.Kind).Argb) })
			{
				if (this.ShowCommonDialog(dialog, this) == DialogResult.OK)
				{
					Color picked = Color.FromArgb(dialog.Color.R, dialog.Color.G, dialog.Color.B);
					this.BleedEdited(controls.Kind, bleed => bleed.Colour = picked);
				}
			}

			this.FillBleedColours(controls);
			this.ShowStatusEffectBleed(controls);
		}

		// The dropdown's choices: the effect's own colour, the predefined set (MarkerIcon.BleedColourChoices), the colour it is set to when
		// that is none of them, and Other…
		private void FillBleedColours(BleedRowControls controls)
		{
			List<BleedColourChoice> choices = new List<BleedColourChoice>
			{
				new BleedColourChoice(null, false, MainForm.GameLogText("BleedColourDefault", "Its own"))
			};
			choices.AddRange(MarkerIcon.BleedColourChoices.Select(colour => new BleedColourChoice(colour, false, MainForm.ColourCode(colour))));
			Color? set = this._statusEffectBleeds[controls.Kind].Colour;
			if (set.HasValue && !set.Value.IsEmpty && (MainForm.IndexOfColour(choices, set.Value) < 0))
			{
				choices.Add(new BleedColourChoice(set.Value, false, MainForm.ColourCode(set.Value)));
			}

			choices.Add(new BleedColourChoice(null, true, MainForm.GameLogText("BleedColourOther", "Other…")));
			this.SetWithoutEvents(() =>
			{
				controls.Colour.Items.Clear();
				controls.Colour.Items.AddRange(choices.ToArray());
			});
			this.ShowStatusEffectBleed(controls);
		}

		private static string ColourCode(Color colour)
		{
			return $"#{colour.R:X2}{colour.G:X2}{colour.B:X2}";
		}

		private static int IndexOfColour(List<BleedColourChoice> choices, Color colour)
		{
			return choices.FindIndex(choice => !choice.Other && choice.Colour.HasValue && ((choice.Colour.Value.ToArgb() & 0xFFFFFF) == (colour.ToArgb() & 0xFFFFFF)));
		}

		private void ShowStatusEffectBleeds()
		{
			foreach (BleedRowControls controls in this._bleedControls.Values)
			{
				this.FillBleedColours(controls);
			}

			this.RefreshDummyPreview();
		}

		// The effect's settings into its row; nothing is reported while it is set
		private void ShowStatusEffectBleed(BleedRowControls controls)
		{
			StatusEffectBleed bleed = this._statusEffectBleeds[controls.Kind];
			BleedLook look = this.StatusEffectLook(controls.Kind);
			List<BleedColourChoice> choices = controls.Colour.Items.Cast<BleedColourChoice>().ToList();
			int colour = (bleed.Colour.HasValue && !bleed.Colour.Value.IsEmpty) ? MainForm.IndexOfColour(choices, bleed.Colour.Value) : 0;
			this.SetWithoutEvents(() =>
			{
				controls.Reach.Value = MainForm.ReachSliderValueOf(look);
				controls.Strength.Value = OverlayLayout.BleedEdgeCells(look.Strength);
				if (controls.Colour.SelectedIndex != colour)
				{
					controls.Colour.SelectedIndex = colour;
				}
			});
		}

		// A choice drawn as a swatch of its colour (the effect's own for the first) and its text, in the settings window's look
		private void DrawBleedColour(ComboBox combo, DrawItemEventArgs e)
		{
			if (e.Index < 0)
			{
				return;
			}

			bool isDark = this.Theme == AppTheme.Dark;
			bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
			Color backColor = selected ? (isDark ? Color.FromArgb(70, 70, 74) : SystemColors.Highlight) : (isDark ? Color.FromArgb(51, 51, 55) : SystemColors.Window);
			Color textColor = selected ? (isDark ? Color.White : SystemColors.HighlightText) : (isDark ? Color.Gainsboro : SystemColors.WindowText);
			using (SolidBrush back = new SolidBrush(backColor))
			{
				e.Graphics.FillRectangle(back, e.Bounds);
			}

			BleedColourChoice choice = (BleedColourChoice)combo.Items[e.Index];
			int x = e.Bounds.X + this.LogicalToDeviceUnits(2);
			if (!choice.Other)
			{
				GameLogMarkerKind kind = this._bleedControls.Values.First(controls => ReferenceEquals(controls.Colour, combo)).Kind;
				Color swatch = choice.Colour ?? MarkerIcon.BleedColour(kind).Value;
				Rectangle box = new Rectangle(x, e.Bounds.Y + 2, this.LogicalToDeviceUnits(16), e.Bounds.Height - 5);
				using (SolidBrush fill = new SolidBrush(swatch))
				{
					e.Graphics.FillRectangle(fill, box);
				}

				using (Pen edge = new Pen(textColor))
				{
					e.Graphics.DrawRectangle(edge, box);
				}

				x = box.Right + this.LogicalToDeviceUnits(4);
			}

			TextRenderer.DrawText(e.Graphics, choice.Text, e.Font, new Rectangle(x, e.Bounds.Y, e.Bounds.Right - x, e.Bounds.Height), textColor,
				TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		}
	}
}
