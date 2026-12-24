using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.View.Implementation;

namespace EveOPreview.View
{
	// Where the icon row and the ISK counter's text stand (both keep off the DPS meter's block), worked out once for the same inputs:
	// every paint and every fade tick ask, and the text is measured by building its path
	public partial class ThumbnailOverlay
	{
		// Everything the two places come from; a label that isn't painted is an empty rectangle
		private readonly record struct MarkerLayoutKey(PartPlace Place, int Symbols, int LiveSymbols, bool Markers, Size Overlay, int BorderWidth, int SizePercent,
			Rectangle ClientLabel, Rectangle SystemName, Rectangle WormholeClass, Rectangle OverlayLabel, string Isk, int IskSizePercent, Rectangle Damage);

		private MarkerLayoutKey? _markerLayoutKey;
		private (OverlayLayout.IconRowPlan Row, Rectangle Isk, bool LiveFirst) _markerLayout;

		// Test seam: how often the places were worked out
		internal int MarkerLayoutCount { get; private set; }

		// Where the row sits now and what it holds: the layout (OverlayLayout.IconRow) with the labels as they are painted, and the
		// ISK counter's text, which a row in its corner would paint over. A row the player put off the nine anchors
		// keeps off none of them (the ISK counter's text keeps off it instead: GetIskTextBox)
		public OverlayLayout.IconRowPlan GetMarkerRow()
		{
			return this.MarkerLayout().Row;
		}

		// Where the text sits now, empty when none is painted. It keeps off the labels, and the icon row at one of the nine anchors keeps off
		// it; a row the player put off the anchors keeps off nothing, so the text keeps off that row
		public Rectangle GetIskTextBox()
		{
			return this.MarkerLayout().Isk;
		}

		private (OverlayLayout.IconRowPlan Row, Rectangle Isk, bool LiveFirst) MarkerLayout()
		{
			PaintedParts parts = this.GetPaintedParts();
			bool isk = parts.HasFlag(PaintedParts.IskCounter);
			MarkerLayoutKey key = new MarkerLayoutKey(this._markerStyle.Place, this.RowSymbolCount, this.LiveRowSymbolCount, parts.HasFlag(PaintedParts.Markers), this.ClientSize,
				this._showBorderWidth, this._markerStyle.SizePercent,
				ThumbnailOverlay.LabelRectangle(parts.HasFlag(PaintedParts.ClientLabel), this.ClientLabel),
				ThumbnailOverlay.LabelRectangle(parts.HasFlag(PaintedParts.SystemName), this.SystemNameLabel),
				ThumbnailOverlay.LabelRectangle(parts.HasFlag(PaintedParts.WormholeClass), this.WormholeClassLabel),
				ThumbnailOverlay.LabelRectangle(parts.HasFlag(PaintedParts.OverlayLabel), this.OverlayLabel),
				isk ? this._iskText : string.Empty, isk ? this._iskSizePercent : 0, this.GetDamageTextBox());
			if (this._markerLayoutKey != key)
			{
				this._markerLayout = this.WorkOutMarkerLayout(key, isk);
				this._markerLayoutKey = key;
				this.MarkerLayoutCount++;
			}

			return this._markerLayout;
		}

		private (OverlayLayout.IconRowPlan Row, Rectangle Isk, bool LiveFirst) WorkOutMarkerLayout(MarkerLayoutKey key, bool isk)
		{
			List<Rectangle> labels = new List<Rectangle>();
			foreach (Rectangle label in new[] { key.ClientLabel, key.SystemName, key.WormholeClass, key.OverlayLabel, key.Damage })
			{
				if (!label.IsEmpty)
				{
					labels.Add(label);
				}
			}

			int margin = OverlayLayout.IconMargin(key.BorderWidth);
			int room = Math.Max(key.Overlay.Height - (2 * margin), OverlayLayout.DotBelow);
			int textWanted = isk ? Math.Min(OverlayLayout.IconSize(key.Overlay.Height, key.IskSizePercent), room) : 0;
			bool shared = isk && key.Markers && (key.Symbols > 0);
			// With both painted the icons leave the text its smallest height, above or below them
			int iconLimit = shared ? Math.Max(room - Math.Min(textWanted, OverlayLayout.IconMinHeight) - OverlayLayout.IconGap, OverlayLayout.DotBelow) : int.MaxValue;

			bool free = this.MarkerRowIsFree;
			bool liveFirst = false;
			OverlayLayout.IconRowPlan Row(IReadOnlyList<Rectangle> keepOff) => OverlayLayout.IconRowLiveFirst(key.Symbols, key.LiveSymbols,
				count => OverlayLayout.IconRow(key.Place, count, key.Overlay.Width, key.Overlay.Height, key.BorderWidth, key.SizePercent, keepOff, iconLimit),
				out liveFirst);

			// A free row is placed first, the text keeps off it
			OverlayLayout.IconRowPlan? freeRow = free ? Row(new Rectangle[0]) : null;
			Rectangle box = Rectangle.Empty;
			if (isk)
			{
				List<Rectangle> keepOff = new List<Rectangle>(labels);
				int textRoom = room;
				if (freeRow.HasValue && key.Markers)
				{
					Rectangle bounds = OverlayLayout.IconRowBounds(freeRow.Value);
					if (!bounds.IsEmpty)
					{
						keepOff.Add(bounds);
						textRoom = Math.Max(bounds.Top - margin, key.Overlay.Height - margin - bounds.Bottom) - OverlayLayout.IconGap;
					}
				}
				else if (shared)
				{
					textRoom = room - Row(labels).IconSize - OverlayLayout.IconGap;
				}

				Size size = OverlayLayout.FitIskText(textWanted, textRoom, key.Overlay.Width - (2 * margin), height => MarkerIcon.MeasureText(key.Isk, height));
				box = OverlayLayout.IskText(size, key.Overlay.Width, key.Overlay.Height, key.BorderWidth, keepOff);
			}

			if (freeRow.HasValue)
			{
				return (freeRow.Value, box, liveFirst);
			}

			if (box.Width > 0)
			{
				labels.Add(box);
			}

			return (Row(labels), box, liveFirst);
		}

		// What a label covers, with the outline round its text; empty for one that isn't painted
		private static Rectangle LabelRectangle(bool painted, BorderLabel label)
		{
			if (!painted || (label.Text == string.Empty))
			{
				return Rectangle.Empty;
			}

			Rectangle covered = new Rectangle(label.Left, label.Top, label.Width, label.Height);
			covered.Inflate(label.BorderSize, label.BorderSize);
			return covered;
		}
	}
}
