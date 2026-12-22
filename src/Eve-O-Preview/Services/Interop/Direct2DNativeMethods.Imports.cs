#if !LINUX
using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	// Direct2D's and DirectWrite's factories: the only entry points of either library. Every other call is a method of an object they make,
	// through its COM table (View/Windowless/Direct2D/D2DNative.cs). EVE-O's own canvases only, never a window of EVE's (eula-allowlist.tsv,
	// OWN; 2026-12-20). The Linux build draws by GDI+ and has neither
	static partial class Direct2DNativeMethods
	{
		[DllImport("d2d1.dll")]
		public static extern int D2D1CreateFactory(int factoryType, ref Guid riid, IntPtr factoryOptions, out IntPtr factory);

		[DllImport("dwrite.dll")]
		public static extern int DWriteCreateFactory(int factoryType, ref Guid iid, out IntPtr factory);
	}
}
#endif
