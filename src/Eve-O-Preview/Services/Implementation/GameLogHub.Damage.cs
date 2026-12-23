using System;

namespace EveOPreview.Services.Implementation
{
	// The damage meter's side of the hub: a client's incoming and outgoing meters, made when damage is read with the meter on, and let go
	// once both windows are empty, so no damage is kept longer than the window.
	public sealed partial class GameLogHub
	{
		private sealed class ClientDamage
		{
			public readonly GameLogDamageMeter Incoming = new GameLogDamageMeter();
			public readonly GameLogDamageMeter Outgoing = new GameLogDamageMeter();

			// The newest line stamp either got and when it was read (IClock's Milliseconds): the client's now is counted on from them, as
			// the stamps and the PC's clock need not agree and EVE writes its file late
			private long _newestSecond = long.MinValue;
			private long _readAtMs;

			public void Add(bool incoming, long second, int amount, long nowMs)
			{
				if (second > this._newestSecond)
				{
					this._newestSecond = second;
					this._readAtMs = nowMs;
				}

				(incoming ? this.Incoming : this.Outgoing).Add(second, amount);
			}

			public long NowSecond(long nowMs)
			{
				return this._newestSecond + ((nowMs - this._readAtMs) / 1000);
			}

			public bool IsActive(long nowMs)
			{
				long now = this.NowSecond(nowMs);
				return this.Incoming.IsActive(now) || this.Outgoing.IsActive(now);
			}
		}

		// The client's damage texts, each empty while it has no rate to show
		public (string IncomingText, string OutgoingText) DamageOf(IntPtr window)
		{
			ClientState client = this.ClientAt(window);
			long nowMs = this._clock.Milliseconds;
			if (client?.Damage?.IsActive(nowMs) != true)
			{
				if (client != null)
				{
					client.Damage = null;
				}

				return (string.Empty, string.Empty);
			}

			long now = client.Damage.NowSecond(nowMs);
			return (GameLogDamageText.Incoming(client.Damage.Incoming.Read(now)), GameLogDamageText.Outgoing(client.Damage.Outgoing.Read(now)));
		}

		private void TakeDamage(ClientState client, GameLogEvent line, bool incoming)
		{
			if (this._settings.IsOn(GameLogFeature.DamageMeter) && (line.Amount > 0))
			{
				client.Damage ??= new ClientDamage();
				client.Damage.Add(incoming, line.Time.Ticks / TimeSpan.TicksPerSecond, line.Amount, this._clock.Milliseconds);
			}
		}
	}
}
