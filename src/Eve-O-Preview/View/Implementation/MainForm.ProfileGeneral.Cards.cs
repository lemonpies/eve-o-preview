using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "General" page, part 3: the cards Switching, Performance and Previews and layouts. Most of their check boxes are the Designer
	// controls of Start (they keep their save path, the settings changed event, and are pushed and read whether or not this page is
	// built); Boost CPU of the client in front, Also boost the next client and Keep stack order are built with the page and have an
	// action of their own
	public partial class MainForm
	{
		public GroupBox SwitchingGroupBox { get; private set; }
		public GroupBox PerformanceGroupBox { get; private set; }
		public GroupBox PreviewsGroupBox { get; private set; }
		public CheckBox PriorityBoostEnabledCheckBox { get; private set; }
		public CheckBox PriorityBoostNextInCycleCheckBox { get; private set; }
		public CheckBox CycleKeepStackOrderCheckBox { get; private set; }

		public Action<bool> PriorityBoostEnabledChanged { get; set; }
		public Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		public Action<bool> CycleKeepStackOrderChanged { get; set; }

		public bool PriorityBoostEnabled
		{
			get => this.PriorityBoostEnabledCheckBox.Checked;
			set => this.PriorityBoostEnabledCheckBox.Checked = value;
		}

		public bool PriorityBoostNextInCycle
		{
			get => this.PriorityBoostNextInCycleCheckBox.Checked;
			set => this.PriorityBoostNextInCycleCheckBox.Checked = value;
		}

		public bool CycleKeepStackOrder
		{
			get => this.CycleKeepStackOrderCheckBox.Checked;
			set => this.CycleKeepStackOrderCheckBox.Checked = value;
		}

		// A card holding the given check boxes one under the other, in the V6 card look
		private GroupBox BuildCheckBoxCard(string name, string defaultTitle, Padding margin, params CheckBox[] boxes)
		{
			GroupBox card = this.CreateGroupBox(name, defaultTitle, margin);
			FlowLayoutPanel flow = this.CreateGroupFlow();
			foreach (CheckBox box in boxes)
			{
				box.AutoSize = true;
				box.Margin = new Padding(2, 1, 2, 1);
				flow.Controls.Add(box);
			}

			card.Controls.Add(flow);
			return card;
		}

		private void BuildSwitchingCard(FlowLayoutPanel column)
		{
			this.SwitchingGroupBox = this.BuildCheckBoxCard(
				"SwitchingGroupBox", "Switching", new Padding(2, 0, 2, 2),
				this.MinimizeInactiveClientsCheckBox, this.UseLazyMinimizeCheckBox, this.HideActiveClientThumbnailCheckBox);
			column.Controls.Add(this.SwitchingGroupBox);
		}

		private void BuildPerformanceCard(FlowLayoutPanel column)
		{
			this.PriorityBoostEnabledCheckBox = this.CreateGeneralCheckBox(
				"PriorityBoostEnabledCheckBox",
				"Boost CPU priority of the client in front",
				value => this.PriorityBoostEnabledChanged?.Invoke(value));
			this.PriorityBoostNextInCycleCheckBox = this.CreateGeneralCheckBox(
				"PriorityBoostNextInCycleCheckBox",
				"Also boost the client the cycle key switches to next",
				value => this.PriorityBoostNextInCycleChanged?.Invoke(value));
			this.CycleKeepStackOrderCheckBox = this.CreateGeneralCheckBox(
				"CycleKeepStackOrderCheckBox",
				"Keep the clients stacked in cycle order",
				value => this.CycleKeepStackOrderChanged?.Invoke(value));
			this.PriorityBoostNextInCycleCheckBox.Visible = false;

			// Unminimize the next client depends on Minimize inactive clients (it is greyed while that is off); Keep stack order only
			// matters while it is off, so it shows only then (MainForm.General.cs: InitUnminimizeNextInCycle)
			this.MinimizeInactiveClientsCheckBox.CheckedChanged += (s, e) => this.UpdateKeepStackOrderVisible();

			this.PerformanceGroupBox = this.BuildCheckBoxCard(
				"PerformanceGroupBox", "Performance", new Padding(2, 0, 2, 2),
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox, this.PriorityBoostFrontGpuCheckBox,
				this.UnminimizeNextInCycleCheckBox, this.CycleKeepStackOrderCheckBox);
			this.UnminimizeNextInCycleCheckBox.Margin = new Padding(12, 1, 2, 1);
			column.Controls.Add(this.PerformanceGroupBox);
		}

		private void BuildPreviewsAndLayoutsCard(FlowLayoutPanel column)
		{
			this.PreviewsGroupBox = this.BuildCheckBoxCard(
				"PreviewsGroupBox", "Previews and layouts", new Padding(2, 0, 2, 2),
				this.ShowThumbnailsAlwaysOnTopCheckBox, this.HideThumbnailsOnLostFocusCheckBox,
				this.EnableClientLayoutTrackingCheckBox, this.EnablePerClientThumbnailsLayoutsCheckBox);
			column.Controls.Add(this.PreviewsGroupBox);
		}

		private void UpdateKeepStackOrderVisible()
		{
			if (this.CycleKeepStackOrderCheckBox != null)
			{
				this.CycleKeepStackOrderCheckBox.Visible = !this.MinimizeInactiveClientsCheckBox.Checked;
			}
		}

		private void SetPerformanceToolTips()
		{
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostEnabledCheckBox, this.ProfileGeneralText(
				"PriorityBoostEnabledCheckBox.ToolTip",
				"Master switch of the priority boost: the client in front runs at Above Normal CPU priority, and so do the client the cycle key will switch to next and the clients in the always-CPU list. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostNextInCycleCheckBox, this.ProfileGeneralText(
				"PriorityBoostNextInCycleCheckBox.ToolTip",
				"The client the cycle key will most likely switch to next, and the one the last used cycle key would switch to, also get Above Normal CPU priority. Needs the master switch above. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostFrontGpuCheckBox, this.ProfileGeneralText(
				"PriorityBoostFrontGpuCheckBox.ToolTip",
				"Also raises the GPU scheduling priority of the client in front to Above Normal (its CPU priority is raised either way). Only for a client on the primary monitor: on a PC with 14 clients, raising the one client on a second monitor froze that client for up to 5 seconds. Experimental and off by default: whether it helps depends on the setup. Default: Off"));
			this._profileGeneralToolTip.SetToolTip(this.CycleKeepStackOrderCheckBox, this.ProfileGeneralText(
				"CycleKeepStackOrderCheckBox.ToolTip",
				"Keeps the clients stacked on one spot in cycle order (by window order only, nothing is activated), so a click right after the cycle key lands on the next client even while that client is still busy. Shown while Minimize inactive EVE clients is off. Default: On"));
		}

		// Sizes the cards to their column and wraps their check boxes inside them instead of widening them
		private void UpdateCardsLayout(int groupW)
		{
			this.PriorityBoostNextInCycleCheckBox.Visible = this.ShowAdvancedOptions;
			this.UpdateKeepStackOrderVisible();

			foreach (GroupBox card in new[] { this.SwitchingGroupBox, this.PerformanceGroupBox, this.PreviewsGroupBox })
			{
				card.Width = groupW;
				card.MaximumSize = new Size(groupW, 0);
			}

			int contentW = groupW - this.LogicalToDeviceUnits(24);
			foreach (CheckBox box in new[]
			{
				this.MinimizeInactiveClientsCheckBox, this.UseLazyMinimizeCheckBox, this.HideActiveClientThumbnailCheckBox,
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox, this.PriorityBoostFrontGpuCheckBox,
				this.CycleKeepStackOrderCheckBox, this.ShowThumbnailsAlwaysOnTopCheckBox, this.HideThumbnailsOnLostFocusCheckBox,
				this.EnableClientLayoutTrackingCheckBox, this.EnablePerClientThumbnailsLayoutsCheckBox, this.EnableWineCompatibilityModeCheckBox
			})
			{
				this.UpdateMultilineCheckBox(box, contentW);
			}

			this.UpdateMultilineCheckBox(this.UnminimizeNextInCycleCheckBox, contentW - this.LogicalToDeviceUnits(12));
		}
	}
}
