using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Where things sit on a preview…" window: the list of the parts that sit on a preview (the character name, the label, the system
	// name, the game log's icon row, the aggression marker, the cycle group indicator and, last, the zoom anchor), each with the cell it is
	// in, and a drawn dummy preview beside it with a 3 x 3 grid of cells. A click on a cell puts the chosen part there, the arrow keys move
	// it, a click on a part of the dummy chooses it, and the dummy is drawn again at once. The window is made when its button is clicked
	// and disposed when it closes, so it holds no state: the settings are on the Overlay and Previews pages (and in the game log's choices),
	// which this window reads and writes through the main window, so a choice made here is the one the pages show and the profile saves
	internal sealed partial class PreviewLayoutForm : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly ToolTip _toolTip;
		private readonly List<PreviewLayoutRow> _rows = new List<PreviewLayoutRow>();
		private LayoutPart _selected;

		public PreviewLayoutForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._toolTip = FormToolTips.For(this);
			this.Name = "PreviewLayoutForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "PreviewLayoutRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.IntroLabel = new Label
			{
				Name = "PreviewLayoutIntroLabel",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				MaximumSize = new Size(this.U(640), 0),
				Margin = new Padding(0, 0, 0, this.U(10))
			};
			root.Controls.Add(this.IntroLabel);
			root.Controls.Add(this.BuildBody());
			this.SharedLabel = new Label
			{
				Name = "PreviewLayoutSharedLabel",
				AutoSize = true,
				MaximumSize = new Size(this.U(640), 0),
				MinimumSize = new Size(0, this.U(18)),
				Margin = new Padding(0, this.U(8), 0, this.U(8))
			};
			root.Controls.Add(this.SharedLabel);
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.PerformLayout();
			this.SelectPart(LayoutPart.Name);
			this.ShowValues();
		}

		public Label IntroLabel { get; private set; }
		public PreviewDummy Dummy { get; private set; }
		public Label SharedLabel { get; private set; }
		public Button CloseButton { get; private set; }
		public IReadOnlyList<PreviewLayoutRow> Rows => this._rows;

		// The part the next click on a cell or arrow key moves
		public LayoutPart Selected => this._selected;

		public PreviewLayoutRow RowOf(LayoutPart part)
		{
			return this._rows[(int)part];
		}

		private Control BuildBody()
		{
			FlowLayoutPanel body = new FlowLayoutPanel
			{
				Name = "PreviewLayoutBody",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			FlowLayoutPanel list = new FlowLayoutPanel
			{
				Name = "PreviewLayoutList",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, this.U(16), 0)
			};
			foreach (LayoutPartInfo info in PreviewLayoutForm.Parts)
			{
				PreviewLayoutRow row = new PreviewLayoutRow(info, this.U(260), this.U(6));
				LayoutPart part = info.Part;
				row.RowClicked += (sender, e) => this.SelectPart(part);
				this._rows.Add(row);
				list.Controls.Add(row);
			}

			this.Dummy = new PreviewDummy
			{
				Name = "PreviewLayoutDummy",
				Size = new Size(this.U(320), this.U(180)),
				Margin = Padding.Empty
			};
			this.Dummy.PartPicked += this.SelectPart;
			this.Dummy.CellPicked += this.PlaceSelected;
			body.Controls.Add(list);
			body.Controls.Add(this.Dummy);
			return body;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "PreviewLayoutButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "PreviewLayoutCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		// A part is chosen: in the list, by a click on its row, or on the dummy
		public void SelectPart(LayoutPart part)
		{
			this._selected = part;
			foreach (PreviewLayoutRow row in this._rows)
			{
				row.Selected = row.Info.Part == part;
			}

			this.Dummy.Selected = part;
		}

		// The chosen part is put in a cell, the settings take it and the window shows what they hold. The icon row takes the four corners
		// and the left or right edge (the overlay reads N, C and S as a corner)
		public void PlaceSelected(ZoomAnchor cell)
		{
			ZoomAnchor place = (this._selected == LayoutPart.IconRow) ? OverlayLayout.IconCorner(cell) : cell;
			this._owner.SetPreviewLayoutPlace(this._selected, place);
			this.ShowValues();
		}

		// An arrow key: the chosen part one cell up, down, left or right, where there is one. The icon row visits NW, W, SW on the left
		// and NE, E, SE on the right (column step 2 skips N, C and S)
		public void MoveSelected(int rowDelta, int columnDelta)
		{
			ZoomAnchor current = this._owner.PreviewLayoutPlaceOf(this._selected);
			int columnStep = (this._selected == LayoutPart.IconRow) ? 2 : 1;
			int row = Math.Max(0, Math.Min(2, ((int)current / 3) + rowDelta));
			int column = Math.Max(0, Math.Min(2, ((int)current % 3) + (columnDelta * columnStep)));
			ZoomAnchor next = (ZoomAnchor)((row * 3) + column);
			if (next != current)
			{
				this.PlaceSelected(next);
			}
		}

		// The arrow keys are taken before the dialog's own use of them (moving the focus between the controls)
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			int rowDelta = (keyData == Keys.Down) ? 1 : (keyData == Keys.Up) ? -1 : 0;
			int columnDelta = (keyData == Keys.Right) ? 1 : (keyData == Keys.Left) ? -1 : 0;
			if ((rowDelta != 0) || (columnDelta != 0))
			{
				this.MoveSelected(rowDelta, columnDelta);
				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		private static string T(string key, string fallback)
		{
			return MainForm.GameLogText(key, fallback);
		}

		// The texts of the window in the language of the settings window
		private void ApplyTexts()
		{
			string title = PreviewLayoutForm.T("PreviewLayoutWindowTitle", "Where things sit on a preview");
			this.Text = title;
			this.Dummy.AccessibleName = title;
			this.IntroLabel.Text = PreviewLayoutForm.T("PreviewLayoutIntroLabel", "Pick a part in the list or on the preview, then click a cell of the preview to put it there. The arrow keys move the chosen part.");
			foreach (PreviewLayoutRow row in this._rows)
			{
				row.NameLabel.Text = PreviewLayoutForm.T(row.Info.RowName, row.Info.English);
				string tip = LocalizationExtensions.GetString(row.Info.TipKey, string.Empty);
				this._toolTip.SetToolTip(row, tip);
				this._toolTip.SetToolTip(row.NameLabel, tip);
				this._toolTip.SetToolTip(row.CellLabel, tip);
				if (row.NoteLabel != null)
				{
					row.NoteLabel.Text = PreviewLayoutForm.T(row.Info.NoteKey, row.Info.NoteEnglish);
				}
			}

			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
		}

		// The settings window's language or theme changed while this window is open: the texts and the look are applied again
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			// The look rule marks a hint label by the system grey it is made with, which the first pass replaced: set again, so they stay muted
			this.IntroLabel.ForeColor = SystemColors.GrayText;
			foreach (PreviewLayoutRow row in this._rows)
			{
				if (row.NoteLabel != null)
				{
					row.NoteLabel.ForeColor = SystemColors.GrayText;
				}
			}

			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.ApplyCaptionTheme();
			this.PerformLayout();
			this.ShowValues();
		}

		// The places the settings hold, into the list and the dummy, and the line that names parts sharing a cell
		internal void ShowValues()
		{
			Dictionary<LayoutPart, ZoomAnchor> places = new Dictionary<LayoutPart, ZoomAnchor>();
			foreach (PreviewLayoutRow row in this._rows)
			{
				ZoomAnchor place = this._owner.PreviewLayoutPlaceOf(row.Info.Part);
				places[row.Info.Part] = place;
				row.Value = place;
			}

			this.Dummy.ShowPlaces(this._owner.PreviewLayoutStyle(), places);
			this.SharedLabel.Text = this.SharedCellsText(places);
		}

		// The parts the dummy draws that sit in one cell, by cell. The icon row's place is always a corner (MainForm.PreviewLayoutPlaceOf),
		// where the overlay puts it. Empty when no two share a cell
		internal List<List<LayoutPart>> SharedCells(IReadOnlyDictionary<LayoutPart, ZoomAnchor> places)
		{
			return PreviewLayoutForm.Parts
				.Where(info => info.Drawn)
				.GroupBy(info => places[info.Part])
				.Where(group => group.Count() > 1)
				.OrderBy(group => (int)group.Key)
				.Select(group => group.Select(info => info.Part).ToList())
				.ToList();
		}

		private string SharedCellsText(IReadOnlyDictionary<LayoutPart, ZoomAnchor> places)
		{
			List<string> groups = new List<string>();
			foreach (List<LayoutPart> shared in this.SharedCells(places))
			{
				string names = string.Join(", ", shared.Select(part => this.RowOf(part).NameLabel.Text));
				groups.Add(names + " (" + AnchorCellNames.Of(places[shared[0]]) + ")");
			}

			if (groups.Count == 0)
			{
				return string.Empty;
			}

			const string english = "Same cell: {0}";
			return LocalizationExtensions.Format(PreviewLayoutForm.T("PreviewLayoutSharedLabel", english), english, string.Join("; ", groups));
		}
	}
}
