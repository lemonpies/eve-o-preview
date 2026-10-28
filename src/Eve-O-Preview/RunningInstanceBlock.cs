using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;

namespace EveOPreview
{
	// What a running EVE-O tells a second start about itself: its version and the folder it runs.
	internal sealed class RunningInstanceInfo
	{
		// Releases of this fork are named <version>-heavy (README, "Release build"): the name the player knows a build by
		internal const string ReleaseSuffix = "-heavy";

		// The most characters of each part a reader takes over: a name that a player can read in a message, not a path's whole limit
		internal const int MaxVersionChars = 64;
		internal const int MaxFolderChars = 1000;

		public string Version { get; }
		public string Folder { get; }

		public RunningInstanceInfo(string version, string folder)
		{
			this.Version = version;
			this.Folder = folder;
		}

		// This copy: its assembly version with the release suffix ("8.0.2.84-pre") and the folder of its exe; null when either is unknown
		internal static RunningInstanceInfo ThisCopy()
		{
			System.Version version = typeof(RunningInstanceInfo).Assembly.GetName().Version;
			string folder = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory ?? string.Empty);
			if ((version == null) || (folder.Length == 0))
			{
				return null;
			}

			return new RunningInstanceInfo(version.ToString() + RunningInstanceInfo.ReleaseSuffix, folder);
		}

		// The text as the block holds it: the version, a line feed, the folder (neither holds a line feed, see Clean), in UTF-8
		internal static byte[] Encode(RunningInstanceInfo info)
		{
			string text = RunningInstanceInfo.Clean(info.Version, RunningInstanceInfo.MaxVersionChars) + "\n"
				+ RunningInstanceInfo.Clean(info.Folder, RunningInstanceInfo.MaxFolderChars);
			return new UTF8Encoding(false).GetBytes(text);
		}

		// The info a block's text holds, or null when it does not hold a version and a folder. Whatever a program put in the block, only
		// printable text of a bounded length comes out
		internal static RunningInstanceInfo Decode(byte[] bytes, int count)
		{
			string text = new UTF8Encoding(false, false).GetString(bytes, 0, count);
			int split = text.IndexOf('\n');
			if (split <= 0)
			{
				return null;
			}

			string version = RunningInstanceInfo.Clean(text.Substring(0, split), RunningInstanceInfo.MaxVersionChars);
			string folder = RunningInstanceInfo.Clean(text.Substring(split + 1), RunningInstanceInfo.MaxFolderChars);
			return ((version.Length == 0) || (folder.Length == 0)) ? null : new RunningInstanceInfo(version, folder);
		}

		// The text without control characters (a line feed included), cut to at most maxChars characters (never in the middle of a
		// surrogate pair), without white space at either end
		internal static string Clean(string text, int maxChars)
		{
			if (string.IsNullOrEmpty(text))
			{
				return string.Empty;
			}

			StringBuilder clean = new StringBuilder(Math.Min(text.Length, maxChars));
			foreach (char c in text)
			{
				if (char.IsControl(c))
				{
					continue;
				}

				if (clean.Length >= maxChars)
				{
					break;
				}

				clean.Append(c);
			}

			if ((clean.Length > 0) && char.IsHighSurrogate(clean[clean.Length - 1]))
			{
				clean.Length--;
			}

			return clean.ToString().Trim();
		}
	}

	// The named block of shared memory in which a running EVE-O publishes its RunningInstanceInfo, and the read of it by a second start. A
	// file mapping with no file behind it: the block exists while the running copy holds it open, so there is nothing to clean up after a
	// crash. Neither side opens a handle on any process, and a copy of an older version publishes nothing, which a reader takes as
	// "unknown".
	//
	// Layout (little-endian): a signature, the number of text bytes, the text (RunningInstanceInfo.Encode). Written once, the text first and the
	// signature last, so a reader that finds the signature finds all of it.
	internal static class RunningInstanceBlock
	{
		public const string BlockName = "EVE-O-Preview Running Instance Info";

		// The bytes "EOI1"
		private const int Signature = 0x31494F45;
		private const int HeaderSize = 8;
		internal const int BlockSize = 8192;

		// Held for the life of the process: the block goes with the last handle on it
#pragma warning disable IDE0052 // Kept on purpose: written and never read, the reference keeps the mapping's handle open
		private static MemoryMappedFile _published;
#pragma warning restore IDE0052

		// Publishes this copy. The block is a courtesy to a second start, so a failure leaves it unpublished and EVE-O starts all the same
		public static void PublishThisCopy()
		{
			try
			{
				RunningInstanceInfo info = RunningInstanceInfo.ThisCopy();
				if (info != null)
				{
					RunningInstanceBlock._published = RunningInstanceBlock.Create(RunningInstanceBlock.BlockName, info);
				}
			}
			catch (Exception)
			{
				// Protects the start of EVE-O: the name is taken or denied by another program (IOException, UnauthorizedAccessException) or the
				// system has no named file mappings (NotSupportedException, PlatformNotSupportedException); the second start then reads nothing
			}
		}

		// Creates the block and writes the info; the caller keeps the returned mapping open as long as the block should exist
		internal static MemoryMappedFile Create(string name, RunningInstanceInfo info)
		{
			byte[] text = RunningInstanceInfo.Encode(info);
			MemoryMappedFile block = MemoryMappedFile.CreateNew(name, RunningInstanceBlock.BlockSize);
			try
			{
				using (MemoryMappedViewAccessor view = block.CreateViewAccessor(0, 0, MemoryMappedFileAccess.ReadWrite))
				{
					view.WriteArray(RunningInstanceBlock.HeaderSize, text, 0, text.Length);
					view.Write(4, text.Length);
					Thread.MemoryBarrier();
					view.Write(0, RunningInstanceBlock.Signature);
				}

				return block;
			}
			catch (Exception)
			{
				// Protects against a half-built block that stays open: the mapping is closed when the write fails, then the failure goes on
				block.Dispose();
				throw;
			}
		}

		// The info the running copy published, or null when there is none to read: no block (a copy of an older version), a block this
		// user cannot open (a copy running as administrator), or one that does not hold a version and a folder
		internal static RunningInstanceInfo Read(string name)
		{
			try
			{
				using (MemoryMappedFile block = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read))
				using (MemoryMappedViewAccessor view = block.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
				{
					if (view.ReadInt32(0) != RunningInstanceBlock.Signature)
					{
						return null;
					}

					int count = view.ReadInt32(4);
					if ((count <= 0) || (count > view.Capacity - RunningInstanceBlock.HeaderSize))
					{
						return null;
					}

					byte[] text = new byte[count];
					view.ReadArray(RunningInstanceBlock.HeaderSize, text, 0, count);
					return RunningInstanceInfo.Decode(text, count);
				}
			}
			catch (Exception)
			{
				// No block is the usual case (FileNotFoundException: a copy of an older version); a block of an elevated copy is denied
				// (UnauthorizedAccessException); another program may have taken the name for something else (IOException, ArgumentException)
				return null;
			}
		}
	}
}
