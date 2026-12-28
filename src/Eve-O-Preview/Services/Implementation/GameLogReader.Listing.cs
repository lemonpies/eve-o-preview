using System;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Threading;

namespace EveOPreview.Services.Implementation
{
	// The reader's folders (game-log design 1.2, 1.4 and 1.5): the check of a folder while no client is open, the listing of the files
	// inside the window while one is, and the watch that asks for a listing when EVE creates a log file and tells of a write to a Gamelog.
	//
	// Which file is new: one created since the folder's last listing or check began (LogFolder.ListedAtUtc). A file that was there
	// before (at the first listing, or one that only now comes into the window, or one let go when the last client closed) gets a tail
	// read, so its lines are not replayed (design 1.4).
	public sealed partial class GameLogReader
	{
		// A file created this long before its folder's last listing began still counts as created after it: the file system stamps a
		// new file from the clock's coarse tick, the reader its listing from the precise time, so a file made right after a listing can
		// carry a time a little before it
		public static readonly TimeSpan CreationMargin = TimeSpan.FromSeconds(2);

		// A folder the listings find missing this many times in a row is gone (the player renamed or deleted it): its files are dropped
		// and its watch stops, as a watch follows a renamed folder, so the folder EVE makes again is watched anew (sweep 2, perf L1)
		public const int FolderGoneListings = 3;

		// As DirectoryInfo.EnumerateFiles listed before: hidden and system files too, no subfolder, and a folder that can't be read is
		// an error, not an empty listing
		private static readonly EnumerationOptions ListingOptions = new EnumerationOptions
		{
			AttributesToSkip = 0,
			IgnoreInaccessible = false,
			RecurseSubdirectories = false
		};

		private sealed class LogFolder
		{
			public string Path;
			public string Pattern;
			public bool IsLocal;
			// Listed or checked at least once: a file created after that is new
			public bool Listed;
			// When the folder's last listing or check began (UTC)
			public DateTime ListedAtUtc;
			// While a client is open: the watch on the folder's file names, and on the writes to a Gamelog
			public FileSystemWatcher Watcher;
			// Set on the watch's own thread when it broke (its buffer ran over, or the folder went): the next listing makes a new one
			public volatile bool WatchBroken;
			// The listings in a row that found the folder missing (FolderGoneListings)
			public int Missing;
		}

		// A file of the window as its directory entry gives it
		private readonly struct ListedFile
		{
			public ListedFile(string path, DateTime lastWriteUtc, long length, DateTime createdUtc)
			{
				this.Path = path;
				this.LastWriteUtc = lastWriteUtc;
				this.Length = length;
				this.CreatedUtc = createdUtc;
			}

			public string Path { get; }

			public DateTime LastWriteUtc { get; }

			public long Length { get; }

			public DateTime CreatedUtc { get; }
		}

		// 1 while a listing is wanted before its time; a watch sets it on its own thread
		private int _listWanted;
		// The files the last listing passed over as outside the window: counted for the report's numbers, never kept
		private int _listedOld;
		// The window start of the last listing; MaxValue while no listing with a client open was made since nothing was kept (Forget)
		private DateTime _listedLimit = DateTime.MaxValue;

		// True when a listing should come before its time: a log file was created in a watched folder, a watch broke, or a client came in
		// whose files no listing has looked for (Rebind). Read from any thread; the next List clears it
		public bool ListWanted => Volatile.Read(ref this._listWanted) != 0;

		// Called when the watch on the Gamelogs told of a write to one, on the watch's own thread and once for each time it tells: the caller
		// (GameLogRunner.Wake) puts them together. Never for a Local file, which keeps the polls' pace. Windows can tell late of a file EVE
		// holds open, and some drives tell nothing, so the polls go on without it
		public Action Written { get; init; }

		// Stops the watches. The caller's thread, once no List or Rebind runs any more
		public void Dispose()
		{
			this.StopWatching();
		}

