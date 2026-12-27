using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using EveOPreview.Services;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ThumbnailConfiguration
	{
		/// <summary>
		/// Applies restrictions to different parameters of the config
		/// </summary>
		public void ApplyRestrictions()
		{
			this.MigrateCycleGroupsIfNeeded();
			this.ReplaceNullCollections();
			// A hand-edited "PerClientLayout": {"EVE - Alpha": null} holds nothing: without this, the get and set of a preview's
			// place throw on that entry when Alpha is in front
			foreach (string emptyLayout in this.PerClientLayout.Where(layout => layout.Value == null).Select(layout => layout.Key).ToList())
			{
				this.PerClientLayout.Remove(emptyLayout);
			}
			this.MigrateAliases();
			this.DropForeignImagePaths();
			this.DropBlankCoreMasks();
			this.CapClientLabels();
			this.LoginScreenCharacters.RemoveAll(string.IsNullOrWhiteSpace);

			this.CycleGroups?.RemoveAll(g => g == null);
			if (this.CycleGroups != null && this.CycleGroups.Count > 0)
			{
				this._cycleGroupSetupOffered = true;
			}

			if (this.CycleGroups != null)
			{
				foreach (CycleGroupConfiguration group in this.CycleGroups)
				{
					// A hand-edited or tool-written group can hold null for its name, its members or its keys: an empty one instead, so every reader
					// of a group (the Cycle groups page, the cycle keys) finds one, and an empty group is just a group with no one in it
					group.Name ??= string.Empty;
					group.ClientsOrder ??= new Dictionary<string, int>();
					group.ForwardHotkeys ??= new List<string>();
					group.BackwardHotkeys ??= new List<string>();
					group.ForwardHotkeys.RemoveAll(h => h == null);
					group.BackwardHotkeys.RemoveAll(h => h == null);
				}

				// One priority group: of a profile saved with several, the topmost keeps it
				CycleGroupPriority.KeepTopmost(this.CycleGroups);
			}

			this.CleanOtherProgramsRestrictions();

			foreach (PropertyInfo property in typeof(ThumbnailConfiguration).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (property.PropertyType == typeof(List<string>))
				{
					var list = (List<string>)property.GetValue(this);
					list?.RemoveAll(item => item == null);
				}
			}

			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, ThumbnailLimits.RefreshPeriodMin, ThumbnailLimits.RefreshPeriodMax);
			this.ThumbnailResizeTimeoutPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailResizeTimeoutPeriod, ThumbnailLimits.ResizeTimeoutPeriodMin, ThumbnailLimits.ResizeTimeoutPeriodMax);

			this.ThumbnailSize = new Size(ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailSize.Width, this.ThumbnailMinimumSize.Width, this.ThumbnailMaximumSize.Width),
				ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailSize.Height, this.ThumbnailMinimumSize.Height, this.ThumbnailMaximumSize.Height));

			// Per-client sizes (PerClientThumbnailSize) load as written, outside the minimum and maximum too: clamping them here
			// would rewrite a player's hand-edited sizes on the next save, and write the profile when nothing asked for it
			this.ThumbnailOpacity = ThumbnailConfiguration.ApplyRestrictions(ThumbnailLimits.OpacityPercentOf(this.ThumbnailOpacity), ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax) / 100.00;
			this.ThumbnailZoomFactor = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailZoomFactor, ThumbnailLimits.ZoomFactorMin, ThumbnailLimits.ZoomFactorMax);
			this.OverlayLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.OverlayLabelOutlineSize, ThumbnailLimits.OverlayLabelOutlineSizeMin, ThumbnailLimits.OverlayLabelOutlineSizeMax);
			this.SystemNameLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.SystemNameLabelOutlineSize, ThumbnailLimits.SystemNameLabelOutlineSizeMin, ThumbnailLimits.SystemNameLabelOutlineSizeMax);
			this.ClientLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.ClientLabelOutlineSize, ThumbnailLimits.ClientLabelOutlineSizeMin, ThumbnailLimits.ClientLabelOutlineSizeMax);
			this.ActiveClientHighlightThickness = ThumbnailConfiguration.ApplyRestrictions(this.ActiveClientHighlightThickness, ThumbnailLimits.ActiveClientHighlightThicknessMin, ThumbnailLimits.ActiveClientHighlightThicknessMax);

			// A number an enum doesn't define (a hand-edited profile) would make the settings window throw when it shows it
			this.CaptionOnClientsStyle = ThumbnailConfiguration.LoadedCaptionStyle(this.CaptionOnClientsStyle);
			if (!Enum.IsDefined(typeof(AnimationStyle), this.WindowsAnimationStyle))
			{
				// Not a style the user picked: the profile behaves as an untouched one (the constructor's style, not chosen)
				this.WindowsAnimationStyle = ThumbnailLimits.WindowsAnimationStyleDefault;
				this.WindowsAnimationStyleChosen = false;
			}
			this.WindowsAnimationStyle = ThumbnailConfiguration.LoadedAnimationStyle(this.WindowsAnimationStyle);
			// Dash-dotted or dash-dot-dotted from an EVE-O earlier (3 and 4): a patterned line stays patterned, as Dash
			this.ActiveClientHighlightDashStyle = ThumbnailConfiguration.LoadedOutlineStyle(this.ActiveClientHighlightDashStyle);
			this.ThumbnailZoomAnchor = ThumbnailConfiguration.DefinedOr(this.ThumbnailZoomAnchor, ThumbnailLimits.ThumbnailZoomAnchorDefault);
			this.OverlayLabelAnchor = ThumbnailConfiguration.DefinedOr(this.OverlayLabelAnchor, ThumbnailLimits.OverlayLabelAnchorDefault);
			this.SystemNameLabelAnchor = ThumbnailConfiguration.DefinedOr(this.SystemNameLabelAnchor, ThumbnailLimits.SystemNameLabelAnchorDefault);
			this.ClientLabelAnchor = ThumbnailConfiguration.DefinedOr(this.ClientLabelAnchor, ThumbnailLimits.ClientLabelAnchorDefault);
			this.GameLogIconAnchor = ThumbnailConfiguration.DefinedOr(this.GameLogIconAnchor, ThumbnailLimits.GameLogIconAnchorDefault);
			// A hand-edited place: each share kept from 0 to 1 to three decimals; one that is no number leaves the component at its anchor
			this.OverlayLabelPlace = ThumbnailConfiguration.RestrictedPlace(this.OverlayLabelPlace);
			this.SystemNameLabelPlace = ThumbnailConfiguration.RestrictedPlace(this.SystemNameLabelPlace);
			this.ClientLabelPlace = ThumbnailConfiguration.RestrictedPlace(this.ClientLabelPlace);
			this.GameLogIconPlace = ThumbnailConfiguration.RestrictedPlace(this.GameLogIconPlace);
			this.GameLogDamagePlace = ThumbnailConfiguration.RestrictedPlace(this.GameLogDamagePlace);
			this.WormholeClassPlace = ThumbnailConfiguration.RestrictedPlace(this.WormholeClassPlace);
			// A map view of an EVE-O earlier (2 to 6, the region map with an overlay): the region map it was. A page a newer EVE-O wrote,
			// or a hand-edited number: the system's own page
			this.DotlanButtonPage = ThumbnailConfiguration.LoadedDotlanPage(this.DotlanButtonPage);
			// An imported or hand-edited size outside 50 to 300 percent
			this.IntelButtonScalePercent = ThumbnailLimits.ClampIntelButtonScalePercent(this.IntelButtonScalePercent);
			// The Dotlan button's own, only where the profile holds one: one it does not hold stays the intel button's
			if (this._dotlanButtonScalePercent.HasValue)
			{
				this.DotlanButtonScalePercent = ThumbnailLimits.ClampIntelButtonScalePercent(this.DotlanButtonScalePercent);
			}
			this.GameLogIconSizePercent = ThumbnailConfiguration.ApplyRestrictions(this.GameLogIconSizePercent, ThumbnailLimits.GameLogIconSizePercentMin, ThumbnailLimits.GameLogIconSizePercentMax);
			this.GameLogMaxSimultaneousSymbols = ThumbnailConfiguration.ApplyRestrictions(this.GameLogMaxSimultaneousSymbols, ThumbnailLimits.GameLogMaxSymbolsMin, ThumbnailLimits.GameLogMaxSymbolsMax);
			// The Status markers tab: a profile from before with its bleed off loads with every Bleed box unticked; the reach and the strength
			// held to what the sliders set; the order read by its rule (left out again when it is the default order); a bleed colour that is the
			// status's own is kept as none (left out again)
			this.ApplyLegacyStatusBleed();
			this.GameLogBleedReach = ThumbnailLimits.BleedReachOf(this.GameLogBleedReach);
			this.GameLogBleedStrength = ThumbnailLimits.BleedStrengthOf(this.GameLogBleedStrength);
			this.GameLogStatusOrder = StatusOrder.SettingOf(this.GameLogStatusOrder);
			foreach (StatusMarkerRow row in StatusMarkerRows.All)
			{
				row.SetBleedColor(this, row.BleedColorOf(this));
			}
			// null is what a hand-edited profile can hold: the field shows and the reader asks for an empty text
			this.GameLogFolder = (this.GameLogFolder ?? string.Empty).Trim();
		}

		// Converts the legacy fixed CycleGroup1..5 properties into the dynamic CycleGroups list
		// the first time an old config (ConfigVersion < 2) is loaded.
		private void MigrateCycleGroupsIfNeeded()
		{
			if (this.CycleGroups == null)
			{
				this.CycleGroups = new List<CycleGroupConfiguration>();
			}

			if (this.ConfigVersion >= 2)
			{
				return;
			}

			// A file below version 2 that already holds named groups keeps them: the legacy keys never write over them
			if (!this.CycleGroups.Any(group => group != null))
			{
				this.CycleGroups = new List<CycleGroupConfiguration>();
				this.AddLegacyCycleGroup("Group 1", this.CycleGroup1ForwardHotkeys, this.CycleGroup1BackwardHotkeys, this.CycleGroup1ClientsOrder);
				this.AddLegacyCycleGroup("Group 2", this.CycleGroup2ForwardHotkeys, this.CycleGroup2BackwardHotkeys, this.CycleGroup2ClientsOrder);
				this.AddLegacyCycleGroup("Group 3", this.CycleGroup3ForwardHotkeys, this.CycleGroup3BackwardHotkeys, this.CycleGroup3ClientsOrder);
				this.AddLegacyCycleGroup("Group 4", this.CycleGroup4ForwardHotkeys, this.CycleGroup4BackwardHotkeys, this.CycleGroup4ClientsOrder);
				this.AddLegacyCycleGroup("Group 5", this.CycleGroup5ForwardHotkeys, this.CycleGroup5BackwardHotkeys, this.CycleGroup5ClientsOrder);
			}

			this.ConfigVersion = 2;
		}

		// The legacy keys' defaults (F13 to F16 for groups 1 and 2, from the constructor) are no player's keys: a profile file is read
		// with none of them (ConfigurationStorage.ParseProfile), so a legacy file's groups get only the keys the file holds, and a group
		// starts with no keys. The legacy keys are never written
		internal void ClearLegacyCycleGroupKeys()
		{
			this.CycleGroup1ForwardHotkeys = new List<string>();
			this.CycleGroup1BackwardHotkeys = new List<string>();
			this.CycleGroup2ForwardHotkeys = new List<string>();
			this.CycleGroup2BackwardHotkeys = new List<string>();
		}

		private void AddLegacyCycleGroup(string name, List<string> forward, List<string> backward, Dictionary<string, int> order)
		{
			this.CycleGroups.Add(new CycleGroupConfiguration
			{
				Name = name,
				ForwardHotkeys = CleanHotkeyList(forward),
				BackwardHotkeys = CleanHotkeyList(backward),
				ClientsOrder = (order != null) ? new Dictionary<string, int>(order) : new Dictionary<string, int>()
			});
		}

		private static List<string> CleanHotkeyList(List<string> source)
		{
			// Drop the empty placeholder entries the legacy defaults used.
			return (source == null)
				? new List<string>()
				: source.Where(hotkey => !string.IsNullOrWhiteSpace(hotkey)).ToList();
		}

		// Whether an overwrite image may be opened: a full drive-letter path on a fixed drive. A UNC or device path, or a network
		// drive, would make Windows contact a host that a shared profile's author picked
		internal static bool IsLocalImagePath(string path)
		{
			return (path != null) && (path.Length > 3) && char.IsAsciiLetter(path[0]) && (path[1] == ':') && ((path[2] == '\\') || (path[2] == '/'))
				&& RecycleBin.IsOnFixedDrive(path);
		}

		// Whether a path leads to another host or a device: a UNC, \\?\, \\.\ or \??\ path, or a drive letter mapped to a share
		internal static bool IsNetworkImagePath(string path)
		{
			return ThumbnailConfiguration.IsNetworkImagePath(path, drive => new DriveInfo(drive).DriveType);
		}

		internal static bool IsNetworkImagePath(string path, Func<string, DriveType> driveTypeOf)
		{
			string trimmed = path?.TrimStart() ?? string.Empty;
			if (trimmed.Length < 2)
			{
				return false;
			}

			if (((trimmed[0] == '\\') || (trimmed[0] == '/')) && ((trimmed[1] == '\\') || (trimmed[1] == '/')))
			{
				return true;
			}

			return trimmed.StartsWith(@"\??\", StringComparison.Ordinal)
				|| (char.IsAsciiLetter(trimmed[0]) && (trimmed[1] == ':') && (driveTypeOf(trimmed.Substring(0, 1)) == DriveType.Network));
		}

		// Every load and import: no path to an image on another host or a device stays. One on a drive that is not there now does: an
		// unplugged drive must not cost the player the path, and the preview opens none but a fixed drive's (IsLocalImagePath). A
		// character's empty text (the colour with no image) stays too
		private void DropForeignImagePaths()
		{
			if (ThumbnailConfiguration.IsNetworkImagePath(this.PreventPreviewImage))
			{
				this.PreventPreviewImage = string.Empty;
			}

			foreach (string title in this.PerClientPreventPreviewImage
				.Where(image => ThumbnailConfiguration.IsNetworkImagePath(image.Value))
				.Select(image => image.Key).ToList())
			{
				this.PerClientPreventPreviewImage.Remove(title);
			}
		}

		// A blank mask is no mask: kept, it would be built as every core and set on a client whose All cores box is ticked
		private void DropBlankCoreMasks()
		{
			foreach (string title in this.PerClientCoreAffinity.Where(mask => string.IsNullOrWhiteSpace(mask.Value)).Select(mask => mask.Key).ToList())
			{
				this.PerClientCoreAffinity.Remove(title);
			}
		}

		// The longest per-character label a loaded or imported profile keeps: the Characters grid's own limit. A longer one is cut
		// (security pass 4, SC2/SS4: a label is painted on every preview). Shorter labels are left as they are
		public const int MaxClientLabelLength = 64;

		private void CapClientLabels()
		{
			foreach (KeyValuePair<string, string> label in this.PerClientLabels.ToList())
			{
				string text = (label.Value ?? string.Empty).Trim();
				if (text.Length > ThumbnailConfiguration.MaxClientLabelLength)
				{
					this.PerClientLabels[label.Key] = ThumbnailConfiguration.CapClientLabel(text);
				}
			}
		}

		// The label, trimmed and cut to MaxClientLabelLength
		public static string CapClientLabel(string label)
		{
			string text = (label ?? string.Empty).Trim();
			if (text.Length <= ThumbnailConfiguration.MaxClientLabelLength)
			{
				return text;
			}

			int length = ThumbnailConfiguration.MaxClientLabelLength;
			// Not between the two halves of a surrogate pair
			if (char.IsHighSurrogate(text[length - 1]))
			{
				length--;
			}

			return text.Substring(0, length);
		}

		// A profile from before the Alias column went: each alias is the character's label and its name is hidden. A label
		// the profile already has for that character stays. The labels are switched on with them, unless the profile says they are off:
		// with its name hidden and its label not drawn, such a preview would say nothing. Once, then the old key is gone and is not written again
		private void MigrateAliases()
		{
			Dictionary<string, string> aliases = this._legacyAliases;
			this._legacyAliases = null;
			foreach (KeyValuePair<string, string> alias in aliases ?? new Dictionary<string, string>())
			{
				string label = (alias.Value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(alias.Key) || (label.Length == 0) || KnownCharacters.IsExample(alias.Key))
				{
					continue;
				}

				this.PerClientLabels.TryAdd(alias.Key, label);
				this.PerClientHideName[alias.Key] = true;
				this._clientLabelEnabled ??= true;
			}
		}

		// A list or dictionary a hand-edited profile holds as null ("ExecutablesToPreview": null) takes its constructor default:
		// null loads without an error, then fails at every use. Properties that are null by default stay null here
		private void ReplaceNullCollections()
		{
			ThumbnailConfiguration defaults = null;
			foreach (PropertyInfo property in typeof(ThumbnailConfiguration).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (property.GetIndexParameters().Length > 0 || property.GetMethod == null || property.GetSetMethod(true) == null
					|| property.PropertyType == typeof(string) || property.PropertyType.IsValueType
					|| !typeof(System.Collections.IEnumerable).IsAssignableFrom(property.PropertyType)
					|| property.GetCustomAttribute<JsonIgnoreAttribute>() != null
					|| property.GetValue(this) != null)
				{
					continue;
				}

				defaults ??= new ThumbnailConfiguration();
				property.SetValue(this, property.GetValue(defaults));
			}
		}

		private static T DefinedOr<T>(T value, T fallback) where T : struct, Enum
		{
			return Enum.IsDefined(typeof(T), value) ? value : fallback;
		}

		// The decimals a place's share keeps
		private const int PlaceDecimals = 3;

		// A place each share of which is kept from 0 to 1 to three decimals; null for none, or for one with a share that is no number
		internal static PartPlace? RestrictedPlace(PartPlace? place)
		{
			if (!place.HasValue || !place.Value.IsFinite)
			{
				return null;
			}

			return place.Value.Rounded(ThumbnailConfiguration.PlaceDecimals);
		}

		// The numbers 2 to 6 the map views had earlier (DotlanPage's comment)
		private const int FirstOldMapView = 2;
		private const int LastOldMapView = 6;

		private static DotlanPage LoadedDotlanPage(DotlanPage page)
		{
			int number = (int)page;
			return ((number >= ThumbnailConfiguration.FirstOldMapView) && (number <= ThumbnailConfiguration.LastOldMapView))
				? DotlanPage.Region
				: ThumbnailConfiguration.DefinedOr(page, DotlanPage.System);
		}

		// The numbers 3 and 4 of two patterned styles there were earlier; a third's 2 is DualComet's now (OutlineStyle's comment)
		private const int FirstOldPatternedStyle = 3;
		private const int LastOldPatternedStyle = 4;

		internal static OutlineStyle LoadedOutlineStyle(OutlineStyle style)
		{
			int number = (int)style;
			return ((number >= ThumbnailConfiguration.FirstOldPatternedStyle) && (number <= ThumbnailConfiguration.LastOldPatternedStyle))
				? OutlineStyle.Dash
				: ThumbnailConfiguration.DefinedOr(style, ThumbnailLimits.ActiveClientHighlightDashStyleDefault);
		}

		// The Setup page's Caption bar is Shown (Windows' own) or Hidden: a profile of an EVE-O earlier that always showed it is Shown
		internal static CaptionBarStyle LoadedCaptionStyle(CaptionBarStyle style)
		{
			return (style == CaptionBarStyle.ForceCaptionBar)
				? CaptionBarStyle.DoNothing
				: ThumbnailConfiguration.DefinedOr(style, ThumbnailLimits.CaptionOnClientsStyleDefault);
		}

		// The Setup page's Animation is Shown (Windows' own) or Hidden, for the EVE windows only: a profile of an EVE-O earlier that hid it for
		// all windows is Hidden
		internal static AnimationStyle LoadedAnimationStyle(AnimationStyle style)
		{
			return (style == AnimationStyle.NoAnimationGlobal) ? AnimationStyle.NoAnimationEve : style;
		}

		private static int ApplyRestrictions(int value, int minimum, int maximum)
		{
			if (value <= minimum)
			{
				return minimum;
			}

			if (value >= maximum)
			{
				return maximum;
			}

			return value;
		}

		partial void CleanOtherProgramsRestrictions();
	}
}
