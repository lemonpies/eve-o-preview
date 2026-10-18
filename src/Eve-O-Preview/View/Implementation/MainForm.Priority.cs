using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Windows and CPU" page, part 2: the group "Priority and CPU" (the priority boost master switch, GPU boost and core
	// affinity moved from Start, the default core mask) with the Advanced options PriorityBoostNextInCycle and EveOPriorityHigh
	public partial class MainForm
	{
		public GroupBox PriorityCpuGroupBox { get; private set; }
		public CheckBox PriorityBoostEnabledCheckBox { get; private set; }
		public Label DefaultCoreAffinityLabel { get; private set; }
		public CoreMaskPicker DefaultCoreAffinityPicker { get; private set; }
		public CheckBox PriorityBoostNextInCycleCheckBox { get; private set; }
		public CheckBox EveOPriorityHighCheckBox { get; private set; }

		public Action<bool> PriorityBoostEnabledChanged { get; set; }
		public Action<string> DefaultCoreAffinityChanged { get; set; }
		public Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		public Action<bool> EveOPriorityHighChanged { get; set; }

		public bool PriorityBoostEnabled
		{
			get => this.PriorityBoostEnabledCheckBox.Checked;
			set => this.PriorityBoostEnabledCheckBox.Checked = value;
		}

		// The "0"/"1" text CoreAffinityMask reads; "All cores" is the empty text
		public string DefaultCoreAffinity
		{
			get => this.DefaultCoreAffinityPicker.Value;
			set => this.DefaultCoreAffinityPicker.Value = value ?? string.Empty;
		}

		public bool PriorityBoostNextInCycle
		{
			get => this.PriorityBoostNextInCycleCheckBox.Checked;
			set => this.PriorityBoostNextInCycleCheckBox.Checked = value;
		}

		public bool EveOPriorityHigh
		{
			get => this.EveOPriorityHighCheckBox.Checked;
			set => this.EveOPriorityHighCheckBox.Checked = value;
		}

		private CheckBox CreatePriorityCheckBox(string name, string defaultText, Action<bool> raiseChanged)
		{
			CheckBox box = new CheckBox
			{
				Name = name,
				Text = this.WindowsCpuText(name, defaultText),
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			box.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				raiseChanged(box.Checked);
			};
			return box;
		}

		private void BuildPriorityCpuGroup(FlowLayoutPanel column)
		{
			this.PriorityCpuGroupBox = this.CreateGroupBox("PriorityCpuGroupBox", "PriorityCpuGroupBox", "Priority and CPU", new Padding(2, 0, 2, 2));
			FlowLayoutPanel flow = this.CreateGroupFlow();
			// Room under the last row, so the group's bottom border never touches the picker or a check box
			flow.Padding = new Padding(0, 0, 0, this.LogicalToDeviceUnits(6));

			this.PriorityBoostEnabledCheckBox = this.CreatePriorityCheckBox(
				"PriorityBoostEnabledCheckBox",
				"Boost CPU priority of the client in front",
				value => this.PriorityBoostEnabledChanged?.Invoke(value));

			// GPU boost and core affinity come from Start: they keep their Designer controls and their save path (the
			// settings changed event), only the place and the locale keys are new
			this.PriorityBoostFrontGpuCheckBox.AutoSize = true;
			this.PriorityBoostFrontGpuCheckBox.Margin = new Padding(2, 1, 2, 1);
			this.CoreAffinityCheckBox.AutoSize = true;
			this.CoreAffinityCheckBox.Margin = new Padding(2, 1, 2, 1);

			this.DefaultCoreAffinityLabel = new Label
			{
				Name = "DefaultCoreAffinityLabel",
				Text = this.WindowsCpuText("DefaultCoreAffinityLabel", "Default cores:"),
				AutoSize = true,
				Margin = new Padding(14, 3, 2, 0)
			};
			this.DefaultCoreAffinityPicker = new CoreMaskPicker
			{
				Name = "DefaultCoreAffinityPicker",
				Margin = new Padding(14, 0, 2, 2)
			};
			this.DefaultCoreAffinityPicker.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				// No shown core ticked (by unticking "All cores" or the last ticked core) means "All cores" again: an all-zero
				// mask is not a mask (CoreAffinityMask reads it as all cores, and ThumbnailManager logs an error line for each client), so it is not saved
				if (!this.DefaultCoreAffinityPicker.CoreCheckBoxes.Any(cb => cb.Checked))
				{
					this.DefaultCoreAffinityPicker.Value = string.Empty;
				}
				this.DefaultCoreAffinityChanged?.Invoke(this.DefaultCoreAffinityPicker.Value);
			};

			this.PriorityBoostNextInCycleCheckBox = this.CreatePriorityCheckBox(
				"PriorityBoostNextInCycleCheckBox",
				"Also boost the client the cycle key switches to next",
				value => this.PriorityBoostNextInCycleChanged?.Invoke(value));
			this.EveOPriorityHighCheckBox = this.CreatePriorityCheckBox(
				"EveOPriorityHighCheckBox",
				"Run EVE-O itself at High priority",
				value => this.EveOPriorityHighChanged?.Invoke(value));
			this.PriorityBoostNextInCycleCheckBox.Visible = false;
			this.EveOPriorityHighCheckBox.Visible = false;

			flow.Controls.Add(this.PriorityBoostEnabledCheckBox);
			flow.Controls.Add(this.PriorityBoostFrontGpuCheckBox);
			flow.Controls.Add(this.CoreAffinityCheckBox);
			flow.Controls.Add(this.DefaultCoreAffinityLabel);
			flow.Controls.Add(this.DefaultCoreAffinityPicker);
			flow.Controls.Add(this.PriorityBoostNextInCycleCheckBox);
			flow.Controls.Add(this.EveOPriorityHighCheckBox);
			this.PriorityCpuGroupBox.Controls.Add(flow);
			column.Controls.Add(this.PriorityCpuGroupBox);
		}

		private void SetPriorityCpuToolTips()
		{
			this._windowsCpuToolTip.SetToolTip(this.PriorityBoostEnabledCheckBox, this.WindowsCpuText(
				"PriorityBoostEnabledCheckBox.ToolTip",
				"Master switch of the priority boost: the client in front runs at Above Normal CPU priority, and so do the client the cycle key will switch to next and the clients in the always-CPU list. Default: On"));
			this._windowsCpuToolTip.SetToolTip(this.PriorityBoostFrontGpuCheckBox, this.WindowsCpuText(
				"PriorityBoostFrontGpuCheckBox.ToolTip",
				"Also raises the GPU scheduling priority of the client in front to Above Normal (its CPU priority is raised either way). Only for a client on the primary monitor: on a PC with 14 clients, raising the one client on a second monitor froze that client for up to 5 seconds. Experimental and off by default: whether it helps depends on the setup. Default: Off"));
			this._windowsCpuToolTip.SetToolTip(this.CoreAffinityCheckBox, this.WindowsCpuText(
				"CoreAffinityCheckBox.ToolTip",
				"Keeps every client on the default cores chosen below, or on the cores set for that client. Default: Off"));
			this._windowsCpuToolTip.SetToolTip(this.DefaultCoreAffinityPicker, this.WindowsCpuText(
				"DefaultCoreAffinityPicker.ToolTip",
				"The cores a client without cores of its own may run on: all cores, or only the ones checked. Default: All cores"));
			this._windowsCpuToolTip.SetToolTip(this.PriorityBoostNextInCycleCheckBox, this.WindowsCpuText(
				"PriorityBoostNextInCycleCheckBox.ToolTip",
				"The client the cycle key will most likely switch to next, and the one the last used cycle key would switch to, also get Above Normal CPU priority. Needs the master switch above. Default: On"));
			this._windowsCpuToolTip.SetToolTip(this.EveOPriorityHighCheckBox, this.WindowsCpuText(
				"EveOPriorityHighCheckBox.ToolTip",
				"EVE-O runs at High priority so its hotkeys and switches are never delayed by a busy CPU. Read when EVE-O starts. Default: On"));
		}

		private void UpdatePriorityCpuLayout(int groupW)
		{
			this.PriorityCpuGroupBox.Width = groupW;
			this.PriorityBoostNextInCycleCheckBox.Visible = this.ShowAdvancedOptions;
			this.EveOPriorityHighCheckBox.Visible = this.ShowAdvancedOptions;

			// Check boxes wrap inside the group instead of widening it
			int contentW = groupW - this.LogicalToDeviceUnits(16);
			this.UpdateMultilineCheckBox(this.PriorityBoostEnabledCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.PriorityBoostFrontGpuCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.CoreAffinityCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.PriorityBoostNextInCycleCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.EveOPriorityHighCheckBox, contentW);

			this.DefaultCoreAffinityPicker.Size = new Size(
				Math.Max(this.LogicalToDeviceUnits(120), contentW - this.LogicalToDeviceUnits(16)),
				this.LogicalToDeviceUnits(136));

			// The group's padding and borders, and the picker's margins, come on top of the picker's width, and at 150 % the group
			// grows to fit them: the picker gives up that difference, so the group keeps its column's width (a column clips a
			// group wider than itself, and the group loses its right border)
			int over = this.PriorityCpuGroupBox.PreferredSize.Width - groupW;
			if (over > 0)
			{
				this.DefaultCoreAffinityPicker.Width = Math.Max(this.LogicalToDeviceUnits(120), this.DefaultCoreAffinityPicker.Width - over);
			}
		}
	}
}
