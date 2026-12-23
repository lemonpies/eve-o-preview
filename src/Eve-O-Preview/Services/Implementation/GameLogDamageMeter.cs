using System;

namespace EveOPreview.Services.Implementation
{
	// One client's damage in one direction: a total per second of the lines' own stamps, and the rate from them. No clock and no I/O: the
	// caller gives each line's second and the client's now. Nothing is allocated per hit.
	//
	// The rate divides the window's total by the time its volleys own. With n damage seconds from first to last, the cycle is
	// (last - first) / (n - 1) and the time is that span and one cycle more, or the time since the first where that is longer: regular
	// fire of any cycle reads exact from its second volley, and a late or last volley fades down. One volley alone has no cycle: its
	// time is the time since it, at least ColdSeconds. One volley left after earlier ones went from the window keeps the cycle they
	// gave: its time is the time since it, at least that cycle, so a weapon slower than half the window doesn't jump up.
	public sealed class GameLogDamageMeter
	{
		public const int Window = 30;
		public const int ColdSeconds = 3;
		// The quiet after which the rate hides; a slower weapon gets two of its cycles, up to the window
		public const int QuietSeconds = 10;
		// A power of two over the window, so a second's place is its low bits
		private const int Buckets = 64;

		private readonly long[] _amounts = new long[Buckets];
		// The newest second given
		private long _head = long.MinValue;
		// The cycle as last measured from two volleys or more, kept for when the window holds only the last of them
		private double _cycle;

		public void Add(long second, int amount)
		{
			if (this._head == long.MinValue)
			{
				this._head = second;
			}
			else if (second > this._head)
			{
				long passed = Math.Min(second - this._head, Buckets);
				for (long i = 1; i <= passed; i++)
				{
					this._amounts[GameLogDamageMeter.PlaceOf(this._head + i)] = 0;
				}

				this._head = second;
			}

			if ((this._head - second) <= Window)
			{
				this._amounts[GameLogDamageMeter.PlaceOf(second)] += amount;
			}
		}

		// Whether the window still holds anything at this time
		public bool IsActive(long now)
		{
			return (this._head != long.MinValue) && ((now - this._head) <= Window);
		}

		// The reading at this time; what has left the window is dropped for good
		public GameLogDamageReading Read(long now)
		{
			if (this._head == long.MinValue)
			{
				return default;
			}

			long sum = 0;
			long peak = 0;
			long first = 0;
			long last = 0;
			int volleys = 0;
			for (long second = this._head - Buckets + 1; second <= this._head; second++)
			{
				int place = GameLogDamageMeter.PlaceOf(second);
				if ((now - second) > Window)
				{
					this._amounts[place] = 0;
					continue;
				}

				long amount = this._amounts[place];
				if (amount == 0)
				{
					continue;
				}

				first = (volleys == 0) ? second : first;
				last = second;
				sum += amount;
				peak = Math.Max(peak, amount);
				volleys++;
			}

			if (volleys == 0)
			{
				this._cycle = 0;
				return default;
			}

			double time = Math.Max(now - first, (this._cycle > 0) ? this._cycle : ColdSeconds);
			if (volleys >= 2)
			{
				this._cycle = (double)(last - first) / (volleys - 1);
				time = Math.Max((last - first) + this._cycle, now - first);
			}

			bool shown = (now - last) <= Math.Min(Window, Math.Max(QuietSeconds, 2 * this._cycle));
			if (!shown)
			{
				this._cycle = 0;
			}

			int rate = (int)Math.Min(int.MaxValue, Math.Round(sum / time, MidpointRounding.AwayFromZero));
			return new GameLogDamageReading(shown, rate, (int)Math.Min(int.MaxValue, peak));
		}

		private static int PlaceOf(long second)
		{
			return (int)(second & (Buckets - 1));
		}
	}
}
