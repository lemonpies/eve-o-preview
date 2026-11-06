namespace EveOPreview.Services.Implementation
{
	// What the reader asks of the file system, counted as it asks (game-log design 1.5): the test seam that shows the cost of a poll or a
	// listing without a real disk to watch. One thread, like the reader that owns it.
	public sealed class GameLogIoCounts
	{
		// Folder checks (does the folder exist) and folder listings (the files of a folder enumerated)
		public int FolderChecks { get; set; }

		public int Listings { get; set; }

		// Metadata calls on a file: the length of a bound file at a poll, and the length of an open header
		public int Stats { get; set; }

		public int Opens { get; set; }

		// Read calls on an open file
		public int Reads { get; set; }

		public int Total => this.FolderChecks + this.Listings + this.Stats + this.Opens + this.Reads;
	}
}
