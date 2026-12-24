using System;

namespace EveOPreview.Services.Implementation
{
	// One client's damage in one direction: a total per second of the lines' own stamps, and the rate from them. No clock and no I/O: the
	// caller gives each line's second and the client's now. Nothing is allocated per hit or per reading.
	//
	// The calm rate divides the window's total by the time its volleys own. With n damage seconds from first to last, the cycle is
	// (last - first) / (n - 1) and the time is that span and one cycle more, or the time since the first where that is longer: regular
	// fire of any cycle reads exact from its second volley, and a late or last volley fades down. One volley alone has no cycle: its
	// time is the time since it, at least ColdSeconds. One volley left after earlier ones went from the window keeps the cycle they
	// gave: its time is the time since it, at least that cycle, so a weapon slower than half the window doesn't jump up.
	//
	// The calm rate holds until the damage steps: until the last seconds (the short window) are off from what the calm rate expects
	// there by more than the largest volley seen. One volley more or less never is, a real change is. While hits still land, all before
	// the short window is then dropped, so the calm rate builds up again from the change on. In silence nothing is dropped: the rate is
	// the short window's alone, which runs empty, so the number fades and hides. As the calm rate fades too, the two can come within a
	// volley of each other again, so until a new hit lands no reading is higher than the one before, and a hidden one stays hidden.
	//
	// A hit after the number hid may be a slow weapon's next volley or a new fight, and the old fight stays until ForgetSeconds for the
	// first. So from that hit on no reading is higher than what the hits since then give alone: a small one doesn't bring the old rate back.
	public sealed class GameLogDamageMeter
	{
		public const int Window = 30;
		public const int ColdSeconds = 3;
		// The quiet after which the rate hides; a slower weapon gets two of its cycles, up to the window
		public const int QuietSeconds = 10;
		// The short window; a slower weapon gets ShortVolleys of its cycles, up to the window
		public const int ShortSeconds = 8;
		private const int ShortVolleys = 3;
		// EVE writes its file late: this many seconds without a line are no silence yet
		private const int SlackSeconds = 3;
		// A fleet's volley is spread over this many seconds
		private const int SalvoSeconds = 3;
		// The quiet after which the old fight is dropped, so it doesn't dilute the next one; a slower weapon gets two of its cycles
		public const int ForgetSeconds = 15;
		// A power of two over the window, so a second's place is its low bits
		private const int Buckets = 64;

		private readonly long[] _amounts = new long[Buckets];
		// The newest second given
		private long _head = long.MinValue;
		// The cycle as last measured from two volleys or more, kept for when the window holds only the last of them
		private double _cycle;
		// The last reading since a hit landed; none right after one
		private GameLogDamageReading? _ceiling;
		// The second of the first hit after the number last hid, and whether it hid on a cycle known by then
		private long _resumed = long.MinValue;
		private bool _resumedWithCycle;

		public void Add(long second, int amount)
		{
			if (this._head == long.MinValue)
			{
				this._head = second;
			}
			else if (second > this._head)
			{
				// Lines read late can bring a pause and the hit behind it with no reading in between
				if ((this._ceiling?.Shown == false) || ((second - this._head) > this.QuietLimit()))
				{
					this._resumed = second;
					this._resumedWithCycle = this._cycle > 0;
				}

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
				this._ceiling = null;
			}
		}

		// Whether the window still holds anything at this time
		public bool IsActive(long now)
		{
			return (this._head != long.MinValue) && ((now - this._head) <= Window);
		}

		// The reading at this time; what has left the window is dropped for good, and so is what came before a step or a long pause
		public GameLogDamageReading Read(long now)
		{
			GameLogDamageReading reading = this.Measure(now);
			if (reading.Shown && (this._resumed > (this._head - Buckets)))
			{
				// After one volley alone the hit may well be a slow weapon's second, whose calm rate its own fading one would undercut
				Fight since = this.Scan(this._resumed);
				GameLogDamageReading alone = GameLogDamageMeter.Shown(since.OwnRateAt(this._resumedWithCycle ? now : since.Last), reading.Peak);
				reading = (alone.Rate < reading.Rate) ? alone : reading;
			}

			if (this._ceiling is GameLogDamageReading ceiling && reading.Shown && (!ceiling.Shown || (reading.Rate > ceiling.Rate)))
			{
				reading = new GameLogDamageReading(ceiling.Shown, ceiling.Rate, reading.Peak);
			}

			this._ceiling = reading;
			return reading;
		}

