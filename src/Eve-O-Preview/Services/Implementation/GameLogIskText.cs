using System.Globalization;

namespace EveOPreview.Services.Implementation
{
	// The ISK counter's text (game-log design 4): short, as a preview is small. 950 ISK, 1.2M ISK, 123M ISK. The units are the
	// letters of EVE's own English, the digits the invariant culture's, so the text is the same on every PC.
	public static class GameLogIskText
	{
		private static readonly string[] Units = { string.Empty, "K", "M", "B", "T" };

		// Empty when there is no total yet: the preview then shows nothing
		public static string Format(decimal? total)
		{
			if (!total.HasValue)
			{
				return string.Empty;
			}

			return GameLogIskText.Scale(total.Value) + " ISK";
		}

		// The short number alone, the damage meter's too: 950, 1.2K, 120K, 1.2M
		internal static string Scale(decimal value)
		{
			decimal scaled = value;
			int unit = 0;
			// 999.5 and over would be written as 1000: the next unit's 1 says the same
			while ((unit < GameLogIskText.Units.Length - 1) && (scaled >= 999.5m))
			{
				scaled /= 1000m;
				unit++;
			}

			string digits = ((unit > 0) && (scaled < 99.95m)) ? "0.#" : "0";
			return scaled.ToString(digits, CultureInfo.InvariantCulture) + GameLogIskText.Units[unit];
		}
	}
}
