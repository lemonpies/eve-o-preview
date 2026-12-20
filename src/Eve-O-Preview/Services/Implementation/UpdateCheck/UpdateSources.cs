using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation.UpdateCheck
{
	// Where update.json is asked for: this repository's file on main, and the base fork's, both at once, the highest version wins
	// (UpdateDecision). The request follows one redirect, only to the hosts below. A file's source field adds one address for the next
	// start, and its url is the page the notice opens: both only inside this repository on github.com (RepositoryPrefix), so whoever can
	// write a file cannot point EVE-O, or the player, at any other repository or host
	public static class UpdateSources
	{
		// The product field a file must hold to count: the base fork's own version line is never offered to a player of this EVE-O
		public const string Product = "lemonpies/eve-o-preview";

		public static readonly IReadOnlyList<string> BuiltIn = new[]
		{
			"https://raw.githubusercontent.com/lemonpies/eve-o-preview/main/update.json",
			"https://raw.githubusercontent.com/Proopai/eve-o-preview/master/update.json"
		};

		private static readonly string[] AllowedHosts = { "raw.githubusercontent.com", "github.com", "objects.githubusercontent.com" };

		// An https address on the default port, with no user info, on one of the hosts above
		public static bool IsAllowed(Uri uri)
		{
			return (uri != null) && uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps) && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
				&& UpdateSources.AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
		}

		public static bool IsBuiltIn(Uri uri)
		{
			return (uri != null) && UpdateSources.BuiltIn.Any(address => Uri.Compare(new Uri(address), uri, UriComponents.HttpRequestUrl, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0);
		}

		// The one place a file's own addresses may point to: this repository on github.com. The hosts above serve every GitHub user's
		// repositories, so a host alone would let a file (the base fork's, or one a source field named) send the player anywhere there
		public const string RepositoryPrefix = "https://github.com/lemonpies/eve-o-preview/";

		private static readonly Uri Repository = new Uri(UpdateSources.RepositoryPrefix);

		// A path in the repository: segments of letters, digits and . _ ~ - (no escaped character, so no hidden dot segment), none of them
		// starting with a dot, so no . or .. segment the browser would step out of the repository with. One slash between two segments, so
		// the match never backtracks
		private static readonly Regex RepositoryPath = new Regex(
			@"^/lemonpies/eve-o-preview/(?:[A-Za-z0-9_~-][A-Za-z0-9._~-]*(?:/[A-Za-z0-9_~-][A-Za-z0-9._~-]*)*/?)?$",
			RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

		// An https address on github.com, on the default port, with no user info, inside this repository (RepositoryPrefix). The update
		// notice's page and a file's source field must be one
		public static bool IsInRepository(Uri uri)
		{
			return (uri != null) && uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps) && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
				&& string.Equals(uri.Host, UpdateSources.Repository.Host, StringComparison.OrdinalIgnoreCase)
				&& UpdateSources.RepositoryPath.IsMatch(uri.AbsolutePath);
		}

		// A stored or offered source field as an address to ask: null when it is not in this repository (IsInRepository) or is one of the
		// built-in ones
		public static Uri ExtraSource(string text)
		{
			return Uri.TryCreate(text ?? string.Empty, UriKind.Absolute, out Uri uri) && UpdateSources.IsInRepository(uri) && !UpdateSources.IsBuiltIn(uri) ? uri : null;
		}

		// The addresses asked at a start: the built-in ones, and the stored source field when it names another allowed file
		public static IReadOnlyList<string> Addresses(string storedSource)
		{
			List<string> addresses = new List<string>(UpdateSources.BuiltIn);
			Uri extra = UpdateSources.ExtraSource(storedSource);
			if (extra != null)
			{
				addresses.Add(extra.AbsoluteUri);
			}

			return addresses;
		}
	}
}
