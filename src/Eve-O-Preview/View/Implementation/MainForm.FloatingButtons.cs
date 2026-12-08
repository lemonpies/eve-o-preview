using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// The place and size a floating button's window was last given (SetIntelButton, SetDotlanButton): the profile's place, which a drag
	// changes, and its size in percent
	internal sealed class FloatingButtonShown
	{
		public FloatingButtonShown(Point location, int scalePercent)
		{
			this.Location = location;
			this.ScalePercent = scalePercent;
		}

		public Point Location { get; set; }

		public int ScalePercent { get; }
	}

	// where the floating intel and Dotlan buttons stand, the B9 and looks2 s5-C2 (option A). Reset position, and switching a button on while
	// it was never placed, put it next to Reset position and save that place as a drag saves where it ended: on the spawn slot of the open
	// page that draws one, else next to the card's reset button. A button standing on a slot the page shows is the drawn 26 px whatever its
	// size; dragged off it, or once no page shows the slot, it takes its own size about its centre
	public partial class MainForm
	{
		// How far right of the card's reset button a button put next to it starts, in logical pixels
		private const int ResetPlaceGap = 8;

		// Test seam: a control's rectangle on the screen while the settings window shows it, null while it does not, so a test reads one of
		// its own and never the desktop it runs on
		internal Func<Control, Rectangle?> ReadShownOnScreen = control => control.Visible ? control.RectangleToScreen(control.ClientRectangle) : (Rectangle?)null;

		// The window at its place: on the slot, the drawn 26 px (100 %), while the place is the one the slot gives a button of its size;
		// elsewhere its own size at its place, moved onto a monitor when it is on none (unplacedSlot: Place's top-centre order). Places and
		// centres are the drawn button's (DrawnSize); the see-through row for the pressed look hangs under it
		private void PlaceFloatingButton(IntelButtonForm window, FloatingButtonShown shown, Point? slotCentre, int unplacedSlot)
		{
			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			if (slotCentre.HasValue && (shown.Location == IntelButtonPlacement.PlaceOn(slotCentre.Value, window.SizeAt(shown.ScalePercent), workAreas, primary)))
			{
				window.SetScale(ThumbnailLimits.IntelButtonScalePercentDefault);
				window.Location = IntelButtonPlacement.CentredOn(slotCentre.Value, window.DrawnSize);
				return;
			}

			window.SetScale(shown.ScalePercent);
			window.Location = IntelButtonPlacement.Place(shown.Location, window.DrawnSize, workAreas, primary, unplacedSlot);
		}

		// Where a drag ended, as it is saved: a window at its own size, where it is; one dragged off the slot takes its own size about its
		// centre, moved onto a monitor when it is on none, and is saved at that place
		private Point DroppedFloatingButton(IntelButtonForm window, FloatingButtonShown shown, Point place)
		{
			if (window.ScalePercent != shown.ScalePercent)
			{
				(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
				Point centre = IntelButtonPlacement.CentreOf(new Rectangle(place, window.DrawnSize));
				window.SetScale(shown.ScalePercent);
				place = IntelButtonPlacement.PlaceOn(centre, window.DrawnSize, workAreas, primary);
				window.Location = place;
			}

			shown.Location = place;
			return place;
		}

		// Next to Reset position at a size: centred on the slot the open page shows, or right of the card's reset button and centred on it
		// from top to bottom while the settings window shows that; null while neither shows. The size is the window's, at its DPI, or at the
		// settings window's while it was never made
		private Point? FloatingButtonResetPlace(IntelButtonForm window, int scalePercent, Point? slotCentre, Control resetButton)
		{
			int side = this.LogicalToDeviceUnits(IntelButtonPlacement.WindowSideAt(scalePercent));
			Size size = window?.SizeAt(scalePercent) ?? new Size(side, side);
			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			if (slotCentre.HasValue)
			{
				return IntelButtonPlacement.PlaceOn(slotCentre.Value, size, workAreas, primary);
			}

			Rectangle? reset = (resetButton == null) ? null : this.ReadShownOnScreen(resetButton);
			if (!reset.HasValue)
			{
				return null;
			}

			Point centre = new Point(reset.Value.Right + Ui.Px(this, MainForm.ResetPlaceGap) + (size.Width / 2), reset.Value.Top + (reset.Value.Height / 2));
			return IntelButtonPlacement.PlaceOn(centre, size, workAreas, primary);
		}
	}
}
