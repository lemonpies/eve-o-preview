using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Implementation.UpdateCheck
{
	// One update.json, read: {"product": "lemonpies/eve-bridgeview", "version": "8.0.2.89", "name": "8.0.2.89", "url": "https://...",
	// "why": "one line", "source": "https://..."}. A file that is not JSON, names another product, has no version of up to four numbers
	// or no https url in this repository on github.com is no file at all (Parse gives null), and nothing says so
	public sealed class UpdateFile
	{
		private const int NameCap = 40;
		private const int WhyCap = 200;

		private static readonly Regex VersionText = new Regex(@"^\d{1,9}(\.\d{1,9}){1,3}$", RegexOptions.CultureInvariant);

		private UpdateFile()
		{
		}

		// Four parts (a missing one is 0), so 8.0.2 and 8.0.2.0 are the same version
		public Version Version { get; private set; }

		// What the notice names ("8.0.2.89"); the version when the file has no name
		public string Name { get; private set; }

		// The page the notice opens: https only, so the browser opens it and no program is started, and only in this repository on
		// github.com (UpdateSources.IsInRepository)
		public string Url { get; private set; }

		// One line on what the version brings; empty when the file has none
		public string Why { get; private set; }

		// The source field, when it names an address in this repository other than the built-in ones (UpdateSources); null otherwise
		public string Source { get; private set; }

		// A source field that names one of the built-in addresses: the stored one is cleared
		public bool SourceIsBuiltIn { get; private set; }

		public static UpdateFile Parse(string body)
		{
			if (string.IsNullOrWhiteSpace(body))
			{
				return null;
			}

			JObject root;
			try
			{
				root = JToken.Parse(body) as JObject;
			}
			// Not JSON, or JSON cut short: the same silent path as no answer
			catch (JsonException)
			{
				return null;
			}

			if ((root == null) || !string.Equals(UpdateFile.Text(root, "product"), UpdateSources.Product, StringComparison.Ordinal))
			{
				return null;
			}

			Version version = UpdateFile.ParseVersion(UpdateFile.Text(root, "version"));
			string url = UpdateFile.Text(root, "url");
			// The page is one of this repository's on github.com (UpdateSources.IsInRepository): https, so the browser opens it and no program
			// is started, and never another repository's or host's page
			if ((version == null) || !Uri.TryCreate(url ?? string.Empty, UriKind.Absolute, out Uri page) || !UpdateSources.IsInRepository(page))
			{
				return null;
			}

			string source = UpdateFile.Text(root, "source");
			Uri extra = UpdateSources.ExtraSource(source);
			bool builtIn = Uri.TryCreate(source ?? string.Empty, UriKind.Absolute, out Uri sourceUri) && UpdateSources.IsBuiltIn(sourceUri);
			string name = UpdateFile.OneLine(UpdateFile.Text(root, "name"), UpdateFile.NameCap);
			return new UpdateFile
			{
				Version = version,
				Name = (name.Length > 0) ? name : version.ToString(),
				Url = page.AbsoluteUri,
				Why = UpdateFile.OneLine(UpdateFile.Text(root, "why"), UpdateFile.WhyCap),
				Source = extra?.AbsoluteUri,
				SourceIsBuiltIn = builtIn
			};
		}

		// "8.0.2.89" as four parts; null for anything else (a name such as "8.0.2.89-beta", letters, more than four parts)
		public static Version ParseVersion(string text)
		{
			if ((text == null) || !UpdateFile.VersionText.IsMatch(text) || !Version.TryParse(text, out Version version))
			{
				return null;
			}

			return UpdateFile.Normalize(version);
		}

		public static Version Normalize(Version version)
		{
			return (version == null) ? null : new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
		}

		// A string value of the object; null when the key is missing or holds anything else
		private static string Text(JObject root, string key)
		{
			return (root.TryGetValue(key, StringComparison.Ordinal, out JToken token) && (token.Type == JTokenType.String)) ? (string)token : null;
		}

		// No control characters (no second line), trimmed, at most cap characters
		private static string OneLine(string text, int cap)
		{
			if (string.IsNullOrEmpty(text))
			{
				return string.Empty;
			}

			StringBuilder line = new StringBuilder(text.Length);
			foreach (char c in text.Where(c => !char.IsControl(c)))
			{
				line.Append(c);
			}

			string trimmed = line.ToString().Trim();
			return (trimmed.Length > cap) ? trimmed.Substring(0, cap).TrimEnd() : trimmed;
		}
	}
}
