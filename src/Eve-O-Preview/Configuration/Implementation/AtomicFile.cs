using System;
using System.IO;
using System.Text;

namespace EveOPreview.Configuration.Implementation
{
	internal static class AtomicFile
	{
		// Writes content to a temporary file (.tmp) first, flushes it to disk, and moves it over path with overwrite,
		// so a write cut short (full disk, crash, power cut) leaves the existing file whole instead of partial or empty.
		public static void WriteAllText(string path, string text, Encoding encoding = null)
		{
			if (path == null)
			{
				throw new ArgumentNullException(nameof(path));
			}

			Encoding enc = encoding ?? new UTF8Encoding(false);
			byte[] bytes = enc.GetBytes(text ?? string.Empty);
			WriteAllBytes(path, bytes);
		}

		public static void WriteAllBytes(string path, byte[] bytes)
		{
			if (path == null)
			{
				throw new ArgumentNullException(nameof(path));
			}

			if (bytes == null)
			{
				throw new ArgumentNullException(nameof(bytes));
			}

			string temporary = path + ".tmp";

			try
			{
				using (FileStream stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					stream.Write(bytes, 0, bytes.Length);
					stream.Flush(true);
				}

				File.Move(temporary, path, true);
			}
			// Clean up temporary file before re-throwing write or rename failure
			catch
			{
				try
				{
					File.Delete(temporary);
				}
				// Best-effort cleanup of temporary file after failed atomic write
				catch (Exception)
				{
				}

				throw;
			}
		}
	}
}
