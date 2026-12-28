using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace EveOPreview.Configuration
{
	// What a program's record said before its entries had a mode of their own (OtherProgramEntry.Match): which of its windows get
	// a preview. Only read, to bring such a profile up to date (OtherProgramMigration), never written
	public enum OtherProgramPreview
	{
		// One window per process, the top one, by an entry's name or else by its title. What a record without the setting, or a listed
		// program without a record, meant
		MainWindowOnly = 0,
		// The windows that match an entry
		WithEntry = 1,
		// Every window: the ones matching no entry shared the program's name
		EveryWindow = 2
	}

	// How an entry finds its window
	public enum EntryMatch
	{
		// The one window whose title contains the entry's text now; let go of as soon as it doesn't. The first value: a mode the
		// converter doesn't know reads as this one, which takes no window it has no text for
		WindowTitle = 0,
		// The program's windows, whatever their titles; with an AppWindow only that app's
		Process = 1
	}

	// Which of the program's windows an entry that goes by the program stands for
	public enum EntryWindows
	{
		// The one used last: the top one in the z-order, an always-on-top window only when there is no other
		LastUsed = 0,
		// All of them, under the entry's one name
		Every = 1
	}

	// One program of ExecutablesToPreview other than EVE's: how its windows are found and named. Saved in the profile's
	// OtherPrograms list. EVE's own program is never one of these: EVE clients go by their title
	public sealed class OtherProgramConfiguration
	{
		public OtherProgramConfiguration()
		{
			this.Executable = "";
			this.Entries = new List<OtherProgramEntry>();
		}

		// The process name, as in ExecutablesToPreview (without ".exe")
		[JsonProperty("Executable")]
		public string Executable { get; set; }

		// null in a record that is up to date (see OtherProgramPreview)
		[JsonProperty("Preview", NullValueHandling = NullValueHandling.Ignore)]
		[JsonConverter(typeof(TolerantEnumConverter))]
		public OtherProgramPreview? Preview { get; set; }

		// A window that no entry takes gets no preview
		[JsonProperty("Entries")]
		public List<OtherProgramEntry> Entries { get; set; }

		// Of a program brought up to date from "main window only", whose windows went by their titles: the titles the profile had settings
		// under. A window that shows exactly one of them still goes by it (WindowIdentity.ResolveProgram), until the player removes the
		// program's own entry. null in every other record: only LegacyWindowTitles fills it, never a program or an entry the player adds
		[JsonProperty("LegacyTitles", NullValueHandling = NullValueHandling.Ignore)]
		public List<string> LegacyTitles { get; set; }

		// A hand-edited profile: a null in the entries, or no list at all
		[OnDeserialized]
		internal void DropNullEntries(StreamingContext context)
		{
			if (this.Entries == null)
			{
				this.Entries = new List<OtherProgramEntry>();
			}

			this.Entries.RemoveAll(entry => entry == null);
			this.LegacyTitles?.RemoveAll(string.IsNullOrWhiteSpace);
		}

		public OtherProgramConfiguration Clone()
		{
			OtherProgramConfiguration copy = new OtherProgramConfiguration
			{
				Executable = this.Executable,
				Preview = this.Preview,
				LegacyTitles = (this.LegacyTitles == null) ? null : new List<string>(this.LegacyTitles)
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
	// (hotkey, hiding, cycle groups, preview place, colours, name and label), instead of the window's title. It finds its window by
	// the title the window shows now, or by the program (Match)
	public sealed class OtherProgramEntry
	{
		public OtherProgramEntry()
		{
			this.Name = "";
			this.TitleContains = "";
		}

		[JsonProperty("Name")]
		public string Name { get; set; }

		// null: an entry from before there were modes (see OtherProgramMigration)
		[JsonProperty("Match", NullValueHandling = NullValueHandling.Ignore)]
		[JsonConverter(typeof(TolerantEnumConverter))]
		public EntryMatch? Match { get; set; }

		// For Process; null is LastUsed
		[JsonProperty("Windows", NullValueHandling = NullValueHandling.Ignore)]
		[JsonConverter(typeof(TolerantEnumConverter))]
		public EntryWindows? Windows { get; set; }

		// For WindowTitle: case-insensitive text the window title contains; a * stands for any text in between. Empty: matches no
		// window (a * alone matches every window)
		[JsonProperty("TitleContains")]
		public string TitleContains { get; set; }

		// For Process: the AppUserModelID of the program's windows the entry is for (an installed web app's, for example)
		[JsonProperty("AppWindow", DefaultValueHandling = DefaultValueHandling.Ignore)]
		public string AppWindow { get; set; }

		// With Track client locations on: the window's position is recorded under the entry's name and applied when the
		// window appears (never at a title change). Off: EVE-O leaves the window where it is, as for every other
		// program's window
		[JsonProperty("RestorePosition")]
		public bool RestorePosition { get; set; }

		// By the program; an entry that names no mode is by its app window when it has one, or else by its title, as it always was
		[JsonIgnore]
		public bool IsByProcess => (this.Match == EntryMatch.Process) || ((this.Match == null) && !string.IsNullOrWhiteSpace(this.AppWindow));

		// By the program alone, not narrowed to an app window: it takes whatever windows of the program the others leave
		[JsonIgnore]
		public bool IsWholeProgram => this.IsByProcess && string.IsNullOrWhiteSpace(this.AppWindow);

		// Not one of the profile's entries: a title of the record's LegacyTitles, as the resolver has it among them. It takes the window
		// that shows its whole Name, nothing more or less, in the same case; a * in it is a * of the title
		[JsonIgnore]
		public bool IsLegacyTitle { get; init; }

		public OtherProgramEntry Clone()
		{
			return (OtherProgramEntry)this.MemberwiseClone();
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
