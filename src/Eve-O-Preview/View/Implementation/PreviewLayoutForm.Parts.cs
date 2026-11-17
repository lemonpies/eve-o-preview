using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The parts the "Where things sit on a preview…" window places, in the order of its list. The zoom anchor is last: it is where a
	// zoomed preview grows from, not a thing drawn on the preview
	internal enum LayoutPart
	{
		Name,
		Label,
		SystemName,
		IconRow,
		Aggression,
		CycleGroup,
		Zoom
	}

	// What the window knows of one part: the name of its row (a setting control of the window, registered in SettingControls), its
	// texts and whether the dummy draws it
	internal sealed class LayoutPartInfo
	{
		public LayoutPartInfo(LayoutPart part, string rowName, string english, string tipKey, string noteKey, string noteEnglish)
		{
			this.Part = part;
			this.RowName = rowName;
			this.English = english;
			this.TipKey = tipKey;
			this.NoteKey = noteKey;
			this.NoteEnglish = noteEnglish;
		}

		public LayoutPart Part { get; }
		public string RowName { get; }
		// The row's text and the name the shared-cell line uses (the locale key is RowName)
		public string English { get; }
		// The locale key of the row's tooltip: the text of the page's own picker of the setting, which says what it is and its default
		public string TipKey { get; }
		// A second line in the row, or null
		public string NoteKey { get; }
		public string NoteEnglish { get; }
		// The zoom anchor is no part of the preview's picture
		public bool Drawn => this.Part != LayoutPart.Zoom;
	}

	internal sealed partial class PreviewLayoutForm
	{
		private const string PageTip = "MainForm.ContentTabControl.OverlayTabPage.";

		// In the order of the list
		internal static readonly IReadOnlyList<LayoutPartInfo> Parts = new List<LayoutPartInfo>
		{
			new LayoutPartInfo(LayoutPart.Name, "PreviewLayoutNameRow", "Character name", PageTip + "OverlayLabelAnchorPicker.ToolTip", null, null),
			new LayoutPartInfo(LayoutPart.Label, "PreviewLayoutLabelRow", "Character label", PageTip + "ClientLabelAnchorPicker.ToolTip", null, null),
			new LayoutPartInfo(LayoutPart.SystemName, "PreviewLayoutSystemNameRow", "System name", PageTip + "SystemNameLabelAnchorPicker.ToolTip", null, null),
			new LayoutPartInfo(LayoutPart.IconRow, "PreviewLayoutIconRow", "Game log icon row", PageTip + "GameLogIconAnchorPicker.ToolTip", "PreviewLayoutIconNote", "Corners only: a side cell counts as its corner."),
			new LayoutPartInfo(LayoutPart.Aggression, "PreviewLayoutAggressionRow", "Aggression marker", PageTip + "AgressionAnchorPicker.ToolTip", null, null),
			new LayoutPartInfo(LayoutPart.CycleGroup, "PreviewLayoutCycleGroupRow", "Cycle group indicator", PageTip + "CycleGroupIndicatorAnchorPicker.ToolTip", null, null),
			new LayoutPartInfo(LayoutPart.Zoom, "PreviewLayoutZoomRow", "Zoom anchor", "MainForm.ContentTabControl.ThumbnailTabPage.ZoomAnchorPicker.ToolTip", "PreviewLayoutZoomNote", "Where a zoomed preview grows from. It is not drawn on the preview.")
		};

		internal static LayoutPartInfo InfoOf(LayoutPart part)
		{
			return PreviewLayoutForm.Parts[(int)part];
		}
	}

	// One row of the list: the part's name, the cell it sits in and, for the two odd parts, a line that says what they are. The window
	// registers each row's name as the control of a setting (SettingControls), so the reset menu and the search reach it
	internal sealed class PreviewLayoutRow : TableLayoutPanel
	{
		private ZoomAnchor _value;
		private bool _selected;

		public PreviewLayoutRow(LayoutPartInfo info, int width, int gap)
		{
			this.Info = info;
			this.Name = info.RowName;
			this.ColumnCount = 2;
			this.RowCount = 2;
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.MinimumSize = new Size(width, 0);
			this.Padding = new Padding(gap / 2);
			this.Margin = new Padding(0, 0, 0, gap / 2);
			this.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			this.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			this.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			this.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			this.NameLabel = new Label { Name = info.RowName + "Text", AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty, UseMnemonic = false };
			this.CellLabel = new Label { Name = info.RowName + "Cell", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(gap, 0, 0, 0), UseMnemonic = false };
			this.Controls.Add(this.NameLabel, 0, 0);
			this.Controls.Add(this.CellLabel, 1, 0);
			if (info.NoteKey != null)
			{
				this.NoteLabel = new Label
				{
					Name = info.RowName + "Note",
					AutoSize = true,
					ForeColor = SystemColors.GrayText,
					MaximumSize = new Size(width - gap, 0),
					Margin = new Padding(0, gap / 4, 0, 0),
					UseMnemonic = false
				};
				this.Controls.Add(this.NoteLabel, 0, 1);
				this.SetColumnSpan(this.NoteLabel, 2);
			}

			this.Value = ZoomAnchor.NW;
		}

		public LayoutPartInfo Info { get; }
		public Label NameLabel { get; }
		public Label CellLabel { get; }
		// The line under the name, or null
		public Label NoteLabel { get; }

		// Raised by a click on the row or on anything in it: the window selects the part
		public event EventHandler RowClicked;

		// The cell the part sits in; the cell's name is shown
		public ZoomAnchor Value
		{
			get => this._value;
			set
			{
				this._value = value;
				this.CellLabel.Text = AnchorCellNames.Of(value);
			}
		}

		// The chosen row has a frame in the system's highlight colour
		public bool Selected
		{
			get => this._selected;
			set
			{
				if (this._selected != value)
				{
					this._selected = value;
					this.Invalidate();
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (this._selected)
			{
				ControlPaint.DrawBorder(e.Graphics, this.ClientRectangle, SystemColors.Highlight, ButtonBorderStyle.Solid);
			}
		}

		protected override void OnControlAdded(ControlEventArgs e)
		{
			base.OnControlAdded(e);
			e.Control.Click += (sender, args) => this.RowClicked?.Invoke(this, EventArgs.Empty);
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			this.RowClicked?.Invoke(this, EventArgs.Empty);
		}
	}
}
