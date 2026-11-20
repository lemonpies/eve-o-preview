using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;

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
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox,
				this.EveOPriorityHighCheckBox, this.CycleKeepStackOrderCheckBox);
			// The hint follows its own check box directly in every state; the hidden EVE-O priority box sits before that pair, so no hidden
			// sibling lies between them and the order is the same in a window built with the page in front and one built before
			FlowLayoutPanel performanceFlow = (FlowLayoutPanel)this.PerformanceGroupBox.Controls[0];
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
			this._profileGeneralToolTip.SetToolTip(this.CycleKeepStackOrderCheckBox, this.ProfileGeneralText(
				"CycleKeepStackOrderCheckBox.ToolTip",
				"Keeps the clients stacked on one spot in cycle order (by window order only, nothing is activated), so a click right after the cycle key lands on the next client even while that client is still busy. Applies only while Minimize inactive EVE clients is off. Default: On"));
			this._profileGeneralToolTip.SetToolTip(this.EveOPriorityHighCheckBox, this.ProfileGeneralText(
				"EveOPriorityHighCheckBox.ToolTip",
				"EVE-O runs at High priority so its hotkeys and switches are never delayed by a busy CPU. Read when EVE-O starts. Default: On"));
		}

		// Each card into the shorter column leaves the right column of the General page taller than the host in the languages with long
		// texts: it holds the Performance and the Global hotkeys cards. While one of the two passes of FitGeneralPageToHost is laid out,
		// _generalBestSplit divides the cards so that the taller column is as short as it can be (SplitCardsBetweenColumns)
		private bool _generalBestSplit;
		private bool _generalSplitTried;

		// The page asks more than the host has with each card into the shorter column: it is laid out again with the best split, which is
		// kept when it asks less (the cards stand as before at a size where nothing overflows, so Compatibility stands under Switching
		// there). Returns the height the page asks after that. Called from UpdateProfileGeneralLayout, which it enters again
		private int FitGeneralPageToHost(int greedyHeight)
		{
			this._updatingProfileGeneralLayout = false;
			try
			{
				this._generalBestSplit = true;
				try
				{
					this.UpdateProfileGeneralLayout();
				}
				finally
				{
					this._generalBestSplit = false;
				}

				int best = this._profileGeneralPage.MinimumSize.Height;
				if (best < greedyHeight)
				{
					return best;
				}

				this._generalSplitTried = true;
				try
				{
					this.UpdateProfileGeneralLayout();
				}
				finally
				{
					this._generalSplitTried = false;
				}

				return greedyHeight;
			}
			finally
			{
				// The layout that called this is still running and clears it itself
				this._updatingProfileGeneralLayout = true;
			}
		}

		// The EVE windows card's choices are sized to their words with 14 px around them. A window made in the language sizes them before the
		// body font is set, a language change after it, 6 to 12 px wider each (es-ES, Advanced on, the choices then stacked under their labels,
		// a line each, and the page asked 607 of a host of 600). When the choices don't fit beside their labels, each column gives up what it
		// needs of its padding, down to 4 px around the words, so the choices don't stack in a language that fits either way
		private void SqueezeWindowsChoices(int windowsRoom)
		{
			if (this._windowsChoiceGrid == null || this._captionBarRadios[0] == null || this._animationStyleRadios[0] == null)
			{
				return;
			}

			// An earlier layout may have trimmed the choices; each layout trims from their natural widths, not from the last trim
			// An earlier layout may have trimmed the choices; each layout trims from their natural widths, not from the last trim
			SegmentedChoiceControl.FitRule11Options(new[] { this._captionBarRadios, this._animationStyleRadios });

			int labelColumn = 0;
			int choiceColumn = 0;
			for (int i = 0; i + 1 < this._windowsChoiceGrid.Controls.Count; i += 2)
			{
				Control label = this._windowsChoiceGrid.Controls[i];
				Control panel = this._windowsChoiceGrid.Controls[i + 1];
				labelColumn = Math.Max(labelColumn, label.GetPreferredSize(Size.Empty).Width + label.Margin.Horizontal);
				choiceColumn = Math.Max(choiceColumn, panel.GetPreferredSize(Size.Empty).Width + panel.Margin.Horizontal);
			}

			int frame = Math.Max(0, this.WindowsStyleGroupBox.Width - this.WindowsStyleGroupBox.DisplayRectangle.Width);
			int over = labelColumn + choiceColumn - (windowsRoom - frame - this._windowsChoiceGrid.Margin.Horizontal);
			if (over <= 0)
			{
				return;
			}

			RadioButton[][] rows = { this._captionBarRadios, this._animationStyleRadios };
			int[] cuts = new int[this._captionBarRadios.Length];
			int remaining = over;
			for (int i = 0; i < cuts.Length; i++)
			{
				int words = rows.Max(row => TextRenderer.MeasureText(row[i].Text, row[i].Font).Width);
				cuts[i] = Math.Max(0, Math.Min(remaining, rows[0][i].Width - (words + this.LogicalToDeviceUnits(4))));
				remaining -= cuts[i];
			}

			if (remaining > 0)
			{
				return;
			}

			foreach (RadioButton[] row in rows)
			{
				for (int i = 0; i < cuts.Length; i++)
				{
					Size squeezed = new Size(row[i].Width - cuts[i], row[i].Height);
					row[i].MinimumSize = squeezed;
					row[i].MaximumSize = squeezed;
					row[i].Size = squeezed;
				}
			}
		}

		private bool _generalBesideBar;

		// The width of the page's panel: the width the host gives the page when it has no scroll bar, and the width beside the bar in the
		// second layout of FitGeneralPageBesideTheScrollBar. Not the width the panel has: that is the width of the last layout of the page,
		// and a page that fits the host has no bar, whether or not the last one asked for it (the EVE windows card's choices stack under
		// their labels in a page narrower by the bar, a line more, which is all it takes to ask for the bar again)
		private int GeneralPanelWidth()
		{
			int frame = this._profileGeneralPage.Width - this._profileGeneralPanel.ClientSize.Width;
			int hostWidth = this._pageHost.Width - (this._generalBesideBar ? SystemInformation.VerticalScrollBarWidth : 0);
			return hostWidth - frame;
		}

		// The page doesn't fit the host at the width without the bar, so the host will show its bar: the page is laid out again for the width
		// beside it. Returns the height the page asks then. Called from UpdateProfileGeneralLayout, which it enters again
		private int FitGeneralPageBesideTheScrollBar()
		{
			this._updatingProfileGeneralLayout = false;
			this._generalBesideBar = true;
			try
			{
				this.UpdateProfileGeneralLayout();
				return this._profileGeneralPage.MinimumSize.Height;
			}
			finally
			{
				this._generalBesideBar = false;
				// The layout that called this is still running and clears it itself
				this._updatingProfileGeneralLayout = true;
			}
		}

		// The Global hotkeys card stacks its four rows (a label on a line of its own, its box and Keys... button under it) when its longest
		// label doesn't fit beside them; a stacked row is a whole line taller, which put the page past the host in the languages with long
		// labels. Run after the cards are fitted: the labels then wrap to two lines inside the label column instead, in all four rows alike,
		// so the boxes and buttons still stand in two columns. The rows stay stacked when a label would need more than two lines
		private void WrapStackedGlobalHotkeyLabels()
		{
			Label[] labels = { this._minimizeAllLabel, this._refreshAllLabel, this._hideAllPreviewsLabel, this._toggleHotkeysLabel };
			FlowLayoutPanel[] rows = { this._minimizeRow, this._refreshRow, this._hideRow, this._toggleRow };
			if (this._globalHotkeysStackedLineWidth == 0 || labels.Any(label => label == null) || rows.Any(row => row == null))
			{
				return;
			}

			// What the rest of a row takes beside its label (the label's own margin, the box and the Keys... button with theirs), and the 10 px
			// the line has beyond the card's inner width (the row's margin and the 6 px the line adds to the card's text)
			int rest = rows.Max(row => row.Controls.Cast<Control>().Sum(child => child.Margin.Horizontal) + row.Controls.Cast<Control>().Skip(1).Sum(child => child.Width));
			int wrapWidth = this._globalHotkeysStackedLineWidth - rest - this.LogicalToDeviceUnits(10);
			if (wrapWidth < this.LogicalToDeviceUnits(60))
			{
				return;
			}

			int tallest = 0;
			foreach (Label label in labels)
			{
				int oneLine = TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height;
				int wrapped = TextRenderer.MeasureText(label.Text, label.Font, new Size(wrapWidth - this.LogicalToDeviceUnits(2), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
				if (wrapped > 2 * oneLine)
				{
					return;
				}

				tallest = Math.Max(tallest, wrapped);
			}

			// Not stacked any more: the labels' width after a text change is the text's again, until the next layout
			this._globalHotkeysStackedLineWidth = 0;
			foreach (Label label in labels)
			{
				label.AutoSize = false;
				label.Size = new Size(wrapWidth, tallest + this.LogicalToDeviceUnits(2));
			}
		}

		// Sizes the cards to their column and wraps their check boxes inside them instead of widening them
		private void UpdateCardsLayout(int groupW)
		{
			this.PriorityBoostNextInCycleCheckBox.Visible = this.ShowAdvancedOptions;
			this.EveOPriorityHighCheckBox.Visible = this.ShowAdvancedOptions;
			this.UpdateKeepStackOrderVisible();

			// The column's whole width, not the card text's 300: a text that wraps in 300 and fits in the column stays on one line (the General
			// page is the tallest, and in the languages with long texts every wrapped line of it is a line of the scroll bar) less the card's
			// frame, and 3 px for the borders the scaling doesn't scale (a box this wide stuck out of its card at 150 %)
			int contentW = Math.Max(1, groupW - this.LogicalToDeviceUnits(24) - 3);
			foreach (CheckBox box in new[]
			{
				this.MinimizeInactiveClientsCheckBox, this.UseLazyMinimizeCheckBox, this.HideActiveClientThumbnailCheckBox, this.LockThumbnailLocationCheckbox,
				this.PriorityBoostEnabledCheckBox, this.PriorityBoostNextInCycleCheckBox,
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
