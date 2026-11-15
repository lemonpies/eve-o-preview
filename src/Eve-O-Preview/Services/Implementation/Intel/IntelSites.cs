using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Implementation.Intel
{
	// One answer of a site to the intel button, as IntelHttpClient reads it: never an exception's text, never more of the body than its
	// cap
	public sealed class IntelAnswer
	{
		// The HTTP status (0: no answer: no network, a timeout, TLS, a body over the cap)
		public int Status { get; set; }

		// The kind of failure ("timeout", an exception's type name), never its text; null when an answer came
		public string Error { get; set; }

		// How long the site asks EVE-O to wait (Retry-After, or ESI's X-ESI-Error-Limit-Reset with a 420); null when it says nothing
		public int? RetryAfterSeconds { get; set; }

		// The answer's Location, made absolute against the address asked; null when it has none
		public Uri Location { get; set; }

		// The text of a 2xx answer; null otherwise
		public string Body { get; set; }
	}

	// What the intel button sends each site and how it reads their answers, without any network. What it sends is the text the player
	// copied, and for ESI the one name the paste is
	public static class IntelSites
	{
		// POST /universe/ids/ takes a JSON array of names: the one name, nothing else
		public static string EsiIdsBody(string name)
		{
			return new JArray(name).ToString(Formatting.None);
		}

		// {"characters":[{"id":90000001,"name":"Some Pilot"}]}: the id of the character whose name is the one asked (ESI matches names
		// without regard to case). null when ESI knows no such character, or the body does not read
		public static long? ReadCharacterId(string body, string name)
		{
			JToken root = IntelSites.Parse(body);
			if (!(root is JObject answer) || !(answer["characters"] is JArray characters))
			{
				return null;
			}

			foreach (JToken token in characters)
			{
				// An id past a long's range reads as a BigInteger, not a long: no character id, and no overflow to throw
				if ((token is JObject entry) && (entry["id"] is JValue id) && (id.Value is long value)
					&& (entry["name"] is JValue named) && (named.Type == JTokenType.String)
					&& string.Equals((string)named, name, StringComparison.OrdinalIgnoreCase))
				{
					return (value > 0) ? value : (long?)null;
				}
			}

			return null;
		}

		// localthreat's report: the paste, as the page itself posts it
		public static string LocalThreatBody(string text)
		{
			return new JObject { ["content"] = text }.ToString(Formatting.None);
		}

		// The page of the report localthreat made: the answer's Location, or the report id in its body. null when it names neither. The
		// caller opens it only when IntelTargets.IsAllowed passes
		public static Uri LocalThreatLink(IntelAnswer answer)
		{
			if (answer.Location != null)
			{
				return answer.Location;
			}

			JToken root = IntelSites.Parse(answer.Body);
			return ((root is JObject report) && (report["id"] is JValue id) && (id.Type == JTokenType.String))
				? IntelTargets.LocalThreatReport((string)id)
				: null;
		}

		// The shareable link dscan.info made: the answer's Location (not followed). The caller opens it only when IntelTargets.IsAllowed passes
		public static Uri DscanLink(IntelAnswer answer)
		{
			return answer.Location;
		}

		private static JToken Parse(string body)
		{
			if (string.IsNullOrEmpty(body))
			{
				return null;
			}

			try
			{
				return JToken.Parse(body);
			}
			// A body that is not JSON (a site's error page): no id and no link, so nothing opens
			catch (JsonException)
			{
				return null;
			}
		}
	}
}
