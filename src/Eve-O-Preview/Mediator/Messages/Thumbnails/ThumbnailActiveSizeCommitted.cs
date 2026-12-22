using System.Drawing;

namespace EveOPreview.Mediator.Messages
{
	sealed class ThumbnailActiveSizeCommitted : NotificationBase<Size>
	{
		public ThumbnailActiveSizeCommitted(Size size)
				: base(size)
		{
		}
	}
}
