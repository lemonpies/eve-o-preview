using System;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Import
{
	internal static class ProfileImportLog
	{
		private const string Header = "time,event,source_file,target_profile,kept_count,changed_count,dropped_count,detail";

		private static readonly Lazy<CsvLog> Log = new Lazy<CsvLog>(() =>
			new CsvLog("EVE-O-Preview-import.csv", Header, "ProfileImportLog"));

		public static void Write(string sourceFile, string targetProfile, int kept, int changed, int dropped, string detail)
		{
			string time = DateTime.Now.ToString("HH:mm:ss.fff");
			Log.Value.Write(string.Join(",",
				time,
				"import",
				CsvLog.Quote(sourceFile),
				CsvLog.Quote(targetProfile),
				kept.ToString(),
				changed.ToString(),
				dropped.ToString(),
				CsvLog.Quote(detail)));
		}

		// A profile that was read and confirmed but not saved: the target name it was for and why
		public static void WriteFailure(string sourceFile, string targetProfile, string reason)
		{
			string time = DateTime.Now.ToString("HH:mm:ss.fff");
			Log.Value.Write(string.Join(",",
				time,
				"failed",
				CsvLog.Quote(sourceFile),
				CsvLog.Quote(targetProfile),
				"",
				"",
				"",
				CsvLog.Quote(reason)));
		}

		public static void WriteRefusal(string sourceFile, string reason)
		{
			string time = DateTime.Now.ToString("HH:mm:ss.fff");
			Log.Value.Write(string.Join(",",
				time,
				"refused",
				CsvLog.Quote(sourceFile),
				"",
				"",
				"",
				"",
				CsvLog.Quote(reason)));
		}
	}
}
