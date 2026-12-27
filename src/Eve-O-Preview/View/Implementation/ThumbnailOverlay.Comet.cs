using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// The active client border's Flow style on the preview (DualCometBorder): the overlay is a member of the one shared timer
	// (MarkerFadeTimer) only while it shows that border and its client has the focus, so a Solid or a Dash border, the other previews and
	// the border of a client behind another program run no timer for it
	public partial class ThumbnailOverlay
	{
		// The one brush of every comet paint, its colour set for each part
		private readonly SolidBrush _cometBrush = new SolidBrush(Color.Transparent);
		// How far round the comets stand as they are painted now: only a step moves them, so every paint between two steps is the same
		private double _cometLap;
		// How far the clock's place is ahead of the comets' own: they stood still while their client was without the focus
		private double _cometsBehind;
		// Whether the border's client has the focus (SetBorderFocused); an overlay nobody tells counts as focused
		private bool _borderFocused = true;

		// Whether the comets are on a preview that is shown, running or not
		private bool ShowsComets => this._showBorder && (this._showBorderStyle == OutlineStyle.DualComet) && (this._shownInTest ?? this.Visible);

		// Whether the comets run now. A hidden preview's stand still, border or not, and so do those of a client without the focus
		private bool HasMovingComets => this.ShowsComets && this._borderFocused;

		// The border's client got the focus or lost it to another program or the desktop. The border stays as it is painted; without the focus
		// its comets stand where they are and the overlay leaves the shared timer, and with it they go on from there
		internal void SetBorderFocused(bool focused)
		{
			if (this._borderFocused == focused)
			{
				return;
			}

			this._borderFocused = focused;
			if (this.HasMovingComets)
			{
				this._cometsBehind = this.ClockLap() - this._cometLap;
			}

			this.UpdateMarkerFadeSubscription();
		}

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

		private double ClockLap()
		{
			return DualCometBorder.LapAt(this.Clock().Ticks / TimeSpan.TicksPerMillisecond);
		}

		private double CometLapNow()
		{
			double lap = this.ClockLap() - this._cometsBehind;
			return lap - Math.Floor(lap);
		}

		// The comets come on with the border: they start at the clock's place
		private void StartComets()
		{
			this._cometsBehind = 0;
			this._cometLap = this.ClockLap();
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
