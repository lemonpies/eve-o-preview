using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// What EVE-X-Preview and EVE MultiPreview keep once for all their profiles (global_Settings) and EVE-O keeps in each: every imported
	// profile takes it. A setting the file doesn't have is left out, so the profile keeps EVE-O's own default. What is taken is reported under
	// EVE-O's key with the value EVE-O gets, as the EVE-APM reader does: the Summary names a setting by that key
	public static partial class ProfileImportReader
	{
		// The name of the login screens' cycle group: the label the Characters page has for the login screen
		private const string LoginScreenTextKey = "Windowless.t.48f88e92e0";

		private static void TakeEveXGlobalSettings(JObject globalSettings, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			void Take(string key, string target, bool isOpposite = false) => TakeEveXFlag(globalSettings, key, target, isOpposite, eveoRoot, kept, dropped);

			// 1: the hotkeys act everywhere; 0: only while an EVE client is in front
			Take("Global_Hotkeys", "ContextualDisable", isOpposite: true);
			Take("HideActiveThumbnail", "HideActiveClientThumbnail");
			Take("LockPositions", "LockThumbnailLocation");
			Take("LockResizeAspect", "LockThumbnailSizeRatio");
			Take("ShowSystemName", "GameLogSystemName");
			Take("MinimizeToTray", "MinimizeToTray");

			TakeEveXPreviewSize(globalSettings["ThumbnailStartLocation"], eveoRoot, kept, changed, dropped);
			TakeEveXLabels(globalSettings["ThumbnailAnnotations"] as JObject, eveoRoot, kept, dropped);

			List<string> hideHotkeys = ReadEveXHotkey(globalSettings["HideShowThumbnailsHotkey"]?.ToString(), "ToggleHideAllPreviewsHotkeys", "converted hotkey", changed, dropped);
			if (hideHotkeys.Count > 0)
			{
				eveoRoot["ToggleHideAllPreviewsHotkeys"] = JArray.FromObject(hideHotkeys);
			}
		}

		// Whether the cycle keys also work while a modifier they don't name is held. EVE-X-Preview says it per key, with AutoHotkey's leading
		// '*'; EVE MultiPreview has one setting for every hotkey, on by default (HotkeyWildcardModifiers). EVE-O has one for the cycle groups'
		// keys: a '*' on any of them turns it on. A character's own key never works so in EVE-O, and its '*' is only left off
		private static void TakeEveXHeldModifiers(JObject globalSettings, bool groupKeyHasWildcard, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> dropped)
		{
			const string target = "SwitchKeysWithHeldModifiers";
			if (!groupKeyHasWildcard)
			{
				TakeEveXFlag(globalSettings, "HotkeyWildcardModifiers", target, false, eveoRoot, kept, dropped);
				return;
			}

			eveoRoot[target] = true;
			kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, target, ImportEntryKind.Kept, null, true.ToString(), null, null));
		}

		private static void TakeEveXFlag(
			JObject globalSettings,
			string key,
			string target,
			bool isOpposite,
			JObject eveoRoot,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> dropped)
		{
			JToken token = globalSettings[key];
			if (!HoldsAValue(token))
			{
				return;
			}

			ProfileImportSections.TryGetSection(target, out ProfileImportSection section);
			if (!TryReadEveXFlag(token, out bool stored))
			{
				dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, token.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
				return;
			}

			bool value = stored != isOpposite;
			eveoRoot[target] = value;
			kept.Add(new ProfileImportEntry(section, target, ImportEntryKind.Kept, null, value.ToString(), null, null));
		}

		// ThumbnailStartLocation's width and height, the size of every new preview -> ThumbnailSize, inside EVE-O's fixed limits
		private static void TakeEveXPreviewSize(JToken startLocation, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			if (!HoldsAValue(startLocation))
			{
				return;
			}

			if (!(startLocation is JObject start) || !TryReadValue(start["width"], out int width) || !TryReadValue(start["height"], out int height) || width <= 0 || height <= 0)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailStartLocation", ImportEntryKind.Dropped, startLocation.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "invalid size format"));
				return;
			}

			Size smallest = ThumbnailLimits.ThumbnailMinimumSizeDefault;
			Size largest = ThumbnailLimits.ThumbnailMaximumSizeDefault;
			Size size = new Size(Math.Clamp(width, smallest.Width, largest.Width), Math.Clamp(height, smallest.Height, largest.Height));
			eveoRoot["ThumbnailSize"] = JToken.FromObject(size);
			if (size == new Size(width, height))
			{
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSize", ImportEntryKind.Kept, null, $"{width}, {height}", null, null));
			}
			else
			{
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSize", ImportEntryKind.Changed, $"{width}, {height}", $"{size.Width}, {size.Height}", "clamped", $"clamped from {width}x{height} to {size.Width}x{size.Height}"));
			}
		}

		// EVE MultiPreview's label per character -> PerClientLabels. It draws them always, EVE-O only while ClientLabelEnabled is on
		private static void TakeEveXLabels(JObject annotations, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> dropped)
		{
			Dictionary<string, string> labels = new Dictionary<string, string>();
			foreach (JProperty annotation in annotations?.Properties() ?? Enumerable.Empty<JProperty>())
			{
				string text = annotation.Value?.ToString();
				if (string.IsNullOrWhiteSpace(text) || ProfileImportHelpers.IsEveLoginScreenTitle(annotation.Name))
				{
					continue;
				}

				if (ProfileImportSections.IsSamplePlaceholder(annotation.Name))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientLabels[{annotation.Name}]", ImportEntryKind.Dropped, text, null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				string title = NormalizeEveXTitle(annotation.Name);
				labels[title] = ThumbnailConfiguration.CapClientLabel(text);
				kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientLabels[{title}]", ImportEntryKind.Kept, null, labels[title], null, null));
			}

			if (labels.Count > 0)
			{
				eveoRoot["PerClientLabels"] = JObject.FromObject(labels);
				eveoRoot["ClientLabelEnabled"] = true;
				kept.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientLabelEnabled", ImportEntryKind.Kept, null, true.ToString(), null, null));
			}
		}

		// EVE MultiPreview's keys that cycle the clients on the login screen -> a cycle group whose one member stands for every login screen
		private static void AddEveXLoginScreenGroup(
			JObject globalSettings,
			List<CycleGroupConfiguration> cycleGroups,
			ref bool groupKeyHasWildcard,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const string forwardKey = "CharSelect_ForwardHotkey";
			const string backwardKey = "CharSelect_BackwardHotkey";
			string forward = globalSettings[forwardKey]?.ToString();
			string backward = globalSettings[backwardKey]?.ToString();
			if (!TryReadEveXFlag(globalSettings["CharSelect_CyclingEnabled"], out bool isOn) || !isOn)
			{
				foreach ((string key, string raw) in new[] { (forwardKey, forward), (backwardKey, backward) })
				{
					if (!string.IsNullOrWhiteSpace(raw))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, key, ImportEntryKind.Dropped, raw, null, "refused", TurnedOffDetail));
					}
				}

				return;
			}

			string name = ProfileImportSections.UniqueName(LocalizationExtensions.GetString(LoginScreenTextKey, "Login Screen"),
				candidate => cycleGroups.Any(group => string.Equals(group.Name, candidate, StringComparison.OrdinalIgnoreCase)));
			CycleGroupConfiguration login = new CycleGroupConfiguration
			{
				Name = name,
				ClientsOrder = new Dictionary<string, int> { { "EVE", 1 } },
				ForwardHotkeys = ReadEveXGroupKey(forward, $"{name}.ForwardHotkeys", ref groupKeyHasWildcard, changed, dropped),
				BackwardHotkeys = ReadEveXGroupKey(backward, $"{name}.BackwardHotkeys", ref groupKeyHasWildcard, changed, dropped)
			};
			if (login.ForwardHotkeys.Count + login.BackwardHotkeys.Count == 0)
			{
				return;
			}

			cycleGroups.Add(login);
			kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Kept, null, "1 clients", null, null));
		}
	}
}
