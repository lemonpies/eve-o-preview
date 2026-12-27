using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation.Intel
{
	// The intel button's sites (the E4 rows in the allowlist name this file for their hosts): where a paste is posted, and the only hosts
	// a page EVE-O opens may be on. A link an answer names is opened only when IsAllowed passes, so a reply from a site can never send
	// the player anywhere else
	public static class IntelTargets
	{
		// zkillboard's own search page finds a character, corporation, alliance, system or ship by name: EVE-O sends no request, it only
		// opens this page in the browser for the line the player copied
		public const string ZkillHost = "zkillboard.com";
		private const string ZkillSearchPage = "https://zkillboard.com/search/";

		// localthreat's api service (github.com/haggen/localthreat, api): the paste itself as plain text (Report.parse reads the raw body), a
		// 201 with the report as JSON and its id back; the report's page is on the site's own host
		public const string LocalThreatHost = "localthreat.xyz";
		public static readonly Uri LocalThreatReports = new Uri("https://api.localthreat.xyz/v1/reports");
		private const string LocalThreatReportPage = "https://localthreat.xyz/";

		// dscan.info's paste form, which its own page posts with jQuery: the paste as the form's one field, and a 200 back with plain text,
		// "OK;<id>" (the scan's page is /v/<id>) or "ERROR;<message>". A Location (not followed) or a link in the text is taken too, should
		// the site answer with one instead
		public const string DscanHost = "dscan.info";
		public static readonly Uri DscanPaste = new Uri("https://dscan.info/");
		public const string DscanField = "paste";
		private const string DscanResultPage = "https://dscan.info/v/";
		private const string DscanMade = "OK;";
		private const string DscanRefused = "ERROR;";

		// A shareable link in the text of dscan.info's answer: absolute on its own host, or a quoted or attribute path "/v/<id>". Only the
		// id is taken from the text; the address is built from DscanResultPage
		private static readonly Regex DscanResult = new Regex(
			"(?:https://" + Regex.Escape(IntelTargets.DscanHost) + "|(?<=[\"'=]))/v/(?<id>[A-Za-z0-9_-]{1,64})(?![A-Za-z0-9_-])",
			RegexOptions.CultureInvariant);

		// The hosts a page EVE-O opens may be on: the three sites' own, nothing else (not their api host, not a subdomain)
		private static readonly string[] PageHosts = { IntelTargets.ZkillHost, IntelTargets.LocalThreatHost, IntelTargets.DscanHost };

		// An id as localthreat mints it for a report and dscan.info for a scan: letters, digits, '-' and '_', nothing that could change the
		// address's path or host
		private static readonly Regex ReportId = new Regex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

		// An absolute https address on the default port, with no user info, on one of the three sites' hosts
		public static bool IsAllowed(Uri uri)
		{
			return (uri != null) && uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps) && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
				&& IntelTargets.PageHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
		}

		// The zkillboard search page of a copied line, trimmed and escaped as one segment of the path; null for a text that is no search
		// (IntelPaste.IsSearchable)
		public static Uri ZkillSearch(string query)
		{
			string text = query?.Trim();
			return IntelPaste.IsSearchable(text) ? new Uri(IntelTargets.ZkillSearchPage + Uri.EscapeDataString(text) + "/") : null;
		}

		// The localthreat page of a report id; null for an id that is not one
		public static Uri LocalThreatReport(string id)
		{
			return ((id != null) && IntelTargets.ReportId.IsMatch(id)) ? new Uri(IntelTargets.LocalThreatReportPage + id) : null;
		}

		// The dscan.info page the answer's text names: the scan of its "OK;<id>" (anything after a further ';' is left out), or else the
		// first shareable link in it. null when it names none; an "ERROR;" or an "OK;" with no id is never searched for a link
		public static Uri DscanResultIn(string body)
		{
			if (string.IsNullOrEmpty(body))
			{
				return null;
			}

			string answer = body.Trim();
			if (answer.StartsWith(IntelTargets.DscanRefused, StringComparison.Ordinal))
			{
				return null;
			}

			if (answer.StartsWith(IntelTargets.DscanMade, StringComparison.Ordinal))
			{
				string id = answer.Substring(IntelTargets.DscanMade.Length).Split(';')[0].TrimEnd();
				return IntelTargets.ReportId.IsMatch(id) ? new Uri(IntelTargets.DscanResultPage + id) : null;
			}

			Match match = IntelTargets.DscanResult.Match(body);
			return match.Success ? new Uri(IntelTargets.DscanResultPage + match.Groups["id"].Value) : null;
		}
	}
}
