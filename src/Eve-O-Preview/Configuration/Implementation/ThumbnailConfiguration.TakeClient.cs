using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// Add character's Import from config file brings a character's settings in from another configuration: every per-client entry the
	// other holds for the title is written here, setting by setting, the preview places in each layout included. The cycle groups, the
	// cycle exclusions, the login-screen preset and the client window places are not taken (their own imports and the windows bring them)
	sealed partial class ThumbnailConfiguration
	{
		// What goes before the title's settings are taken: the named settings' entries of it. Its own preview layout stays; only
		// its places in the other layouts go (TakeClientSettings replaces the layout when the other configuration has one)
		internal void RemoveForTake(IEnumerable<ClientSettingEntry> settings, string title)
		{
			foreach (ClientSettingEntry setting in settings)
			{
				if (setting.Name == nameof(this.PerClientLayout))
				{
					ClientKeyRemove.RemovePlaces(this.PerClientLayout, title, true);
				}
				else
				{
					setting.Remove(title, true);
				}
			}
		}

		internal void TakeClientSettings(ThumbnailConfiguration from, string title)
		{
			if ((from == null) || string.IsNullOrEmpty(title))
			{
				return;
			}

			ThumbnailConfiguration.Take(from.ClientHotkey, this.ClientHotkey ??= new Dictionary<string, string>(), title);
			ThumbnailConfiguration.Take(from.DisableThumbnail, this.DisableThumbnail ??= new Dictionary<string, bool>(), title);
			ThumbnailConfiguration.Take(from.FlatLayout, this.FlatLayout ??= new Dictionary<string, Point>(), title);
			ClientKeyRemove.TakeNested(from.PerClientLayout, this.PerClientLayout ??= new Dictionary<string, Dictionary<string, Point>>(), title);

			ThumbnailConfiguration.Take(from.PerClientActiveClientHighlightColor, this.PerClientActiveClientHighlightColor ??= new Dictionary<string, Color>(), title);
			ThumbnailConfiguration.Take(from.PerClientPreventPreviewColor, this.PerClientPreventPreviewColor ??= new Dictionary<string, Color>(), title);
			ThumbnailConfiguration.Take(from.PerClientPreventPreviewImage, this.PerClientPreventPreviewImage ??= new Dictionary<string, string>(), title);
			ThumbnailConfiguration.Take(from.PerClientCoreAffinity, this.PerClientCoreAffinity ??= new Dictionary<string, string>(), title);
			ThumbnailConfiguration.Take(from.PerClientHideName, this.PerClientHideName ??= new Dictionary<string, bool>(), title);
			ThumbnailConfiguration.Take(from.PerClientLabels, this.PerClientLabels ??= new Dictionary<string, string>(), title);
			ThumbnailConfiguration.Take(from.PerClientPreventPreviews, this.PerClientPreventPreviews ??= new Dictionary<string, bool>(), title);
			ThumbnailConfiguration.Take(from.PerClientThumbnailSize, this.PerClientThumbnailSize ??= new Dictionary<string, Size>(), title);
			ThumbnailConfiguration.Take(from.PerClientZoomAnchor, this.PerClientZoomAnchor ??= new Dictionary<string, ZoomAnchor>(), title);
			if ((from.PriorityClients != null) && from.PriorityClients.Contains(title, StringComparer.OrdinalIgnoreCase))
			{
				this.SetPriorityClient(title, true);
			}

			ThumbnailConfiguration.Take(from.PerClientRefusedMarkers, this.PerClientRefusedMarkers, title);
			ThumbnailConfiguration.Take(from.PerClientHideSystemName, this.PerClientHideSystemName, title);
			ThumbnailConfiguration.Take(from.PerClientNoLoginSupport, this.PerClientNoLoginSupport, title);
			ThumbnailConfiguration.Take(from.PerClientOpacity, this.PerClientOpacity, title);
			ThumbnailConfiguration.Take(from.PerClientZoomFactor, this.PerClientZoomFactor, title);
			ThumbnailConfiguration.Take(from.PerClientHideLabel, this.PerClientHideLabel, title);
			ThumbnailConfiguration.Take(from.PerClientHideHighlight, this.PerClientHideHighlight, title);
			ThumbnailConfiguration.Take(from.PerClientHideDamageMeter, this.PerClientHideDamageMeter, title);
			ThumbnailConfiguration.Take(from.PerClientHideWormholeClass, this.PerClientHideWormholeClass, title);
			ThumbnailConfiguration.Take(from.PerClientRefusedBleeds, this.PerClientRefusedBleeds, title);
		}

		// The other's entry of the title, when it has one; a list is copied, so the two configurations never share it
		private static void Take<T>(Dictionary<string, T> from, Dictionary<string, T> to, string title)
		{
			if ((from == null) || !from.TryGetValue(title, out T value))
			{
				return;
			}

			to[title] = (value is List<string> list) ? (T)(object)new List<string>(list) : value;
		}
	}
}