		// No client open: nothing of a file is kept, and no folder is watched
		private void Forget()
		{
			this._files.Clear();
			this._englishSystems.Clear();
			this._listedOld = 0;
			this._listedLimit = DateTime.MaxValue;
			this.StopWatching();
			Interlocked.Exchange(ref this._listWanted, 0);
		}

		// No client open: whether the folder is there, one check, and nothing listed
		private void CheckFolder(LogFolder folder, GameLogStatus status)
		{
			DateTime startedUtc = DateTime.UtcNow;
			try
			{
				DirectoryInfo directory = new DirectoryInfo(folder.Path);
				this.Io.FolderChecks++;
				if (directory.Exists)
				{
					this._folderFound = true;
					folder.Listed = true;
					folder.ListedAtUtc = startedUtc;
				}
			}
			catch (ArgumentException)
			{
				// The path the player typed is no path (a null character in a hand-edited profile): no folder, and the next check tries
				// again. Exists itself throws nothing: it is false on any error
				status.Unreadable++;
			}
		}

		// Lists the files inside the window only (design 1.4). The enumeration reads last write, length, attributes and creation time from
		// the directory entry, with no call per file, and passes over a file outside the window before any object is made for it, so a
		// long log history costs neither memory nor garbage. A file the listing no longer gives (EVE deleted it, or it left the window)
		// is forgotten.
		private void ListFolder(LogFolder folder, GameLogStatus status, DateTime limit)
		{
			DateTime startedUtc = DateTime.UtcNow;
			try
			{
				DirectoryInfo directory = new DirectoryInfo(folder.Path);
				this.Io.FolderChecks++;
				if (!directory.Exists)
				{
					// Exists is false on any error too, not only for a folder that is gone (a drive that drops for one listing, a denied
					// access): what is known of it stays, or its files would come back as new and be read from their start. Missing
					// FolderGoneListings times in a row, the folder is gone: its files and its watch go (DropFolder)
					folder.Missing++;
					if (folder.Missing >= GameLogReader.FolderGoneListings)
					{
						this.DropFolder(folder);
					}

					return;
				}

				folder.Missing = 0;
				this._folderFound = true;
				// Watched before it is listed: a file created during the listing asks for the next one, so none falls between the two
				this.Watch(folder);
				this.Io.Listings++;
				foreach (ListedFile listed in this.RecentFiles(folder, limit))
				{
					this.Note(listed, folder);
				}

				folder.Listed = true;
				folder.ListedAtUtc = startedUtc;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				// The folder is locked, gone or denied just now, or the path the player typed is no path (ArgumentException, a null
				// character in a hand-edited profile): what is known of it stays, and the next listing tries again
				status.Unreadable++;
				return;
			}

			foreach (LogFile gone in this._files.Values.Where(file => (file.IsLocal == folder.IsLocal) && (file.Listing != this._listing)).ToList())
			{
				this._files.Remove(gone.Path);
			}
		}

		// A folder gone (renamed or deleted, FolderGoneListings): the files it held are dropped, and its watch, which would go on watching
		// the renamed folder, stops; the folder EVE makes again is watched from its first listing (Watch), and a file there that was
		// created before the folder's last listing gets a tail read, as any file new to the reader
		private void DropFolder(LogFolder folder)
		{
			foreach (LogFile gone in this._files.Values.Where(file => file.IsLocal == folder.IsLocal).ToList())
			{
				this._files.Remove(gone.Path);
			}

			GameLogReader.StopWatching(folder);
		}

		private FileSystemEnumerable<ListedFile> RecentFiles(LogFolder folder, DateTime limit)
		{
			return new FileSystemEnumerable<ListedFile>(folder.Path,
				(ref FileSystemEntry entry) => new ListedFile(entry.ToFullPath(), entry.LastWriteTimeUtc.UtcDateTime, entry.Length, entry.CreationTimeUtc.UtcDateTime),
				GameLogReader.ListingOptions)
			{
				ShouldIncludePredicate = (ref FileSystemEntry entry) => this.IsRecentLogFile(ref entry, folder, limit)
			};
		}

