using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's character part, its sections that hold lists (the part is built in
	// MainForm.CharacterPanel.cs): the core mask with a box per core, what the character does not show (the markers, a list that folds),
	// its login screen opt out, and its saved places with their Reset buttons
	public partial class MainForm
	{
		// The markers a character can switch off, by the name its set holds (a GameLogFeature member) and the Overlay page's box of the same
		// marker, whose text names it here too. The events, then the effects, in the Overlay page's order. The ISK counter is text, not a
		// marker, and is not refused per character (ThumbnailView.IsRefused asks only for markers)
		private static readonly (GameLogFeature Feature, string OverlayBox, string English)[] CharacterPanelEvents =
		{
			(GameLogFeature.Disconnected, "GameLogDisconnectedCheckBox", "Disconnected"),
			(GameLogFeature.Decloak, "GameLogDecloakCheckBox", "Decloaked"),
			(GameLogFeature.AutopilotArrived, "GameLogAutopilotArrivedCheckBox", "Autopilot complete"),
			(GameLogFeature.OutOfAmmo, "GameLogOutOfAmmoCheckBox", "Out of ammo"),
			(GameLogFeature.Invites, "GameLogInvitesCheckBox", "Chat+fleet invites"),
			(GameLogFeature.Aggression, "GameLogAggressionCheckBox", "Aggression+stargate denied"),
			(GameLogFeature.BountyTicks, "GameLogBountyTicksCheckBox", "Bounty ticks"),
			(GameLogFeature.RattingIdle, "GameLogRattingIdleCheckBox", "Ratting idle")
		};

		private static readonly (GameLogFeature Feature, string OverlayBox, string English)[] CharacterPanelEffects =
		{
			(GameLogFeature.UnderFire, "GameLogUnderFireCheckBox", "Under fire"),
			(GameLogFeature.WarpScramble, "GameLogWarpScrambleCheckBox", "Warp scrambled"),
			(GameLogFeature.WarpDisruption, "GameLogWarpDisruptionCheckBox", "Warp disrupted"),
			(GameLogFeature.DidntWarp, "GameLogDidntWarpCheckBox", "Failed warp"),
			(GameLogFeature.NeutralizerOnYou, "GameLogEnergyOnYouCheckBox", "Neuts"),
			(GameLogFeature.NosferatuOnYou, "GameLogNosferatuOnYouCheckBox", "Nosferatu"),
			(GameLogFeature.DecloakEffect, "GameLogDecloakEffectCheckBox", "Decloak")
		};

		private FlowLayoutPanel _characterCoreSection;
		private Button _characterCoreButton;
		private CheckBox _characterCoreMaskCheckBox;
		private CheckBox _characterAllCoresCheckBox;
		private FlowLayoutPanel _characterCoresFlow;
		private readonly List<CheckBox> _characterCoreBoxes = new List<CheckBox>();
		// A saved mask's characters past this PC's cores, kept as they are when the mask is written again (as CoreMaskPicker keeps them)
		private string _characterCoreSuffix = string.Empty;
		private FlowLayoutPanel _characterEveSection;
		private Label _characterNotShownLabel;
		private Label _characterNotShownHintLabel;
		private Button _characterNotShownButton;
		private FlowLayoutPanel _characterNotShownList;
		private bool _characterNotShownListOpen;
		private Label _characterEventsLabel;
		private Label _characterEffectsLabel;
		private readonly Dictionary<GameLogFeature, CheckBox> _characterMarkerBoxes = new Dictionary<GameLogFeature, CheckBox>();
		private CheckBox _characterSystemNameCheckBox;
		private CheckBox _characterNoLoginCheckBox;
		private Button _characterSavedButton;
		private Label _characterPreviewPlaceLabel;
		private Label _characterPreviewPlaceValueLabel;
		private Label _characterPreviewPlaceHintLabel;
		private Button _characterResetPreviewButton;
		private Label _characterWindowPlaceLabel;
		private Label _characterWindowPlaceValueLabel;
		private Button _characterResetWindowButton;
		private Label _characterResetHintLabel;

		internal FlowLayoutPanel CharacterCoreSection => this._characterCoreSection;
		internal Button CharacterCoreButton => this._characterCoreButton;
		internal Button CharacterSavedButton => this._characterSavedButton;
		internal CheckBox CharacterCoreMaskCheckBox => this._characterCoreMaskCheckBox;
		internal CheckBox CharacterAllCoresCheckBox => this._characterAllCoresCheckBox;
		internal IReadOnlyList<CheckBox> CharacterCoreBoxes => this._characterCoreBoxes;
		internal FlowLayoutPanel CharacterEveSection => this._characterEveSection;
		internal Label CharacterNotShownHintLabel => this._characterNotShownHintLabel;
		internal Button CharacterNotShownButton => this._characterNotShownButton;
		internal FlowLayoutPanel CharacterNotShownList => this._characterNotShownList;
		internal IReadOnlyDictionary<GameLogFeature, CheckBox> CharacterMarkerBoxes => this._characterMarkerBoxes;
		internal CheckBox CharacterSystemNameCheckBox => this._characterSystemNameCheckBox;
		internal CheckBox CharacterNoLoginCheckBox => this._characterNoLoginCheckBox;
		internal Label CharacterPreviewPlaceValueLabel => this._characterPreviewPlaceValueLabel;
		internal Label CharacterPreviewPlaceHintLabel => this._characterPreviewPlaceHintLabel;
		internal Button CharacterResetPreviewButton => this._characterResetPreviewButton;
		internal Label CharacterWindowPlaceValueLabel => this._characterWindowPlaceValueLabel;
		internal Button CharacterResetWindowButton => this._characterResetWindowButton;
		internal Label CharacterResetHintLabel => this._characterResetHintLabel;

		private FlowLayoutPanel NewCharacterPanelSection(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		// --- Core mask (CPU affinity), a section that folds: the override's tick box, then All cores and a box per core of this PC ---
		private void BuildCharacterPanelCores()
		{
			this._characterCoreSection = this.NewCharacterPanelSection("CharacterPanelCoreSection");
			this._characterCoreMaskCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelCoreMaskCheckBox");
			this._characterCoreMaskCheckBox.CheckedChanged += (sender, e) => this.ReportCharacterOverrideSwitch(this._characterCoreMaskCheckBox, CharacterOverride.CoreMask, row =>
			{
				row.Details.CoreMask = null;
				this.CharacterCoreMaskChanged?.Invoke(row.Title, null);
			});

			this._characterAllCoresCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelAllCoresCheckBox");
			this._characterAllCoresCheckBox.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, this.LogicalToDeviceUnits(2));
			this._characterAllCoresCheckBox.CheckedChanged += (sender, e) => this.CharacterAllCoresChanged();

			this._characterCoresFlow = new FlowLayoutPanel
			{
				Name = "CharacterPanelCoresFlow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = false,
				Padding = new Padding(0),
				Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, this.LogicalToDeviceUnits(4))
			};
			// As many as the mask holds (CoreAffinityMask.MAX_CORES): a core past them would never take effect
			for (int core = 0; core < Math.Max(1, CoreAffinityMask.UsableCores(Environment.ProcessorCount)); core++)
			{
				CheckBox box = this.NewCharacterPanelCheckBox("CharacterPanelCore" + core);
				box.Margin = new Padding(0, 0, this.LogicalToDeviceUnits(6), 0);
				box.CheckedChanged += (sender, e) => this.CharacterCoreBoxChanged();
				this._characterCoreBoxes.Add(box);
				this._characterCoresFlow.Controls.Add(box);
			}

			FlowLayoutPanel body = this.NewCharacterPanelSection("CharacterPanelCoreBody");
			body.Controls.AddRange(new Control[] { this._characterCoreMaskCheckBox, this._characterAllCoresCheckBox, this._characterCoresFlow });
			this._characterCoreButton = this.NewCharacterPanelFold("CharacterPanelCoreButton", "CoreMaskOverrideCheckBox", "Core mask (CPU affinity)", body);
			this._characterCoreSection.Controls.AddRange(new Control[] { this._characterCoreButton, body });
			this._characterPanelPart.Controls.Add(this._characterCoreSection);
		}

		// --- What this character does not show (the markers and the system name), a list that folds, and its login screen opt out. An EVE
		// character's only: another program's window and a login screen have no game log of their own ---
		private void BuildCharacterPanelNotShown()
		{
			this._characterEveSection = this.NewCharacterPanelSection("CharacterPanelEveSection");
			this._characterNotShownLabel = this.NewCharacterPanelLabel("CharacterPanelNotShownLabel", true);
			this._characterNotShownHintLabel = this.NewCharacterPanelLabel("CharacterPanelNotShownHintLabel", false);
			this._characterNotShownButton = this.NewCharactersWindowButton("CharacterPanelNotShownButton", "Show the list");
			this._characterNotShownButton.Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4));
			this._characterNotShownButton.Click += (sender, e) => this.ToggleCharacterNotShownList();

			this._characterNotShownList = this.NewCharacterPanelSection("CharacterPanelNotShownList");
			this._characterNotShownList.Visible = false;
			this._characterEventsLabel = this.NewCharacterPanelLabel("CharacterPanelEventsLabel", false);
			this._characterNotShownList.Controls.Add(this._characterEventsLabel);
			this.AddCharacterMarkerBoxes(MainForm.CharacterPanelEvents);
			this._characterEffectsLabel = this.NewCharacterPanelLabel("CharacterPanelEffectsLabel", false);
			this._characterEffectsLabel.Margin = new Padding(0, this.LogicalToDeviceUnits(6), 0, this.LogicalToDeviceUnits(4));
			this._characterNotShownList.Controls.Add(this._characterEffectsLabel);
			this.AddCharacterMarkerBoxes(MainForm.CharacterPanelEffects);
			this._characterSystemNameCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelSystemNameCheckBox");
			this._characterSystemNameCheckBox.Margin = new Padding(0, this.LogicalToDeviceUnits(6), 0, this.LogicalToDeviceUnits(2));
			this._characterSystemNameCheckBox.CheckedChanged += (sender, e) => this.CharacterPanelEdit(row =>
			{
				row.Details.HideSystemName = this._characterSystemNameCheckBox.Checked;
				this.UpdateCharacterNotShownHint(row);
				this.CharacterHideSystemNameChanged?.Invoke(row.Title, this._characterSystemNameCheckBox.Checked);
			});
			this._characterNotShownList.Controls.Add(this._characterSystemNameCheckBox);

			this._characterNoLoginCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelNoLoginCheckBox");
			this._characterNoLoginCheckBox.Margin = new Padding(0, this.LogicalToDeviceUnits(8), 0, this.LogicalToDeviceUnits(2));
			this._characterNoLoginCheckBox.CheckedChanged += (sender, e) => this.CharacterPanelEdit(row =>
			{
				row.Details.NoLoginSupport = this._characterNoLoginCheckBox.Checked;
				this.CharacterNoLoginSupportChanged?.Invoke(row.Title, this._characterNoLoginCheckBox.Checked);
			});

			this._characterEveSection.Controls.AddRange(new Control[]
			{
				this._characterNotShownLabel, this._characterNotShownHintLabel, this._characterNotShownButton, this._characterNotShownList, this._characterNoLoginCheckBox
			});
			this._characterPanelPart.Controls.Add(this._characterEveSection);
		}

		// A tick box per marker, indented under its header: ticked, the character's preview does not show that marker
		private void AddCharacterMarkerBoxes((GameLogFeature Feature, string OverlayBox, string English)[] markers)
		{
			foreach ((GameLogFeature Feature, string OverlayBox, string English) marker in markers)
			{
				GameLogFeature feature = marker.Feature;
				CheckBox box = this.NewCharacterPanelCheckBox("CharacterPanelMarker" + feature);
				box.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, this.LogicalToDeviceUnits(2));
				box.CheckedChanged += (sender, e) => this.CharacterPanelEdit(row =>
				{
					List<string> refused = new List<string>(row.Details.RefusedMarkers);
					refused.RemoveAll(name => string.Equals(name, feature.ToString(), StringComparison.OrdinalIgnoreCase));
					if (box.Checked)
					{
						refused.Add(feature.ToString());
					}

					row.Details.RefusedMarkers = refused;
					this.UpdateCharacterNotShownHint(row);
					this.CharacterMarkerRefusedChanged?.Invoke(row.Title, feature.ToString(), box.Checked);
				});
				this._characterMarkerBoxes[feature] = box;
				this._characterNotShownList.Controls.Add(box);
			}
		}

		// The list folds: it is long (fifteen markers and the system name), and a character that shows what the profile shows needs none of it.
		// Whether it is open is kept here: Visible answers false for every control of a window not shown yet
		private void ToggleCharacterNotShownList()
		{
			this._characterNotShownListOpen = !this._characterNotShownListOpen;
			this._characterNotShownList.Visible = this._characterNotShownListOpen;
			this.RefreshCharacterNotShownButtonText();
			this.FitSettingsPanelWidths();
		}

		// --- Saved places, a section that folds: the preview position and the client window, each with its Reset ---
		private void BuildCharacterPanelSaved()
		{
			this._characterPreviewPlaceLabel = this.NewCharacterPanelLabel("CharacterPanelPreviewPlaceLabel", false);
			this._characterPreviewPlaceLabel.Margin = new Padding(0);
			this._characterPreviewPlaceValueLabel = this.NewCharacterPanelLabel("CharacterPanelPreviewPlaceValueLabel", false);
			this._characterPreviewPlaceValueLabel.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, 0);
			this._characterPreviewPlaceHintLabel = this.NewCharacterPanelLabel("CharacterPanelPreviewPlaceHintLabel", false);
			this._characterPreviewPlaceHintLabel.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, 0);
			this._characterResetPreviewButton = this.NewCharacterPanelResetButton("CharacterPanelResetPreviewButton", CharacterLayoutKind.PreviewPosition);

			this._characterWindowPlaceLabel = this.NewCharacterPanelLabel("CharacterPanelWindowPlaceLabel", false);
			this._characterWindowPlaceLabel.Margin = new Padding(0);
			this._characterWindowPlaceValueLabel = this.NewCharacterPanelLabel("CharacterPanelWindowPlaceValueLabel", false);
			this._characterWindowPlaceValueLabel.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, 0);
			this._characterResetWindowButton = this.NewCharacterPanelResetButton("CharacterPanelResetWindowButton", CharacterLayoutKind.WindowLayout);
			// Why the Reset buttons wait while the client is open, as the "Other…" window says it: an open client writes its places again as
			// it is used (a disabled button shows no tooltip)
			this._characterResetHintLabel = this.NewCharacterPanelLabel("CharacterPanelResetHintLabel", false);

			FlowLayoutPanel body = this.NewCharacterPanelSection("CharacterPanelSavedBody");
			body.Controls.AddRange(new Control[]
			{
				this._characterPreviewPlaceLabel, this._characterPreviewPlaceValueLabel, this._characterPreviewPlaceHintLabel, this._characterResetPreviewButton,
				this._characterWindowPlaceLabel, this._characterWindowPlaceValueLabel, this._characterResetWindowButton,
				this._characterResetHintLabel
			});
			this._characterSavedButton = this.NewCharacterPanelFold("CharacterPanelSavedButton", "OtherSavedGroup", "Saved places", body);
			this._characterPanelPart.Controls.AddRange(new Control[] { this._characterSavedButton, body });
		}

		private Button NewCharacterPanelResetButton(string name, CharacterLayoutKind kind)
		{
			Button button = this.NewCharactersWindowButton(name, "Reset");
			button.Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), this.LogicalToDeviceUnits(2), 0, this.LogicalToDeviceUnits(6));
			button.Click += (sender, e) => this.CharacterPanelEdit(row => this.CharacterLayoutResetRequested?.Invoke(row.Title, kind));
			return button;
		}
	}
}
