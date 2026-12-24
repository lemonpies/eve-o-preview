using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace EveOPreview.Services.Implementation.Intel
{
	// The class of a wormhole system, for the system name a preview shows: J151530 is drawn as J151530 (C5). Display only: the game log's
	// hub and the Dotlan button keep the plain name. CCP's static data gives every system of a wormhole region that region's class, so the
	// table EVE-O ships (WormholeClasses.txt) names the regions of the classes shown, 1 to 6 and 13, and a system's region comes from the
	// Dotlan button's table (DotlanRegions). No request and no read of EVE. The regions of Thera and of the Drifter systems are not in the
	// table, so those names stay as they are, as does the name of a system newer than the tables
	public static class WormholeClasses
	{
		// The table's name in the assembly: Eve-O-Preview.csproj embeds WormholeClasses.txt under it, and so do the test projects that read it
		internal const string TableName = "EveOPreview.Intel.WormholeClasses.txt";

		private static readonly Lazy<Dictionary<string, int>> Classes = new Lazy<Dictionary<string, int>>(WormholeClasses.Load);
		private static readonly DotlanRegions Regions = new DotlanRegions();

		// The name as a preview shows it: with its class behind it for a system of a shown class, else unchanged
		public static string FormatSystemDisplay(string systemName)
		{
			if (!WormholeClasses.IsNumbered(systemName)
				|| !WormholeClasses.Regions.TryKnown(systemName, out DotlanPlace place)
				|| !WormholeClasses.Classes.Value.TryGetValue(place.Region, out int number))
			{
				return systemName;
			}

			return systemName + " (C" + number.ToString(CultureInfo.InvariantCulture) + ")";
		}

		// Every system of the shown classes is named J and a number, so the tables are not read for the other names
		private static bool IsNumbered(string systemName)
		{
			return (systemName?.Length > 1) && (systemName[0] == 'J') && char.IsAsciiDigit(systemName[1]);
		}

		// The table: a region's name, a tab and its class on each line (LF, UTF-8)
		private static Dictionary<string, int> Load()
		{
			using (Stream stream = typeof(WormholeClasses).Assembly.GetManifestResourceStream(WormholeClasses.TableName)
				?? throw new InvalidOperationException(WormholeClasses.TableName + " is not embedded"))
			using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
			{
				Dictionary<string, int> table = new Dictionary<string, int>(StringComparer.Ordinal);
				string line;
				while ((line = reader.ReadLine()) != null)
				{
					int tab = line.IndexOf('\t');
					table.Add(line.Substring(0, tab), int.Parse(line.Substring(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture));
				}

				return table;
			}
		}
	}
}
