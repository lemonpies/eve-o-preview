using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Implementation.Intel
{
	// The Dotlan button's pages (the three pages; the E4 row in the allowlist names this file for its host): one compiled address per
	// entry of the settings' dropdown, with the system's name and, for a map or a constellation page, its region's and its
	// constellation's names put. Nothing is sent to Dotlan but the opening of that address in the browser, and the address carries the
	// public system, region and constellation names, nothing else. An address opens only when IsAllowed passes, so no name can make the
	// button open anything but a page of Dotlan's own host.
	// The forms: the system's page /system/<System>; its region's map /map/<Region>/<System>, which marks the system; and its
	// constellation's page /map/<Region>/<Constellation>, the address Dotlan's own system page links its constellation. Dotlan writes
	// a space in a name as '_' (The_Forge); anything else that is no plain letter, digit, '-' or '.' is percent-encoded, so a name is
	// always one path segment
	public static class DotlanTargets
	{
		public const string Host = "evemaps.dotlan.net";
		private const string SystemPage = "https://evemaps.dotlan.net/system/";
		private const string MapPage = "https://evemaps.dotlan.net/map/";

		// The dropdown's entries, in its order
		public static readonly IReadOnlyList<DotlanPage> Pages = new[] { DotlanPage.System, DotlanPage.Region, DotlanPage.Constellation };

		// A system, constellation or region name as EVE writes them (Jita, 1DQ1-A, J123456, Old Man Star, The Forge, Kimotoro): a letter or
		// digit first, then letters, digits, spaces, '-', '.' and '\''. A name that starts with '.' could make a path step up, so it is no
		// name
		private static readonly Regex Name = new Regex("^[A-Za-z0-9][A-Za-z0-9 .'-]{0,63}$", RegexOptions.CultureInvariant);

		// Only the system's own page is built from the name EVE-O already shows; the region and constellation pages also need the system's
		// region and constellation, from EVE-O's table (DotlanRegions)
		public static bool NeedsTable(DotlanPage page)
		{
			return page != DotlanPage.System;
		}

		public static bool IsName(string name)
		{
			return (name != null) && DotlanTargets.Name.IsMatch(name);
		}

		// The page's address for the system (and, for the region or constellation page, the system's place in EVE-O's table); null when a
		// name it needs is no name, or the page is none of the dropdown's
		public static Uri Build(DotlanPage page, string system, DotlanPlace place)
		{
			if (!DotlanTargets.IsName(system))
			{
				return null;
			}

			switch (page)
			{
				case DotlanPage.System:
					return new Uri(DotlanTargets.SystemPage + DotlanTargets.Segment(system));
				case DotlanPage.Region:
					return DotlanTargets.IsName(place.Region) ? DotlanTargets.Map(place.Region, system) : null;
				case DotlanPage.Constellation:
					return (DotlanTargets.IsName(place.Region) && DotlanTargets.IsName(place.Constellation))
						? DotlanTargets.Map(place.Region, place.Constellation)
						: null;
				default:
					return null;
			}
		}

		// Dotlan's map page of a region with one system or constellation in it: /map/<Region>/<Name>
		private static Uri Map(string region, string name)
		{
			return new Uri(DotlanTargets.MapPage + DotlanTargets.Segment(region) + "/" + DotlanTargets.Segment(name));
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
