using EveOPreview.View;

namespace EveOPreview.Services
{
	public interface IThumbnailManager
	{
		void Start();
		void Stop();

		void UpdateCycleGroupIndicator();
		void UpdateThumbnailsSize();
		void UpdateThumbnailFrames();
		void ApplyAllClientLayouts();
		void ApplyAllCoreAffinities();
		// EVE-O's own process class from the profile's setting (C4)
		void ApplyEveOPriority();
		void ReclampAllThumbnailLocations();
		// A saved preview place of this title was removed or brought in: its cached places are read from the profile again
		void ForgetCachedThumbnailLocations(string title);
		// A CPU priority setting was edited: applied to the clients at once
		void ApplyPriorityBoost();

		// The previews may be blank (power resume, display change, DWM composition change, session unlock): the next
		// refresh takes new DWM thumbnails for all of them
		void RequestFullRefresh();

		void RefreshHotkeys();

		// The tray menu's Hide all previews and Hotkeys on rows: what they tick, and the toggle each does, the same as its hotkey's
		bool AllPreviewsHidden { get; }
		void ToggleHideAllPreviews();
		bool HotkeysOn { get; }
		void ToggleHotkeys();

		// The other programs' settings changed: their windows are named again (see WindowIdentity)
		void RefreshOtherPrograms();

		// The launch route's ESI name lookup and a character import never ask at the same time: the route's asks nothing while paused says
		// so, and NameLookupInFlight tells the import that a request of the route's is still on its way
		void PauseNameLookupWhile(System.Func<bool> paused);
		bool NameLookupInFlight { get; }

		IThumbnailView GetClientByTitle(string title);
		IThumbnailView GetClientByPointer(System.IntPtr ptr);
		IThumbnailView GetActiveClient();

		// The client-area sizes of the EVE client windows that are up and not minimized (read only; another program's windows and a minimized
		// client, whose rectangle is its icon's, are left out): the setup wizard takes the shape of the previews from them
		System.Collections.Generic.IReadOnlyList<System.Drawing.Size> GetClientAreaSizes();
	}
}