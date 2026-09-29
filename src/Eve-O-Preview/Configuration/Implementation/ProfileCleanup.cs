using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// Why "Clean up saved window names" lists an entry. The first four are ticked at first: removing them changes nothing
	// the player uses. The others are listed unticked, with the reason
	public enum ProfileCleanupReason
	{
		// Not an EVE character's name ("EVE - …"), and nothing else uses the title: left by another program's window (a
		// browser's tab titles) or by a character name no longer in use
		NotEveName,
		// A DisableThumbnail entry that is false, or a ClientHotkey entry without a key ("None"): the same as no entry
		NoEffect,
		// Under the login title "EVE" where EVE-O never reads it (a login screen's thumbnail or window position)
		LoginNeverRead,
		// PerClientLayout["EVE"]: the previews' places while a login screen is in front. Mostly written under a stale title
		// (a character that logged in while in front)
		LoginLayout,

		// A window has this title now
		OpenNow,
		// A member of a cycle group (Detail: the group's name)
		InCycleGroup,
		// The title has a hotkey of its own
		HasHotkey,
		// In PriorityClients or PriorityBoostAlwaysCpu
		PriorityClient,
		// A PerClient* setting: those are written only by hand, in the profile file
		SetByHand,
		// Under "EVE", where it applies to the login screens (a hidden preview, a hotkey, a label, colours, affinity)
		LoginSetting,
	}

	// One entry of the active profile that the cleanup lists
	public sealed class ProfileCleanupEntry
	{
		public ProfileCleanupEntry(string place, string title, string inner, ProfileCleanupReason reason, string detail = null)
		{
			this.Place = place;
			this.Title = title;
			this.Inner = inner;
			this.Reason = reason;
			this.Detail = detail;
		}

		// The profile key it is saved under: ClientLayout, FlatLayout, PerClientLayout, DisableThumbnail, ClientHotkey or a
		// PerClient* setting
		public string Place { get; }
		// The title it is saved under; for PerClientLayout, the client in front whose layout it is
		public string Title { get; }
		// PerClientLayout only: one preview's place in that layout; null for the whole layout
		public string Inner { get; }
		public ProfileCleanupReason Reason { get; }
		// InCycleGroup: the group's name
		public string Detail { get; }

		// Ticked at first: safe to remove
		public bool Ticked => ProfileCleanup.IsSafe(this.Reason);

		public override string ToString()
		{
			return this.Place + "[" + this.Title + "]" + ((this.Inner != null) ? "[" + this.Inner + "]" : "");
		}
	}

	// What the cleanup looks at: the active profile's per-title entries, and what uses a title
	public sealed class ProfileCleanupInput
	{
		// Per profile key, the titles saved there: ClientLayout, FlatLayout and the PerClient* settings (DisableThumbnail,
		// ClientHotkey and PerClientLayout have their own below)
		public Dictionary<string, List<string>> Titles { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		// PerClientLayout: the client in front -> the titles of the previews placed in its layout
		public Dictionary<string, List<string>> PerClientLayout { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		// DisableThumbnail: title -> preview hidden
		public Dictionary<string, bool> DisableThumbnail { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);
		// ClientHotkey: title -> has a key (false: "None", or text that is no key)
		public Dictionary<string, bool> ClientHotkey { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);
		// The titles windows have now
		public HashSet<string> OpenTitles { get; } = new HashSet<string>(StringComparer.Ordinal);
		// Title -> the (first) cycle group it is a member of
		public Dictionary<string, string> CycleGroupMembers { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
		// PriorityClients and PriorityBoostAlwaysCpu
		public HashSet<string> PriorityTitles { get; } = new HashSet<string>(StringComparer.Ordinal);
	}

	// "Clean up saved window names": the per-title entries of a profile that are likely left over. Titles are keys by exact
	// text, and every title a previewed window ever had could be written: window positions at every pick, thumbnail
	// places, a hidden preview per browser tab title. EVE characters' own entries ("EVE - …", "EVE Frontier - …") are
	// never listed, so alts not played for a while keep theirs; nor are cycle groups or the priority lists.
	public static class ProfileCleanup
	{
		// The title of an EVE window with no character logged in
		public const string LOGIN_TITLE = "EVE";

		public const string CLIENT_LAYOUT = "ClientLayout";
		public const string FLAT_LAYOUT = "FlatLayout";
		public const string PER_CLIENT_LAYOUT = "PerClientLayout";
		public const string DISABLE_THUMBNAIL = "DisableThumbnail";
		public const string CLIENT_HOTKEY = "ClientHotkey";
		public const string PER_CLIENT_THUMBNAIL_SIZE = "PerClientThumbnailSize";

		// An EVE character's window title
		public static bool LooksLikeEveCharacter(string title)
		{
			return (title != null) && (title.StartsWith("EVE - ", StringComparison.Ordinal) || title.StartsWith("EVE Frontier - ", StringComparison.Ordinal));
		}

		public static bool IsSafe(ProfileCleanupReason reason)
		{
			return reason <= ProfileCleanupReason.LoginLayout;
		}

		// The entries to list, by title, then by where they are saved
		public static List<ProfileCleanupEntry> Find(ProfileCleanupInput input)
		{
			var entries = new List<ProfileCleanupEntry>();

			foreach (KeyValuePair<string, List<string>> place in input.Titles)
			{
				foreach (string title in place.Value ?? new List<string>())
				{
					ProfileCleanupEntry entry = ProfileCleanup.ForTitle(input, place.Key, title);
					if (entry != null)
					{
						entries.Add(entry);
					}
				}
			}

			foreach (KeyValuePair<string, List<string>> layout in input.PerClientLayout)
			{
				if (layout.Key == ProfileCleanup.LOGIN_TITLE)
				{
					entries.Add(new ProfileCleanupEntry(ProfileCleanup.PER_CLIENT_LAYOUT, layout.Key, null, ProfileCleanupReason.LoginLayout));
				}
				else if (!ProfileCleanup.LooksLikeEveCharacter(layout.Key))
				{
					entries.Add(ProfileCleanup.Unused(input, ProfileCleanup.PER_CLIENT_LAYOUT, layout.Key, null, ProfileCleanupReason.NotEveName));
				}
				else
				{
					// A character's layout: only the places of previews in it that aren't a character's
					foreach (string inner in layout.Value ?? new List<string>())
					{
						if (inner == ProfileCleanup.LOGIN_TITLE)
						{
							entries.Add(new ProfileCleanupEntry(ProfileCleanup.PER_CLIENT_LAYOUT, layout.Key, inner, ProfileCleanupReason.LoginNeverRead));
						}
						else if (!ProfileCleanup.LooksLikeEveCharacter(inner))
						{
							ProfileCleanupReason? used = ProfileCleanup.Used(input, inner, out string detail);
							entries.Add(new ProfileCleanupEntry(ProfileCleanup.PER_CLIENT_LAYOUT, layout.Key, inner, used ?? ProfileCleanupReason.NotEveName, detail));
						}
					}
				}
			}

			foreach (KeyValuePair<string, bool> hidden in input.DisableThumbnail)
			{
				if (!hidden.Value)
				{
					entries.Add(new ProfileCleanupEntry(ProfileCleanup.DISABLE_THUMBNAIL, hidden.Key, null, ProfileCleanupReason.NoEffect));
				}
				else if (hidden.Key == ProfileCleanup.LOGIN_TITLE)
				{
					entries.Add(new ProfileCleanupEntry(ProfileCleanup.DISABLE_THUMBNAIL, hidden.Key, null, ProfileCleanupReason.LoginSetting));
				}
				else if (!ProfileCleanup.LooksLikeEveCharacter(hidden.Key))
				{
					entries.Add(ProfileCleanup.Unused(input, ProfileCleanup.DISABLE_THUMBNAIL, hidden.Key, null, ProfileCleanupReason.NotEveName));
				}
			}

			foreach (KeyValuePair<string, bool> hotkey in input.ClientHotkey)
			{
				if (!hotkey.Value)
				{
					entries.Add(new ProfileCleanupEntry(ProfileCleanup.CLIENT_HOTKEY, hotkey.Key, null, ProfileCleanupReason.NoEffect));
				}
				else if (hotkey.Key == ProfileCleanup.LOGIN_TITLE)
				{
					entries.Add(new ProfileCleanupEntry(ProfileCleanup.CLIENT_HOTKEY, hotkey.Key, null, ProfileCleanupReason.LoginSetting));
				}
				else if (!ProfileCleanup.LooksLikeEveCharacter(hotkey.Key))
				{
					// Its own key makes it used (HasHotkey), unless a window has it now or it is in a group
					entries.Add(ProfileCleanup.Unused(input, ProfileCleanup.CLIENT_HOTKEY, hotkey.Key, null, ProfileCleanupReason.HasHotkey));
				}
			}

			return entries
				.OrderBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
				.ThenBy(entry => entry.Title, StringComparer.Ordinal)
				.ThenBy(entry => ProfileCleanup.PlaceOrder(entry.Place))
				.ThenBy(entry => entry.Place, StringComparer.Ordinal)
				.ThenBy(entry => entry.Inner ?? "", StringComparer.Ordinal)
				.ToList();
		}

		// ClientLayout, FlatLayout or a PerClient* setting
		private static ProfileCleanupEntry ForTitle(ProfileCleanupInput input, string place, string title)
		{
			bool automatic = (place == ProfileCleanup.CLIENT_LAYOUT) || (place == ProfileCleanup.FLAT_LAYOUT);
			if (title == ProfileCleanup.LOGIN_TITLE)
			{
				// A login screen's window position and thumbnail place are never read; its thumbnail size neither (only the
				// thumbnails of characters are sized per client). The other PerClient* settings apply to login screens
				bool neverRead = automatic || (place == ProfileCleanup.PER_CLIENT_THUMBNAIL_SIZE);
				return new ProfileCleanupEntry(place, title, null, neverRead ? ProfileCleanupReason.LoginNeverRead : ProfileCleanupReason.LoginSetting);
			}

			if (ProfileCleanup.LooksLikeEveCharacter(title))
			{
				return null;
			}

			return ProfileCleanup.Unused(input, place, title, null, automatic ? ProfileCleanupReason.NotEveName : ProfileCleanupReason.SetByHand);
		}

		// An entry under a title that isn't a character's: listed with what uses the title, if anything does, or else with
		// the given reason
		private static ProfileCleanupEntry Unused(ProfileCleanupInput input, string place, string title, string inner, ProfileCleanupReason otherwise)
		{
			ProfileCleanupReason? used = ProfileCleanup.Used(input, title, out string detail);
			return new ProfileCleanupEntry(place, title, inner, used ?? otherwise, detail);
		}

		// What uses a title, if anything: a window has it now, a cycle group, its own hotkey, the priority lists
		private static ProfileCleanupReason? Used(ProfileCleanupInput input, string title, out string detail)
		{
			detail = null;
			if (input.OpenTitles.Contains(title))
			{
				return ProfileCleanupReason.OpenNow;
			}

			if (input.CycleGroupMembers.TryGetValue(title, out string group))
			{
				detail = group;
				return ProfileCleanupReason.InCycleGroup;
			}

			if (input.ClientHotkey.TryGetValue(title, out bool hasKey) && hasKey)
			{
				return ProfileCleanupReason.HasHotkey;
			}

			if (input.PriorityTitles.Contains(title))
			{
				return ProfileCleanupReason.PriorityClient;
			}

			return null;
		}

		private static int PlaceOrder(string place)
		{
			switch (place)
			{
				case ProfileCleanup.CLIENT_LAYOUT: return 0;
				case ProfileCleanup.FLAT_LAYOUT: return 1;
				case ProfileCleanup.PER_CLIENT_LAYOUT: return 2;
				case ProfileCleanup.DISABLE_THUMBNAIL: return 3;
				case ProfileCleanup.CLIENT_HOTKEY: return 4;
				default: return 5;
			}
		}
	}
}