		private GameLogDamageReading Measure(long now)
		{
			if (this._head == long.MinValue)
			{
				return default;
			}

			this.DropBefore(now - Window);
			Fight fight = this.Scan(long.MinValue);
			if (fight.Volleys == 0)
			{
				this._cycle = 0;
				return default;
			}

			long quiet = now - fight.Last;
			if (fight.Volleys >= 2)
			{
				this._cycle = fight.Cycle;
				if (quiet > Math.Max(ForgetSeconds, 2 * this._cycle))
				{
					this.DropBefore(this._head + 1);
					this._cycle = 0;
					return default;
				}
			}

			if (quiet > this.QuietLimit())
			{
				return GameLogDamageMeter.Hidden(fight.Peak);
			}

			double calm = (fight.Volleys >= 2) ? fight.RateAt(now) : fight.Sum / Math.Max(quiet, (this._cycle > 0) ? this._cycle : ColdSeconds);

			// A gap no longer than one the fight already had is no silence either
			bool silent = quiet > Math.Max(SlackSeconds, fight.LongestGap);
			int span = this.ShortWindow();
			long start = (silent ? now : fight.Last) - span + 1;
			long recent = this.Total(start, this._head);
			if ((fight.First >= start) || (Math.Abs(recent - (calm * span)) <= this.LargestVolley(fight, calm)))
			{
				return GameLogDamageMeter.Shown(calm, fight.Peak);
			}

			if (silent)
			{
				return (recent > 0) ? GameLogDamageMeter.Shown((double)recent / span, fight.Peak) : GameLogDamageMeter.Hidden(fight.Peak);
			}

			this.DropBefore(start);
			fight = this.Scan(start);
			// One volley left is a fight's first again
			return GameLogDamageMeter.Shown(fight.OwnRateAt(now), fight.Peak);
		}

		private double QuietLimit()
		{
			return Math.Min(Window, Math.Max(QuietSeconds, 2 * this._cycle));
		}

		// All of the window while the cycle isn't known
		private int ShortWindow()
		{
			return (this._cycle > 0) ? (int)Math.Min(Window, Math.Max(ShortSeconds, Math.Ceiling(ShortVolleys * this._cycle))) : Window;
		}

		// One second's damage, or what SalvoSeconds in a row brought over the calm rate
		private double LargestVolley(in Fight fight, double calm)
		{
			long salvo = 0;
			for (long second = fight.First; second <= fight.Last; second++)
			{
				salvo = Math.Max(salvo, this.Total(second, second + SalvoSeconds - 1));
			}

			return Math.Max(fight.Peak, salvo - (SalvoSeconds * calm));
		}

		// What the ring holds from the second first on
		private Fight Scan(long first)
		{
			Fight fight = default;
			for (long second = Math.Max(first, this._head - Buckets + 1); second <= this._head; second++)
			{
				long amount = this._amounts[GameLogDamageMeter.PlaceOf(second)];
				if (amount == 0)
				{
					continue;
				}

				if (fight.Volleys == 0)
				{
					fight.First = second;
				}
				else
				{
					fight.LongestGap = Math.Max(fight.LongestGap, second - fight.Last);
				}

				fight.Last = second;
				fight.Sum += amount;
				fight.Peak = Math.Max(fight.Peak, amount);
				fight.Volleys++;
			}

			return fight;
		}

		// The damage from the second first to the second last, both included; the ring holds nothing after its head
		private long Total(long first, long last)
		{
			long total = 0;
			long end = Math.Min(last, this._head);
			for (long second = Math.Max(first, this._head - Buckets + 1); second <= end; second++)
			{
				total += this._amounts[GameLogDamageMeter.PlaceOf(second)];
			}

			return total;
		}

		private void DropBefore(long first)
		{
			long end = Math.Min(first - 1, this._head);
			for (long second = this._head - Buckets + 1; second <= end; second++)
			{
				this._amounts[GameLogDamageMeter.PlaceOf(second)] = 0;
			}
		}

		private static GameLogDamageReading Shown(double rate, long peak)
		{
			return new GameLogDamageReading(true, (int)Math.Min(int.MaxValue, Math.Round(rate, MidpointRounding.AwayFromZero)), (int)Math.Min(int.MaxValue, peak));
		}

		private static GameLogDamageReading Hidden(long peak)
		{
			return new GameLogDamageReading(false, 0, (int)Math.Min(int.MaxValue, peak));
		}

		private static int PlaceOf(long second)
		{
			return (int)(second & (Buckets - 1));
		}

		// What the ring holds, from one pass over it
		private struct Fight
		{
			public long Sum;
			public long Peak;
			public long First;
			public long Last;
			public long LongestGap;
			public int Volleys;

			// Cycle and RateAt need two volleys or more
			public readonly double Cycle => (double)(this.Last - this.First) / (this.Volleys - 1);

			public readonly double RateAt(long now)
			{
				return this.Sum / Math.Max((this.Last - this.First) + this.Cycle, now - this.First);
			}

			// The rate of a fight nothing is known of from before: one volley alone counts from ColdSeconds on
			public readonly double OwnRateAt(long now)
			{
				return (this.Volleys >= 2) ? this.RateAt(now) : (double)this.Sum / Math.Max(now - this.Last, ColdSeconds);
			}
		}
	}
}
