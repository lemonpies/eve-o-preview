using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "General" page, part 1: the page itself (its intro line, the cards in two columns), its layout and its helpers. It holds
	// what is per profile and was spread over Start, Windows and CPU and Login screens before: the cards Switching and Performance
	// (MainForm.ProfileGeneral.Cards.cs), EVE windows (caption bar style, animation style) and, Advanced, Compatibility and timing
	// (MainForm.ProfileGeneral.Windows.cs). "Previews and layouts" is on the Previews page. The app-wide settings stay on Start; the
	// settings of the cores and of the login screens are in two windows, opened by a button of the Performance card ("CPU cores…") and
	// of the EVE windows card ("Login screens…"). Built when the page is first shown
	// (plan 9.2 rule 1)
	public partial class MainForm
	{
		internal const string ProfileGeneralTab = "ProfileGeneralTabPage";
		private const string ProfileGeneralKeyPrefix = ".ContentTabControl.ProfileGeneralTabPage.";

		private UserControl _profileGeneralPage;
		private Panel _profileGeneralPanel;
		private Panel _windowsStyleHost;
		private FlowLayoutPanel _profileGeneralTopPanel;
		private TableLayoutPanel _profileGeneralColumnsPanel;
		private ToolTip _profileGeneralToolTip;
		private bool _updatingProfileGeneralLayout;

		public UserControl ProfileGeneralTabPage => this._profileGeneralPage;
		public Label ProfileGeneralIntroLabel { get; private set; }

		internal string ProfileGeneralText(string keySuffix, string fallback)
		{
			return LocalizationExtensions.GetString($"{this.Name}{ProfileGeneralKeyPrefix}{keySuffix}", fallback);
		}

		private FlowLayoutPanel CreateRow()
		{
			return new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
		}

		private FlowLayoutPanel CreateColumnFlow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		private FlowLayoutPanel CreateGroupFlow()
		{
			return new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		private GroupBox CreateGroupBox(string name, string defaultTitle, Padding margin)
		{
			return new GroupBox
			{
				Name = name,
				Text = this.ProfileGeneralText(name, defaultTitle),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = margin
			};
		}

		private CheckBox CreateGeneralCheckBox(string name, string defaultText, Action<bool> raiseChanged)
		{
			CheckBox box = new CheckBox
			{
				Name = name,
				Text = this.ProfileGeneralText(name, defaultText),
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

		private void InitProfileGeneralPage()
		{
			this._profileGeneralPage = new UserControl
			{
				Name = ProfileGeneralTab,
				Text = "General",
				AutoScaleMode = AutoScaleMode.Dpi,
				AutoScaleDimensions = new SizeF(96F, 96F),
				AutoScroll = false,
				Margin = new Padding(0),
				Padding = new Padding(4),
				MinimumSize = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345)),
				Size = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345))
			};

			this._profileGeneralPanel = new Panel
			{
				Name = "ProfileGeneralSettingsPanel",
				Dock = DockStyle.Fill,
				BorderStyle = BorderStyle.None,
				AutoScroll = false
			};
			this._profileGeneralPage.Controls.Add(this._profileGeneralPanel);
			this._profileGeneralPanel.SuspendLayout();

			// --- Top panel: the intro line under the page title ---
			this._profileGeneralTopPanel = new FlowLayoutPanel
			{
				Name = "ProfileGeneralTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};
			this.ProfileGeneralIntroLabel = new Label
			{
				Name = "IntroLabel",
				Text = this.ProfileGeneralText("IntroLabel", "Client switching, CPU use and window handling. Per profile."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._profileGeneralTopPanel.Controls.Add(this.ProfileGeneralIntroLabel);

			// --- Columns panel (left and right) ---
			this._profileGeneralColumnsPanel = new TableLayoutPanel
			{
				Name = "ProfileGeneralColumnsPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._profileGeneralColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._profileGeneralColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._profileGeneralColumnsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			FlowLayoutPanel leftFlow = this.CreateColumnFlow("ProfileGeneralLeftFlowPanel");
			FlowLayoutPanel rightFlow = this.CreateColumnFlow("ProfileGeneralRightFlowPanel");

			// The EVE windows card (full width: both settings are rule 11 grids of three choices)
			this.BuildEveWindowsCard();
			this.BuildSwitchingCard(leftFlow);
			this.BuildPerformanceCard(rightFlow);
			this.BuildCompatibilityCard(leftFlow);
			this.BuildGlobalHotkeysCard(rightFlow);

			this.BuildShowAdvancedLine(leftFlow);
			this._profileGeneralColumnsPanel.Controls.Add(leftFlow, 0, 0);
			this._profileGeneralColumnsPanel.Controls.Add(rightFlow, 1, 0);
			this._profileGeneralColumnsPanel.Padding = new Padding(0, this.LogicalToDeviceUnits(4), 0, 0);

			// a docked card ignores its margin, so the EVE windows card lies in a host that keeps it where the cards of the columns are
			// (their margin from the page's edge, Ui.PageContentInset)
			this._windowsStyleHost = new Panel
			{
				Name = "WindowsStyleHost",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(this.LogicalToDeviceUnits(Ui.PageContentInset), 0, 0, 0),
				Margin = new Padding(0)
			};
			this._windowsStyleHost.Controls.Add(this.WindowsStyleGroupBox);

			this._profileGeneralPanel.Controls.Add(this._profileGeneralColumnsPanel);
			this._profileGeneralPanel.Controls.Add(this._windowsStyleHost);
			this._profileGeneralPanel.Controls.Add(this._profileGeneralTopPanel);
			// Top panel docks first (SendToBack), then the full-width EVE windows card, then the columns panel below it
			this._profileGeneralTopPanel.SendToBack();
			this._windowsStyleHost.BringToFront();
			this._profileGeneralColumnsPanel.BringToFront();

			this.InitProfileGeneralToolTips();
			this.CompatibilityGroupBox.Visible = false;
			this.UpdateKeepStackOrderVisible();

			this._profileGeneralPanel.Resize += (s, e) => this.UpdateProfileGeneralLayout();

			this._profileGeneralPanel.ResumeLayout(true);
		}

		private void InitProfileGeneralToolTips()
		{
			// Also called when the language changes; nothing to do before the page is built
			if (this.CaptionBarStylePanel == null)
			{
				return;
			}

			this._profileGeneralToolTip ??= FormToolTips.For(this);
			this.SetSwitchingToolTips();
			this.SetEveWindowsToolTips();
			this.SetCompatibilityToolTips();
			this.SetPerformanceToolTips();
			this.SetGlobalHotkeysToolTips();
			this.SetGeneralWindowButtonTexts();
			this._profileGeneralToolTip.SetToolTip(this.ProfileGeneralShowAdvancedCheckBox, this.ProfileGeneralText(
				"ProfileGeneralShowAdvancedCheckBox.ToolTip", "Hide advanced settings across all pages"));
		}

		private void RegisterProfileGeneralPage()
		{
			this._profileGeneralPage ??= new UserControl { Name = ProfileGeneralTab };
			this.RegisterPage(this._profileGeneralPage, ProfileGeneralTab, "General");
		}

		public void UpdateProfileGeneralAdvancedOptions()
		{
			if (this.CompatibilityGroupBox != null)
			{
				this.CompatibilityGroupBox.Visible = this.ShowAdvancedOptions;
			}

			this.UpdateProfileGeneralLayout();
		}

		// The cards the page lays out: the Compatibility card only counts while the Advanced options are shown
		private IEnumerable<Control> GeneralPlacedCards()
		{
			yield return this.WindowsStyleGroupBox;
			yield return this.SwitchingGroupBox;
			yield return this.PerformanceGroupBox;
			if (this.ShowAdvancedOptions)
			{
				yield return this.CompatibilityGroupBox;
			}

			yield return this.GlobalHotkeysGroupBox;
			yield return this.ProfileGeneralShowAdvancedCheckBox;
		}

		public void UpdateProfileGeneralLayout()
		{
			if (this.BatchingPageLayout)
			{
				return;
			}

			if (this._updatingProfileGeneralLayout || this._profileGeneralPage == null || this._profileGeneralColumnsPanel == null)
			{
				return;
			}

			this._updatingProfileGeneralLayout = true;
			// What the page asked before this pass: a nested pass (the fits in Cards.cs) writes the new minimum itself, so the host is
			// told by comparing with this value in the outermost pass, not with what the nested pass left
			Size minBeforePass = this._profileGeneralPage.MinimumSize;
			try
			{
				int totalW = Math.Max(this.LogicalToDeviceUnits(495), this.GeneralPanelWidth());
				int colGap = this.LogicalToDeviceUnits(4);
				int colW = Math.Max(this.LogicalToDeviceUnits(240), (totalW - colGap) / 2);
				int groupW = colW - this.LogicalToDeviceUnits(4);

				SuspendRecursiveLayout(this._profileGeneralColumnsPanel);
				this._profileGeneralPanel.SuspendLayout();
				try
				{
					this.CompatibilityGroupBox.Visible = this.ShowAdvancedOptions;
					this.UpdateCardsLayout(groupW);

					// The hint wraps inside the group instead of widening it
					Size hintMax = new Size(Math.Max(1, Math.Min(groupW - this.LogicalToDeviceUnits(24), this.CardTextMaxWidth)), 0);
					if (this.CompatibilityRestartHintLabel.MaximumSize != hintMax)
					{
						this.CompatibilityRestartHintLabel.MaximumSize = hintMax;
					}

					// The EVE windows card is docked on top of the page: its width is limited to its content, so it stays at the left. Its
					// two rows of choices stand beside their labels, or under them when the texts are too long for the page's width
					int windowsRoom = totalW - this._windowsStyleHost.Padding.Horizontal;
					this.SqueezeWindowsChoices(windowsRoom);
					this.FitWindowsChoiceGrid(windowsRoom);
					int windowsW = this.NaturalCardWidth(this.WindowsStyleGroupBox, windowsRoom);
					this.WindowsStyleGroupBox.MinimumSize = new Size(windowsW, 0);
					this.WindowsStyleGroupBox.MaximumSize = new Size(windowsW, 0);

					// Narrow cards, each into the shorter column
					List<Control> shownCards = new List<Control> { this.SwitchingGroupBox, this.PerformanceGroupBox };
					if (this.ShowAdvancedOptions)
					{
						shownCards.Add(this.CompatibilityGroupBox);
					}
					shownCards.Add(this.GlobalHotkeysGroupBox);
					shownCards.Add(this.ProfileGeneralShowAdvancedCheckBox);
					this.FitAndBalanceCards(this._profileGeneralColumnsPanel, groupW, shownCards, this._generalBestSplit, this.ShowAdvancedOptions ? null : this.CompatibilityGroupBox);
					this.WrapStackedGlobalHotkeyLabels();
				}
				finally
				{
					ResumeRecursiveLayout(this._profileGeneralColumnsPanel);
					this._profileGeneralPanel.ResumeLayout(false);
					this._profileGeneralPanel.PerformLayout();
				}

				int baseMinW = this.LogicalToDeviceUnits(495);
				int baseMinH = this.LogicalToDeviceUnits(345);

				// The cards the layout just placed, never Visible (an unshown form reports false for every control): the page asks for
				// the lowest card bottom, so the host scrolls instead of clipping what the columns grew past the panel
				int maxBottom = 0;
				foreach (Control card in this.GeneralPlacedCards())
				{
					maxBottom = Math.Max(maxBottom, GetControlBottomIn(card, this._profileGeneralPanel));
				}

				int requiredPageHeight = maxBottom + this.LogicalToDeviceUnits(Ui.PagePadding) + this._profileGeneralPage.Padding.Vertical;
				if (!this._generalBestSplit && !this._generalSplitTried && requiredPageHeight > this._pageHost.Height)
				{
					requiredPageHeight = this.FitGeneralPageToHost(requiredPageHeight);
				}

				if (!this._generalBestSplit && !this._generalSplitTried && !this._generalBesideBar && requiredPageHeight > this._pageHost.Height)
				{
					requiredPageHeight = this.FitGeneralPageBesideTheScrollBar();
				}

				Size newMinSize = new Size(baseMinW, Math.Max(baseMinH, requiredPageHeight));
				this._profileGeneralPage.MinimumSize = newMinSize;
				if (minBeforePass != newMinSize)
				{
					// The host sizes the page in front and decides its scroll bar from this minimum: when what the page asks changes without
					// the host being resized (a language change), it is told, so a bar the old minimum asked for goes away with it
					if (!this._generalBestSplit && !this._generalSplitTried && !this._generalBesideBar
						&& this._pageHost.Controls.Count > 0 && this._pageHost.Controls[0] == this._profileGeneralPage)
					{
						this.UpdatePageHostLayout();
					}
				}
			}
			finally
			{
				this._updatingProfileGeneralLayout = false;
			}
		}
	}
}
