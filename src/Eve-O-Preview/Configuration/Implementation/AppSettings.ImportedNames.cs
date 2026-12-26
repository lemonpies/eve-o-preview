using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// The characters brought in from a configuration file (Add character, Import from config file), beside ImportedCharacters: such a file
	// names a character and holds no id, so the name is what is kept. App-wide like ImportedCharacters, so bringing characters in changes no
	// profile, and they are on the Characters page after a restart
	public sealed partial class AppSettings
	{
		private sealed partial class FileData
		{
			public List<string> ImportedCharacterNames { get; set; }
		}

		private readonly List<string> _importedCharacterNames = new List<string>();

		// The names as the file spelled them, each once in any case. Never null
		public IReadOnlyList<string> ImportedCharacterNames => this._importedCharacterNames;

		// true: the name is new here, to be saved
		public bool AddImportedCharacterName(string name)
		{
			if (string.IsNullOrWhiteSpace(name) || this.IsImportedCharacterName(name))
			{
				return false;
			}

			this._importedCharacterNames.Add(name.Trim());
			return true;
		}

		public bool IsImportedCharacterName(string name)
		{
			return !string.IsNullOrWhiteSpace(name) && this._importedCharacterNames.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);
		}

		private bool RemoveImportedCharacterName(string name)
		{
			return this._importedCharacterNames.RemoveAll(held => string.Equals(held, name?.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
		}

		private void TakeImportedCharacterNames(IEnumerable<string> names)
		{
			foreach (string name in names ?? Enumerable.Empty<string>())
			{
				this.AddImportedCharacterName(name);
			}
		}
	}
}
