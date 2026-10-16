using System;
using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	sealed class ThumbnailViewFactory : IThumbnailViewFactory
	{
		private readonly IApplicationController _controller;
#if LINUX
		private readonly bool _enableWineCompatibilityMode;
#endif

		public ThumbnailViewFactory(IApplicationController controller, IThumbnailConfiguration configuration)
		{
			this._controller = controller;
#if LINUX
			this._enableWineCompatibilityMode = configuration.EnableWineCompatibilityMode;
#endif
		}

		public IThumbnailView Create(IntPtr id, string title, Size size, int processId)
		{
#if LINUX
			IThumbnailView view = this._enableWineCompatibilityMode
				? (IThumbnailView)this._controller.Create<StaticThumbnailView>()
				: (IThumbnailView)this._controller.Create<LiveThumbnailView>();
#else
			IThumbnailView view = (IThumbnailView)this._controller.Create<LiveThumbnailView>();
#endif

			view.Id = id;
			view.Title = title;
			view.ThumbnailSize = size;
			view.ProcessId = processId;
			return view;
		}
	}
}