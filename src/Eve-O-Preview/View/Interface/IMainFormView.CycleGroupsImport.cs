using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Import cycle groups window's two tabs (04's window 2a and 2b)
	public enum CycleGroupsImportTab
	{
		// Import from EVE Launcher: the launcher's launch groups, read only on Scan Launcher
		Launcher,
		// Import from config file: the cycle groups of a configuration file the player names
		ConfigFile
	}

	// One character of a launch group as the launcher's logs name it (B16): its id, and its name where EVE-O knows it (null: the row shows "ID
	// {0}")
	public sealed class CycleGroupImportCharacter
	{
		public CycleGroupImportCharacter(long id, string name)
		{
			this.Id = id;
			this.Name = name;
		}

		public long Id { get; }

		public string Name { get; }
	}

	// One row of the Import cycle groups window: a launch group (its characters in the launcher's order) or a configuration file's cycle group
	// (its member count, each direction's first key, whether it is the priority group); Exists: a cycle group has its name now
	public sealed class CycleGroupImportRow
	{
		private CycleGroupImportRow(string name, bool exists)
		{
			this.Name = name ?? string.Empty;
			this.Exists = exists;
		}

		// A launch group of the launcher's logs
		public static CycleGroupImportRow Launch(string name, IReadOnlyList<CycleGroupImportCharacter> characters, bool exists)
		{
			return new CycleGroupImportRow(name, exists) { Characters = characters ?? Array.Empty<CycleGroupImportCharacter>() };
		}

		// A cycle group of a configuration file: its index in the file's list, its member count, each direction's first key (Keys.None: none)
		// and whether it is the priority group
		public static CycleGroupImportRow FromFile(int index, string name, int members, Keys forward, Keys backward, bool priority, bool exists)
		{
			return new CycleGroupImportRow(name, exists) { FileIndex = index, Members = members, Forward = forward, Backward = backward, Priority = priority };
		}

		public string Name { get; }

		public bool Exists { get; }

		public IReadOnlyList<CycleGroupImportCharacter> Characters { get; private set; }

		public int FileIndex { get; private set; } = -1;

		public int Members { get; private set; }

		public Keys Forward { get; private set; }

		public Keys Backward { get; private set; }

		public bool Priority { get; private set; }

		// The same row with another Exists (after Bring in, a row brought in "already exists")
		public CycleGroupImportRow WithExists(bool exists)
		{
			return new CycleGroupImportRow(this.Name, exists)
			{
				Characters = this.Characters,
				FileIndex = this.FileIndex,
				Members = this.Members,
				Forward = this.Forward,
				Backward = this.Backward,
				Priority = this.Priority
			};
		}
	}

	// What the Import cycle groups window asks the presenter while it is open: Scan Launcher's groups (null: nothing was read, the player said
	// no to the game-log question), a path's cycle groups (why the file can't be read), Bring in (the ticked rows of a tab, in the table's
	// order; its answer the keys left off), whether a cycle group has a name now, and the path the config file tab opens with (the newest
	// configuration found; null: an empty box)
	public sealed class CycleGroupsImportSource
	{
		public Func<IReadOnlyList<CycleGroupImportRow>> Scan { get; set; }

		public Func<string, CycleGroupsFileRead> Read { get; set; }

		public Func<CycleGroupsImportTab, IReadOnlyList<CycleGroupImportRow>, IReadOnlyList<CycleGroupKeyLeftOff>> BringIn { get; set; }

		public Func<string, bool> NameInUse { get; set; }

		public string NewestPath { get; set; }

		/// <summary>
		/// Whether another profile was loaded since the window opened: Scan Launcher, the path and Bring in then do nothing, as every
		/// prompt of the presenter does once the profile it was opened for is no longer the active one
		/// </summary>
		public Func<bool> ProfileChanged { get; set; }
	}

	// What reading a configuration file for its cycle groups gave: its rows, or null where the file can't be read as a configuration, with the
	// line of the error where the reader knows it (B26's File Not Read; 0: no line)
	public sealed class CycleGroupsFileRead
	{
		public CycleGroupsFileRead(IReadOnlyList<CycleGroupImportRow> rows, int refusalLine = 0)
		{
			this.Rows = rows;
			this.RefusalLine = refusalLine;
		}

		public IReadOnlyList<CycleGroupImportRow> Rows { get; }

		public int RefusalLine { get; }
	}

	// A key of a file's cycle group that something else holds already, left off the group as it came in (B28): the key as a drawn page shows
	// it, and the row of its holder's words with the holder's name (rows 0325ca450d, 04700c975a, 15bcc7687a, 411402ce54, 4339bc0f35)
	public sealed class CycleGroupKeyLeftOff
	{
		public CycleGroupKeyLeftOff(string key, string holderRow, string holderName)
		{
			this.Key = key;
			this.HolderRow = holderRow;
			this.HolderName = holderName;
		}

		public string Key { get; }

		public string HolderRow { get; }

		public string HolderName { get; }
	}
}
