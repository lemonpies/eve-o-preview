using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Setup by hand screen of the wizard: live list of recognized EVE windows or typing character names / window titles
	public sealed partial class WizardForm
	{
		private Label _setupByHandIntroLabel;
		private Label _liveClientsLabel;
		private Label _noClientsLabel;
		private Label _manualTypeLabel;
		private Label _manualHintLabel;
		private readonly List<string> _manualTitles = new List<string>();
		private readonly List<string> _liveClientTitles = new List<string>();
		private bool _setupByHandPrimed;

		public ListBox LiveClientsList { get; private set; }
		public TextBox ManualNameTextBox { get; private set; }
		public Button ManualAddButton { get; private set; }

		private void BuildSetupByHandScreen()
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.SetupByHand, "SetupByHandScreen");
			this._setupByHandIntroLabel = this.NewWrappingLabel("SetupByHandIntroLabel");

			this._liveClientsLabel = this.NewWrappingLabel("LiveClientsLabel");
			this._liveClientsLabel.Font = this._boldFont;
			this._liveClientsLabel.Margin = new Padding(0, 0, 0, 2);

			this.LiveClientsList = new ListBox
			{
				Name = "LiveClientsList",
				IntegralHeight = false,
				HorizontalScrollbar = true,
				Height = this.LogicalToDeviceUnits(120),
				Dock = DockStyle.Top,
				Margin = new Padding(0, 0, 0, 4)
			};

			this._noClientsLabel = this.NewWrappingLabel("NoClientsLabel");
			this._noClientsLabel.ForeColor = SystemColors.GrayText;

			this._manualTypeLabel = this.NewWrappingLabel("ManualTypeLabel");
			this._manualTypeLabel.Margin = new Padding(0, 6, 0, 2);

			FlowLayoutPanel typeRow = this.NewRow("ManualTypeRow");
			this.ManualNameTextBox = new TextBox
			{
				Name = "ManualNameTextBox",
				Width = this.LogicalToDeviceUnits(240),
				Margin = new Padding(0, 2, 8, 2)
			};
			this.ManualAddButton = this.NewButton("ManualAddButton");
			this.ManualAddButton.Margin = new Padding(0, 0, 0, 0);
			this.ManualAddButton.Click += (sender, e) => this.AddManualName();

			typeRow.Controls.Add(this.ManualNameTextBox);
			typeRow.Controls.Add(this.ManualAddButton);

			this._manualHintLabel = this.NewWrappingLabel("ManualHintLabel");
			this._manualHintLabel.ForeColor = SystemColors.GrayText;

			WizardForm.AddRow(screen, this._setupByHandIntroLabel);
			WizardForm.AddRow(screen, this._liveClientsLabel);
			WizardForm.AddRow(screen, this.LiveClientsList);
			WizardForm.AddRow(screen, this._noClientsLabel);
			WizardForm.AddRow(screen, this._manualTypeLabel);
			WizardForm.AddRow(screen, typeRow);
			WizardForm.AddRow(screen, this._manualHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("SetupByHandFill"), true);
		}

		private void PrimeSetupByHand()
		{
			if (this._setupByHandPrimed)
			{
				return;
			}

			this._setupByHandPrimed = true;
			IReadOnlyList<string> live = this.LiveClientsRequested?.Invoke();
			if (live != null)
			{
				this.UpdateLiveClients(live);
			}
		}

		public void UpdateLiveClients(IReadOnlyList<string> titles)
		{
			this._liveClientTitles.Clear();
			if (titles != null)
			{
				foreach (string title in titles)
				{
					if (!string.IsNullOrWhiteSpace(title) && !this._liveClientTitles.Contains(title, StringComparer.Ordinal))
					{
						this._liveClientTitles.Add(title);
					}
				}
			}

			this.RefreshSetupByHandList();
		}

		public void AddManualName()
		{
			string input = this.ManualNameTextBox?.Text?.Trim();
			if (string.IsNullOrEmpty(input))
			{
				return;
			}

			string cleanName = KnownCharacters.NameOfTitle(input) ?? input;
			string title = KnownCharacters.TitleOfName(cleanName);
			if (!this._manualTitles.Contains(title, StringComparer.Ordinal))
			{
				this._manualTitles.Add(title);
				if (this._standalone)
				{
					// The standalone screen puts the name on its list only: Finish adds the names, Cancel adds none
					this._stagedNames.Add(cleanName);
				}
				else
				{
					this.ManualCharacterAdded?.Invoke(cleanName);
				}
			}

			this.ManualNameTextBox.Text = string.Empty;
			this.RefreshSetupByHandList();
			this.ManualNameTextBox.Focus();
		}

		private void RefreshSetupByHandList()
		{
			if (this.LiveClientsList == null)
			{
				return;
			}

			this.LiveClientsList.BeginUpdate();
			this.LiveClientsList.Items.Clear();
			List<string> all = this._liveClientTitles.Concat(this._manualTitles).Distinct(StringComparer.Ordinal).ToList();
			foreach (string item in all)
			{
				this.LiveClientsList.Items.Add(item);
			}

			this.LiveClientsList.EndUpdate();
			if (this._noClientsLabel != null)
			{
				this._noClientsLabel.Visible = this.LiveClientsList.Items.Count == 0;
			}

			// The wizard offers the names on this list as a cycle group on its Cycle keys screen (and the Characters screen's footer counts
			// them). The standalone screen has no such screen, and a list made by hand must not make the Characters screen say that characters
			// were brought in. On the other ways the list is not the character list (the panel's Bring in or the Find way's own import
			// set the titles), so an opening or closing client must not overwrite them: only the flow and the texts are refreshed
			if (!this._standalone)
			{
				if (this.Way == WizardWay.SetupByHand)
				{
					this.ShowImported(all, this._manualTitles.Count);
				}
				else
				{
					this.RefreshFlow();
					this.RefreshScreenTexts();
				}
			}
		}
	}
}
