using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Configuration.Implementation
{
	// Copy settings and Paste settings of the More settings window: the named per-client settings of one title as they were when copied
	// (each its entry, or none), held in memory only, and written over another title's entries of the same settings: an entry the copy has
	// is written, one it lacks is taken out, so the other title ends as the copied one was. A setting the copy didn't take is left as it is
	internal sealed class ClientSettingsCopy
	{
		// Each per-client setting a copy can take, by its name: the profile's map of it, made first when it is to be written
		private static readonly Dictionary<string, Func<IThumbnailConfiguration, bool, IDictionary>> Maps =
			new Dictionary<string, Func<IThumbnailConfiguration, bool, IDictionary>>(StringComparer.Ordinal)
			{
				[nameof(IThumbnailConfiguration.PerClientPreventPreviews)] = (p, make) => make ? p.PerClientPreventPreviews ??= new Dictionary<string, bool>() : p.PerClientPreventPreviews,
				[nameof(IThumbnailConfiguration.PerClientPreventPreviewColor)] = (p, make) => make ? p.PerClientPreventPreviewColor ??= new Dictionary<string, Color>() : p.PerClientPreventPreviewColor,
				[nameof(IThumbnailConfiguration.PerClientPreventPreviewImage)] = (p, make) => make ? p.PerClientPreventPreviewImage ??= new Dictionary<string, string>() : p.PerClientPreventPreviewImage,
				[nameof(IThumbnailConfiguration.PerClientThumbnailSize)] = (p, make) => make ? p.PerClientThumbnailSize ??= new Dictionary<string, Size>() : p.PerClientThumbnailSize,
				[nameof(IThumbnailConfiguration.PerClientOpacity)] = (p, make) => make ? p.PerClientOpacity ??= new Dictionary<string, int>() : p.PerClientOpacity,
				[nameof(IThumbnailConfiguration.PerClientZoomFactor)] = (p, make) => make ? p.PerClientZoomFactor ??= new Dictionary<string, int>() : p.PerClientZoomFactor,
				[nameof(IThumbnailConfiguration.PerClientZoomAnchor)] = (p, make) => make ? p.PerClientZoomAnchor ??= new Dictionary<string, ZoomAnchor>() : p.PerClientZoomAnchor,
				[nameof(IThumbnailConfiguration.PerClientActiveClientHighlightColor)] = (p, make) => make ? p.PerClientActiveClientHighlightColor ??= new Dictionary<string, Color>() : p.PerClientActiveClientHighlightColor,
				[nameof(IThumbnailConfiguration.PerClientLabels)] = (p, make) => make ? p.PerClientLabels ??= new Dictionary<string, string>() : p.PerClientLabels,
				[nameof(IThumbnailConfiguration.PerClientCoreAffinity)] = (p, make) => make ? p.PerClientCoreAffinity ??= new Dictionary<string, string>() : p.PerClientCoreAffinity,
				[nameof(IThumbnailConfiguration.PerClientHideName)] = (p, make) => make ? p.PerClientHideName ??= new Dictionary<string, bool>() : p.PerClientHideName,
				[nameof(IThumbnailConfiguration.PerClientHideSystemName)] = (p, make) => make ? p.PerClientHideSystemName ??= new Dictionary<string, bool>() : p.PerClientHideSystemName,
				[nameof(IThumbnailConfiguration.PerClientHideLabel)] = (p, make) => make ? p.PerClientHideLabel ??= new Dictionary<string, bool>() : p.PerClientHideLabel,
				[nameof(IThumbnailConfiguration.PerClientHideHighlight)] = (p, make) => make ? p.PerClientHideHighlight ??= new Dictionary<string, bool>() : p.PerClientHideHighlight,
				[nameof(IThumbnailConfiguration.PerClientHideDamageMeter)] = (p, make) => make ? p.PerClientHideDamageMeter ??= new Dictionary<string, bool>() : p.PerClientHideDamageMeter,
				[nameof(IThumbnailConfiguration.PerClientHideWormholeClass)] = (p, make) => make ? p.PerClientHideWormholeClass ??= new Dictionary<string, bool>() : p.PerClientHideWormholeClass,
				[nameof(IThumbnailConfiguration.PerClientHideStatusMarkers)] = (p, make) => make ? p.PerClientHideStatusMarkers ??= new Dictionary<string, bool>() : p.PerClientHideStatusMarkers,
				[nameof(IThumbnailConfiguration.PerClientRefusedMarkers)] = (p, make) => make ? p.PerClientRefusedMarkers ??= new Dictionary<string, List<string>>() : p.PerClientRefusedMarkers,
				[nameof(IThumbnailConfiguration.PerClientRefusedBleeds)] = (p, make) => make ? p.PerClientRefusedBleeds ??= new Dictionary<string, List<string>>() : p.PerClientRefusedBleeds,
			};

		// Each setting taken, by its name: the title's entry then (a list copied, so the profile and the copy never share one), or null for none
		private readonly Dictionary<string, object> _entries = new Dictionary<string, object>(StringComparer.Ordinal);

		private ClientSettingsCopy()
		{
		}

		/// <summary>The named settings of a title as they are now.</summary>
		internal static ClientSettingsCopy Take(IThumbnailConfiguration profile, string title, IEnumerable<string> settings)
		{
			ClientSettingsCopy copy = new ClientSettingsCopy();
			foreach (string setting in settings)
			{
				IDictionary map = ClientSettingsCopy.Maps[setting](profile, false);
				copy._entries[setting] = (map != null) && map.Contains(title) ? ClientSettingsCopy.Own(map[title]) : null;
			}

			return copy;
		}

		/// <summary>Writes the copy over a title's entries of those of its settings that are named, and leaves the title's other settings as they are.</summary>
		internal void PasteOn(IThumbnailConfiguration profile, string title, IEnumerable<string> settings)
		{
			foreach (string setting in settings)
			{
				if (!this._entries.TryGetValue(setting, out object entry))
				{
					continue;
				}

				if (entry == null)
				{
					ClientSettingsCopy.Maps[setting](profile, false)?.Remove(title);
				}
				else
				{
					ClientSettingsCopy.Maps[setting](profile, true)[title] = ClientSettingsCopy.Own(entry);
				}
			}
		}

		private static object Own(object entry) => (entry is List<string> list) ? new List<string>(list) : entry;
	}
}
