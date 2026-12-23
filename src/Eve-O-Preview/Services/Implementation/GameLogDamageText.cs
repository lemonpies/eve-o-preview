namespace EveOPreview.Services.Implementation
{
	// The damage meter's texts, short as the ISK counter's: IN 950, OUT 14.5K. Empty while there is no rate to show.
	public static class GameLogDamageText
	{
		public static string Incoming(GameLogDamageReading reading)
		{
			return GameLogDamageText.Of("IN ", reading);
		}

		public static string Outgoing(GameLogDamageReading reading)
		{
			return GameLogDamageText.Of("OUT ", reading);
		}

		private static string Of(string direction, GameLogDamageReading reading)
		{
			return reading.Shown ? direction + GameLogIskText.Scale(reading.Rate) : string.Empty;
		}
	}
}
