namespace EveOPreview.Services
{
	// What a damage meter reads at one moment, one direction: whether there is a rate to show, the rate in damage per second, and the
	// largest damage of one second in its window
	public readonly struct GameLogDamageReading
	{
		public GameLogDamageReading(bool shown, int rate, int peak)
		{
			this.Shown = shown;
			this.Rate = rate;
			this.Peak = peak;
		}

		public bool Shown { get; }

		public int Rate { get; }

		public int Peak { get; }
	}
}
