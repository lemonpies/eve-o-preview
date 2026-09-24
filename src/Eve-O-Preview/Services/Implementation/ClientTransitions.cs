using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Turns the Windows minimize / restore animation off for each client window on its own, through the window's
	// DWMWA_TRANSITIONS_FORCEDISABLED attribute, instead of through the system-wide animation setting. The attribute stays
	// on the window, so it also covers the restores and minimizes EVE-O only posts to a client (the client carries them
	// out later, when a temporary system-wide switch would already be undone) and the refresh of minimized clients, and
	// other applications keep their animation. Compositor state of the window only: nothing inside any client is read or
	// written, and no input is sent. Only windows changed here are put back, when the style changes or EVE-O exits.
	sealed class ClientTransitions
	{
		private const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

		private sealed class ClientState
		{
			public string Title;
			public bool Disabled; // transitions switched off by us
		}

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-animation.csv", "time,client,window,transitions,result", "AnimationLog");

		// Every client window tried, so a window that refuses is not retried on every tick; guarded by itself
		private readonly Dictionary<IntPtr, ClientState> _clients = new Dictionary<IntPtr, ClientState>();
		private bool _disable;
		private bool _stopped;

		public ClientTransitions()
		{
			Application.ApplicationExit += (s, e) => this.RestoreAll();
			AppDomain.CurrentDomain.ProcessExit += (s, e) => this.RestoreAll();
		}

		// Called on every thumbnail refresh tick; only new clients and a change of the wanted state cost a call
		public void Update(IEnumerable<(IntPtr Handle, string Title)> clients, bool disable)
		{
			lock (this._clients)
			{
				if (this._stopped)
				{
					return;
				}

				if (disable != this._disable)
				{
					this._disable = disable;
					foreach (var entry in this._clients.Where(x => !x.Value.Disabled).ToList())
					{
						// Refused before: may be tried again now that the wanted state changed
						this._clients.Remove(entry.Key);
					}
				}

				var current = new HashSet<IntPtr>();
				foreach (var (handle, title) in clients)
				{
					current.Add(handle);
					if (!this._clients.TryGetValue(handle, out ClientState client))
					{
						client = new ClientState { Title = title };
						this._clients.Add(handle, client);
						if (disable)
						{
							client.Disabled = Set(handle, title, true);
						}
					}
					else
					{
						client.Title = title; // the login window gets the character name
						if (!disable && client.Disabled)
						{
							Set(handle, title, false);
							client.Disabled = false;
						}
					}
				}

				// Closed clients: nothing left to put back
				foreach (IntPtr gone in this._clients.Keys.Where(h => !current.Contains(h)).ToList())
				{
					this._clients.Remove(gone);
				}
			}
		}

		private static bool Set(IntPtr handle, string title, bool disabled)
		{
			int value = disabled ? 1 : 0;
			int result = DwmSetWindowAttribute(handle, DWMWA_TRANSITIONS_FORCEDISABLED, ref value, sizeof(int));
			Log.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), CsvLog.Quote(title), "0x" + handle.ToString("X"),
				disabled ? "off" : "on", result == 0 ? "ok" : "0x" + result.ToString("X8")));
			return result == 0;
		}

		private void RestoreAll()
		{
			lock (this._clients)
			{
				if (this._stopped)
				{
					return;
				}
				this._stopped = true;
				foreach (var entry in this._clients.Where(x => x.Value.Disabled))
				{
					try
					{
						Set(entry.Key, entry.Value.Title, false);
					}
					catch
					{
						// Best effort while shutting down
					}
				}
			}
		}
	}
}
