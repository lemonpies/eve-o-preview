using System.Windows.Forms;

namespace EveOPreview.View
{
	public class ViewCloseRequest
	{
		public ViewCloseRequest()
			: this(CloseReason.None)
		{
		}

		public ViewCloseRequest(CloseReason closeReason)
		{
			this.CloseReason = closeReason;
			this.Allow = true;
		}

		public CloseReason CloseReason { get; set; }
		public bool Allow { get; set; }
	}
}
