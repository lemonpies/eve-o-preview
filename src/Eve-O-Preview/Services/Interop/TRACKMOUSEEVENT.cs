using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	[StructLayout(LayoutKind.Sequential)]
	internal struct TRACKMOUSEEVENT
	{
		public int cbSize;
		public uint dwFlags;
		public IntPtr hwndTrack;
		public int dwHoverTime;
	}
}
