using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Implementation.Intel
{
	// The Dotlan button's pages (the E4 row in the allowlist names this file for its host): one compiled address per entry of the
	// settings' dropdown, with the system's name and, for a map, its region's name put. Nothing is sent to Dotlan but the opening of that
	// address in the browser, and the address carries the public system and region names, nothing else. An address opens only when
	// IsAllowed passes, so no name can make the button open anything but a page of Dotlan's own host.
	//
	// The forms: the system's page /system/<System>, and its region's map /map/<Region>/<System>, which marks the system; the map's
	// overlays are the map's own fragment (#jumps, #kills, #pod, #npc, #npc_delta), which the page reads in the browser and Dotlan's
	// server never sees. Dotlan writes a space in a name as '_' (The_Forge); anything else that is no plain letter, digit, '-' or '.'
	// is percent-encoded, so a name is always one path segment
	public static class DotlanTargets
	{
		public const string Host = "evemaps.dotlan.net";
		private const string SystemPage = "https://evemaps.dotlan.net/system/";
		private const string MapPage = "https://evemaps.dotlan.net/map/";

		// The dropdown's entries, in its order
		public static readonly IReadOnlyList<DotlanPage> Pages = new[]
		{
			DotlanPage.System, DotlanPage.RegionMap, DotlanPage.Jumps, DotlanPage.ShipKills, DotlanPage.PodKills, DotlanPage.NpcKills,
			DotlanPage.NpcDelta
		};

		// The map overlay of each map page (none: the map with the system marked)
		private static readonly Dictionary<DotlanPage, string> Overlays = new Dictionary<DotlanPage, string>
		{
			[DotlanPage.RegionMap] = string.Empty,
			[DotlanPage.Jumps] = "#jumps",
			[DotlanPage.ShipKills] = "#kills",
			[DotlanPage.PodKills] = "#pod",
			[DotlanPage.NpcKills] = "#npc",
			[DotlanPage.NpcDelta] = "#npc_delta"
		};

		// A system or region name as EVE writes them (Jita, 1DQ1-A, J123456, Old Man Star, The Forge): a letter or digit first, then
		// letters, digits, spaces, '-', '.' and '\''. A name that starts with '.' could make a path step up, so it is no name
		private static readonly Regex Name = new Regex("^[A-Za-z0-9][A-Za-z0-9 .'-]{0,63}$", RegexOptions.CultureInvariant);

		// Only the system's own page is built from the name EVE-O already shows; every map page also needs the system's region
		public static bool NeedsRegion(DotlanPage page)
		{
			return page != DotlanPage.System;
		}

		public static bool IsName(string name)
		{
			return (name != null) && DotlanTargets.Name.IsMatch(name);
		}

		// The page's address for the system (and, for a map, its region); null when a name it needs is no name, or the page is none of
		// the dropdown's
		public static Uri Build(DotlanPage page, string system, string region)
		{
			if (!DotlanTargets.IsName(system))
			{
				return null;
			}

			if (page == DotlanPage.System)
			{
				return new Uri(DotlanTargets.SystemPage + DotlanTargets.Segment(system));
			}

			if (!DotlanTargets.Overlays.TryGetValue(page, out string overlay) || !DotlanTargets.IsName(region))
			{
				return null;
			}

			return new Uri(DotlanTargets.MapPage + DotlanTargets.Segment(region) + "/" + DotlanTargets.Segment(system) + overlay);
		}

		// An absolute https address on the default port, with no user info, on Dotlan's own host (not a subdomain, not another site)
		public static bool IsAllowed(Uri uri)
		{
			return (uri != null) && uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps) && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
				&& string.Equals(uri.Host, DotlanTargets.Host, StringComparison.OrdinalIgnoreCase);
		}

		// Dotlan's spelling of a name in its addresses: spaces as '_', the rest percent-encoded where it is no plain character
		internal static string Segment(string name)
		{
			return Uri.EscapeDataString(name.Replace(' ', '_'));
		}
	}
}
