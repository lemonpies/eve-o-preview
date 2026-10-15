using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	//Definition for Window Placement Structure
	[StructLayout(LayoutKind.Sequential)]
	struct WINDOWPLACEMENT
	{
		public int length;
		public int flags;
		public int showCmd;
		public System.Drawing.Point ptMinPosition;
		public System.Drawing.Point ptMaxPosition;
		public RECT rcNormalPosition;
	}
}
