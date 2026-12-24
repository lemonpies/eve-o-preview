using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// The active client border's Dual comet style on the preview (DualCometBorder): the overlay is a member of the one shared timer
	// (MarkerFadeTimer) only while it shows that border, so a Solid or a Dash border and the other previews run no timer for it
	public partial class ThumbnailOverlay
	{
		// The one brush of every comet paint, its colour set for each part
		private readonly SolidBrush _cometBrush = new SolidBrush(Color.Transparent);
		// How far round the comets stand as they are painted now: only a step moves them, so every paint between two steps is the same
		private double _cometLap;

		// Whether the comets run now. A hidden preview's stand still, border or not
		private bool HasMovingComets => this._showBorder && (this._showBorderStyle == OutlineStyle.DualComet) && (this._shownInTest ?? this.Visible);

		private bool? _shownInTest;

		// Test seam: whether the overlay counts as shown, for a test, whose windows never are; null in production: Form.Visible
		internal bool? ShownInTest
		{
			get => this._shownInTest;
			set
			{
				this._shownInTest = value;
				this.UpdateMarkerFadeSubscription();
			}
		}

		// Test seam: how many times the timer moved the comets
		internal int CometStepCount { get; private set; }

		private double CometLapNow()
		{
			return DualCometBorder.LapAt(this.Clock().Ticks / TimeSpan.TicksPerMillisecond);
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			this.UpdateMarkerFadeSubscription();
		}

		private void ShowComets(PaintEventArgs e)
		{
			DualCometBorder.Paint(e.Graphics, this.ClientRectangle, this._showBorderWidth, this._showBorderColour, this._cometLap, this._cometBrush, e.ClipRectangle);
		}

		// One step: only what the comets left and reached is painted again. Each part is painted on its own, at once: Windows would hand the
		// parts of two sides to one paint as the rectangle round them, the whole preview, and the labels' outline is (2b+1)^2 text passes each
		private void StepComets()
		{
			double from = this._cometLap;
			this._cometLap = this.CometLapNow();
			this.CometStepCount++;
			PictureBox area = this.OverlayAreaPictureBox;
			if (!this.IsHandleCreated || (area == null) || area.IsDisposed)
			{
				return;
			}

			DualCometBorder.Track track = new DualCometBorder.Track(this.ClientRectangle, this._showBorderWidth);
			for (int comet = 0; comet < DualCometBorder.Comets; comet++)
			{
				(int at, int count) = DualCometBorder.Changed(track, from, this._cometLap, comet);
				while (count > 0)
				{
					int taken = track.Take(at, count, out Rectangle part);
					area.Invalidate(part);
					area.Update();
					at += taken;
					count -= taken;
				}
			}
		}
	}
}
