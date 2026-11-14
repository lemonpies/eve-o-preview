using System;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration
{
	// The version of EVE-O that wrote a saved profile or the app-settings file, stored in the file under "AppVersion". It is
	// not the schema number (ThumbnailConfiguration.ConfigVersion stays 1/2): it tells which EVE-O made the file, so the
	// first start can take over a config of the first public release (9.x.x.x) or newer, and never one of an older EVE-O.
	// The value is the assembly's version string, so the release number is the only place the version is kept.
	// A file without the stamp counts as older than 9.
	public static class AppVersionStamp
	{
		// "Last edited by": the running version, written at every save
		public const string KeyName = "AppVersion";

		// "Created by": the version that first wrote the file. Kept as read and never rewritten by a save; a file that
		// predates the key has none and none is invented (it would claim the last writer created the file)
		public const string CreatedByKeyName = "CreatedByVersion";

		// Both stamps go before every other key of a file (Json.NET sorts an unnumbered key as -1)
		public const int CreatedByOrder = -3;
		public const int KeyOrder = -2;

		// The first public release; a config stamped lower than this is never taken over without the user's say
		public const int FirstPublicMajor = 9;

		// For tests, which run in an assembly whose version is not EVE-O's: null uses the assembly's own version
		internal static string CurrentOverride { get; set; }

		public static string Current => CurrentOverride ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0.0";

		// True for a stamp that reads as a version of 9 or newer; false for none, text that is no version, or older
		public static bool IsFirstPublicOrNewer(string stamp)
		{
			return Version.TryParse(stamp, out Version version) && (version.Major >= AppVersionStamp.FirstPublicMajor);
		}

		// The stamp of a profile file's text: null when it has none, is not JSON, or its top level is not an object
		public static string ReadFrom(string json)
		{
			if (string.IsNullOrWhiteSpace(json))
			{
				return null;
			}

			try
			{
				JToken stamp = (JToken.Parse(json) as JObject)?[KeyName];
				return (stamp?.Type == JTokenType.String) ? (string)stamp : null;
			}
			// Text that is not JSON (a hand-edited or damaged file) has no stamp: it counts as older than 9
			catch (Newtonsoft.Json.JsonException)
			{
				return null;
			}
		}
	}
}
