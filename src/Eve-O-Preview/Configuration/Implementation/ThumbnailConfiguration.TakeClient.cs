using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// Add character's Import from config file puts a whole configuration in the place of the active profile's. The characters and applications
	// of the profile that the file has nothing for stay on the page as they are: what the profile keeps for each is taken over here, every
	// per-client entry of the title, setting by setting, the preview places in each layout included
	sealed partial class ThumbnailConfiguration
	{
		// Every title the profile holds and this configuration doesn't, with its settings, and every application of the profile's list this
		// one's lacks, with its record. A title this configuration has any setting for is as this configuration has it
		internal void KeepClientsOf(ThumbnailConfiguration profile)
		{
			foreach (string title in profile.GetClientSettingTitles().Where(title => !this.HasAnyClientSetting(title)).ToList())
			{
				this.TakeClientSettings(profile, title);
			}

			foreach (string program in profile.GetExecutablesToPreview().Where(this.AddExecutableToPreview))
			{
				OtherProgramConfiguration record = profile.GetOtherProgram(program);
				if (record != null)
				{
					(this.OtherPrograms ??= new List<OtherProgramConfiguration>()).Add(record);
				}
			}
		}

		private void TakeClientSettings(ThumbnailConfiguration from, string title)
		{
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
			ThumbnailConfiguration.Take(from.ClientLayout, this.ClientLayout ??= new Dictionary<string, ClientLayout>(), title);
			ThumbnailConfiguration.Take(from.CycleGroupExclusions, this.CycleGroupExclusions, title);
			(this.LoginScreenCharacters ??= new List<string>()).AddRange((from.LoginScreenCharacters ?? new List<string>())
				.Where(name => ClientKeyRemove.RemoveName(new List<string> { name }, KnownCharacters.NameOfTitle(title), false) > 0));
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
