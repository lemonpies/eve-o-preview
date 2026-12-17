using System;
using System.Collections.Generic;
using System.Drawing;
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
					group.ForwardHotkeys?.RemoveAll(h => h == null);
					group.BackwardHotkeys?.RemoveAll(h => h == null);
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

			if (this.OverlayLabelFont == null)
			{
				this.OverlayLabelFont = ThumbnailLimits.CreateDefaultFont();
			}
			if (this.SystemNameLabelFont == null)
			{
				this.SystemNameLabelFont = ThumbnailLimits.CreateDefaultFont();
			}

			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, ThumbnailLimits.RefreshPeriodMin, ThumbnailLimits.RefreshPeriodMax);
			this.ThumbnailResizeTimeoutPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailResizeTimeoutPeriod, ThumbnailLimits.ResizeTimeoutPeriodMin, ThumbnailLimits.ResizeTimeoutPeriodMax);

			// The delay before the previews are hidden is not a setting any more: the value a profile holds (0 for none, 5 or 10 as the
			// settings window let it be set, a hand-edited negative one) loads without error and is replaced by the fixed delay, so the
			// preview manager reads one delay whatever the profile says
			this.HideThumbnailsDelay = ThumbnailLimits.HideThumbnailsDelayFixed;

			int minWidth = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMinimumSize.Width, ThumbnailLimits.MinThumbnailDimension, ThumbnailLimits.MaxThumbnailDimension);
			int minHeight = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMinimumSize.Height, ThumbnailLimits.MinThumbnailDimension, ThumbnailLimits.MaxThumbnailDimension);
			int maxWidth = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMaximumSize.Width, ThumbnailLimits.MinThumbnailDimension, ThumbnailLimits.MaxThumbnailDimension);
			int maxHeight = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMaximumSize.Height, ThumbnailLimits.MinThumbnailDimension, ThumbnailLimits.MaxThumbnailDimension);

			if (minWidth > maxWidth)
			{
				maxWidth = minWidth;
			}
			if (minHeight > maxHeight)
			{
				maxHeight = minHeight;
			}

			this.ThumbnailMinimumSize = new Size(minWidth, minHeight);
			this.ThumbnailMaximumSize = new Size(maxWidth, maxHeight);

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
			this.CaptionOnClientsStyle = ThumbnailConfiguration.DefinedOr(this.CaptionOnClientsStyle, ThumbnailLimits.CaptionOnClientsStyleDefault);
			if (!Enum.IsDefined(typeof(AnimationStyle), this.WindowsAnimationStyle))
			{
				// Not a style the user picked: the profile behaves as an untouched one (the constructor's style, not chosen)
				this.WindowsAnimationStyle = ThumbnailLimits.WindowsAnimationStyleDefault;
				this.WindowsAnimationStyleChosen = false;
			}
			// Dotted, dash-dotted or dash-dot-dotted from an EVE-O earlier (2 to 4): a patterned line stays patterned, as Dash
			this.ActiveClientHighlightDashStyle = ThumbnailConfiguration.LoadedOutlineStyle(this.ActiveClientHighlightDashStyle);
			this.ThumbnailZoomAnchor = ThumbnailConfiguration.DefinedOr(this.ThumbnailZoomAnchor, ThumbnailLimits.ThumbnailZoomAnchorDefault);
			this.OverlayLabelAnchor = ThumbnailConfiguration.DefinedOr(this.OverlayLabelAnchor, ThumbnailLimits.OverlayLabelAnchorDefault);
			this.SystemNameLabelAnchor = ThumbnailConfiguration.DefinedOr(this.SystemNameLabelAnchor, ThumbnailLimits.SystemNameLabelAnchorDefault);
			this.ClientLabelAnchor = ThumbnailConfiguration.DefinedOr(this.ClientLabelAnchor, ThumbnailLimits.ClientLabelAnchorDefault);
			this.CycleGroupIndicatorAnchor = ThumbnailConfiguration.DefinedOr(this.CycleGroupIndicatorAnchor, ThumbnailLimits.CycleGroupIndicatorAnchorDefault);
			this.GameLogIconAnchor = ThumbnailConfiguration.DefinedOr(this.GameLogIconAnchor, ThumbnailLimits.GameLogIconAnchorDefault);
			// A map view of an EVE-O earlier (2 to 6, the region map with an overlay): the region map it was. A page a newer EVE-O wrote,
			// or a hand-edited number: the system's own page
			this.DotlanButtonPage = ThumbnailConfiguration.LoadedDotlanPage(this.DotlanButtonPage);
			// An imported or hand-edited size outside 50 to 300 percent
			this.IntelButtonScalePercent = ThumbnailConfiguration.ApplyRestrictions(this.IntelButtonScalePercent, ThumbnailLimits.IntelButtonScalePercentMin, ThumbnailLimits.IntelButtonScalePercentMax);
			// The Dotlan button's own, only where the profile holds one: one it does not hold stays the intel button's
			if (this._dotlanButtonScalePercent.HasValue)
			{
				this.DotlanButtonScalePercent = ThumbnailConfiguration.ApplyRestrictions(this.DotlanButtonScalePercent, ThumbnailLimits.IntelButtonScalePercentMin, ThumbnailLimits.IntelButtonScalePercentMax);
			}
			this.GameLogIconSizePercent = ThumbnailConfiguration.ApplyRestrictions(this.GameLogIconSizePercent, ThumbnailLimits.GameLogIconSizePercentMin, ThumbnailLimits.GameLogIconSizePercentMax);
			// The Status markers tab: a profile from before with its bleed off loads with every Bleed box unticked; the reach and the strength
			// held to what the sliders set; the order read by its rule (left out again when it is the drawn order); a bleed colour of a number
			// no choice has is Its own
			this.ApplyLegacyStatusBleed();
			this.GameLogBleedReach = ThumbnailLimits.BleedReachOf(this.GameLogBleedReach);
			this.GameLogBleedStrength = ThumbnailLimits.BleedStrengthOf(this.GameLogBleedStrength);
			this.GameLogStatusOrder = StatusOrder.SettingOf(this.GameLogStatusOrder);
			foreach (StatusMarkerRow row in StatusMarkerRows.All)
			{
				row.SetBleedColor(this, ThumbnailConfiguration.DefinedOr(row.BleedColorOf(this), StatusBleedColor.ItsOwn));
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

			this.CycleGroups = new List<CycleGroupConfiguration>();
			this.AddLegacyCycleGroup("Group 1", this.CycleGroup1ForwardHotkeys, this.CycleGroup1BackwardHotkeys, this.CycleGroup1ClientsOrder);
			this.AddLegacyCycleGroup("Group 2", this.CycleGroup2ForwardHotkeys, this.CycleGroup2BackwardHotkeys, this.CycleGroup2ClientsOrder);
			this.AddLegacyCycleGroup("Group 3", this.CycleGroup3ForwardHotkeys, this.CycleGroup3BackwardHotkeys, this.CycleGroup3ClientsOrder);
			this.AddLegacyCycleGroup("Group 4", this.CycleGroup4ForwardHotkeys, this.CycleGroup4BackwardHotkeys, this.CycleGroup4ClientsOrder);
			this.AddLegacyCycleGroup("Group 5", this.CycleGroup5ForwardHotkeys, this.CycleGroup5BackwardHotkeys, this.CycleGroup5ClientsOrder);

			this.ConfigVersion = 2;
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
		// the profile already has for that character stays. Once, then the old key is gone and is not written again
		private void MigrateAliases()
		{
			Dictionary<string, string> aliases = this._legacyAliases;
			this._legacyAliases = null;
			foreach (KeyValuePair<string, string> alias in aliases ?? new Dictionary<string, string>())
			{
				string label = (alias.Value ?? string.Empty).Trim();
				if (string.IsNullOrEmpty(alias.Key) || (label.Length == 0))
				{
					continue;
				}

				this.PerClientLabels.TryAdd(alias.Key, label);
				this.PerClientHideName[alias.Key] = true;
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

		// The numbers 2 to 4 the patterned styles other than Dash had earlier (OutlineStyle's comment)
		private const int FirstOldPatternedStyle = 2;
		private const int LastOldPatternedStyle = 4;

		internal static OutlineStyle LoadedOutlineStyle(OutlineStyle style)
		{
			int number = (int)style;
			return ((number >= ThumbnailConfiguration.FirstOldPatternedStyle) && (number <= ThumbnailConfiguration.LastOldPatternedStyle))
				? OutlineStyle.Dash
				: ThumbnailConfiguration.DefinedOr(style, ThumbnailLimits.ActiveClientHighlightDashStyleDefault);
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
