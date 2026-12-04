using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Controls
{
	// CPU core affinity mask picker: a checkbox per logical core and an "All cores" checkbox.
	// Reads and writes the "0"/"1" binary string used by CoreAffinityMask.Build.
	// "All cores" writes an empty string. Any cores beyond the shown count retain their original values.
	public class CoreMaskPicker : UserControl
	{
		// The columns of the cores grid: fixed, never computed from the width
		public const int Columns = 4;

		private readonly CheckBox _allCoresCheckBox;
		private readonly List<CheckBox> _coreCheckBoxes;
		private readonly TableLayoutPanel _coresPanel;
		private readonly int _processorCount;

		private string _extraSuffix = string.Empty;
		private bool _updating;
		private int _maxVisibleRows = 4;
		private int _logicalMinimumWidth;
		private bool _sizingToPreferred;

		public event EventHandler ValueChanged;

		// The texts of the picker, in the window's language (the Cores… window and the Other… window are made after it is set)
		private static string AllCoresText => LocalizationExtensions.GetString("MainForm.CoreMaskPicker.AllCores", "All cores");

		private static string CoreText(int index) => LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.CoreMaskPicker.Core", "Core {0}"), "Core {0}", index);

		public CoreMaskPicker()
			: this(Environment.ProcessorCount)
		{
		}

		public CoreMaskPicker(int processorCount)
		{
			this.SuspendLayout();

			this._processorCount = (processorCount > 0) ? processorCount : Environment.ProcessorCount;
			this._coreCheckBoxes = new List<CheckBox>(this._processorCount);

			this.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.CoreMaskPicker", "Core affinity mask picker");
			this.AccessibleRole = AccessibleRole.Grouping;
			this.AutoSize = false;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Size = new Size(Ui.Px(this, 360), Ui.Px(this, 140));
			this.Padding = new Padding(Ui.Px(this, 4));

			this._allCoresCheckBox = new CheckBox
			{
				Text = CoreMaskPicker.AllCoresText,
				AccessibleName = CoreMaskPicker.AllCoresText,
				AccessibleRole = AccessibleRole.CheckButton,
				AutoSize = true,
				TabStop = true,
				TabIndex = 0,
				Checked = true,
				Dock = DockStyle.Top,
				Margin = new Padding(Ui.Px(this, 3))
			};
			this._allCoresCheckBox.CheckedChanged += this.OnAllCoresCheckedChanged;

			// Four columns of equal width, rows as high as their boxes, filled left to right (rule R5)
			this._coresPanel = new TableLayoutPanel
			{
				ColumnCount = CoreMaskPicker.Columns,
				RowCount = 0,
				GrowStyle = TableLayoutPanelGrowStyle.AddRows,
				AutoScroll = true,
				Dock = DockStyle.Fill,
				TabStop = false,
				Padding = new Padding(Ui.Px(this, 2)),
				Margin = new Padding(0, Ui.Px(this, 4), 0, 0)
			};
			this._coresPanel.SuspendLayout();
			for (int column = 0; column < CoreMaskPicker.Columns; column++)
			{
				this._coresPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / CoreMaskPicker.Columns));
			}

			for (int i = 0; i < this._processorCount; i++)
			{
				int coreIndex = i;
				var cb = new CheckBox
				{
					Text = CoreMaskPicker.CoreText(coreIndex),
					AccessibleName = CoreMaskPicker.CoreText(coreIndex),
					AccessibleRole = AccessibleRole.CheckButton,
					AutoSize = true,
					TabStop = true,
					TabIndex = i + 1,
					Checked = true,
					Margin = new Padding(Ui.Px(this, 3))
				};
				cb.CheckedChanged += (s, e) => this.OnCoreCheckedChanged(coreIndex);
				this._coreCheckBoxes.Add(cb);
				this._coresPanel.Controls.Add(cb);
			}

			this._coresPanel.ResumeLayout(false);

			// Dock order: add Fill first, then Top
			this.Controls.Add(this._coresPanel);
			this.Controls.Add(this._allCoresCheckBox);

			this.ResumeLayout(false);
		}

		public int ProcessorCount => this._processorCount;

		// Whole core rows shown without scrolling when AutoSize is on (4 for More settings, 6 for Cores; rule R5)
		public int MaxVisibleRows
		{
			get => this._maxVisibleRows;
			set
			{
				int clamped = (value > 0) ? value : 1;
				if (this._maxVisibleRows != clamped)
				{
					this._maxVisibleRows = clamped;
					this.PerformLayout();
					this.Parent?.PerformLayout();
				}
			}
		}

		// Minimum width in logical pixels (96 DPI), converted at the control's current DPI each time preferred size is asked (rule R6)
		public int LogicalMinimumWidth
		{
			get => this._logicalMinimumWidth;
			set
			{
				int clamped = (value > 0) ? value : 0;
				if (this._logicalMinimumWidth != clamped)
				{
					this._logicalMinimumWidth = clamped;
					this.PerformLayout();
					this.Parent?.PerformLayout();
				}
			}
		}

		// Computes the picker's size from its current boxes, font, margins, paddings and DPI every time it is asked: no device-pixel
		// size is stored, so a scale pass has nothing to multiply (OPEN-G, rules R5 and R6)
		public override Size GetPreferredSize(Size proposedSize)
		{
			if (this._coreCheckBoxes.Count == 0)
			{
				return base.GetPreferredSize(proposedSize);
			}

			CheckBox first = this._coreCheckBoxes[0];
			Size box = first.GetPreferredSize(Size.Empty);
			for (int i = 1; i < this._coreCheckBoxes.Count; i++)
			{
				Size preferred = this._coreCheckBoxes[i].GetPreferredSize(Size.Empty);
				if (preferred.Width > box.Width)
				{
					box.Width = preferred.Width;
				}

				if (preferred.Height > box.Height)
				{
					box.Height = preferred.Height;
				}
			}

			// box is in device pixels; margins and paddings are read as WinForms' scaling left them (6, 8 and 4 at 100 %, plus
			// 17 for the reserved scroll bar = 29, keeping OPEN-G: 4 x (widest box + 6) + 29 = 329 at 100 %)
			int chromeWidth = this.Padding.Horizontal + this._coresPanel.Padding.Horizontal + Ui.Px(this, 17);
			int width = Math.Max(Ui.Px(this, this._logicalMinimumWidth), (CoreMaskPicker.Columns * (box.Width + first.Margin.Horizontal)) + chromeWidth);
			int rows = Math.Min(this._maxVisibleRows, (this._processorCount + CoreMaskPicker.Columns - 1) / CoreMaskPicker.Columns);
			int allCores = this._allCoresCheckBox.GetPreferredSize(Size.Empty).Height;
			// A row is a box and its margin above and below, as the cores panel lays it out
			int pitch = box.Height + first.Margin.Vertical;
			// The picker's padding, the all-cores row (docked: its margin takes no room, and nor does the cores panel's, which is docked
			// too), the cores panel's padding, and the whole rows: the cores area is exactly its rows high, so none is cut
			int height = this.Padding.Vertical + allCores + this._coresPanel.Padding.Vertical + (rows * pitch);
			return new Size(width, height);
		}

		// When AutoSize is on, keep the control at its freshly measured preferred size, keep the docked all-cores box from staying
		// inflated after a Scale pass, and lay out the cores panel at the exact inner area so no stale scrollbar remains
		protected override void OnLayout(LayoutEventArgs e)
		{
			if (this.AutoSize && !this._sizingToPreferred)
			{
				this._sizingToPreferred = true;
				try
				{
					Size preferred = this.GetPreferredSize(Size.Empty);
					if (this.AutoSizeMode == AutoSizeMode.GrowOnly)
					{
						preferred = new Size(Math.Max(this.Width, preferred.Width), Math.Max(this.Height, preferred.Height));
					}

					if (this.Size != preferred)
					{
						this.Size = preferred;
					}

					int allCoresHeight = this._allCoresCheckBox.GetPreferredSize(Size.Empty).Height;
					if (this._allCoresCheckBox.Height != allCoresHeight)
					{
						this._allCoresCheckBox.Height = allCoresHeight;
					}

					base.OnLayout(e);
					this._coresPanel.PerformLayout();
					return;
				}
				finally
				{
					this._sizingToPreferred = false;
				}
			}

			base.OnLayout(e);
		}

		public bool IsAllCores => this._allCoresCheckBox.Checked;

		public IReadOnlyList<CheckBox> CoreCheckBoxes => this._coreCheckBoxes;

		public CheckBox AllCoresCheckBox => this._allCoresCheckBox;

		public string Value
		{
			get
			{
				if (this._allCoresCheckBox.Checked)
				{
					return string.Empty;
				}

				var sb = new StringBuilder(this._processorCount + this._extraSuffix.Length);
				for (int i = 0; i < this._coreCheckBoxes.Count; i++)
				{
					sb.Append(this._coreCheckBoxes[i].Checked ? '1' : '0');
				}

				sb.Append(this._extraSuffix);
				return sb.ToString();
			}
			set
			{
				this.SetMask(value);
			}
		}

		public bool GetCore(int index)
		{
			if ((index >= 0) && (index < this._coreCheckBoxes.Count))
			{
				return this._coreCheckBoxes[index].Checked;
			}

			return false;
		}

		public void SetCore(int index, bool enabled)
		{
			if ((index >= 0) && (index < this._coreCheckBoxes.Count))
			{
				this._coreCheckBoxes[index].Checked = enabled;
			}
		}

		private void OnAllCoresCheckedChanged(object sender, EventArgs e)
		{
			if (this._updating)
			{
				return;
			}

			this._updating = true;
			try
			{
				if (this._allCoresCheckBox.Checked)
				{
					this._extraSuffix = string.Empty;
					for (int i = 0; i < this._coreCheckBoxes.Count; i++)
					{
						this._coreCheckBoxes[i].Checked = true;
					}
				}
				else
				{
					for (int i = 0; i < this._coreCheckBoxes.Count; i++)
					{
						this._coreCheckBoxes[i].Checked = false;
					}
				}
			}
			finally
			{
				this._updating = false;
			}

			this.ValueChanged?.Invoke(this, EventArgs.Empty);
		}

		private void OnCoreCheckedChanged(int coreIndex)
		{
			if (this._updating)
			{
				return;
			}

			this._updating = true;
			try
			{
				bool allChecked = string.IsNullOrEmpty(this._extraSuffix);
				if (allChecked)
				{
					for (int i = 0; i < this._coreCheckBoxes.Count; i++)
					{
						if (!this._coreCheckBoxes[i].Checked)
						{
							allChecked = false;
							break;
						}
					}
				}

				this._allCoresCheckBox.Checked = allChecked;
			}
			finally
			{
				this._updating = false;
			}

			this.ValueChanged?.Invoke(this, EventArgs.Empty);
		}

		private void SetMask(string mask)
		{
			this._updating = true;
			try
			{
				if (string.IsNullOrWhiteSpace(mask))
				{
					this._extraSuffix = string.Empty;
					this._allCoresCheckBox.Checked = true;
					for (int i = 0; i < this._coreCheckBoxes.Count; i++)
					{
						this._coreCheckBoxes[i].Checked = true;
					}

					return;
				}

				bool allBinary = true;
				for (int i = 0; i < mask.Length; i++)
				{
					if ((mask[i] != '0') && (mask[i] != '1'))
					{
						allBinary = false;
						break;
					}
				}

				if (!allBinary)
				{
					this._extraSuffix = string.Empty;
					this._allCoresCheckBox.Checked = true;
					for (int i = 0; i < this._coreCheckBoxes.Count; i++)
					{
						this._coreCheckBoxes[i].Checked = true;
					}

					return;
				}

				if (mask.Length > this._processorCount)
				{
					this._extraSuffix = mask.Substring(this._processorCount);
				}
				else
				{
					this._extraSuffix = string.Empty;
				}

				bool allChecked = string.IsNullOrEmpty(this._extraSuffix);
				for (int i = 0; i < this._coreCheckBoxes.Count; i++)
				{
					bool bitSet = (i < mask.Length) && (mask[i] == '1');
					this._coreCheckBoxes[i].Checked = bitSet;
					if (!bitSet)
					{
						allChecked = false;
					}
				}

				this._allCoresCheckBox.Checked = allChecked;
			}
			finally
			{
				this._updating = false;
			}
		}
	}
}
