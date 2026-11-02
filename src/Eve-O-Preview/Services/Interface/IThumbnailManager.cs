using EveOPreview.View;
using System.Text.Json;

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
		void ReclampAllThumbnailLocations();

		// The previews may be blank (power resume, display change, DWM composition change, session unlock): the next
		// refresh takes new DWM thumbnails for all of them
		void RequestFullRefresh();

		void RefreshHotkeys();

		// The other programs' settings changed: their windows are named again (see WindowIdentity)
		void RefreshOtherPrograms();

		void ProcessPipeMessage(string type, JsonElement payload);

		IThumbnailView GetClientByTitle(string title);
		IThumbnailView GetClientByPointer(System.IntPtr ptr);
		IThumbnailView GetActiveClient();

		// The client-area sizes of the EVE client windows that are up and not minimized (read only; another program's windows and a minimized
		// client, whose rectangle is its icon's, are left out): the setup wizard takes the shape of the previews from them
		System.Collections.Generic.IReadOnlyList<System.Drawing.Size> GetClientAreaSizes();
	}
}