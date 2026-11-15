using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the Intel page, for intel things only: the Intel button card, and room under it for the Dotlan card. It is built in code in the shape
	// of the designer's pages (a page with a panel that fills it, the intro line on top, the cards under it), and like them only when it is
	// first shown. The update check and the name lookup stay where they are
	public partial class MainForm
	{
		internal const string IntelPage = "IntelTabPage";

		private UserControl _intelPage;
		private FlowLayoutPanel _intelCardsPanel;
		private bool _updatingIntelLayout;

		public Label IntelIntroLabel { get; private set; }

		private string IntelIntroText() => this.TabText(MainForm.IntelPage, "IntroLabel", "Lookups of what you copied in EVE, sent only when you click. Per profile.");

		// The page itself, empty until it is first shown (BuildPage)
		private void RegisterIntelPage()
		{
			if (this._intelPage == null)
			{
				this._intelPage = new UserControl
				{
					Name = MainForm.IntelPage,
					Text = "Intel",
					AutoScaleMode = AutoScaleMode.Dpi,
					AutoScaleDimensions = new SizeF(96F, 96F),
					AutoScroll = true,
					BackColor = SystemColors.Control,
					Location = new Point(0, 0),
					Margin = new Padding(0),
					MinimumSize = new Size(515, 345),
					Padding = new Padding(4),
					Size = new Size(515, 345)
				};
				this._intelPage.Resize += (s, e) => this.UpdateIntelLayout();
			}

			this.RegisterPage(this._intelPage, MainForm.IntelPage, "Intel");
		}

		private void InitIntelPage()
		{
			Panel intelPanel = new Panel
			{
				Name = "IntelSettingsPanel",
				Dock = DockStyle.Fill,
				Margin = new Padding(4)
			};
			intelPanel.Resize += (s, e) => this.UpdateIntelLayout();

			// --- Top Panel: Intro Line under Page Title (Rule 2), as on the Overlay page ---
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "IntelTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.IntelIntroLabel = new Label
			{
				Name = "IntelIntroLabel",
				Text = this.IntelIntroText(),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.IntelIntroLabel);

			// The cards, one under the other: the Intel button's now, 802's Dotlan card next
			this._intelCardsPanel = new FlowLayoutPanel
			{
				Name = "IntelCardsPanel",
				Dock = DockStyle.Top,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._intelCardsPanel.Controls.Add(this.BuildIntelButtonCard());
			// A text, a font or a scale that changes the card's lines changes its height: measured again then (UpdateIntelLayout)
			foreach (Control control in new Control[] { this.IntelButtonCheckBox, this.IntelButtonHintLabel, this.IntelButtonResetButton })
			{
				control.TextChanged += (s, e) => this.UpdateIntelLayout();
				control.FontChanged += (s, e) => this.UpdateIntelLayout();
			}

			this.IntelGroupBox.FontChanged += (s, e) => this.UpdateIntelLayout();
			this.IntelGroupBox.PaddingChanged += (s, e) => this.UpdateIntelLayout();

			intelPanel.Controls.Add(this._intelCardsPanel);
			intelPanel.Controls.Add(topPanel);
			topPanel.SendToBack();
			this._intelPage.Controls.Add(intelPanel);

			this.InitIntelButtonToolTips(FormToolTips.For(this));
			this.UpdateIntelLayout();
		}

		// A card as wide as a card's text may be (Ui.CardTextMaxWidth) plus its frame, narrower only when the page is: its box and its line
		// wrap inside it. Its height is measured as the two-column pages measure theirs (NaturalCardHeight): the group box's own auto-size
		// left the reset button past the card's bottom where its line wraps longer (de-DE at 100%, nl-NL at 150%; WindowWalkerTests)
		private void UpdateIntelLayout()
		{
			if (this._updatingIntelLayout || (this._intelCardsPanel == null) || (this.IntelGroupBox == null))
			{
				return;
			}

			this._updatingIntelLayout = true;
			try
			{
				int available = Math.Max(this.LogicalToDeviceUnits(240), this._intelCardsPanel.Parent.ClientSize.Width - this.LogicalToDeviceUnits(4));
				int groupW = Math.Min(available, this.CardTextMaxWidth + this.LogicalToDeviceUnits(16));
				int contentW = groupW - this.LogicalToDeviceUnits(16);

				this.UpdateMultilineCheckBox(this.IntelButtonCheckBox, contentW);
				this.UpdateHintLabel(this.IntelButtonHintLabel, contentW);
				int height = this.NaturalCardHeight(this.IntelGroupBox, groupW) - this.IntelGroupBox.Margin.Vertical;
				Size min = new Size(groupW, height);
				Size max = new Size(groupW, short.MaxValue);
				if (this.IntelGroupBox.MinimumSize != min)
				{
					this.IntelGroupBox.MinimumSize = min;
				}

				if (this.IntelGroupBox.MaximumSize != max)
				{
					this.IntelGroupBox.MaximumSize = max;
				}
			}
			finally
			{
				this._updatingIntelLayout = false;
			}
		}
	}
}
