using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation.Intel
{
	// The intel button's sites (the E4 rows in the allowlist name this file for their hosts): where a paste is posted, and the only hosts
	// a page EVE-O opens may be on. A link an answer names is opened only when IsAllowed passes, so a reply from a site can never send
	// the player anywhere else. The ESI request that turns a name into an id is IntelHttpClient's
	public static class IntelTargets
	{
		// zkillboard addresses a character by id, never by name: EVE-O sends zkillboard nothing, it only opens this page for the id
		// public ESI returned
		public const string ZkillHost = "zkillboard.com";
		private const string ZkillCharacterPage = "https://zkillboard.com/character/";

		// localthreat's api service (github.com/haggen/localthreat, api): the paste itself as plain text (Report.parse reads the raw body), a
		// 201 with the report as JSON and its id back; the report's page is on the site's own host
		public const string LocalThreatHost = "localthreat.xyz";
		public static readonly Uri LocalThreatReports = new Uri("https://api.localthreat.xyz/v1/reports");
		private const string LocalThreatReportPage = "https://localthreat.xyz/";

		// dscan.info's paste form: the paste as the form's one field, the shareable link back in the answer's Location (not followed) or,
		// since that is not verified (verifying it would publish a paste), in the answer's own text
		public const string DscanHost = "dscan.info";
		public static readonly Uri DscanPaste = new Uri("https://dscan.info/");
		public const string DscanField = "paste";
		private const string DscanResultPage = "https://dscan.info/v/";

		// Public ESI, the one place the intel code names CCP's host (the ids POST and the Dotlan button's universe GETs build their
		// addresses from it, in IntelHttpClient). Not a page host: IsAllowed never passes it, and no profile or setting changes it
		internal const string EsiUniverseBase = "https://esi.evetech.net/latest/universe/";
		internal const string EsiQuery = "?datasource=tranquility&language=en";

		// A shareable link in the text of dscan.info's answer: absolute on its own host, or a quoted or attribute path "/v/<id>". Only the
		// id is taken from the text; the address is built from DscanResultPage
		private static readonly Regex DscanResult = new Regex(
			"(?:https://" + Regex.Escape(IntelTargets.DscanHost) + "|(?<=[\"'=]))/v/(?<id>[A-Za-z0-9_-]{1,64})(?![A-Za-z0-9_-])",
			RegexOptions.CultureInvariant);

		// The hosts a page EVE-O opens may be on: the three sites' own, nothing else (not their api host, not a subdomain)
		private static readonly string[] PageHosts = { IntelTargets.ZkillHost, IntelTargets.LocalThreatHost, IntelTargets.DscanHost };

		// A report id as localthreat mints it: letters, digits, '-' and '_', nothing that could change the address's path or host
		private static readonly Regex ReportId = new Regex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

		// An absolute https address on the default port, with no user info, on one of the three sites' hosts
		public static bool IsAllowed(Uri uri)
		{
			return (uri != null) && uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps) && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
				&& IntelTargets.PageHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
		}

		// The zkillboard page of a character id; null for an id that is no character id
		public static Uri ZkillCharacter(long id)
		{
			return (id > 0) ? new Uri(IntelTargets.ZkillCharacterPage + id.ToString(CultureInfo.InvariantCulture) + "/") : null;
		}

		// The localthreat page of a report id; null for an id that is not one
		public static Uri LocalThreatReport(string id)
		{
			return ((id != null) && IntelTargets.ReportId.IsMatch(id)) ? new Uri(IntelTargets.LocalThreatReportPage + id) : null;
		}

		// The dscan.info page of the first shareable link the answer's text names; null when it names none
		public static Uri DscanResultIn(string body)
		{
			if (string.IsNullOrEmpty(body))
			{
				return null;
			}

			Match match = IntelTargets.DscanResult.Match(body);
			return match.Success ? new Uri(IntelTargets.DscanResultPage + match.Groups["id"].Value) : null;
		}
	}
}
