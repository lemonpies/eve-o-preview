using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// Add character's Import from config file puts a whole configuration in the place of the active profile's. The characters and applications
	// of the profile that the file has nothing for stay on the page as they are: what the profile keeps for each is taken over here, every
	// per-client entry of the title, setting by setting, the preview places in each layout included. Its ticked characters alone come into the
	// profile the other way round: the file's entries take the place of the profile's (ReplaceClientSettingsFrom)
	sealed partial class ThumbnailConfiguration
	{
		// What a file may say of a character beside its own settings: a cycle group it is in, its cycle exclusion, the login-screen preset, its
		// client window's place. None of them makes it a character the file has settings for
		private static readonly HashSet<string> NotOwnClientSettings = new HashSet<string>(StringComparer.Ordinal)
			{ nameof(CycleGroups), nameof(CycleGroupExclusions), nameof(LoginScreenCharacters), nameof(ClientLayout) };

		// The per-client settings a title of a configuration file is known by: the tab's rows, the overwrite question and KeepClientsOf all go by
		// these, so a title whose settings are replaced is one the question names
		internal List<ClientSettingEntry> GetOwnClientSettings()
		{
			return this.GetAllClientSettings().Where(setting => !ThumbnailConfiguration.NotOwnClientSettings.Contains(setting.Name)).ToList();
		}

		// Every title the profile holds and this configuration has no setting of its own for (GetOwnClientSettings), with its settings, and every
		// application of the profile's list, with the entries this configuration has none of that name for. The profile's places in the
		// Characters page's order follow this one's. What this configuration says of such a title beside that (a cycle
		// group it is in) stands beside what is kept; where both have an entry, the profile's stays. A title it has a setting of its own for is as this configuration has it
		internal void KeepClientsOf(ThumbnailConfiguration profile)
		{
			HashSet<string> own = new HashSet<string>(this.GetOwnClientSettings().SelectMany(setting => setting.Keys()), StringComparer.Ordinal);
			foreach (string title in profile.GetClientSettingTitles().Where(title => !own.Contains(title)).ToList())
			{
				this.TakeClientSettings(profile, title);
			}

			foreach (string program in profile.GetExecutablesToPreview())
			{
				this.AddExecutableToPreview(program);
				OtherProgramConfiguration kept = profile.GetOtherProgram(program)?.Clone();
				OtherProgramConfiguration record = this.GetOtherProgram(program);
				if ((kept != null) && (record == null))
				{
					(this.OtherPrograms ??= new List<OtherProgramConfiguration>()).Add(kept);
				}
				else if (kept != null)
				{
					// One entry only can be for the whole program: this configuration's, when it has one
					record.Entries.AddRange(kept.Entries.Where(entry => !record.Entries.Any(own => (own.IsWholeProgram && entry.IsWholeProgram)
						|| string.Equals((own.Name ?? "").Trim(), (entry.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase))).ToList());
					LegacyWindowTitles.Add(record, kept.LegacyTitles);
				}
			}

			this.CharacterOrder = (this.CharacterOrder ?? new List<string>()).Union(profile.CharacterOrder ?? new List<string>(), StringComparer.Ordinal).ToList();
		}

		// The titles as another configuration has them: this one's own settings of each go (GetOwnClientSettings), and every entry the other has
		// for it is written. A title's own preview layout stays unless the other has one: it holds the other clients' places too. Only the
		// title's own place in it goes, or it would win over the other's shared place while that client is in front. All titles
		// are cleared before any is written, as one title's places lie in another's layout. A layout may name clients that neither this
		// configuration has a setting for nor the titles hold: their places are left out, or they would be on the page unasked
		internal void ReplaceClientSettingsFrom(ThumbnailConfiguration from, IReadOnlyCollection<string> titles)
		{
			HashSet<string> known = new HashSet<string>(this.GetClientSettingTitles().Concat(titles), StringComparer.Ordinal);
			foreach (string title in titles)
			{
				foreach (ClientSettingEntry setting in this.GetOwnClientSettings())
				{
					if (setting.Name == nameof(this.PerClientLayout))
					{
						ClientKeyRemove.RemovePlaces(this.PerClientLayout, title, true);
						this.RemoveSavedPlace(title, title);
					}
					else
					{
						setting.Remove(title, true);
					}
				}
			}

			foreach (string title in titles)
			{
				this.TakeClientSettings(from, title);
			}

			ClientSettingEntry layouts = this.GetOwnClientSettings().Single(setting => setting.Name == nameof(this.PerClientLayout));
			foreach (string stranger in layouts.Keys().Where(title => !known.Contains(title)).ToList())
			{
				layouts.Remove(stranger, true);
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
			ThumbnailConfiguration.Take(from.PerClientHideStatusMarkers, this.PerClientHideStatusMarkers, title);
			ThumbnailConfiguration.Take(from.PerClientRefusedBleeds, this.PerClientRefusedBleeds, title);
			ThumbnailConfiguration.Take(from.ClientLayout, this.ClientLayout ??= new Dictionary<string, ClientLayout>(), title);
			ThumbnailConfiguration.Take(from.CycleGroupExclusions, this.CycleGroupExclusions, title);
			string character = KnownCharacters.NameOfTitle(title);
			this.LoginScreenCharacters ??= new List<string>();
			if (ClientKeyRemove.RemoveName(this.LoginScreenCharacters, character, false) == 0)
			{
				this.LoginScreenCharacters.AddRange((from.LoginScreenCharacters ?? new List<string>())
					.Where(name => ClientKeyRemove.RemoveName(new List<string> { name }, character, false) > 0));
			}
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
