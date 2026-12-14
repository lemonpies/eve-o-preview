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
	// it was never placed, put it next to Reset position and save that place as a drag saves where it ended: on the spawn slot the drawn Intel
	// page shows beside Reset position (05 D13, D26: the slot shows whenever Reset position can be clicked, so the old cards' place beside the
	// reset button went with them). A button standing on a slot the page shows is the drawn 26 px whatever its size; dragged off it, or once
	// no page shows the slot, it takes its own size about its centre
	public partial class MainForm
	{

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

		// Next to Reset position at a size: centred on the slot the open page shows; null while it shows none. The size is the window's, at
		// its DPI, or at the settings window's while it was never made
		private Point? FloatingButtonResetPlace(IntelButtonForm window, int scalePercent, Point? slotCentre)
		{
			if (!slotCentre.HasValue)
			{
				return null;
			}

			int side = this.LogicalToDeviceUnits(IntelButtonPlacement.WindowSideAt(scalePercent));
			Size size = window?.SizeAt(scalePercent) ?? new Size(side, side);
			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			return IntelButtonPlacement.PlaceOn(slotCentre.Value, size, workAreas, primary);
		}
	}
}
