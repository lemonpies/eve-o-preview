using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// A system name a pipe message gave, and when it came (IClock's Milliseconds)
	public readonly struct GameLogPipeName
	{
		public GameLogPipeName(IntPtr window, string name, long receivedMs)
		{
			this.Window = window;
			this.Name = name;
			this.ReceivedMs = receivedMs;
		}

		public IntPtr Window { get; }

		public string Name { get; }

		public long ReceivedMs { get; }
	}

	// What each preview's system name label shows (game-log design 5), on the UI thread. A pipe message goes on the label at once, as
	// it always did: nothing is newer. What a read found comes after it and paints only what differs, so a label nothing changes is not
	// touched.
	//
	// The pipe's names are kept here too, as they outlive what the hub knows: a hub ends with the reader, and a client's state with its
	// character, while a pipe's name stays on the label until the next one. So every read tells the hub all of them again, by the time
	// they came, and with the reader stopped they are what the labels go back to.
	public sealed class GameLogSystemLabels
	{
		// Puts a name on a window's label; false when the window has no preview any more
		private readonly Func<IntPtr, string, bool> _show;
		private readonly Dictionary<IntPtr, GameLogPipeName> _pipeNames = new Dictionary<IntPtr, GameLogPipeName>();
		// What is on the labels; a window not in here has an empty one
		private readonly Dictionary<IntPtr, string> _onLabel = new Dictionary<IntPtr, string>();

		public GameLogSystemLabels(Func<IntPtr, string, bool> show)
		{
			this._show = show;
		}

		// What a read tells the hub: a copy, as the read runs off the UI thread
		public IReadOnlyList<GameLogPipeName> PipeNames()
		{
			return this._pipeNames.Values.ToList();
		}

		// A pipe message put this name on the window's label
		public void Pipe(IntPtr window, string systemName, long receivedMs)
		{
			string name = systemName ?? string.Empty;
			this._pipeNames[window] = new GameLogPipeName(window, name, receivedMs);
			this._onLabel[window] = name;
		}

		// What a read found, null for a client with no name. A pipe message that came after the read was asked for is newer than what
		// it says: the next read, which knows of it, decides
		public void Show(IReadOnlyDictionary<IntPtr, string> systems, long askedMs)
		{
			foreach (KeyValuePair<IntPtr, string> system in systems)
			{
				bool newerPipeName = this._pipeNames.TryGetValue(system.Key, out GameLogPipeName pipeName) && (pipeName.ReceivedMs >= askedMs);
				if (!newerPipeName)
				{
					this.Paint(system.Key, system.Value ?? string.Empty);
				}
			}

			// A window the read no longer tells of (its start can't be read just now) keeps no name of the log: its label is the pipe's alone
			foreach (IntPtr window in this._onLabel.Keys.Where(window => !systems.ContainsKey(window)).ToList())
			{
				this.Paint(window, this.PipeNameOf(window));
			}
		}

		// The reader stopped: what the log put on a label goes, and the pipe's name is back, if there was one
		public void ShowPipeNames()
		{
			foreach (IntPtr window in this._onLabel.Keys.ToList())
			{
				this.Paint(window, this.PipeNameOf(window));
			}
		}

		private string PipeNameOf(IntPtr window)
		{
			return this._pipeNames.TryGetValue(window, out GameLogPipeName pipeName) ? pipeName.Name : string.Empty;
		}

		// The window's preview is gone, and the label with it. A new preview of that window starts empty, so the name is painted again
		public void Forget(IntPtr window)
		{
			this._pipeNames.Remove(window);
			this._onLabel.Remove(window);
		}

		private void Paint(IntPtr window, string name)
		{
			this._onLabel.TryGetValue(window, out string shown);
			if (((shown ?? string.Empty) != name) && this._show(window, name))
			{
				// Only a name a preview took is on a label: a window that went meanwhile is painted again when it comes back
				this._onLabel[window] = name;
			}
		}
	}
}