		// The folder's pattern, inside the window (never a cloud-only file, which a read would download, nor one over the size cap), and
		// of the Local files only those with a Local file's name: no other channel's log (design 1.6). The name is matched on the
		// entry's own characters, so a file passed over costs no string
		private bool IsRecentLogFile(ref FileSystemEntry entry, LogFolder folder, DateTime limit)
		{
			if (entry.IsDirectory || !FileSystemName.MatchesSimpleExpression(folder.Pattern, entry.FileName))
			{
				return false;
			}

			if (!this.IsRecent(entry.LastWriteTimeUtc.UtcDateTime, entry.Length, (entry.Attributes & GameLogReader.CloudOnlyAttributes) != 0, limit))
			{
				this._listedOld++;
				return false;
			}

			return !folder.IsLocal || GameLogParser.IsLocalFileName(entry.FileName);
		}

		private void Note(ListedFile listed, LogFolder folder)
		{
			if (!this._files.TryGetValue(listed.Path, out LogFile file))
			{
				bool created = folder.Listed && (listed.CreatedUtc >= folder.ListedAtUtc - GameLogReader.CreationMargin);
				file = new LogFile(listed.Path, folder.IsLocal, created);
				this._files[listed.Path] = file;
			}
			else if (listed.Length < file.Length)
			{
				GameLogReader.StartOver(file);
			}

			file.Listing = this._listing;
			file.LastWrite = listed.LastWriteUtc;
			file.Length = listed.Length;
		}

		// The one watch on a folder while a client is open: a log file EVE creates asks for a listing at once (ListWanted), and a write to a
		// Gamelog is told on (Written). The
		// listing every GameLogRunner.ListEvery stays, so a watch that can't be made or that breaks (its buffer ran over, a drive that
		// tells nothing) costs only time, and a broken one is made again at the next listing
		private void Watch(LogFolder folder)
		{
			if ((folder.Watcher != null) && !folder.WatchBroken)
			{
				return;
			}

			GameLogReader.StopWatching(folder);
			FileSystemWatcher watcher = null;
			try
			{
				watcher = new FileSystemWatcher(folder.Path, folder.Pattern)
				{
					NotifyFilter = folder.IsLocal ? NotifyFilters.FileName : NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
					IncludeSubdirectories = false
				};
				watcher.Created += this.OnFileNamed;
				watcher.Renamed += this.OnFileNamed;
				if (!folder.IsLocal)
				{
					watcher.Changed += this.OnFileWritten;
				}

				watcher.Error += (sender, e) =>
				{
					folder.WatchBroken = true;
					this.WantListing();
				};
				watcher.EnableRaisingEvents = true;
				folder.Watcher = watcher;
			}
			catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is PlatformNotSupportedException)
			{
				// The folder went since its check (ArgumentException, FileNotFoundException), or the system gives no watch on it (a network
				// drive at its limit, a denied access, a platform with none): no watch, and the listing every ListEvery finds the files
				watcher?.Dispose();
			}
		}

		// On the watch's own thread: only the wish for a listing, nothing of the reader is touched
		private void OnFileNamed(object sender, FileSystemEventArgs e)
		{
			this.WantListing();
		}

		// On the watch's own thread too
		private void OnFileWritten(object sender, FileSystemEventArgs e)
		{
			this.Written?.Invoke();
		}

		private void WantListing()
		{
			Interlocked.Exchange(ref this._listWanted, 1);
		}

		private void StopWatching()
		{
			foreach (LogFolder folder in this._folders)
			{
				GameLogReader.StopWatching(folder);
			}
		}

		private static void StopWatching(LogFolder folder)
		{
			folder.Watcher?.Dispose();
			folder.Watcher = null;
			folder.WatchBroken = false;
		}
	}
}
