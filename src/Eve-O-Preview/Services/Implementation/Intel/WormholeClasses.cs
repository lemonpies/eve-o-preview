using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace EveOPreview.Services.Implementation.Intel
{
	// The class of a wormhole system, for the Wormhole class component of a preview: C5 for J151530, in that class's colour. CCP's static
	// data gives every system of a wormhole region that region's class, so the table EVE-O ships (WormholeClasses.txt) names the regions of
	// the classes shown, 1 to 6 and 13, and a system's region comes from the Dotlan button's table (DotlanRegions). No request and no read
	// of EVE. The regions of Thera and of the Drifter systems are not in the table, so those systems have no class here, nor has a system
	// newer than the tables
	public static class WormholeClasses
	{
		// The table's name in the assembly: Eve-O-Preview.csproj embeds WormholeClasses.txt under it, and so do the test projects that read it
		internal const string TableName = "EveOPreview.Intel.WormholeClasses.txt";

		private static readonly Lazy<Dictionary<string, int>> Classes = new Lazy<Dictionary<string, int>>(WormholeClasses.Load);
		private static readonly DotlanRegions Regions = new DotlanRegions();

		// The colour each shown class is drawn in: the wormhole mapper Wanderer's own (its eve-common-variables.scss), fixed, with no setting
		private static readonly Dictionary<int, Color> Colours = new Dictionary<int, Color>
		{
			[1] = Color.FromArgb(0x69, 0xbf, 0xce),
			[2] = Color.FromArgb(0x69, 0x91, 0xce),
			[3] = Color.FromArgb(0xa8, 0xcb, 0x70),
			[4] = Color.FromArgb(0xe3, 0x9c, 0x68),
			[5] = Color.FromArgb(0xde, 0x86, 0x86),
			[6] = Color.FromArgb(0xe7, 0x63, 0x63),
			[13] = Color.FromArgb(0x98, 0x8c, 0xb5),
		};

		// The class of a system by its name, or null for a system of no shown class
		public static int? ClassOf(string systemName)
		{
			return WormholeClasses.IsNumbered(systemName)
				&& WormholeClasses.Regions.TryKnown(systemName, out DotlanPlace place)
				&& WormholeClasses.Classes.Value.TryGetValue(place.Region, out int number) ? number : (int?)null;
		}

		// A class as a preview shows it: C5
		public static string TextOf(int number) => "C" + number.ToString(CultureInfo.InvariantCulture);

		// The colour of a shown class
		public static Color ColourOf(int number) => WormholeClasses.Colours[number];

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
