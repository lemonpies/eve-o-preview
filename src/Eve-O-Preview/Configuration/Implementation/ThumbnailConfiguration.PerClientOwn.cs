using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// A character's own values of the Characters page's More settings window beyond the older per-client entries: its opacity and zoom
	// factor (Custom Preview Settings), whether its preview leaves out its custom label, the active client's highlight and the DPS meter, and
	// the status bleeds it does not show (Custom Marker Settings). Each is empty by default, written only when a character has an entry, and a character
	// with none follows the profile. The hides and the bleeds are one way, as the refused markers are: they switch off what the profile has
	// on and never switch on what it has off
	sealed partial class ThumbnailConfiguration
	{
		// The character's opacity, in percent (ThumbnailLimits.OpacityMin to OpacityMax)
		[JsonProperty("PerClientOpacity", Order = 3010)]
		public Dictionary<string, int> PerClientOpacity
		{
			get => field ??= new Dictionary<string, int>();
			set => field = value ?? new Dictionary<string, int>();
		}

		public bool ShouldSerializePerClientOpacity()
		{
			return this.PerClientOpacity.Count > 0;
		}

		// The character's zoom factor (ThumbnailLimits.ZoomFactorMin to ZoomFactorMax)
		[JsonProperty("PerClientZoomFactor", Order = 3011)]
		public Dictionary<string, int> PerClientZoomFactor
		{
			get => field ??= new Dictionary<string, int>();
			set => field = value ?? new Dictionary<string, int>();
		}

		public bool ShouldSerializePerClientZoomFactor()
		{
			return this.PerClientZoomFactor.Count > 0;
		}

		// The character's preview leaves out its custom label (a title maps to true)
		[JsonProperty("PerClientHideLabel", Order = 3017)]
		public Dictionary<string, bool> PerClientHideLabel
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideLabel()
		{
			return this.PerClientHideLabel.Count > 0;
		}

		// The character's preview draws no active client highlight while it is the active client (a title maps to true)
		[JsonProperty("PerClientHideHighlight", Order = 3018)]
		public Dictionary<string, bool> PerClientHideHighlight
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideHighlight()
		{
			return this.PerClientHideHighlight.Count > 0;
		}

		// The character's preview draws no DPS meter (a title maps to true)
		[JsonProperty("PerClientHideDamageMeter", Order = 3023)]
		public Dictionary<string, bool> PerClientHideDamageMeter
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideDamageMeter()
		{
			return this.PerClientHideDamageMeter.Count > 0;
		}

		// The character's preview draws no wormhole class (a title maps to true)
		[JsonProperty("PerClientHideWormholeClass", Order = 3024)]
		public Dictionary<string, bool> PerClientHideWormholeClass
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideWormholeClass()
		{
			return this.PerClientHideWormholeClass.Count > 0;
		}

		// The character's preview draws no status marker at all, no symbol and no bleed (a title maps to true). Its refused markers and
		// bleeds stay as they are and apply again once this goes
		[JsonProperty("PerClientHideStatusMarkers", Order = 3025)]
		public Dictionary<string, bool> PerClientHideStatusMarkers
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideStatusMarkers()
		{
			return this.PerClientHideStatusMarkers.Count > 0;
		}

		// The status bleeds the character does not show: names of GameLogFeature members, one per status
		[JsonProperty("PerClientRefusedBleeds", Order = 3020)]
		public Dictionary<string, List<string>> PerClientRefusedBleeds
		{
			get => field ??= new Dictionary<string, List<string>>();
			set => field = value ?? new Dictionary<string, List<string>>();
		}

		public bool ShouldSerializePerClientRefusedBleeds()
		{
			return this.PerClientRefusedBleeds.Count > 0;
		}

		// True when the character hides its status markers or its set holds the bleed (a GameLogFeature name, compared in any case). False for a
		// character with no entry
		public bool IsBleedRefused(string currentClient, string marker)
		{
			return !this.AreStatusMarkersShown(currentClient) || ThumbnailConfiguration.IsRefused(this.PerClientRefusedBleeds, currentClient, marker);
		}

		// The custom label on the character's preview: on unless the character hides it. The profile's own switch (ClientLabelEnabled) is
		// asked separately
		public bool IsClientLabelShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideLabel.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// The active client's highlight on the character's preview: on unless the character hides it. The profile's own switch
		// (EnableActiveClientHighlight) is asked separately
		public bool IsHighlightShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideHighlight.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// The DPS meter on the character's preview: on unless the character hides it. The profile's own switch (GameLogDamageMeterEnabled) is
		// asked separately
		public bool IsDamageMeterShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideDamageMeter.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// The wormhole class on the character's preview: on unless the character hides it. The profile's own switches (GameLogWormholeClass and
		// GameLogSystemName) are asked separately
		public bool IsWormholeClassShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideWormholeClass.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// The status markers on the character's preview: on unless the character hides them all. Its refused markers and bleeds are asked with it
		// (IsMarkerRefused, IsBleedRefused), and the profile's own boxes separately
		public bool AreStatusMarkersShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideStatusMarkers.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// The places saved for the character's preview: its place in the shared layout (key null) first, then its place in each client's own
		// layout (key: the client in front), in the layouts' order
		internal IReadOnlyList<KeyValuePair<string, Point>> SavedPlacesOf(string currentClient)
		{
			List<KeyValuePair<string, Point>> places = new List<KeyValuePair<string, Point>>();
			if (string.IsNullOrEmpty(currentClient))
			{
				return places;
			}

			if ((this.FlatLayout != null) && this.FlatLayout.TryGetValue(currentClient, out Point shared))
			{
				places.Add(new KeyValuePair<string, Point>(null, shared));
			}

			foreach (KeyValuePair<string, Dictionary<string, Point>> layout in this.PerClientLayout ?? new Dictionary<string, Dictionary<string, Point>>())
			{
				if ((layout.Value != null) && layout.Value.TryGetValue(currentClient, out Point place))
				{
					places.Add(new KeyValuePair<string, Point>(layout.Key, place));
				}
			}

			return places;
		}

		// Takes one of those places out: activeClient null for the shared layout's, else the one in that client's own layout. A layout it
		// leaves empty goes too, as Forget's removal does (ClientKeyRemove.RemovePlaces). False when there was none
		public bool RemoveSavedPlace(string currentClient, string activeClient)
		{
			if (activeClient == null)
			{
				return ClientKeyRemove.Remove(this.FlatLayout, currentClient, true) > 0;
			}

			if ((this.PerClientLayout == null) || !this.PerClientLayout.TryGetValue(activeClient, out Dictionary<string, Point> layout)
				|| (ClientKeyRemove.Remove(layout, currentClient, true) == 0))
			{
				return false;
			}

			if (layout.Count == 0)
			{
				this.PerClientLayout.Remove(activeClient);
			}

			return true;
		}

		public double GetThumbnailOpacity(string currentClient)
		{
			return (!string.IsNullOrEmpty(currentClient) && this.PerClientOpacity.TryGetValue(currentClient, out int percent))
				? Math.Clamp(percent, ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax) / (double)ThumbnailLimits.OpacityMax
				: this.ThumbnailOpacity;
		}

		public int GetThumbnailZoomFactor(string currentClient)
		{
			return (!string.IsNullOrEmpty(currentClient) && this.PerClientZoomFactor.TryGetValue(currentClient, out int factor))
				? Math.Clamp(factor, ThumbnailLimits.ZoomFactorMin, ThumbnailLimits.ZoomFactorMax)
				: this.ThumbnailZoomFactor;
		}
	}
}
