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
