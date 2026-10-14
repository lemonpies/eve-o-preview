using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using EveOPreview.NamedPipe.Messages;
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
            this.LoginScreenCharacters.RemoveAll(string.IsNullOrWhiteSpace);

            this.CycleGroups?.RemoveAll(g => g == null);
            if (this.CycleGroups != null)
            {
                foreach (CycleGroupConfiguration group in this.CycleGroups)
                {
                    group.ForwardHotkeys?.RemoveAll(h => h == null);
                    group.BackwardHotkeys?.RemoveAll(h => h == null);
                }
            }

            PropertyInfo otherProgramsProp = typeof(ThumbnailConfiguration).GetProperty("OtherPrograms");
            if (otherProgramsProp != null && otherProgramsProp.GetValue(this) is System.Collections.IList otherProgramsList)
            {
                for (int i = otherProgramsList.Count - 1; i >= 0; i--)
                {
                    if (otherProgramsList[i] == null)
                    {
                        otherProgramsList.RemoveAt(i);
                    }
                    else
                    {
                        PropertyInfo entriesProp = otherProgramsList[i].GetType().GetProperty("Entries");
                        if (entriesProp?.GetValue(otherProgramsList[i]) is System.Collections.IList entries)
                        {
                            for (int j = entries.Count - 1; j >= 0; j--)
                            {
                                if (entries[j] == null)
                                {
                                    entries.RemoveAt(j);
                                }
                            }
                        }
                    }
                }
            }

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
                this.OverlayLabelFont = new Font(FontFamily.GenericSansSerif, 10.0F, FontStyle.Bold);
            }
            if (this.SystemNameLabelFont == null)
            {
                this.SystemNameLabelFont = new Font(FontFamily.GenericSansSerif, 10.0F, FontStyle.Bold);
            }

#if LINUX
			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, 10, 1000);
#else
			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, 100, 2000);
