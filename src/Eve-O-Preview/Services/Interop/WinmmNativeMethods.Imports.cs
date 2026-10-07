using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	static partial class WinmmNativeMethods
	{
		[DllImport("winmm.dll")]
		public static extern uint timeBeginPeriod(uint uPeriod);

		[DllImport("winmm.dll")]
		public static extern uint timeEndPeriod(uint uPeriod);
	}
}
