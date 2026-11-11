using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// Moves files to the Windows Recycle Bin (SHFileOperation with FO_DELETE and FOF_ALLOWUNDO). A file the bin can not take (a drive
	// with no bin, a network path, a file over its limit) is not destroyed in silence: FOF_WANTNUKEWARNING makes the shell ask first,
	// and a declined question comes back as false. Tests never touch the real Recycle Bin (the field seam takes its place)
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

			if (RecycleBin.RecycleFileSeam != null)
			{
				foreach (string path in paths)
				{
					RecycleBin.RecycleFileSeam(path);
				}

				return true;
			}

			try
			{
				List<string> existing = paths.Where(File.Exists).Select(Path.GetFullPath).ToList();
				if (existing.Count == 0)
				{
					return false;
				}

				RecycleBinNativeMethods.SHFILEOPSTRUCT fileOp = new RecycleBinNativeMethods.SHFILEOPSTRUCT
				{
					hwnd = IntPtr.Zero,
					wFunc = RecycleBinNativeMethods.FO_DELETE,
					pFrom = string.Join("\0", existing) + "\0",
					fFlags = (short)(RecycleBinNativeMethods.FOF_ALLOWUNDO | RecycleBinNativeMethods.FOF_NOCONFIRMATION | RecycleBinNativeMethods.FOF_SILENT | RecycleBinNativeMethods.FOF_WANTNUKEWARNING)
				};

				int result = RecycleBinNativeMethods.SHFileOperation(ref fileOp);
				return (result == 0) && !fileOp.fAnyOperationsAborted && (existing.Count == paths.Count);
			}
			catch (Exception)
			{
				// SHFileOperation (shell32) refused or a path could not be resolved (Path.GetFullPath throws on a bad path): the
				// files stay where they are and the caller reports that not everything went to the Recycle Bin
				return false;
			}
		}
	}
}
