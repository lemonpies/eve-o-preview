using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Presenters
{
	interface IMainFormPresenter
	{
		void AddThumbnails(IList<string> thumbnailTitles);
		void RemoveThumbnails(IList<string> thumbnailTitles);

		void UpdateThumbnailSize(Size size);
		void CommitThumbnailSize(Size size);

		// The animation style in effect changed by itself; may be called on any thread
		void UpdateWindowsAnimationStyle();

		// A cycle key had nowhere to go because the open clients of the group are left out of the cycle: a tray notice
		void ShowCycleGroupAllExcludedNotice(string group);
	}
}
