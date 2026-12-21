using System;
using System.Collections.Concurrent;
using System.Threading;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Values by key, kept in two generations so the cache never grows past twice its cap (MockupText's one-line widths): the newer takes
	/// every value; when it holds its cap it becomes the older and a new one starts, and a value found in the older moves into the newer. Safe
	/// on any number of threads: a value is a pure function of its key, so a race only makes or places it twice
	/// </summary>
	internal sealed class GenerationCache<TKey, TValue>
	{
		private readonly int _cap;
		private Generation _newer = new Generation();
		private Generation _older = new Generation();

		/// <summary>A cache whose newer generation holds at most <paramref name="cap"/> values.</summary>
		internal GenerationCache(int cap)
		{
			if (cap < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(cap), cap, "a generation holds at least one value");
			}

			this._cap = cap;
		}

		/// <summary>How many values the two generations hold now (never more than twice the cap, but for a value a thread adds as another starts the next generation).</summary>
		internal int Count => Volatile.Read(ref this._newer).Count + Volatile.Read(ref this._older).Count;

		/// <summary>
		/// The key's value: the one kept, or the one <paramref name="make"/> makes from the key and <paramref name="state"/>, which is then kept
		/// (the state passed in, so a caller's make captures nothing and a hit allocates nothing)
		/// </summary>
		internal TValue Get<TState>(TKey key, TState state, Func<TKey, TState, TValue> make)
		{
			Generation newer = Volatile.Read(ref this._newer);
			if (newer.Values.TryGetValue(key, out TValue value))
			{
				return value;
			}

			if (!Volatile.Read(ref this._older).Values.TryGetValue(key, out value))
			{
				value = make(key, state);
			}

			// Counted as added, not read from the dictionary (its Count takes every bucket's lock); the one thread that fills it starts the next
			if (newer.Values.TryAdd(key, value) && Interlocked.Increment(ref newer.Count) == this._cap)
			{
				Volatile.Write(ref this._older, newer);
				Volatile.Write(ref this._newer, new Generation());
			}

			return value;
		}

		private sealed class Generation
		{
			public readonly ConcurrentDictionary<TKey, TValue> Values = new ConcurrentDictionary<TKey, TValue>();

			public int Count;
		}
	}
}
