using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// Moves files to the Windows Recycle Bin (SHFileOperation with FO_DELETE and FOF_ALLOWUNDO). A file the bin can not take (a drive
	// with no bin, a network path, a file over its limit) is not destroyed in silence: FOF_WANTNUKEWARNING makes the shell ask first,
	// and a declined question comes back as false. A file on a drive that is not a fixed one is not sent at all (false). Tests never touch the real Recycle Bin (the field seam takes its place)
	static class RecycleBin
	{
		// Test seam: takes the place of SHFileOperation when set; called once per path
		internal static Action<string> RecycleFileSeam = null;

		public static bool SendToRecycleBin(string path)
		{
			return RecycleBin.SendToRecycleBin(new[] { path });
		}

		// All the files in one call, so the shell asks at most once. true only when every file went
		public static bool SendToRecycleBin(IReadOnlyList<string> paths)
		{
			if ((paths == null) || (paths.Count == 0) || paths.Any(string.IsNullOrEmpty))
			{
				return false;
			}

			try
			{
				if (RecycleBin.RecycleFileSeam != null)
				{
					foreach (string path in paths)
					{
						RecycleBin.RecycleFileSeam(path);
					}

					return true;
				}

				List<string> existing = paths.Where(File.Exists).Select(Path.GetFullPath).ToList();
				if ((existing.Count == 0) || !existing.All(RecycleBin.IsOnFixedDrive))
				{
					return false;
				}

				RecycleBinNativeMethods.SHFILEOPSTRUCT fileOp = new RecycleBinNativeMethods.SHFILEOPSTRUCT
				{
					hwnd = IntPtr.Zero,
					wFunc = RecycleBinNativeMethods.FO_DELETE,
					pFrom = string.Join("\0", existing) + "\0",
					fFlags = (short)(RecycleBinNativeMethods.FOF_ALLOWUNDO | RecycleBinNativeMethods.FOF_NOCONFIRMATION | RecycleBinNativeMethods.FOF_SILENT | RecycleBinNativeMethods.FOF_WANTNUKEWARNING | RecycleBin.FOF_NOERRORUI)
				};

				int result = RecycleBinNativeMethods.SHFileOperation(ref fileOp);
				return (result == 0) && !fileOp.fAnyOperationsAborted && (existing.Count == paths.Count);
			}
			catch (Exception)
			{
				// SHFileOperation (shell32) refused, a path could not be resolved (Path.GetFullPath throws on a bad path) or the
				// test seam stands for a refusal by throwing: the files stay where they are and the caller reports that not
				// everything went to the Recycle Bin
				return false;
			}
		}

		// Shows no error dialog of its own on the window thread when a file is in use: the call just fails (shellapi.h FOF_NOERRORUI)
		private const short FOF_NOERRORUI = 0x0400;

		// Only a fixed drive has a Recycle Bin: on a removable or network drive the shell would delete for good. false for a
		// path whose root DriveInfo can not take (a UNC path throws ArgumentException): not recycled, nothing deleted
		internal static bool IsOnFixedDrive(string fullPath)
		{
			try
			{
				return new DriveInfo(Path.GetPathRoot(fullPath)).DriveType == DriveType.Fixed;
			}
			// A UNC path, a root DriveInfo does not accept or a drive that went away: no Recycle Bin to count on
			catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}
	}
}
