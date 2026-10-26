using System.Runtime.InteropServices;

namespace EveOPreview.Configuration.Implementation
{
	static partial class RecycleBinNativeMethods
	{
		[DllImport("shell32.dll", CharSet = CharSet.Auto)]
		internal static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);
	}
}
