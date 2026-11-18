using System;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The place of the per-character label (the Characters page's Label column): a setting of the "Where things sit on a preview…" window.
	// The label is drawn in the character label's font, colour and outline, so it has no look settings of its own
	public partial class MainForm
	{
		private ZoomAnchor _clientLabelAnchor = ThumbnailLimits.ClientLabelAnchorDefault;

		public Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }

		public ZoomAnchor ClientLabelAnchor
		{
			get => this._clientLabelAnchor;
			set
			{
				this._clientLabelAnchor = value;
				this.RefreshPlaceLines();
			}
		}
	}
}
