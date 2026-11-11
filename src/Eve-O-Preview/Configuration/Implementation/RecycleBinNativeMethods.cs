using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Configuration.Implementation
{
	static partial class RecycleBinNativeMethods
	{
		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
		internal struct SHFILEOPSTRUCT
		{
			public IntPtr hwnd;
			[MarshalAs(UnmanagedType.U4)]
			public int wFunc;
			public string pFrom;
			public string pTo;
			public short fFlags;
			[MarshalAs(UnmanagedType.Bool)]
			public bool fAnyOperationsAborted;
			public IntPtr hNameMappings;
			public string lpszProgressTitle;
		}

		internal const int FO_DELETE = 0x0003;
		internal const short FOF_ALLOWUNDO = 0x0040;
		internal const short FOF_NOCONFIRMATION = 0x0010;
		internal const short FOF_SILENT = 0x0004;
		// Overrides FOF_NOCONFIRMATION for a file the Recycle Bin can not take: the shell asks before it destroys it
		internal const short FOF_WANTNUKEWARNING = 0x4000;
	}
}
