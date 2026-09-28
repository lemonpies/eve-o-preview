using EveOPreview.Configuration;
using System;
using System.Drawing;

namespace EveOPreview.Services
{
	public interface IWindowManager
	{
		bool IsCompositionEnabled { get; }

		IntPtr GetForegroundWindowHandle();
#if LINUX
		void ActivateWindow(IntPtr handle, string windowName, bool focus);
#else
		void ActivateWindow(IntPtr handle, AnimationStyle animation, bool focus);
#endif
		// Set when Windows refused the last SetForegroundWindow (foreground lock)
		bool LastForegroundRefused { get; set; }
		// Window z-order only (see ThumbnailManager.KeepStackOrder)
		void RaiseNoActivate(IntPtr handle);
		void PlaceBelowNoActivate(IntPtr handle, IntPtr insertAfter);
		bool Overlaps(IntPtr a, IntPtr b);
		IntPtr GetFirstVisibleWindowBelow(IntPtr handle);
		IntPtr GetLowestClientInRunBelow(IntPtr handle, Func<IntPtr, bool> isClient);
		IntPtr[] GetWindowsAbove(IntPtr handle);
		void ShowWindowNoActivate(IntPtr handle);
		void MinimizeWindowNoActivate(IntPtr handle, AnimationStyle animation);
		void MinimizeWindow(IntPtr handle, AnimationStyle animation, bool enableAnimation);
		void MoveWindow(IntPtr handle, int left, int top, int width, int height);
		// A minimized window's place for its next restore, without restoring or activating it
		void SetRestoredPlacement(IntPtr handle, int left, int top, int width, int height, bool maximized);
		// A window that is up, shown at a place, maximized or normal (activates it: only for the client in front)
		void ShowPlaced(IntPtr handle, int left, int top, int width, int height, bool maximized);
		void MaximizeWindow(IntPtr handle);
		(int Left, int Top, int Right, int Bottom) GetWindowPosition(IntPtr handle);
		bool IsWindowMaximized(IntPtr handle);
		bool IsWindowMinimized(IntPtr handle);
		IDwmThumbnail GetLiveThumbnail(IntPtr destination, IntPtr source);
		Image GetStaticThumbnail(IntPtr source);
	}
}