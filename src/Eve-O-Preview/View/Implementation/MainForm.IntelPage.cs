using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the Intel page, for intel things only: the Intel button card, and under it the Dotlan button card (MainForm.Dotlan.cs). It is built in code in the
	// shape of the designer's pages (a page with a panel that fills it, the intro line on top, the cards under it), and like them only when it is first
	// shown. The update check and the name lookup stay where they are
	public partial class MainForm
	{
		internal const string IntelPage = "IntelTabPage";

		private UserControl _intelPage;
		private FlowLayoutPanel _intelCardsPanel;
		private bool _updatingIntelLayout;

		public Label IntelIntroLabel { get; private set; }

		private string IntelIntroText() => this.TabText(MainForm.IntelPage, "IntroLabel", "Lookups of what you copy in EVE, and Dotlan for the system you are in. Per profile.");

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

			// The cards, one under the other: the Intel button's, then the Dotlan button's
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
			this._intelCardsPanel.Controls.Add(this.BuildDotlanButtonCard());
			// A text, a font or a scale that changes the cards' lines changes their height: measured again then (UpdateIntelLayout)
			foreach (Control control in new Control[]
			{
				this.IntelButtonCheckBox, this.IntelButtonHideCheckBox, this.IntelClipboardHotkeyLabel, this.IntelButtonHintLabel, this.IntelButtonResetButton,
				this.DotlanButtonCheckBox, this.DotlanButtonHideCheckBox, this.DotlanPageLabel, this.DotlanButtonHintLabel, this.DotlanButtonResetButton
			})
			{
				control.TextChanged += (s, e) => this.UpdateIntelLayout();
				control.FontChanged += (s, e) => this.UpdateIntelLayout();
			}

			foreach (GroupBox card in new[] { this.IntelGroupBox, this.DotlanGroupBox })
			{
				card.FontChanged += (s, e) => this.UpdateIntelLayout();
				card.PaddingChanged += (s, e) => this.UpdateIntelLayout();
				// A scale change scales a card's size limits after its fonts: the card scaled last was left half again as wide as the
				// other (SettingsWindowTests.EveryPage_TheCardsOfAColumn_AreOneWidth, 150%), so a card that changes size is fitted again
				card.SizeChanged += (s, e) => this.UpdateIntelLayout();
			}

			intelPanel.Controls.Add(this._intelCardsPanel);
			intelPanel.Controls.Add(topPanel);
			topPanel.SendToBack();
			this._intelPage.Controls.Add(intelPanel);

			ToolTip toolTip = FormToolTips.For(this);
			this.InitIntelButtonToolTips(toolTip);
			this.InitDotlanButtonToolTips(toolTip);
			this.UpdateIntelLayout();
		}

		// A card as wide as a card's text may be (Ui.CardTextMaxWidth) plus its frame, narrower only when the page is: its box and its line
		// wrap inside it. Its height is measured as the two-column pages measure theirs (NaturalCardHeight): the group box's own auto-size
		// left the reset button past the card's bottom where its line wraps longer (de-DE at 100%, nl-NL at 150%; WindowWalkerTests)
		private void UpdateIntelLayout()
		{
			if (this._updatingIntelLayout || (this._intelCardsPanel == null) || (this.IntelGroupBox == null) || (this.DotlanGroupBox == null) || (this._dotlanPageRow == null)
				|| (this._intelKeyRow == null))
			{
				return;
			}

			this._updatingIntelLayout = true;
			try
			{
				int available = Math.Max(this.LogicalToDeviceUnits(240), this._intelCardsPanel.Parent.ClientSize.Width - this.LogicalToDeviceUnits(4));
				int groupW = Math.Min(available, this.CardTextMaxWidth + this.LogicalToDeviceUnits(16));

				this.UpdateMultilineCheckBox(this.IntelButtonCheckBox, this.IntelCardLineWidth(this.IntelGroupBox, groupW, this.IntelButtonCheckBox));
				this.UpdateMultilineCheckBox(this.IntelButtonHideCheckBox, this.IntelCardLineWidth(this.IntelGroupBox, groupW, this.IntelButtonHideCheckBox));
				this.FitIntelKeyRow(this.IntelCardLineWidth(this.IntelGroupBox, groupW, this._intelKeyRow));
				this.UpdateHintLabel(this.IntelButtonHintLabel, this.IntelCardLineWidth(this.IntelGroupBox, groupW, this.IntelButtonHintLabel));
				this.UpdateMultilineCheckBox(this.DotlanButtonCheckBox, this.IntelCardLineWidth(this.DotlanGroupBox, groupW, this.DotlanButtonCheckBox));
				this.UpdateMultilineCheckBox(this.DotlanButtonHideCheckBox, this.IntelCardLineWidth(this.DotlanGroupBox, groupW, this.DotlanButtonHideCheckBox));
				this.FitDotlanPageRow(this.IntelCardLineWidth(this.DotlanGroupBox, groupW, this._dotlanPageRow));
				this.UpdateHintLabel(this.DotlanButtonHintLabel, this.IntelCardLineWidth(this.DotlanGroupBox, groupW, this.DotlanButtonHintLabel));
				this.FitIntelCard(this.IntelGroupBox, groupW);
				this.FitIntelCard(this.DotlanGroupBox, groupW);
			}
			finally
			{
				this._updatingIntelLayout = false;
			}
		}

		// How wide a line of a card the width given may be: inside the card's frame (its padding and border as they are scaled now) and the
		// line's own margins, and never wider than a card's text may be. A fixed 16 px frame left the Dotlan card's hint 10 px past the card's
		// inner edge once a scale had grown the padding (sv-SE at 150%; WindowWalkerTests)
		private int IntelCardLineWidth(GroupBox card, int groupW, Control line)
		{
			int frame = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			return Math.Max(1, Math.Min(this.CardTextMaxWidth, groupW - frame - line.Margin.Horizontal));
		}

		// One card of the page at the width given and at the height its lines need
		private void FitIntelCard(GroupBox card, int groupW)
		{
			int height = this.NaturalCardHeight(card, groupW) - card.Margin.Vertical;
			Size min = new Size(groupW, height);
			Size max = new Size(groupW, short.MaxValue);
			if (card.MinimumSize != min)
			{
				card.MinimumSize = min;
			}

			if (card.MaximumSize != max)
			{
				card.MaximumSize = max;
			}
		}
	}
}
