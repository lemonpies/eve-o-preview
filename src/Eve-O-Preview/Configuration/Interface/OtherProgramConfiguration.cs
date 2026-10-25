using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace EveOPreview.Configuration
{
	// Which windows of another program in ExecutablesToPreview (a browser, for example) get a preview (the program's
	// "Preview" setting in the Other programs tab). EVE's own program is never one of these: EVE clients go by their title.
	public enum OtherProgramPreview
	{
		// One window per process, the one Windows calls its main window (the top one), as before this setting existed.
		// A window matching one of the program's entries goes by the entry's name; any other by its title, as before. A
		// profile without an OtherPrograms record for the program behaves like this
		MainWindowOnly = 0,
		// Every window of the program that matches an entry, by the entry's name; the others get no preview. The
		// default for a program added in the Other programs tab
		WithEntry = 1,
		// Every window of the program: the ones matching an entry by the entry's name, the others all by the program's
		// name (e.g. "chrome"), which stands for all of them by window handle, like the nameless "EVE" entry
		EveryWindow = 2
	}

	// What an entry's preview shows while its window shows something else (keep until closed: the window stays the
	// entry's, but its title no longer matches, e.g. a browser with another tab in front)
	public enum EntryBackground
	{
		// The fake-preview fill (as for PerClientPreventPreviews), labelled with the entry's name, still clickable
		Placeholder = 0,
		// The window as it is
		Show = 1,
		// No preview until the title matches again
		Hide = 2
	}

	// One program of ExecutablesToPreview other than EVE's: how its windows are found and named. Saved in the profile's
	// OtherPrograms list, only for programs set up in the Other programs tab (see ThumbnailConfiguration.OtherPrograms)
	public sealed class OtherProgramConfiguration
	{
		public OtherProgramConfiguration()
		{
			this.Executable = "";
			this.Preview = OtherProgramPreview.MainWindowOnly;
			this.Entries = new List<OtherProgramEntry>();
		}

		// The process name, as in ExecutablesToPreview (without ".exe")
		[JsonProperty("Executable")]
		public string Executable { get; set; }

		[JsonProperty("Preview")]
		[JsonConverter(typeof(TolerantEnumConverter))]
		public OtherProgramPreview Preview { get; set; }

		[JsonProperty("Entries")]
		public List<OtherProgramEntry> Entries { get; set; }

		// A hand-edited profile: a null in the entries (or no list at all) would shift the Other programs tab's rows
		// against the list
		[OnDeserialized]
		internal void DropNullEntries(StreamingContext context)
		{
			if (this.Entries == null)
			{
				this.Entries = new List<OtherProgramEntry>();
			}

			this.Entries.RemoveAll(entry => entry == null);
		}

		public OtherProgramConfiguration Clone()
		{
			OtherProgramConfiguration copy = new OtherProgramConfiguration
			{
				Executable = this.Executable,
				Preview = this.Preview
			};
			foreach (OtherProgramEntry entry in this.Entries ?? new List<OtherProgramEntry>())
			{
				if (entry != null)
				{
					copy.Entries.Add(entry.Clone());
				}
			}
			return copy;
		}
	}

	// An entry: a name for a window of another program, the key every per-client setting of that window goes under
	// (hotkey, hiding, cycle groups, preview place, colours, name and label), instead of the window's title. A window keeps its
	// entry until it closes (KeepUntilClosed), whatever its title becomes. One window per entry.
	//
	// Stage 2 (not built): an entry may name a tab of a browser window ("Bring this tab to the front when picked",
	// SelectTab in the design's JSON). A window then holds the entries of its tabs, and only the active tab's entry shows
	// the live picture; the others show the placeholder. That adds a field here and a binding per tab in WindowIdentity.
	public sealed class OtherProgramEntry
	{
		public OtherProgramEntry()
		{
			this.Name = "";
			this.TitleContains = "";
			this.AppWindow = null;
			this.KeepUntilClosed = true;
			this.Background = EntryBackground.Placeholder;
			this.RestorePosition = false;
		}

		[JsonProperty("Name")]
		public string Name { get; set; }

		// Case-insensitive text the window title contains; a * stands for any text in between. Empty: matches no window
		// (a * alone matches every window). Not used when AppWindow is set
		[JsonProperty("TitleContains")]
		public string TitleContains { get; set; }

		// The window's AppUserModelID (an installed web app's window, for example): matched instead of the title
		[JsonProperty("AppWindow", DefaultValueHandling = DefaultValueHandling.Ignore)]
		public string AppWindow { get; set; }

		// The window keeps the entry whatever its title becomes, until it closes. Off: the entry lets the window go when
		// its title stops matching
		[JsonProperty("KeepUntilClosed")]
		public bool KeepUntilClosed { get; set; }

		// While the window's title doesn't match (another tab in front)
		[JsonProperty("Background")]
		[JsonConverter(typeof(TolerantEnumConverter))]
		public EntryBackground Background { get; set; }

		// With Track client locations on: the window's position is recorded under the entry's name and applied when the
		// window appears (never at a title change). Off: EVE-O leaves the window where it is, as for every other
		// program's window
		[JsonProperty("RestorePosition")]
		public bool RestorePosition { get; set; }

		public OtherProgramEntry Clone()
		{
			return (OtherProgramEntry)this.MemberwiseClone();
		}
	}

	// The Preview setting as discovery (ProcessMonitor) and naming (WindowIdentity) both read it, so they never disagree
	public static class OtherProgramPreviews
	{
		// A value the enum doesn't define (a number in a hand-edited profile) is "main window only (as before)"
		public static OtherProgramPreview Effective(OtherProgramPreview preview)
		{
			return Enum.IsDefined(typeof(OtherProgramPreview), preview) ? preview : OtherProgramPreview.MainWindowOnly;
		}

		// Every window of the program is found, not only its main window
		public static bool FindsEveryWindow(OtherProgramPreview preview)
		{
			OtherProgramPreview effective = OtherProgramPreviews.Effective(preview);
			return (effective == OtherProgramPreview.WithEntry) || (effective == OtherProgramPreview.EveryWindow);
		}
	}

	// An enum written by name. A name it doesn't know (a typo in a hand-edited profile), or a number it doesn't define,
	// reads as the enum's default instead of making the whole profile unreadable
	public sealed class TolerantEnumConverter : StringEnumConverter
	{
		public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
		{
			Type type = Nullable.GetUnderlyingType(objectType) ?? objectType;
			try
			{
				object value = base.ReadJson(reader, objectType, existingValue, serializer);
				return ((value == null) || Enum.IsDefined(type, value)) ? value : Activator.CreateInstance(type);
			}
			// Unrecognized enum value name or malformed literal: fallback to enum default instance
			catch (JsonSerializationException)
			{
				return Activator.CreateInstance(type);
			}
		}
	}
}
