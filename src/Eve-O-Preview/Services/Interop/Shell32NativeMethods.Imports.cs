using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	static partial class Shell32NativeMethods
	{
		[DllImport("shell32.dll")]
		private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore propertyStore);

		[DllImport("ole32.dll")]
		private static extern int PropVariantClear(ref PropVariant value);
	}
}
