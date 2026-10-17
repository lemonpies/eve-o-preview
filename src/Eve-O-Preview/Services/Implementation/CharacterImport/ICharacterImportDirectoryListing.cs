using System.Collections.Generic;
using System.IO;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public sealed class ListedEntry
	{
		public ListedEntry(string name, bool isDirectory, FileAttributes attributes)
		{
			this.Name = name;
			this.IsDirectory = isDirectory;
			this.Attributes = attributes;
		}

		public string Name { get; }
		public bool IsDirectory { get; }
		public FileAttributes Attributes { get; }
	}

	/// <summary>
	/// Seam for directory and file enumeration during character import.
	/// </summary>
	public interface ICharacterImportDirectoryListing
	{
		IEnumerable<ListedEntry> List(string directory);
	}
}
