using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	static partial class Gdi32NativeMethods
	{
		[DllImport("gdi32.dll")]
		public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		public static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		public static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

		[DllImport("gdi32.dll")]
		public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

		[DllImport("gdi32.dll")]
		public static extern bool DeleteObject(IntPtr hObject);

		[DllImport("gdi32.dll")]
		public static extern bool BitBlt(IntPtr hObject, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hObjectSource, int nXSrc, int nYSrc, int dwRop);

		[DllImport("gdi32.dll")]
		public static extern int D3DKMTGetProcessSchedulingPriorityClass(IntPtr process, out int priorityClass);

		[DllImport("gdi32.dll")]
		public static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr process, int priorityClass);
	}
}
