#if !LINUX
using System;
#endif

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Whether DWM rounds a window of EVE-O's own that asked for round corners (the settings window and DialogWindow share it). Windows 10
	/// refuses the attribute (DWMWA_WINDOW_CORNER_PREFERENCE); Wine's DwmSetWindowAttribute is a stub that answers S_OK to every attribute and
	/// does nothing, so its answer says nothing: under Wine, the Linux build always, the canvas keeps drawing the rounded edge
	/// </summary>
	internal static class SystemCorners
	{
		/// <summary>Whether DWM rounds the window, from the HRESULT of asking it for DWMWCP_ROUND.</summary>
		internal static bool Rounds(int hresult)
		{
			return hresult == 0 && !SystemCorners.UnderWine;
		}

#if LINUX
		private static bool UnderWine => true;
#else
		/// <summary>Test seam: this thread's answer to whether EVE-O runs under Wine; null, as in the product, asks MainForm.IsWine.</summary>
		[field: ThreadStatic]
		internal static bool? WineForTest { get; set; }

		private static bool UnderWine => SystemCorners.WineForTest ?? MainForm.IsWine();
#endif
	}
}
