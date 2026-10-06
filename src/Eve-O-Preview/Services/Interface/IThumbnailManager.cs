using EveOPreview.Mediator.Messages;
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
		void UpdateClientLayouts();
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
    }
}