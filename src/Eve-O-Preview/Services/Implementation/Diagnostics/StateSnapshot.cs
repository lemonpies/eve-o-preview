using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services.Diagnostics
{
	// What EVE-O believes at one moment, for the state snapshot file: only what EVE-O already holds, copied on the UI thread
	// (ThumbnailManager.TakeSnapshot). Nothing in it is read from a window or the screen for it; a value EVE-O doesn't hold is left out
	sealed class StateSnapshot
	{
		// When it was taken, on EVE-O's clock (UTC), and the active profile's name
		public DateTime TakenAt { get; set; }
		public string Profile { get; set; } = "";
		// False: no manager was running (EVE-O still loading, or a test without one): the file says so and lists no client
		public bool ManagerRunning { get; set; }
		public bool DebugMode { get; set; }

		public List<SnapshotClient> Clients { get; } = new List<SnapshotClient>();
		// The client EVE-O believes is in front (its active client), Zero when none
		public IntPtr InFront { get; set; }
		public string InFrontTitle { get; set; } = "";
		// Where the last cycle key went (empty: none since the start), and the client last picked by its own hotkey or preview
		public string LastCycleTarget { get; set; } = "";
		public string LastPicked { get; set; } = "";
		// The previews hidden by the hide-all hotkey, and the zoom on hover as the profile sets it
		public bool AllPreviewsHidden { get; set; }
		public bool ZoomEnabled { get; set; }
		public int ZoomFactor { get; set; }

		public List<SnapshotGroup> Groups { get; } = new List<SnapshotGroup>();
		public SnapshotPrewarm Prewarm { get; } = new SnapshotPrewarm();
		// A switch EVE-O started and hasn't seen carried out, or one waiting for the mouse release: one line each
		public List<string> PendingSwitches { get; } = new List<string>();

		public List<SnapshotHotkey> Hotkeys { get; } = new List<SnapshotHotkey>();
		// The hotkeys EVE-O could not register at its last registration, one line each ("F1 for client X: ...")
		public List<string> HotkeyFailures { get; } = new List<string>();
		// The toggle-hotkeys hotkey has turned the hotkeys off
		public bool HotkeysToggledOff { get; set; }

		// The monitor layout as Windows' display list gives it, by the caller (the EVE-O files and logs window): empty when not given
		public List<SnapshotMonitor> Monitors { get; } = new List<SnapshotMonitor>();
	}

	sealed class SnapshotClient
	{
		public IntPtr Handle { get; set; }
		public int ProcessId { get; set; }
		// The name every per-client setting goes by, the window's own title when it differs, and the label the profile gives it
		public string Title { get; set; } = "";
		public string WindowTitle { get; set; } = "";
		public string Label { get; set; } = "";
		public bool OtherProgram { get; set; }
		public bool LoggedOff { get; set; }
		// The preview's place and size as EVE-O's own preview window holds them
		public Point Location { get; set; }
		public Size Size { get; set; }
		// Shown by EVE-O, and a placeholder instead of the client's picture (the profile's "do not display previews", or an entry's)
		public bool Shown { get; set; }
		public bool Placeholder { get; set; }
		public bool Zoomed { get; set; }
		public string ZoomAnchor { get; set; } = "";
		public bool ExcludedFromCycle { get; set; }
		// What the last look at the preview's place in the stack found wrong (";"-separated, "cloaked" among them); empty: all right;
		// null: not looked at since EVE-O started or the preview was last hidden ("Previews always on top" off, or not shown)
		public string LastLayerLook { get; set; }
		// Its own hotkey as registered, empty when none
		public string Hotkey { get; set; } = "";
	}

	sealed class SnapshotGroup
	{
		public string Name { get; set; } = "";
		// The members in their cycle order
		public List<string> Members { get; } = new List<string>();
		public List<string> ForwardKeys { get; } = new List<string>();
		public List<string> BackwardKeys { get; } = new List<string>();
		public bool KeepPlace { get; set; }
		// With KeepPlace: the member last in front of the group, empty when none yet
		public string Place { get; set; } = "";
		// The member EVE-O believes is in front, empty when that client is not in the group
		public string InFront { get; set; } = "";
	}

	sealed class SnapshotPrewarm
	{
		// The setting (Unminimize next in cycle), and whether it acts now (it needs Minimize inactive clients)
		public bool Setting { get; set; }
		public bool Acting { get; set; }
		// The clients restored ahead and the ones in their grace period, one line each
		public List<string> Clients { get; } = new List<string>();
		// Clients the user or another program minimized while prewarmed: not prewarmed again until the next switch
		public int Declined { get; set; }
		// Minimizes the prewarm posted and hasn't seen carried out yet
		public int PostedMinimizes { get; set; }
		public bool AfterFrontMinimize { get; set; }
		public bool AfterMinimizeAll { get; set; }
	}

	sealed class SnapshotHotkey
	{
		public string Key { get; set; } = "";
		public string For { get; set; } = "";
		// Registered with EVE-O's hotkey list; a key another program holds stays in the list, held back until it is free
		public bool Registered { get; set; }
	}

	readonly struct SnapshotMonitor
	{
		public SnapshotMonitor(string name, Rectangle bounds, Rectangle workArea, bool primary)
		{
			this.Name = name ?? "";
			this.Bounds = bounds;
			this.WorkArea = workArea;
			this.Primary = primary;
		}

		public string Name { get; }
		public Rectangle Bounds { get; }
		public Rectangle WorkArea { get; }
		public bool Primary { get; }
	}
}