#endif
            this.ThumbnailResizeTimeoutPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailResizeTimeoutPeriod, 200, 5000);
            this.CycleMouseReleaseSettleMs = ThumbnailConfiguration.ApplyRestrictions(this.CycleMouseReleaseSettleMs, 0, 250);
            this.CycleMouseReleaseMaxWaitMs = ThumbnailConfiguration.ApplyRestrictions(this.CycleMouseReleaseMaxWaitMs, 0, 3000);
            this.UnminimizeNextInCycleDepth = ThumbnailConfiguration.ApplyRestrictions(this.UnminimizeNextInCycleDepth, 1, 3);
            this.UnminimizeNextInCycleSettleMs = ThumbnailConfiguration.ApplyRestrictions(this.UnminimizeNextInCycleSettleMs, 0, 2000);

            const int MinThumbnailDimension = 1;
            const int MaxThumbnailDimension = 999999;

            int minWidth = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMinimumSize.Width, MinThumbnailDimension, MaxThumbnailDimension);
            int minHeight = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMinimumSize.Height, MinThumbnailDimension, MaxThumbnailDimension);
            int maxWidth = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMaximumSize.Width, MinThumbnailDimension, MaxThumbnailDimension);
            int maxHeight = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailMaximumSize.Height, MinThumbnailDimension, MaxThumbnailDimension);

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

            if (this.PerClientThumbnailSize != null)
            {
                foreach (string key in this.PerClientThumbnailSize.Keys.ToList())
                {
                    Size size = this.PerClientThumbnailSize[key];
                    this.PerClientThumbnailSize[key] = new Size(
                        ThumbnailConfiguration.ApplyRestrictions(size.Width, this.ThumbnailMinimumSize.Width, this.ThumbnailMaximumSize.Width),
                        ThumbnailConfiguration.ApplyRestrictions(size.Height, this.ThumbnailMinimumSize.Height, this.ThumbnailMaximumSize.Height));
                }
            }
            this.ThumbnailOpacity = ThumbnailConfiguration.ApplyRestrictions((int)Math.Round(this.ThumbnailOpacity * 100.00), 20, 100) / 100.00;
            this.ThumbnailZoomFactor = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailZoomFactor, 2, 10);
			this.OverlayLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.OverlayLabelOutlineSize, 0, 10);
			this.SystemNameLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.SystemNameLabelOutlineSize, 0, 10);
			this.ActiveClientHighlightThickness = ThumbnailConfiguration.ApplyRestrictions(this.ActiveClientHighlightThickness, 1, 6);

			// A grid cell of 0 (or less) would snap a dropped thumbnail to x or y 0: it takes the default
			if (this.ThumbnailSnapToGridSizeX < 1)
			{
				this.ThumbnailSnapToGridSizeX = ThumbnailConfiguration.DefaultSnapToGridSizeX;
			}
			if (this.ThumbnailSnapToGridSizeY < 1)
			{
				this.ThumbnailSnapToGridSizeY = ThumbnailConfiguration.DefaultSnapToGridSizeY;
			}
			this.ThumbnailSnapToGridSizeX = Math.Min(this.ThumbnailSnapToGridSizeX, ThumbnailConfiguration.MaximumSnapToGridSize);
			this.ThumbnailSnapToGridSizeY = Math.Min(this.ThumbnailSnapToGridSizeY, ThumbnailConfiguration.MaximumSnapToGridSize);

			// A number an enum doesn't define (a hand-edited profile) would make the settings window throw when it shows it
			this.CaptionOnClientsStyle = ThumbnailConfiguration.DefinedOr(this.CaptionOnClientsStyle, CaptionBarStyle.DoNothing);
			if (!Enum.IsDefined(typeof(AnimationStyle), this.WindowsAnimationStyle))
			{
				// Not a style the user picked: the profile behaves as an untouched one (the constructor's style, not chosen)
				this.WindowsAnimationStyle = AnimationStyle.NoAnimationGlobal;
				this.WindowsAnimationStyleChosen = false;
			}
			this.ActiveClientHighlightDashStyle = ThumbnailConfiguration.DefinedOr(this.ActiveClientHighlightDashStyle, OutlineStyle.DashDotDot);
			this.ThumbnailZoomAnchor = ThumbnailConfiguration.DefinedOr(this.ThumbnailZoomAnchor, ZoomAnchor.NW);
			this.OverlayLabelAnchor = ThumbnailConfiguration.DefinedOr(this.OverlayLabelAnchor, ZoomAnchor.NW);
			this.SystemNameLabelAnchor = ThumbnailConfiguration.DefinedOr(this.SystemNameLabelAnchor, ZoomAnchor.NE);
			this.CycleGroupIndicatorAnchor = ThumbnailConfiguration.DefinedOr(this.CycleGroupIndicatorAnchor, ZoomAnchor.NW);
			this.AgressionAnchor = ThumbnailConfiguration.DefinedOr(this.AgressionAnchor, ZoomAnchor.E);

			if (this.AlertColors == null || this.AlertColors.Length != 10)
			{
				this.AlertColors = new Color[10];

				this.AlertColors[PipeAlertClient.AlertTypeIntel] = Color.Gold;
				this.AlertColors[PipeAlertClient.AlertTypeKill] = Color.Red;
				this.AlertColors[PipeAlertClient.AlertTypeDecloak] = Color.DeepSkyBlue;
				this.AlertColors[PipeAlertClient.AlertTypeFaction] = Color.MediumOrchid;
				this.AlertColors[PipeAlertClient.AlertTypeMiningOver] = Color.LimeGreen;
			}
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

		public IList<string> GetAllKnownClients()
		{
			// Prefer FlatLayout keys as the source of known clients
			return this.FlatLayout?.Keys?.ToList() ?? new List<string>();
		}

		// A list or dictionary a hand-edited profile holds as null ("ExecutablesToPreview": null) takes its constructor default:
		// null loads without an error, then fails at every use. Properties that are null by default (AlertColors, which
		// ApplyRestrictions builds) stay null here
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
	}
}
