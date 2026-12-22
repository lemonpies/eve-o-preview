using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Services.Interop;

namespace EveOPreview.Services
{
	// Turns the Windows minimize / restore animation off for each client window on its own, through the window's
	// DWMWA_TRANSITIONS_FORCEDISABLED attribute, instead of through the system-wide animation setting. The attribute stays
	// on the window, so it also covers the restores and minimizes EVE-O only posts to a client (the client carries them
	// out later, when a temporary system-wide switch would already be undone) and the refresh of minimized clients, and
	// other applications keep their animation. Compositor state of the window only: nothing inside any client is read or
	// written, and no input is sent. Only windows changed here are put back, when the style changes or EVE-O exits.
	// Under the other styles a window can also have its transitions off for one restore or minimize only (HoldOff /
	// EndHold, for the unminimize-next-in-cycle prewarm): put back once that change is done, or when EVE-O exits.
	sealed class ClientTransitions
	{
		private const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;

		private sealed class ClientState
		{
			public string Title;
			public bool Disabled; // transitions switched off by us
		}

		private static readonly CsvLog Log = new CsvLog(DiagnosticLogs.Animation,"time,client,window,transitions,result", "AnimationLog");

		// Every client window tried, so a window that refuses is not retried on every tick; guarded by itself
		private readonly Dictionary<IntPtr, ClientState> _clients = new Dictionary<IntPtr, ClientState>();
		// Windows with transitions off for one restore or minimize (see HoldOff), by title; guarded by _clients
		private readonly Dictionary<IntPtr, string> _held = new Dictionary<IntPtr, string>();
		private bool _disable;
		private bool _stopped;
		// Another program's window previewed through ExecutablesToPreview (a browser): its transitions are never changed
		// here (issue #295). Update is passed the EVE clients only; HoldOff refuses such a window
		private readonly Func<IntPtr, bool> _isOtherProgramWindow;

		public ClientTransitions(Func<IntPtr, bool> isOtherProgramWindow)
		{
			this._isOtherProgramWindow = isOtherProgramWindow;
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
							if (client.Disabled)
							{
								// Off for good now: nothing to put back when a hold ends
								this._held.Remove(handle);
							}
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

				// Windows no longer passed in: restore animation if switched off, rather than forgetting it
				foreach (IntPtr gone in this._clients.Keys.Where(h => !current.Contains(h)).ToList())
				{
					ClientState client = this._clients[gone];
					if (client.Disabled)
					{
						Set(gone, client.Title, false);
					}
					this._clients.Remove(gone);
				}
				foreach (IntPtr gone in this._held.Keys.Where(h => !current.Contains(h)).ToList())
				{
					string title = this._held[gone];
					this._held.Remove(gone);
					Set(gone, title, false);
				}
			}
		}

		// Transitions off on this window for one restore or minimize that EVE-O is about to post. false: nothing to put
		// back later, because they are off already (NoAnimationEve), the window refused, or it is another program's
		public bool HoldOff(IntPtr handle, string title)
		{
			lock (this._clients)
			{
				if (this._stopped || this._isOtherProgramWindow(handle))
				{
					return false;
				}

				if (this._held.ContainsKey(handle))
				{
					return true;
				}

				if (this._clients.TryGetValue(handle, out ClientState client) && client.Disabled)
				{
					return false;
				}

				if (!Set(handle, title, true))
				{
					return false;
				}

				this._held.Add(handle, title);
				return true;
			}
		}

		// The restore or minimize is done: the window's transitions go back on, as they were before HoldOff, unless the
		// style has switched them off for good meanwhile
		public void EndHold(IntPtr handle)
		{
			lock (this._clients)
			{
				if (this._stopped || !this._held.TryGetValue(handle, out string title))
				{
					return;
				}

				this._held.Remove(handle);
				if (!(this._clients.TryGetValue(handle, out ClientState client) && client.Disabled))
				{
					Set(handle, title, false);
				}
			}
		}

		private static bool Set(IntPtr handle, string title, bool disabled)
		{
			if (!disabled && User32NativeMethods.GetWindowThreadProcessId(handle, out _) == 0)
			{
				return false;
			}
			int value = disabled ? 1 : 0;
			int result = DwmNativeMethods.DwmSetWindowAttribute(handle, DWMWA_TRANSITIONS_FORCEDISABLED, ref value, sizeof(int));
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
				var restore = this._clients.Where(x => x.Value.Disabled).Select(x => (x.Key, x.Value.Title))
					.Concat(this._held.Select(x => (x.Key, x.Value)));
				foreach (var (handle, title) in restore)
				{
					try
					{
						Set(handle, title, false);
					}
					catch
					{
						// A DWM call failing for one window (closed meanwhile) must not stop the other windows being put back at exit
					}
				}
			}
		}
	}
}
