using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// The window size per language the size solver wrote (LayoutData\window-sizes.tsv, README section 10; E8): "settings", "wizard", or a
	/// page's dialog as "page/view". A window or language without a row, or a row the solver found no size for ("none"), has none: the view's
	/// own size stands
	/// </summary>
	public static class WindowSizes
	{
		public const string ResourceName = "EveOPreview.Windowless.LayoutData.window-sizes.tsv";

		private static Dictionary<(string Window, string Language), SizeF> _builtIn;

		/// <summary>A window's size in a language from EVE-O's built-in table, or null.</summary>
		public static SizeF? Of(string window, string language)
		{
			Dictionary<(string, string), SizeF> table = WindowSizes._builtIn ??= WindowSizes.Read(typeof(WindowSizes).Assembly);
			return table.TryGetValue((window, language), out SizeF size) ? size : (SizeF?)null;
		}

		/// <summary>The table built into an assembly (empty when it has none).</summary>
		public static Dictionary<(string Window, string Language), SizeF> Read(Assembly assembly)
		{
			using (Stream stream = assembly.GetManifestResourceStream(WindowSizes.ResourceName))
			{
				if (stream == null)
				{
					return new Dictionary<(string, string), SizeF>();
				}

				using (StreamReader reader = new StreamReader(stream))
				{
					return WindowSizes.Parse(reader.ReadToEnd());
				}
			}
		}

		/// <summary>The table's rows: window, language, width, height (comment lines, the header and "none" rows left out).</summary>
		public static Dictionary<(string Window, string Language), SizeF> Parse(string table)
		{
			Dictionary<(string, string), SizeF> sizes = new Dictionary<(string, string), SizeF>();
			foreach (string line in table.Split('\n'))
			{
				string[] cells = line.TrimEnd('\r').Split('\t');
				if (cells.Length < 4 || cells[0].StartsWith("#", StringComparison.Ordinal))
				{
					continue;
				}

				if (float.TryParse(cells[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float width)
					&& float.TryParse(cells[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float height))
				{
					sizes[(cells[0], cells[1])] = new SizeF(width, height);
				}
			}

			return sizes;
		}
	}
}
