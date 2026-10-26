using System;
using System.IO;

namespace EveOPreview.Configuration.Implementation
{
	// Moves files to the Windows Recycle Bin (SHFileOperation with FO_DELETE and FOF_ALLOWUNDO).
	// Never a hard delete; tests never touch the real Recycle Bin (the field seam takes its place)
	static class RecycleBin
	{
		// Test seam: takes the place of SHFileOperation when set
		internal static Action<string> RecycleFileSeam = null;

		public static bool SendToRecycleBin(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return false;
			}

			if (RecycleBin.RecycleFileSeam != null)
			{
				RecycleBin.RecycleFileSeam(path);
				return true;
			}

			if (!File.Exists(path))
			{
				return false;
			}

			try
			{
				RecycleBinNativeMethods.SHFILEOPSTRUCT fileOp = new RecycleBinNativeMethods.SHFILEOPSTRUCT
				{
					hwnd = IntPtr.Zero,
					wFunc = RecycleBinNativeMethods.FO_DELETE,
					pFrom = Path.GetFullPath(path) + '\0',
					fFlags = RecycleBinNativeMethods.FOF_ALLOWUNDO | RecycleBinNativeMethods.FOF_NOCONFIRMATION | RecycleBinNativeMethods.FOF_SILENT
				};

				int result = RecycleBinNativeMethods.SHFileOperation(ref fileOp);
				return (result == 0) && !fileOp.fAnyOperationsAborted;
			}
			catch (Exception)
			{
				// SHFileOperation (shell32) refused or the path could not be resolved (Path.GetFullPath throws on a bad path): the
				// file stays where it is and the caller reports that not everything went to the Recycle Bin
				return false;
			}
		}
	}
}
