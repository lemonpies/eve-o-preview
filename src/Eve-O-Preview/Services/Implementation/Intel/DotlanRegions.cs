using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace EveOPreview.Services.Implementation.Intel
{
	// The region of a system, for the Dotlan button's map pages: read from the table EVE-O ships (DotlanSystems.txt, every system of
	// one release of CCP's static data, wormhole space included, made by the release build), with no request at all. The table is read
	// the first time a map page asks, never at a start, and kept for as long as EVE-O runs. A name not in it is no system Dotlan can
	// map: not a system, or one newer than the table. Not thread-safe: the UI thread presses
	public sealed class DotlanRegions
	{
		// The table's name in the assembly: Eve-O-Preview.csproj embeds DotlanSystems.txt under it, and so does LauncherIdentity.Tests.csproj
		internal const string TableName = "EveOPreview.Intel.DotlanSystems.txt";

		private readonly Lazy<Dictionary<string, string>> _table = new Lazy<Dictionary<string, string>>(DotlanRegions.Load);

		// Test seam: whether the table has been read yet
		internal bool IsLoaded => this._table.IsValueCreated;

		public bool TryKnown(string system, out string region)
		{
			return this._table.Value.TryGetValue(system, out region);
		}

		// The table as the script writes it: the count of systems, then each region's name on a line of its own, followed by its systems'
		// names, one per line after a tab (LF, UTF-8). Names match without regard to case, as the table holds no two that differ only so
		private static Dictionary<string, string> Load()
		{
			using (Stream stream = typeof(DotlanRegions).Assembly.GetManifestResourceStream(DotlanRegions.TableName)
				?? throw new InvalidOperationException(DotlanRegions.TableName + " is not embedded"))
			using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
			{
				int count = int.Parse(reader.ReadLine(), NumberStyles.None, CultureInfo.InvariantCulture);
				Dictionary<string, string> table = new Dictionary<string, string>(count, StringComparer.OrdinalIgnoreCase);
				string region = null;
				string line;
				while ((line = reader.ReadLine()) != null)
				{
					if (line.StartsWith('\t'))
					{
						table.Add(line.Substring(1), region);
					}
					else
					{
						region = line;
					}
				}

				return table;
			}
		}
	}
}
