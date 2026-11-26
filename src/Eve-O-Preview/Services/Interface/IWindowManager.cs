using EveOPreview.Configuration;
using System;
using System.Collections.Generic;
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
		// Set when the last ActivateWindow on the calling thread posted a restore (the window was minimized); Windows builds
		bool LastActivateRestored { get; }
		// Window z-order only (see ThumbnailManager.KeepStackOrder)
		void RaiseNoActivate(IntPtr handle);
		void PlaceBelowNoActivate(IntPtr handle, IntPtr insertAfter);
		bool Overlaps(IntPtr a, IntPtr b);
		bool OverlapsWhenRestored(IntPtr a, IntPtr b);
		bool IsShownAndNotCloaked(IntPtr handle);
		// EVE-O's own preview and overlay windows only: topmost bit, visible, cloaked (see ThumbnailManager.CheckPreviewLayers)
		WindowLayerState GetLayerState(IntPtr handle);
		// The topmost bit alone (EVE-O's overlays; the client in front, as the stack order reads it)
		bool IsTopMost(IntPtr handle);
		// Every window above handle in the z-order, EVE-O's own included; null when handle is gone
		HashSet<IntPtr> GetZOrderAbove(IntPtr handle);
		// HWND_TOPMOST again for one of EVE-O's own windows: no move, no size, no activation
		void SetTopMostNoActivate(IntPtr handle);
		IntPtr GetFirstVisibleWindowBelow(IntPtr handle);
		IntPtr GetLowestClientInRunBelow(IntPtr handle, Func<IntPtr, bool> isClient);
		IntPtr[] GetWindowsAbove(IntPtr handle);
		// The same for several clients from one look at the z-order, which KeepStackOrder reads once per tick
		StackSnapshot CaptureStackSnapshot(IReadOnlyList<IntPtr> clients);
		void ShowWindowNoActivate(IntPtr handle);
		void MinimizeWindowNoActivate(IntPtr handle, AnimationStyle animation);
		void MinimizeWindowAsync(IntPtr handle);
		void RestoreWindowAsync(IntPtr handle);
		// false: the minimize message wasn't carried out within its timeout (a busy or hung client); it may still be later
		// timeoutMs: how long it waits at most (a Minimize all passes what is left of its budget, see MinimizeBudget)
		bool MinimizeWindow(IntPtr handle, AnimationStyle animation, bool enableAnimation, uint timeoutMs = IWindowManager.MINIMIZE_TIMEOUT_MS);

		// How long EVE-O waits for a client to carry out the minimize message it sends, by default (see WindowManager.SendMinimize)
		public const uint MINIMIZE_TIMEOUT_MS = 1000;
		// Moved and sized without activation or a z-order change, posted: EVE-O never waits for a busy client
		void MoveWindowNoActivateAsync(IntPtr handle, int left, int top, int width, int height);
		// A minimized window's place for its next restore, without restoring or activating it
		void SetRestoredPlacement(IntPtr handle, int left, int top, int width, int height, bool maximized);
		// A window that is up, shown at a place, maximized or normal (activates it: only for the client in front)
		void ShowPlaced(IntPtr handle, int left, int top, int width, int height, bool maximized);
		(int Left, int Top, int Right, int Bottom) GetWindowPosition(IntPtr handle);
		bool GetWindowPlacement(IntPtr handle, out (int Left, int Top, int Right, int Bottom) position, out bool isMaximized);
		bool IsWindowMaximized(IntPtr handle);
		bool IsWindowMinimized(IntPtr handle);
		// The window is maximized or restores to maximized (GetWindowPlacement, read only): what RestoreWindowAsync restores
		// it to
		bool RestoresToMaximized(IntPtr handle);
		// The size of a window's client area (GetClientRect, read only): what a preview of it shows, so its shape. Size.Empty when the call fails
		Size GetClientAreaSize(IntPtr handle);
		bool IsOnMonitorOf(IntPtr handle, Rectangle place);
		Rectangle GetNearestWorkArea(Rectangle rect);
		(Rectangle MonitorBounds, Rectangle WorkArea) GetNearestMonitor(Rectangle rect);
		// The bounds of every monitor that is on now
		IReadOnlyList<Rectangle> GetAllMonitorBounds();
		// The window is the active window of its own thread (GetGUIThreadInfo), foreground or not
		bool IsActiveInOwnThread(IntPtr handle);
		IDwmThumbnail GetLiveThumbnail(IntPtr destination, IntPtr source);
		Image GetStaticThumbnail(IntPtr source);
	}
}