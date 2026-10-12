using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	[StructLayout(LayoutKind.Sequential)]
	class DWM_THUMBNAIL_PROPERTIES
	{
		public uint dwFlags;
		public RECT rcDestination;
		// Reserved field to preserve the DWM struct layout; never set (previews show whole clients only)
		public RECT rcReserved;
		public byte opacity;
		[MarshalAs(UnmanagedType.Bool)]
		public bool fVisible;
		[MarshalAs(UnmanagedType.Bool)]
		public bool fSourceClientAreaOnly;
	}
}