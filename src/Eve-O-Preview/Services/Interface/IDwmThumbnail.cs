using System;

namespace EveOPreview.Services
{
	public interface IDwmThumbnail
	{
		// Holds a DWM thumbnail: false when DWM refused one (the source was not ready, DWM not available) and after Unregister
		bool IsRegistered { get; }
		void Register(IntPtr destination, IntPtr source);
		void Unregister();

		void Move(int left, int top, int right, int bottom);
		void Update();
	}
}
