using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;

namespace EveOPreview.Services.Diagnostics
{
	// The state snapshot as the file holds it: plain text a player can read and send, one section per part of EVE-O's picture. It holds
	// character names and EVE windows' titles, and no folder, user name or machine name: only what the snapshot holds
	static class StateSnapshotText
	{
		public static string Format(StateSnapshot snapshot)
		{
			var text = new StringBuilder();
			text.AppendLine("EVE-BridgeView state snapshot: what EVE-BridgeView believes at this moment");
			text.AppendLine("Taken: " + snapshot.TakenAt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
			text.AppendLine("Profile: " + snapshot.Profile);
			text.AppendLine("Debug mode: " + StateSnapshotText.OnOff(snapshot.DebugMode));
			if (!snapshot.ManagerRunning)
			{
				text.AppendLine("EVE-BridgeView is not looking for clients yet: nothing more is known.");
			}

			StateSnapshotText.AppendClients(text, snapshot);
			StateSnapshotText.AppendGroups(text, snapshot);
			StateSnapshotText.AppendPrewarm(text, snapshot);
			StateSnapshotText.AppendSection(text, "Pending switches", snapshot.PendingSwitches);
			StateSnapshotText.AppendHotkeys(text, snapshot);
			StateSnapshotText.AppendMonitors(text, snapshot);
			return StateSnapshotText.WithoutProgramTitles(text.ToString(), snapshot);
		}

		// Another program's window whose entry has its whole title as name ("C:\Users\<name>\notes.txt", from a tick in Add application) is
		// held under that title, so the title is also the name the groups, the hotkeys and the switches use for it: wherever the text
		// names it, the window's number stands for it instead. Any other entry's name is the player's own
		private static string WithoutProgramTitles(string text, StateSnapshot snapshot)
		{
			foreach (SnapshotClient client in snapshot.Clients.Where(c => c.OtherProgram && c.Title.Length > 0 && c.Title == c.WindowTitle).OrderByDescending(c => c.Title.Length))
			{
				text = text.Replace(client.Title, "other program's window " + StateSnapshotText.Handle(client.Handle), StringComparison.Ordinal);
			}

			return text;
		}

		private static void AppendClients(StringBuilder text, StateSnapshot snapshot)
		{
			text.AppendLine();
			text.AppendLine($"[Clients] {snapshot.Clients.Count}");
			text.AppendLine("In front (as EVE-BridgeView believes): " + StateSnapshotText.ClientName(snapshot.InFront,
				StateSnapshotText.HeldName(snapshot.Clients.Any(c => c.Handle == snapshot.InFront), snapshot.InFrontTitle)));
			text.AppendLine("Last cycle key went to: "
				+ StateSnapshotText.OrNone(StateSnapshotText.HeldName(snapshot.Clients.Any(c => c.Title == snapshot.LastCycleTarget), snapshot.LastCycleTarget)));
			text.AppendLine("Last picked by its own hotkey or preview: "
				+ StateSnapshotText.OrNone(StateSnapshotText.HeldName(snapshot.Clients.Any(c => c.Title == snapshot.LastPicked), snapshot.LastPicked)));
			text.AppendLine("All previews hidden by the hotkey: " + StateSnapshotText.YesNo(snapshot.AllPreviewsHidden));
			text.AppendLine($"Zoom on hover: {StateSnapshotText.OnOff(snapshot.ZoomEnabled)}, factor {snapshot.ZoomFactor}");
			if (snapshot.Clients.Count == 0)
			{
				text.AppendLine("- none found yet");
				return;
			}

			foreach (SnapshotClient client in snapshot.Clients)
			{
				// Another program's window title can hold a path or a user name ("C:\Users\<name>\notes.txt - Notepad"): the entry's own name
				// identifies it, and the title stays out of a file made to be sent
				string window = !client.OtherProgram && client.WindowTitle.Length > 0 && client.WindowTitle != client.Title ? $" (window title \"{client.WindowTitle}\")" : "";
				text.AppendLine($"- {client.Title}{window}: window {StateSnapshotText.Handle(client.Handle)}, process {client.ProcessId}"
					+ (client.OtherProgram ? ", another program" : "") + (client.LoggedOff ? ", logged off" : ""));
				text.AppendLine("    label: " + StateSnapshotText.OrNone(client.Label));
				text.AppendLine($"    preview: at {StateSnapshotText.PointText(client.Location)}, size {StateSnapshotText.SizeText(client.Size)}, "
					+ (client.Shown ? "shown" : "not shown") + (client.Placeholder ? ", placeholder" : "")
					+ (client.Zoomed ? ", zoomed" : ", not zoomed") + ", zoom anchor " + client.ZoomAnchor);
				text.AppendLine("    last layer look: " + (client.LastLayerLook == null ? "none" : StateSnapshotText.OrText(client.LastLayerLook, "all right")));
				text.AppendLine("    cycle: " + (client.ExcludedFromCycle ? "excluded" : "included") + ", own hotkey: " + StateSnapshotText.OrNone(client.Hotkey));
			}
		}

		private static void AppendGroups(StringBuilder text, StateSnapshot snapshot)
		{
			text.AppendLine();
			text.AppendLine($"[Cycle groups] {snapshot.Groups.Count}");
			foreach (SnapshotGroup group in snapshot.Groups)
			{
				text.AppendLine($"- {StateSnapshotText.OrText(group.Name, "default")}: forward {StateSnapshotText.Keys(group.ForwardKeys)}, backward {StateSnapshotText.Keys(group.BackwardKeys)}, keep place {StateSnapshotText.OnOff(group.KeepPlace)}");
				text.AppendLine("    order: " + (group.Members.Count == 0 ? "none" : string.Join(", ", group.Members)));
				text.AppendLine("    in front: " + StateSnapshotText.OrText(group.InFront, "not a member")
					+ (group.KeepPlace ? ", place: " + StateSnapshotText.OrNone(group.Place) : ""));
			}
		}

		private static void AppendPrewarm(StringBuilder text, StateSnapshot snapshot)
		{
			SnapshotPrewarm prewarm = snapshot.Prewarm;
			text.AppendLine();
			text.AppendLine("[Prewarm]");
			text.AppendLine($"Unminimize next in cycle: {StateSnapshotText.OnOff(prewarm.Setting)}, acting: {StateSnapshotText.YesNo(prewarm.Acting)}");
			text.AppendLine($"Declined until the next switch: {prewarm.Declined}, posted minimizes not seen yet: {prewarm.PostedMinimizes}");
			text.AppendLine($"After a Ctrl+click minimize: {StateSnapshotText.YesNo(prewarm.AfterFrontMinimize)}, after Minimize all: {StateSnapshotText.YesNo(prewarm.AfterMinimizeAll)}");
			if (prewarm.Clients.Count == 0)
			{
				text.AppendLine("- no client prewarmed");
			}

			foreach (string line in prewarm.Clients)
			{
				text.AppendLine("- " + line);
			}
		}

		private static void AppendHotkeys(StringBuilder text, StateSnapshot snapshot)
		{
			text.AppendLine();
			text.AppendLine($"[Hotkeys] {snapshot.Hotkeys.Count}");
			text.AppendLine("Turned off by the toggle-hotkeys hotkey: " + StateSnapshotText.YesNo(snapshot.HotkeysToggledOff));
			foreach (SnapshotHotkey hotkey in snapshot.Hotkeys)
			{
				text.AppendLine($"- {hotkey.Key} for {hotkey.For}" + (hotkey.Registered ? "" : ": not registered"));
			}

			StateSnapshotText.AppendSection(text, "Hotkeys that failed to register", snapshot.HotkeyFailures);
		}

		private static void AppendMonitors(StringBuilder text, StateSnapshot snapshot)
		{
			text.AppendLine();
			text.AppendLine($"[Monitors] {snapshot.Monitors.Count}");
			foreach (SnapshotMonitor monitor in snapshot.Monitors)
			{
				text.AppendLine($"- {monitor.Name}{(monitor.Primary ? " (primary)" : "")}: {StateSnapshotText.RectangleText(monitor.Bounds)}, work area {StateSnapshotText.RectangleText(monitor.WorkArea)}");
			}
		}

		private static void AppendSection(StringBuilder text, string title, IReadOnlyCollection<string> lines)
		{
			text.AppendLine();
			text.AppendLine($"[{title}] {lines.Count}");
			foreach (string line in lines)
			{
				text.AppendLine("- " + line);
			}
		}

		// A name EVE-O remembers (in front, last cycle target, last picked) of a window it no longer holds: it can have been another
		// program's window under its own title, which can name a folder or a user, and nothing here tells it from a closed EVE client
		private static string HeldName(bool held, string name)
		{
			return held || string.IsNullOrEmpty(name) ? name : "a window EVE-BridgeView no longer holds";
		}

		private static string ClientName(IntPtr handle, string title)
		{
			return handle == IntPtr.Zero ? "none" : $"{title} (window {StateSnapshotText.Handle(handle)})";
		}

		public static string Handle(IntPtr handle) => "0x" + handle.ToInt64().ToString("X", CultureInfo.InvariantCulture);

		private static string Keys(List<string> keys) => keys.Count == 0 ? "none" : string.Join(" ", keys);

		private static string PointText(Point point) =>
			point.X.ToString(CultureInfo.InvariantCulture) + "," + point.Y.ToString(CultureInfo.InvariantCulture);

		private static string SizeText(Size size) =>
			size.Width.ToString(CultureInfo.InvariantCulture) + "x" + size.Height.ToString(CultureInfo.InvariantCulture);

		private static string RectangleText(Rectangle rectangle) =>
			StateSnapshotText.PointText(rectangle.Location) + " " + StateSnapshotText.SizeText(rectangle.Size);

		private static string OrNone(string text) => StateSnapshotText.OrText(text, "none");

		private static string OrText(string text, string otherwise) => string.IsNullOrEmpty(text) ? otherwise : text;

		private static string OnOff(bool on) => on ? "on" : "off";

		private static string YesNo(bool yes) => yes ? "yes" : "no";
	}
}
