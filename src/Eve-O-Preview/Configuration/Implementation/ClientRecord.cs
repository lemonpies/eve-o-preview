using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	// What the restart record keeps of one EVE client window: its window handle, its process id and the character it had
	// (the key it goes by, "EVE - Example Pilot"). See ClientRecord.
	public readonly struct ClientRecordEntry
	{
		public ClientRecordEntry(long handle, int processId, string character, long startTicks = 0)
		{
			this.Handle = handle;
			this.ProcessId = processId;
			this.Character = character;
			this.StartTicks = startTicks;
		}

		public long Handle { get; }
		public int ProcessId { get; }
		public string Character { get; }
		// The process's start time (UTC ticks) when the launch-line route had it, else 0
		public long StartTicks { get; }
	}

	// The restart record (client-identity design 3.10, rule R8): the character each EVE client window had, so that after an
	// EVE-O restart a window that is logged off gets its character back. A small text file in EVE-O's settings folder, next
	// to the profile hotkeys, with a name that doesn't end in .json (so it isn't listed as a profile; see
	// ConfigurationStorage). It stays on the PC and is about windows, not settings: nothing of it is in a profile.
	//
	// The first line is the format ("eveo-client-record 1"); then one line per client window that has a character, its
	// fields separated by tabs: window handle, process id, the character's title, and the process's start time (UTC ticks)
	// when it is known (the launch-line route on; with the route off the field is left out, so the file is as it was without
	// it, and a line without it reads as an unknown start time). A file in another format, or a line that
	// doesn't read, gives nothing (the windows then stay plain "EVE" until their next login, as without a record). No
	// WinForms, so unit tests can cover it (tests/unit/WindowIdentity.Tests).
	public static class ClientRecord
	{
		public const string Header = "eveo-client-record 1";

		public static string Format(IEnumerable<ClientRecordEntry> entries)
		{
			StringBuilder text = new StringBuilder();
			text.Append(ClientRecord.Header).Append('\n');
			foreach (ClientRecordEntry entry in entries ?? new List<ClientRecordEntry>())
			{
				if (!ClientRecord.IsCharacterTitle(entry.Character))
				{
					continue;
				}

				text.Append(entry.Handle).Append('\t').Append(entry.ProcessId).Append('\t').Append(entry.Character);
				if (entry.StartTicks > 0)
				{
					text.Append('\t').Append(entry.StartTicks);
				}

				text.Append('\n');
			}

			return text.ToString();
		}

		public static List<ClientRecordEntry> Parse(string text)
		{
			List<ClientRecordEntry> entries = new List<ClientRecordEntry>();
			if (string.IsNullOrEmpty(text))
			{
				return entries;
			}

			string[] lines = text.Split('\n');
			if (lines[0].TrimEnd('\r') != ClientRecord.Header)
			{
				return entries;
			}

			for (int index = 1; index < lines.Length; index++)
			{
				string[] fields = lines[index].TrimEnd('\r').Split('\t');
				if ((fields.Length >= 3) && long.TryParse(fields[0], out long handle) && int.TryParse(fields[1], out int processId)
					&& ClientRecord.IsCharacterTitle(fields[2]))
				{
					long startTicks = ((fields.Length >= 4) && long.TryParse(fields[3], out long ticks) && (ticks > 0)) ? ticks : 0;
					entries.Add(new ClientRecordEntry(handle, processId, fields[2], startTicks));
				}
			}

			return entries;
		}

		private static readonly SearchValues<char> InvalidTitleChars = SearchValues.Create(new[] { '\t', '\r', '\n' });

		// A title a character can have: not the login screen's ("EVE"), not empty, one line
		public static bool IsCharacterTitle(string title)
		{
			return !string.IsNullOrEmpty(title) && (title != "EVE") && (title.AsSpan().IndexOfAny(InvalidTitleChars) < 0);
		}

		// Reads the record. A missing file, or one that can't be read, gives an empty one
		public static List<ClientRecordEntry> Load(string path)
		{
			try
			{
				// A file over the size limit is treated like one that can't be read
				return (File.Exists(path) && ProfileFileReader.TryReadText(path, ProfileFileReader.MaxFileBytes, Encoding.UTF8, out string text)) ? ClientRecord.Parse(text) : new List<ClientRecordEntry>();
			}
			// The file is locked by another process or this user can't read it: no record yet, the next save writes a new one
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return new List<ClientRecordEntry>();
			}
		}

		// Writes the record to a temporary file first, so a write cut short leaves the old file whole. false: it couldn't be
		// written (the record is a convenience: nothing else depends on it)
		public static bool Save(string path, IEnumerable<ClientRecordEntry> entries)
		{
			try
			{
				AtomicFile.WriteAllText(path, ClientRecord.Format(entries), new UTF8Encoding(false));
				return true;
			}
			// The file is locked by another process or this user can't write it: the record isn't kept this time
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}
	}
}
