using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Where things sit" window's control: the drawn preview (PreviewPartsView, the same drawing the Dummy preview window shows) with the
	// 3 x 3 grid of cells over it and the chosen part's cell. A click on a part of the picture picks that part, a click anywhere else puts the
	// chosen part in that cell
	internal sealed class PreviewDummy : PreviewPartsView
	{
		private LayoutPart _selected;

		// A part was picked by a click on it
		public event Action<LayoutPart> PartPicked;
		// The chosen part was put in a cell by a click
		public event Action<ZoomAnchor> CellPicked;

		public LayoutPart Selected
		{
			get => this._selected;
			set
			{
				this._selected = value;
				this.Invalidate();
			}
		}

		// The cell of a point of the control: the grid is 3 x 3 over the whole picture
		public static ZoomAnchor CellAt(Point point, Size size)
		{
			int column = Math.Max(0, Math.Min(2, (point.X * 3) / Math.Max(size.Width, 1)));
			int row = Math.Max(0, Math.Min(2, (point.Y * 3) / Math.Max(size.Height, 1)));
			return (ZoomAnchor)((row * 3) + column);
		}

		// The cell as a rectangle of the control
		public static Rectangle CellRectangle(ZoomAnchor cell, Size size)
		{
			int row = (int)cell / 3;
			int column = (int)cell % 3;
			int left = (size.Width * column) / 3;
			int top = (size.Height * row) / 3;
			return new Rectangle(left, top, ((size.Width * (column + 1)) / 3) - left, ((size.Height * (row + 1)) / 3) - top);
		}

		// A click: on a part it picks the part, anywhere else (or while the zoom anchor, which is no part of the picture, is chosen) it
		// puts the chosen part in the cell
		public void ClickAt(Point point)
		{
			LayoutPart? part = (this._selected == LayoutPart.Zoom) ? null : this.PartAt(point);
			if (part.HasValue)
			{
				this.PartPicked?.Invoke(part.Value);
			}
			else
			{
				this.CellPicked?.Invoke(PreviewDummy.CellAt(point, this.ClientSize));
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				this.ClickAt(e.Location);
			}
		}

		// The picture (the view's own painting), then the chosen part's cell, the grid and the frame round the chosen part
		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			Size size = this.ClientSize;
			using (Brush tint = new SolidBrush(Color.FromArgb(48, SystemColors.Highlight)))
			{
				e.Graphics.FillRectangle(tint, PreviewDummy.CellRectangle(this.Places[this._selected], size));
			}

			using (Pen grid = new Pen(Color.FromArgb(110, Color.White)))
			{
				for (int i = 1; i < 3; i++)
				{
					e.Graphics.DrawLine(grid, (size.Width * i) / 3, 0, (size.Width * i) / 3, size.Height);
					e.Graphics.DrawLine(grid, 0, (size.Height * i) / 3, size.Width, (size.Height * i) / 3);
				}
			}

			Rectangle? chosen = this.HitOf(this._selected);
			if (chosen.HasValue)
			{
				using (Pen frame = new Pen(SystemColors.Highlight, 2))
				{
					e.Graphics.DrawRectangle(frame, Rectangle.Inflate(chosen.Value, 2, 2));
				}
			}
		}
	}

	// The Dummy preview window's control: the drawn preview of the components the Overlay page has on. A part is dragged to another of
	// the nine cells and put there when it is let go; while it is dragged the grid shows and the cell under the pointer is tinted
	internal sealed class DummyPreviewView : PreviewPartsView
	{
		private LayoutPart? _dragged;
		private ZoomAnchor _dragCell;

		// A part was let go over a cell
		public event Action<LayoutPart, ZoomAnchor> PartDropped;

		// The part being dragged, or null
		public LayoutPart? Dragged => this._dragged;

		// A press: on a part it starts that part's drag
		public bool BeginDrag(Point point)
		{
			this._dragged = this.PartAt(point);
			if (!this._dragged.HasValue)
			{
				return false;
			}

			this._dragCell = PreviewDummy.CellAt(point, this.ClientSize);
			this.Invalidate();
			return true;
		}

		public void DragTo(Point point)
		{
			ZoomAnchor cell = PreviewDummy.CellAt(point, this.ClientSize);
			if (this._dragged.HasValue && (cell != this._dragCell))
			{
				this._dragCell = cell;
				this.Invalidate();
			}
		}

		// The release: the dragged part snaps to the cell under the pointer
		public void Drop(Point point)
		{
			if (!this._dragged.HasValue)
			{
				return;
			}

			LayoutPart part = this._dragged.Value;
			this._dragged = null;
			this.Invalidate();
			this.PartDropped?.Invoke(part, PreviewDummy.CellAt(point, this.ClientSize));
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if ((e.Button == MouseButtons.Left) && this.BeginDrag(e.Location))
			{
				this.Capture = true;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			this.DragTo(e.Location);
			this.Cursor = (this._dragged.HasValue || this.PartAt(e.Location).HasValue) ? Cursors.SizeAll : Cursors.Default;
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button == MouseButtons.Left)
			{
				// The drop comes first: letting go of the capture raises OnMouseCaptureChanged at once, which cancels a drag still held.
				// WinForms does the same after this handler (Control.WmMouseUp releases the capture once OnMouseUp returns), so the drag must be done by then
				this.Drop(e.Location);
				this.Capture = false;
			}
		}

		// A drag ended by something else than the release (the window lost the mouse): the part stays where it was
		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			base.OnMouseCaptureChanged(e);
			if (!this.Capture && this._dragged.HasValue)
			{
				this._dragged = null;
				this.Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (!this._dragged.HasValue)
			{
				return;
			}

			Size size = this.ClientSize;
			using (Brush tint = new SolidBrush(Color.FromArgb(60, SystemColors.Highlight)))
			{
				e.Graphics.FillRectangle(tint, PreviewDummy.CellRectangle(this._dragCell, size));
			}

			using (Pen grid = new Pen(Color.FromArgb(110, Color.White)))
			{
				for (int i = 1; i < 3; i++)
				{
					e.Graphics.DrawLine(grid, (size.Width * i) / 3, 0, (size.Width * i) / 3, size.Height);
					e.Graphics.DrawLine(grid, 0, (size.Height * i) / 3, size.Width, (size.Height * i) / 3);
				}
			}
		}
	}

	// The Dummy preview window (the page spec): its own small window, opened by the Overlay page's Open dummy preview button and closed by
	// the small X of its title bar, which shows the page's components that are on, as the page's settings draw them, and follows every edit
	// of the page at once. A component is dragged between the nine cells and snaps to one when it is let go; the place is the page's
	// Position setting, so its dropdown follows. Along the bottom, one toggle per status effect the page has ticked, in the page's order of
	// the bleeds: with one or several on, the bleed of the one the order puts first shows as its settings draw it, as a preview shows one
	// bleed at a time. A preview control and no setting, without the effects' own timers, pulsing as the previews' glow does when the page's
	// Pulse the glow box is on. The window holds no state of the settings: it reads and writes them through the main window, which closes it
	// with the page
	internal sealed class DummyPreviewForm : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly List<CheckBox> _toggles = new List<CheckBox>();
		// The effects whose toggle is on; a toggle made again for its effect keeps its state
		private readonly HashSet<GameLogMarkerKind> _toggledEffects = new HashSet<GameLogMarkerKind>();

		public DummyPreviewForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this.Name = "DummyPreviewForm";
			this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
			this.StartPosition = FormStartPosition.Manual;
			this.MinimumSize = new Size(this.U(200), this.U(150));
			this.ClientSize = new Size(this.U(384), this.U(250));

			this.View = new DummyPreviewView
			{
				Name = "DummyPreviewView",
				Dock = DockStyle.Fill,
				Margin = Padding.Empty
			};
			this.View.PartDropped += this.PlacePart;
			this.Toggles = new FlowLayoutPanel
			{
				Name = "DummyPreviewToggles",
				Dock = DockStyle.Bottom,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(this.U(2)),
				Margin = Padding.Empty
			};
			// Esc closes the window as its title bar's X does: the Close button under the toggles is the window's CancelButton
			FlowLayoutPanel closeRow = new FlowLayoutPanel
			{
				Name = "DummyPreviewCloseRow",
				Dock = DockStyle.Bottom,
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(this.U(2)),
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "DummyPreviewCloseButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(80), this.U(26)),
				Margin = Padding.Empty
			};
			this.CloseButton.Click += (s, e) => this.Close();
			closeRow.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			this.Controls.Add(this.View);
			this.Controls.Add(this.Toggles);
			this.Controls.Add(closeRow);

			this.ApplyTexts();
			this._owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.ShowValues();
		}

		public DummyPreviewView View { get; }
		// The row of effect toggles along the bottom
		public FlowLayoutPanel Toggles { get; }
		public Button CloseButton { get; }
		public IReadOnlyList<CheckBox> EffectToggles => this._toggles;

		// The effect whose bleed is shown: of those toggled on, the first in the order (the toggles stand in it), or null for none
		public GameLogMarkerKind? ShownEffect
		{
			get
			{
				CheckBox first = this._toggles.FirstOrDefault(toggle => this._toggledEffects.Contains((GameLogMarkerKind)toggle.Tag));
				return (first == null) ? (GameLogMarkerKind?)null : (GameLogMarkerKind)first.Tag;
			}
		}

		// The toggle of an effect, or null when the page has it unticked
		public CheckBox ToggleOf(GameLogMarkerKind kind)
		{
			return this._toggles.FirstOrDefault(toggle => (GameLogMarkerKind)toggle.Tag == kind);
		}

		// A part let go over a cell: the page's setting takes it. The status events take a corner or the left or right edge (the overlay
		// reads N, C and S as a corner)
		private void PlacePart(LayoutPart part, ZoomAnchor cell)
		{
			this._owner.SetPreviewLayoutPlace(part, (part == LayoutPart.IconRow) ? OverlayLayout.IconCorner(cell) : cell);
			this.ShowValues();
		}

		private void ApplyTexts()
		{
			this.Text = MainForm.GameLogText("DummyPreviewWindowTitle", "Dummy preview");
			this.View.AccessibleName = this.Text;
			this.Toggles.AccessibleName = MainForm.GameLogText("DummyPreviewToggles", "Show a status effect");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
		}

		// The settings window's language or theme changed while the window is open
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.ApplyCaptionTheme();
			this.RebuildToggles(force: true);
			this.ShowValues();
		}

		// What the page holds now: the components that are on, at their places, in their look, and the toggles of the effects it ticks
		internal void ShowValues()
		{
			this.RebuildToggles(force: false);
			DummyStyle style = this._owner.DummyPreviewStyle(this.ShownEffect);
			// The effect's glow pulses as the previews' does, by the page's Pulse the glow box
			style.BleedPulse = this._owner.StatusBleedPulse;
			this.View.ShowPlaces(style, this._owner.DummyPreviewPlaces());
		}

		// One toggle per effect the page ticks, in the page's order; made again only when that list or its order changed. An effect that
		// was toggled on and is unticked now is toggled off
		private void RebuildToggles(bool force)
		{
			IReadOnlyList<GameLogMarkerKind> effects = this._owner.DummyPreviewEffects();
			if (!force && effects.SequenceEqual(this._toggles.Select(toggle => (GameLogMarkerKind)toggle.Tag)))
			{
				return;
			}

			this._toggledEffects.IntersectWith(effects);

			this.Toggles.SuspendLayout();
			foreach (CheckBox old in this._toggles)
			{
				old.Dispose();
			}

			this._toggles.Clear();
			foreach (GameLogMarkerKind kind in effects)
			{
				CheckBox toggle = new CheckBox
				{
					Name = "DummyPreviewToggle" + kind,
					Tag = kind,
					Appearance = Appearance.Button,
					TextAlign = ContentAlignment.MiddleCenter,
					AutoSize = true,
					Text = this._owner.StatusEffectName(kind),
					Checked = this._toggledEffects.Contains(kind),
					Margin = new Padding(this.U(1)),
					UseMnemonic = false
				};
				toggle.CheckedChanged += this.ToggleChanged;
				this._toggles.Add(toggle);
				this.Toggles.Controls.Add(toggle);
				// As wide as its text and the room of a tick mark, in the font it took from the window: the settings window's layout rules
				// give every check box's text that room, drawn as a button too, and an effect's name in a longer language gets it here
				int text = TextRenderer.MeasureText(toggle.Text, toggle.Font, new Size(int.MaxValue, int.MaxValue),
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
				toggle.MinimumSize = new Size(text + this.U(26), 0);
			}

			this.Toggles.ResumeLayout(true);
		}

		// A toggle switched on or off: the bleed shown is that of the first effect toggled on (ShownEffect). No setting changes
		private void ToggleChanged(object sender, EventArgs e)
		{
			CheckBox toggle = (CheckBox)sender;
			GameLogMarkerKind kind = (GameLogMarkerKind)toggle.Tag;
			if (toggle.Checked)
			{
				this._toggledEffects.Add(kind);
			}
			else
			{
				this._toggledEffects.Remove(kind);
			}

			this.ShowValues();
		}
	}
}
