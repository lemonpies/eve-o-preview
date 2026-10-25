using System;
using System.Collections;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public sealed class CharacterImportResult : IReadOnlyList<DiscoveredCharacter>
	{
		private readonly IReadOnlyList<DiscoveredCharacter> _characters;

		public CharacterImportResult(
			IReadOnlyList<DiscoveredCharacter> characters,
			int totalFilesCount,
			int settingsFoldersCount,
			bool truncated = false)
		{
			this._characters = characters ?? Array.Empty<DiscoveredCharacter>();
			this.TotalFilesCount = totalFilesCount;
			this.SettingsFoldersCount = settingsFoldersCount;
			this.Truncated = truncated;
		}

		// The walk stopped at its limits (CharacterImporter.MaxServerFolders and the like): the list is not the whole tree
		public bool Truncated { get; }

		public int TotalFilesCount { get; }
		public int SettingsFoldersCount { get; }

		public int Count => this._characters.Count;

		public DiscoveredCharacter this[int index] => this._characters[index];

		public IEnumerator<DiscoveredCharacter> GetEnumerator() => this._characters.GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
	}
}
