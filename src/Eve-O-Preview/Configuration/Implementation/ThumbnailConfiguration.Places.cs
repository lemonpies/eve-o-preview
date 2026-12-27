using System.Runtime.Serialization;

namespace EveOPreview.Configuration.Implementation
{
	// The character name and the status markers start at a place off the nine anchors (ThumbnailLimits.OverlayLabelPlaceDefault,
	// GameLogIconPlaceDefault), and an anchor key with no place key stands for "at that anchor". So a file that holds the anchor of one of
	// them and no place (an older profile, a player who picked an anchor, an import that knows anchors only) leaves its place unset, and
	// only a file with neither key takes the default place
	sealed partial class ThumbnailConfiguration
	{
		// No anchor's number: what the anchors hold while a file is read, so one the file does not name is told from one it does
		private const ZoomAnchor AnchorNotRead = (ZoomAnchor)(-1);

		private (ZoomAnchor Anchor, PartPlace? Place) _overlayLabelBeforeRead;
		private (ZoomAnchor Anchor, PartPlace? Place) _gameLogIconBeforeRead;

		[OnDeserializing]
		private void ForgetPlacesBeforeRead(StreamingContext context)
		{
			this._overlayLabelBeforeRead = (this.OverlayLabelAnchor, this.OverlayLabelPlace);
			this._gameLogIconBeforeRead = (this.GameLogIconAnchor, this.GameLogIconPlace);
			(this.OverlayLabelAnchor, this.OverlayLabelPlace) = (ThumbnailConfiguration.AnchorNotRead, null);
			(this.GameLogIconAnchor, this.GameLogIconPlace) = (ThumbnailConfiguration.AnchorNotRead, null);
		}

		[OnDeserialized]
		private void KeepPlacesNotRead(StreamingContext context)
		{
			(this.OverlayLabelAnchor, this.OverlayLabelPlace) = ThumbnailConfiguration.ReadOrBefore(this.OverlayLabelAnchor, this.OverlayLabelPlace, this._overlayLabelBeforeRead);
			(this.GameLogIconAnchor, this.GameLogIconPlace) = ThumbnailConfiguration.ReadOrBefore(this.GameLogIconAnchor, this.GameLogIconPlace, this._gameLogIconBeforeRead);
		}

		private static (ZoomAnchor Anchor, PartPlace? Place) ReadOrBefore(ZoomAnchor anchor, PartPlace? place, (ZoomAnchor Anchor, PartPlace? Place) before)
		{
			return (anchor == ThumbnailConfiguration.AnchorNotRead) ? (before.Anchor, place ?? before.Place) : (anchor, place);
		}

		// The status markers' two keys are written only off their defaults. Markers at the default anchor itself need the anchor key, and
		// markers put back at the default place under another anchor the place key: without it the file would say something else
		public bool ShouldSerializeGameLogIconAnchor() => (this.GameLogIconPlace == null) || (this.GameLogIconAnchor != ThumbnailLimits.GameLogIconAnchorDefault);

		public bool ShouldSerializeGameLogIconPlace() => (this.GameLogIconPlace != ThumbnailLimits.GameLogIconPlaceDefault) || (this.GameLogIconAnchor != ThumbnailLimits.GameLogIconAnchorDefault);
	}
}
