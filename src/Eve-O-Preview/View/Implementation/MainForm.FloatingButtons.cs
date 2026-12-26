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

		// Where the window was put for that place (PlaceFloatingButton): the place itself, or the nearest one on a monitor
		public Point PlacedAt { get; set; }
	}

	// where the floating intel and Dotlan buttons stand, the B9 and looks2 s5-C2 (option A). Reset positions, and switching a button on while
	// it was never placed, put it on its card's spawn slot and save that place as a drag saves where it ended: the spawn slot the drawn Intel
	// page shows beside its card's Button size while the card is On (05 D13, D26; 1263e). A button standing on a slot the page shows is the
	// drawn 26 px whatever its size; dragged off it, or once no page shows the slot, it takes its own size about its centre
	public partial class MainForm
	{
		// Activating the settings window again (back from an EVE client, Alt+Tab) lifts it above the topmost floating buttons: they come
		// back above it, as SetIntelButton raises them
		protected override void OnActivated(EventArgs e)
		{
			base.OnActivated(e);
			this._intelButtonWindow?.RaiseAboveWindow();
			this._dotlanButtonWindow?.RaiseAboveWindow();
		}

		// The window at its place: on the slot, the drawn 26 px (100 %), while the place is the one the slot gives a button of its size;
		// elsewhere its own size at its place, moved onto a monitor when it is on none (unplacedSlot: Place's top-centre order). Places and
		// centres are the drawn button's (DrawnSize); the see-through row for the pressed look hangs under it. On the slot both sizes are at
		// the slot's DPI, the settings window's monitor's that shows it, whatever monitor the button's window stood on before
		private void PlaceFloatingButton(IntelButtonForm window, FloatingButtonShown shown, Point? slotCentre, int unplacedSlot)
		{
			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			if (slotCentre.HasValue && (shown.Location == IntelButtonPlacement.PlaceOn(slotCentre.Value, IntelButtonForm.SizeAt(shown.ScalePercent, this.DeviceDpi), workAreas, primary)))
			{
				window.SetScale(ThumbnailLimits.IntelButtonScalePercentDefault, this.DeviceDpi);
				window.Location = IntelButtonPlacement.CentredOn(slotCentre.Value, window.DrawnSize);
				shown.PlacedAt = window.Location;
				return;
			}

			window.SetScale(shown.ScalePercent);
			MainForm.PlaceOnMonitor(window, shown.Location, workAreas, primary, unplacedSlot);
			shown.PlacedAt = window.Location;
		}

		// The window put at a saved place, moved onto the nearest monitor at the size it has there. Its size is known only once it stands on a
		// monitor (each has its own DPI), so it goes first onto the one the place is on: moved off the place for the size it had on the monitor
		// it came from, it would stay off a place it fits at, or reach past the work area at one it no longer fits at
		private static void PlaceOnMonitor(IntelButtonForm window, Point saved, List<Rectangle> workAreas, Rectangle primary, int unplacedSlot)
		{
			Rectangle home = workAreas.Find(area => area.Contains(saved));
			if (!home.IsEmpty)
			{
				window.MoveTo(IntelButtonPlacement.Place(saved, window.DrawnSize, new[] { home }, home));
			}

			Size size = window.DrawnSize;
			Point place = IntelButtonPlacement.Place(saved, size, workAreas, primary, unplacedSlot);
			window.MoveTo(place);
			if (window.DrawnSize != size)
			{
				// That was another monitor's (the place is on none, or most of the button is on the next one): it stays on it, at its new size
				Rectangle area = workAreas.Find(candidate => candidate.Contains(place));
				area = area.IsEmpty ? primary : area;
				window.MoveTo(IntelButtonPlacement.Place(saved, window.DrawnSize, new[] { area }, area, unplacedSlot));
			}
		}

		// The window took another DPI's size on its own (IntelButtonForm.MonitorDpiTaken). Still where it was put: put there again, its saved
		// place kept where the button fits at it now. Moved by Windows since (a monitor unplugged): kept whole on the monitor it stands on, not
		// sent back to a place that may be gone
		private void FloatingButtonDpiTaken(IntelButtonForm window, FloatingButtonShown shown, Point? slotCentre, int unplacedSlot)
		{
			if (window.Location == shown.PlacedAt)
			{
				this.PlaceFloatingButton(window, shown, slotCentre, unplacedSlot);
				return;
			}

			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			MainForm.PlaceOnMonitor(window, window.Location, workAreas, primary, unplacedSlot);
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
			shown.PlacedAt = place;
			return place;
		}

		// On the spawn slot at a size: centred on the slot the open page shows; null while it shows none. The size is at the slot's DPI, the
		// settings window's monitor's that shows it, also while the button's window stands on a monitor of another DPI (PlaceFloatingButton
		// finds it on the slot by the same size)
		private Point? FloatingButtonResetPlace(int scalePercent, Point? slotCentre)
		{
			if (!slotCentre.HasValue)
			{
				return null;
			}

			Size size = IntelButtonForm.SizeAt(scalePercent, this.DeviceDpi);
			(List<Rectangle> workAreas, Rectangle primary) = this.ReadMonitors();
			return IntelButtonPlacement.PlaceOn(slotCentre.Value, size, workAreas, primary);
		}
	}
}
