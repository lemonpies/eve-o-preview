using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Configuration
{
	// The three settings of a status effect's bleed by what each is: the reach (the Overlay page's Intensity X), the strength (Intensity
	// Y) and the colour. The names are the last part of the profile keys ("GameLogWarpScrambleBleedReach")
	internal enum BleedPart
	{
		Reach,
		Strength,
		Color
	}

	// The 21 bleed settings of the Overlay page's Status effects list ('s controls): a slider each for the reach and the strength and a dropdown
	// for the colour, per effect. Every one is unset (null) by default, which is the default look the painter draws, so a reset leaves the key
	// out of the profile again. Then the glow's pulse box and the bleeds' order
	public static partial class SettingControls
	{
		// The Status effects list's headers over the columns: their text is the part's name in the search ("Warp scrambled: Intensity X")
		private const string BleedReachHeader = "StatusEffectsIntensityXHeaderLabel";
		private const string BleedStrengthHeader = "StatusEffectsIntensityYHeaderLabel";
		private const string BleedColourHeader = "StatusEffectsColorHeaderLabel";

		// The profile key of an effect's bleed setting; the sliders and the dropdown are named after it (MainForm.BuildBleedControls)
		internal static string BleedKey(GameLogMarkerKind kind, BleedPart part)
		{
			return $"GameLog{kind}Bleed{part}";
		}

		// The effect and the part a key names, or false for any other key
		internal static bool TryGetBleedPart(string propertyName, out GameLogMarkerKind kind, out BleedPart part)
		{
			foreach (GameLogMarkerKind candidate in BleedLooks.Kinds)
			{
				foreach (BleedPart candidatePart in Enum.GetValues(typeof(BleedPart)))
				{
					if (string.Equals(propertyName, SettingControls.BleedKey(candidate, candidatePart), StringComparison.Ordinal))
					{
						kind = candidate;
						part = candidatePart;
						return true;
					}
				}
			}

			kind = default;
			part = default;
			return false;
		}

		// Each effect on the page in the order of its row, with the tick box of the row, whose text is the effect's name in the search
		private static void RegisterBleedControls()
		{
			RegisterBleedEffect(GameLogMarkerKind.WarpScramble, "GameLogWarpScrambleCheckBox",
				c => c.GameLogWarpScrambleBleedReach, (c, v) => c.GameLogWarpScrambleBleedReach = v,
				c => c.GameLogWarpScrambleBleedStrength, (c, v) => c.GameLogWarpScrambleBleedStrength = v,
				c => c.GameLogWarpScrambleBleedColor, (c, v) => c.GameLogWarpScrambleBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.WarpDisruption, "GameLogWarpDisruptionCheckBox",
				c => c.GameLogWarpDisruptionBleedReach, (c, v) => c.GameLogWarpDisruptionBleedReach = v,
				c => c.GameLogWarpDisruptionBleedStrength, (c, v) => c.GameLogWarpDisruptionBleedStrength = v,
				c => c.GameLogWarpDisruptionBleedColor, (c, v) => c.GameLogWarpDisruptionBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.NeutralizerOnYou, "GameLogEnergyOnYouCheckBox",
				c => c.GameLogNeutralizerOnYouBleedReach, (c, v) => c.GameLogNeutralizerOnYouBleedReach = v,
				c => c.GameLogNeutralizerOnYouBleedStrength, (c, v) => c.GameLogNeutralizerOnYouBleedStrength = v,
				c => c.GameLogNeutralizerOnYouBleedColor, (c, v) => c.GameLogNeutralizerOnYouBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.NosferatuOnYou, "GameLogNosferatuOnYouCheckBox",
				c => c.GameLogNosferatuOnYouBleedReach, (c, v) => c.GameLogNosferatuOnYouBleedReach = v,
				c => c.GameLogNosferatuOnYouBleedStrength, (c, v) => c.GameLogNosferatuOnYouBleedStrength = v,
				c => c.GameLogNosferatuOnYouBleedColor, (c, v) => c.GameLogNosferatuOnYouBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.UnderFire, "GameLogUnderFireCheckBox",
				c => c.GameLogUnderFireBleedReach, (c, v) => c.GameLogUnderFireBleedReach = v,
				c => c.GameLogUnderFireBleedStrength, (c, v) => c.GameLogUnderFireBleedStrength = v,
				c => c.GameLogUnderFireBleedColor, (c, v) => c.GameLogUnderFireBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.DidntWarp, "GameLogDidntWarpCheckBox",
				c => c.GameLogDidntWarpBleedReach, (c, v) => c.GameLogDidntWarpBleedReach = v,
				c => c.GameLogDidntWarpBleedStrength, (c, v) => c.GameLogDidntWarpBleedStrength = v,
				c => c.GameLogDidntWarpBleedColor, (c, v) => c.GameLogDidntWarpBleedColor = v);
			RegisterBleedEffect(GameLogMarkerKind.DecloakEffect, "GameLogDecloakEffectCheckBox",
				c => c.GameLogDecloakEffectBleedReach, (c, v) => c.GameLogDecloakEffectBleedReach = v,
				c => c.GameLogDecloakEffectBleedStrength, (c, v) => c.GameLogDecloakEffectBleedStrength = v,
				c => c.GameLogDecloakEffectBleedColor, (c, v) => c.GameLogDecloakEffectBleedColor = v);

			// The glow's pulse, the box beside the bleed's own box (Status effects): on, the glow pulses (shape E), off it stands still
			// (shape B). Under that box in the search
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			Register(new SettingControlEntry("GameLogStatusBleedPulse", "GameLogStatusBleedPulseCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogStatusBleedPulse,
				c => c.GameLogStatusBleedPulse, (c, v) => c.GameLogStatusBleedPulse = (bool)v, contextControlName: "GameLogStatusBleedCheckBox"));

			// The order of the bleeds: the list's Priority heading is its control, so its text is the search's ("Status effects (bleed
			// effects): Priority") and a right click on it resets the order. Unset is the default order, which the tooltip and the Reset menu
			// name in the effects' names as the page's boxes read them
			Register(new SettingControlEntry("GameLogStatusEffectOrder", MainForm.StatusEffectPriorityHeaderName, "OverlayTabPage", SettingLevel.Normal, null,
				c => c.GameLogStatusEffectOrder, (c, v) => c.GameLogStatusEffectOrder = (v is List<string> order) ? new List<string>(order) : null,
				contextControlName: "StatusEffectsTitleLabel", defaultText: MainForm.StatusEffectOrderDefaultText));
		}

		// One effect's three settings. The tooltip and the search words of the reach and the strength are the same for every effect (the
		// page's tooltips); the search words of each control are its own, so a search names the effect with the part. The default the
		// tooltip and the Reset menu name is what the unset setting draws, as the control shows it (the slider's value, the dropdown's
		// first choice): the same for every effect but for the colour's swatch, which the dropdown names "Its own"
		private static void RegisterBleedEffect(
			GameLogMarkerKind kind,
			string boxName,
			Func<IThumbnailConfiguration, double?> getReach,
			Action<IThumbnailConfiguration, double?> setReach,
			Func<IThumbnailConfiguration, double?> getStrength,
			Action<IThumbnailConfiguration, double?> setStrength,
			Func<IThumbnailConfiguration, Color?> getColour,
			Action<IThumbnailConfiguration, Color?> setColour)
		{
			const string page = "OverlayTabPage";
			Register(new SettingControlEntry(SettingControls.BleedKey(kind, BleedPart.Reach), $"{SettingControls.BleedKey(kind, BleedPart.Reach)}Slider", page, SettingLevel.Normal, null,
				c => getReach(c), (c, v) => setReach(c, (double?)v), labelControlName: BleedReachHeader, contextControlName: boxName,
				textsKey: "OverlayTabPage.StatusEffectBleedReach", defaultText: () => MainForm.ReachSliderValueOf(BleedLooks.DefaultOf(kind).Value).ToString(CultureInfo.InvariantCulture)));
			Register(new SettingControlEntry(SettingControls.BleedKey(kind, BleedPart.Strength), $"{SettingControls.BleedKey(kind, BleedPart.Strength)}Slider", page, SettingLevel.Normal, null,
				c => getStrength(c), (c, v) => setStrength(c, (double?)v), labelControlName: BleedStrengthHeader, contextControlName: boxName,
				textsKey: "OverlayTabPage.StatusEffectBleedStrength", defaultText: () => OverlayLayout.BleedEdgeCells(BleedLooks.DefaultOf(kind).Value.Strength).ToString(CultureInfo.InvariantCulture)));
			Register(new SettingControlEntry(SettingControls.BleedKey(kind, BleedPart.Color), $"GameLog{kind}BleedColorPicker", page, SettingLevel.Normal, null,
				c => getColour(c), (c, v) => setColour(c, (Color?)v), labelControlName: BleedColourHeader, contextControlName: boxName,
				textsKey: "OverlayTabPage.StatusEffectBleedColor", defaultText: () => MainForm.GameLogText("BleedColourDefault", "Its own")));
		}
	}
}
