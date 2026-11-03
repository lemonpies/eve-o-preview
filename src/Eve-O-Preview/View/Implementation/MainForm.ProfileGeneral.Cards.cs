using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "General" page, part 3: the cards Switching and Performance. Most of their check boxes are the Designer
	// controls of Start (they keep their save path, the settings changed event, and are pushed and read whether or not this page is
	// built); Boost CPU of the client in front, Also boost the next client and Keep stack order are built with the page and have an
	// action of their own
	public partial class MainForm
	{
		public GroupBox SwitchingGroupBox { get; private set; }
		public GroupBox PerformanceGroupBox { get; private set; }
		public CheckBox PriorityBoostEnabledCheckBox { get; private set; }
		public CheckBox PriorityBoostNextInCycleCheckBox { get; private set; }
		public CheckBox CycleKeepStackOrderCheckBox { get; private set; }
		public CheckBox EveOPriorityHighCheckBox { get; private set; }
		public Label CycleKeepStackOrderHintLabel { get; private set; }
		private Button _coresWindowButton;
		private Button _loginScreensWindowButton;

		// The two buttons that open the windows of the Cores and Login screens settings (they were on the Characters page). Their
		// texts are keys of the Characters page's block of the locale
		public Button CoresWindowButton
		{
			get
			{
				this.EnsurePageBuilt(MainForm.ProfileGeneralTab);
				return this._coresWindowButton;
			}
		}

		public Button LoginScreensWindowButton
		{
			get
			{
				this.EnsurePageBuilt(MainForm.ProfileGeneralTab);
				return this._loginScreensWindowButton;
			}
		}

		public Action<bool> PriorityBoostEnabledChanged { get; set; }
		public Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		public Action<bool> CycleKeepStackOrderChanged { get; set; }
		public Action<bool> EveOPriorityHighChanged { get; set; }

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

		public bool EveOPriorityHigh
		{
			get => this.EveOPriorityHighCheckBox.Checked;
			set => this.EveOPriorityHighCheckBox.Checked = value;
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
				this.MinimizeInactiveClientsCheckBox, this.UnminimizeNextInCycleCheckBox, this.UseLazyMinimizeCheckBox, this.HideActiveClientThumbnailCheckBox, this.LockThumbnailLocationCheckbox);
			this.UnminimizeNextInCycleCheckBox.Margin = new Padding(14, 1, 2, 1);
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
			// (SG-3): the next-client boost depends on the master switch above it: greyed and indented under it while it is off
			this.PriorityBoostNextInCycleCheckBox.Margin = new Padding(14, 1, 2, 1);
			this.PriorityBoostEnabledCheckBox.CheckedChanged += (s, e) => this.UpdatePriorityBoostNextInCycleEnabled();
			this.UpdatePriorityBoostNextInCycleEnabled();
			this.CycleKeepStackOrderCheckBox = this.CreateGeneralCheckBox(
				"CycleKeepStackOrderCheckBox",
				"Keep the clients stacked in cycle order",
				value => this.CycleKeepStackOrderChanged?.Invoke(value));
			this.EveOPriorityHighCheckBox = this.CreateGeneralCheckBox(
				"EveOPriorityHighCheckBox",
				"Run EVE-O itself at High priority",
				value => this.EveOPriorityHighChanged?.Invoke(value));
			// A disabled check box shows no tooltip, so a hint says why it is greyed out (plan 3.11 rule 4)
			this.CycleKeepStackOrderHintLabel = new Label
			{
				Name = "CycleKeepStackOrderHintLabel",
				Text = this.ProfileGeneralText("CycleKeepStackOrderHintLabel", "Applies only while Minimize inactive EVE clients is off"),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(14, 0, 2, 1)
			};
			this.PriorityBoostNextInCycleCheckBox.Visible = false;
			this.EveOPriorityHighCheckBox.Visible = false;

			// Unminimize the next client depends on Minimize inactive clients (greyed while that is off); Keep stack order only matters while
			// it is off, so it is greyed while it is on (MainForm.General.cs: InitUnminimizeNextInCycle)
			this.MinimizeInactiveClientsCheckBox.CheckedChanged += (s, e) => this.UpdateKeepStackOrderVisible();

			this.PerformanceGroupBox = this.BuildCheckBoxCard(
				"PerformanceGroupBox", "Performance", new Padding(2, 0, 2, 1),
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox, this.PriorityBoostFrontGpuCheckBox,
				this.CycleKeepStackOrderCheckBox);
			// The hint comes last among the check boxes, in the order the flow keeps once the Advanced check box has made its neighbour
			// above it (EVE-O at High priority) visible: a control that gets its window handle moves behind the nearest sibling that has one,
			// so an order set here for the two hidden controls would differ between a window built with the page in front and one built before
			FlowLayoutPanel performanceFlow = (FlowLayoutPanel)this.PerformanceGroupBox.Controls[0];
			this.EveOPriorityHighCheckBox.AutoSize = true;
			this.EveOPriorityHighCheckBox.Margin = new Padding(2, 1, 2, 1);
			performanceFlow.Controls.Add(this.EveOPriorityHighCheckBox);
			performanceFlow.Controls.Add(this.CycleKeepStackOrderHintLabel);
			// "CPU cores…": Enforce Core Affinity and the default mask, in a window of their own
			this._coresWindowButton = this.NewGeneralWindowButton("CoresWindowButton", "CPU cores…", () => this.ShowCoresWindow());
			performanceFlow.Controls.Add(this._coresWindowButton);
			column.Controls.Add(this.PerformanceGroupBox);
		}

		// A button of a card that opens one of the windows of the Characters page's settings
		private Button NewGeneralWindowButton(string name, string defaultText, Action open)
		{
			Button button = this.NewCharactersWindowButton(name, defaultText);
			button.Margin = new Padding(2, 4, 2, 2);
			button.Click += (s, e) => open();
			return button;
		}

		// The texts of the two buttons, in the window's language (the cards' other texts are the controls' own)
		private void SetGeneralWindowButtonTexts()
		{
			this._coresWindowButton.Text = this.CharactersText("CoresWindowButton", "CPU cores…");
			this._loginScreensWindowButton.Text = this.CharactersText("LoginScreensWindowButton", "Login screens…");
			this._profileGeneralToolTip.SetToolTip(this._coresWindowButton, this.CharactersText("CoresWindowButton.ToolTip",
				"Opens the window of the CPU cores: Enforce Core Affinity and the cores for characters without their own. Default: Enforce Core Affinity off"));
			this._profileGeneralToolTip.SetToolTip(this._loginScreensWindowButton, this.CharactersText("LoginScreensWindowButton.ToolTip",
				"Opens the window of the login screens: their previews, the EVE launcher's log and the characters of its accounts, and the character names lookup. Default: Login screens are named EVE"));
		}

		private void UpdatePriorityBoostNextInCycleEnabled()
		{
			this.PriorityBoostNextInCycleCheckBox.Enabled = this.PriorityBoostEnabledCheckBox.Checked;
		}

		private void UpdateKeepStackOrderVisible()
		{
			if (this.CycleKeepStackOrderCheckBox != null)
			{
				bool minimizing = this.MinimizeInactiveClientsCheckBox.Checked;
				this.CycleKeepStackOrderCheckBox.Enabled = !minimizing;
				this.CycleKeepStackOrderHintLabel.Visible = minimizing;
			}
		}

		internal void SetSwitchingToolTips()
		{
			this._profileGeneralToolTip.SetToolTip(this.MinimizeInactiveClientsCheckBox, this.ProfileGeneralText(
				"MinimizeInactiveClientsCheckBox.ToolTip",
				"Minimize other EVE clients when a client window is brought to front. Minimized clients use less of your graphics card, but their previews are not live: Never minimize on the Characters page keeps a client up and its preview live, and the Refresh all clients key refreshes the previews of the minimized ones. Default: Off"));
			this._profileGeneralToolTip.SetToolTip(this.UnminimizeNextInCycleCheckBox, this.ProfileGeneralText(
				"UnminimizeNextInCycleCheckBox.ToolTip",
				"With Minimize inactive EVE clients: shortly after each switch, the client the cycle key will most likely switch to next is restored in the background, under the client in front (same screen only), so the next switch to it doesn't wait for EVE's first frame. Each is minimized again when the prediction moves on. Default: Off"));
			this._profileGeneralToolTip.SetToolTip(this.UseLazyMinimizeCheckBox, this.ProfileGeneralText(
				"UseLazyMinimizeCheckBox.ToolTip",
				"Wait briefly before minimizing inactive clients to reduce window switching overhead. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.HideActiveClientThumbnailCheckBox, this.ProfileGeneralText(
				"HideActiveClientThumbnailCheckBox.ToolTip",
				"Hide the preview of the currently active EVE client. Default: Off"));
			this._profileGeneralToolTip.SetToolTip(this.LockThumbnailLocationCheckbox, this.ProfileGeneralText(
				"LockThumbnailLocationCheckbox.ToolTip",
				"Lock preview positions so they cannot be moved by dragging: a right-button drag moves one preview, Ctrl + right-button drag moves all previews together, and a drag with both buttons resizes one. Every mouse action is listed under Mouse on previews on the Previews page. Default: Off"));
		}

		private void SetPerformanceToolTips()
		{
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostEnabledCheckBox, this.ProfileGeneralText(
				"PriorityBoostEnabledCheckBox.ToolTip",
				"Master switch of the priority boost: the client in front runs at Above Normal CPU priority, and so does the client the cycle key will switch to next. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostNextInCycleCheckBox, this.ProfileGeneralText(
				"PriorityBoostNextInCycleCheckBox.ToolTip",
				"The client the cycle key will most likely switch to next, and the one the last used cycle key would switch to, also get Above Normal CPU priority. Needs the master switch above. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.PriorityBoostFrontGpuCheckBox, this.ProfileGeneralText(
				"PriorityBoostFrontGpuCheckBox.ToolTip",
				"Also raises the GPU scheduling priority of the client in front to Above Normal (its CPU priority is raised either way). Only for a client on the primary monitor: on a PC with 14 clients, raising the one client on a second monitor froze that client for up to 5 seconds. Experimental and off by default: whether it helps depends on the setup. Default: Off"));
			this._profileGeneralToolTip.SetToolTip(this.CycleKeepStackOrderCheckBox, this.ProfileGeneralText(
				"CycleKeepStackOrderCheckBox.ToolTip",
				"Keeps the clients stacked on one spot in cycle order (by window order only, nothing is activated), so a click right after the cycle key lands on the next client even while that client is still busy. Applies only while Minimize inactive EVE clients is off. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.EveOPriorityHighCheckBox, this.ProfileGeneralText(
				"EveOPriorityHighCheckBox.ToolTip",
				"EVE-O runs at High priority so its hotkeys and switches are never delayed by a busy CPU. Read when EVE-O starts. Default: On"));
		}

		// Sizes the cards to their column and wraps their check boxes inside them instead of widening them
		private void UpdateCardsLayout(int groupW)
		{
			this.PriorityBoostNextInCycleCheckBox.Visible = this.ShowAdvancedOptions;
			this.EveOPriorityHighCheckBox.Visible = this.ShowAdvancedOptions;
			this.UpdateKeepStackOrderVisible();

			int contentW = Math.Min(groupW - this.LogicalToDeviceUnits(24), this.CardTextMaxWidth);
			foreach (CheckBox box in new[]
			{
				this.MinimizeInactiveClientsCheckBox, this.UseLazyMinimizeCheckBox, this.HideActiveClientThumbnailCheckBox, this.LockThumbnailLocationCheckbox,
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox, this.PriorityBoostFrontGpuCheckBox,
				this.CycleKeepStackOrderCheckBox, this.EveOPriorityHighCheckBox, this.EnableWineCompatibilityModeCheckBox,
				this.ProfileGeneralShowAdvancedCheckBox
			})
			{
				this.UpdateMultilineCheckBox(box, contentW);
			}

			this.UpdateMultilineCheckBox(this.UnminimizeNextInCycleCheckBox, contentW - this.LogicalToDeviceUnits(14));
			this.UpdateHintLabel(this.CycleKeepStackOrderHintLabel, contentW - this.LogicalToDeviceUnits(16));
			this.UpdateGlobalHotkeysCardLayout(contentW);
		}
	}
}
