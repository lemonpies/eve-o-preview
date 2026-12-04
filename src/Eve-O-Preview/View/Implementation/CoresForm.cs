using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Cores…" window of the Characters page (settings GUI plan 10.11 P13, P14): Enforce Core Affinity, the default mask ("Cores for
	// characters without their own"; a character's own mask is in its "Other…" window), two settings of the profile that were on the Windows
	// and CPU page, with their keys and their save paths. The window is made when the button is clicked and disposed when it closes (plan
	// 9.2 rule 1), so it holds no state: the main window keeps the values (MainForm.CoresWindow.cs) and the window shows them when it is
	// made and while it is open; an edit goes back through the same actions the page had.
	internal sealed class CoresForm : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
		// Above zero while the controls are filled from the main window's values: their events then report nothing
		private int _filling;

		private CardControl _coresCard;
		private FlowLayoutPanel _coresContent;
		// The PC's logical cores (or the test seam's), before the cap CoreAffinityMask.MAX_CORES
		private int _countedCores;
		private bool _layingOutCards;

		public CoresForm(MainForm owner)
			: this(owner, 0)
		{
		}

		public CoresForm(MainForm owner, int processorCount)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._filling = 1;
			this.Name = "CoresForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "CoresRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this.BuildCoresCard(processorCount));
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.FitCoreMaskPicker(this.DefaultCoreAffinityPicker, 300, maxVisibleRows: 6);
			this.CoresLimitLabel.MaximumSize = new Size(this.DefaultCoreAffinityPicker.GetPreferredSize(Size.Empty).Width, 0);
			// No height cap (R4): the button is as high as its font needs
			this.CloseButton.MinimumSize = new Size(this.U(84), Math.Max(this.U(26), this.Font.Height + this.U(10)));
			this.SizeCards();
			this.ResumeLayout(true);
			this.PerformLayout();
			this._filling = 0;
			this.Fill();
		}

		public CheckBox CoreAffinityCheckBox { get; private set; }
		public Label DefaultCoreAffinityLabel { get; private set; }
		public CoreMaskPicker DefaultCoreAffinityPicker { get; private set; }
		public Label CoresAllowedLabel { get; private set; }
		public Label CoresLimitLabel { get; private set; }
		public Button CloseButton { get; private set; }
		public CardControl CoresCard => this._coresCard;

		private Control BuildCoresCard(int processorCount)
		{
			this._coresCard = new CardControl { Name = "CoresGroupBox", Margin = new Padding(0, 0, 0, this.U(8)) };
			this._coresContent = new FlowLayoutPanel
			{
				Name = "CoresContent",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this.CoreAffinityCheckBox = new CheckBox { Name = "CoreAffinityCheckBox", AutoSize = true, Margin = new Padding(0, this.U(2), 0, this.U(8)) };
			this.CoreAffinityCheckBox.CheckedChanged += (sender, e) =>
			{
				this.UpdatePickerEnabled();
				if (this._filling == 0)
				{
					this._owner.CoreAffinityEdited(this.CoreAffinityCheckBox.Checked);
				}
			};

			this.DefaultCoreAffinityLabel = new Label { Name = "DefaultCoreAffinityLabel", AutoSize = true, Margin = new Padding(0, 0, 0, this.U(4)) };
			// A mask names at most CoreAffinityMask.MAX_CORES cores: on a PC with more, only the first ones are offered, and a
			// line says so
			this._countedCores = (processorCount > 0) ? processorCount : Environment.ProcessorCount;
			this.DefaultCoreAffinityPicker = new CoreMaskPicker(CoreAffinityMask.UsableCores(this._countedCores)) { Name = "DefaultCoreAffinityPicker", Margin = Padding.Empty };
			this.DefaultCoreAffinityPicker.ValueChanged += (sender, e) =>
			{
				if (this._filling > 0)
				{
					return;
				}

				// No shown core ticked (by unticking "All cores" or the last ticked core) means "All cores" again: an all-zero mask is
				// not a mask (CoreAffinityMask reads it as all cores, and ThumbnailManager logs an error line for each client), so it
				// is not saved
				if (!this.DefaultCoreAffinityPicker.CoreCheckBoxes.Any(box => box.Checked))
				{
					this.DefaultCoreAffinityPicker.Value = string.Empty;
				}

				this.ShowAllowed();
				this._owner.DefaultCoreAffinityEdited(this.DefaultCoreAffinityPicker.Value);
			};

			// "Allows 4 of 16 cores", shown while the default mask leaves cores out, so a mask such as 11001100 is visible
			this.CoresAllowedLabel = new Label
			{
				Name = "CoresAllowedLabel",
				AutoSize = true,
				Visible = false,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(0, this.U(4), 0, 0)
			};

			// "This PC has 96 cores: only the first 64 can be chosen", shown only on such a PC
			this.CoresLimitLabel = new Label
			{
				Name = "CoresLimitLabel",
				AutoSize = true,
				Visible = this._countedCores > CoreAffinityMask.MAX_CORES,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(0, this.U(4), 0, 0)
			};

			this._coresContent.Controls.Add(this.CoreAffinityCheckBox);
			this._coresContent.Controls.Add(this.DefaultCoreAffinityLabel);
			this._coresContent.Controls.Add(this.DefaultCoreAffinityPicker);
			this._coresContent.Controls.Add(this.CoresAllowedLabel);
			this._coresContent.Controls.Add(this.CoresLimitLabel);
			this._coresCard.Controls.Add(this._coresContent);
			return this._coresCard;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "CoresButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "CoresCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), 0),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		private string T(string key, string fallback)
		{
			return this._owner.CharactersText(key, fallback);
		}

		// The texts of the window in the language of the settings window, and the tooltips (each ends in "Default: ...")
		private void ApplyTexts()
		{
			this.Text = this.T("CoresTitle", "Cores");
			this._coresCard.Text = this.T("CoresGroupBox", "Core affinity");
			this.CoreAffinityCheckBox.Text = this.T("CoreAffinityCheckBox", "Enforce core affinity");
			this.DefaultCoreAffinityLabel.Text = this.T("DefaultCoreAffinityLabel", "Cores for characters without their own");
			this.CoresLimitLabel.Text = LocalizationExtensions.Format(this.T("CoresLimitLabel", "This PC has {0} cores: only the first {1} can be chosen"),
				"This PC has {0} cores: only the first {1} can be chosen", this._countedCores, CoreAffinityMask.MAX_CORES);
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");

			this._toolTip.SetToolTip(this.CoreAffinityCheckBox, this.T("CoreAffinityCheckBox.ToolTip",
				"Keeps every client on the default cores chosen below, or on the cores set for that client. Default: Off"));
			string pickerTip = this.T("DefaultCoreAffinityPicker.ToolTip",
				"The cores a client without cores of its own may run on: all cores, or only the ones checked. Default: All cores");
			this._toolTip.SetToolTip(this.DefaultCoreAffinityLabel, pickerTip);
			this._toolTip.SetToolTip(this.DefaultCoreAffinityPicker, pickerTip);
		}

		// The cards as large as their content needs; again when the allowed-cores line shows or goes
		private void SizeCards()
		{
			SettingsPopup.SizeCardAround(this._coresCard, this._coresContent);
		}

		// Keep the self-sizing picker, limit label and card synced to current contents on every layout pass, so any scaling pass
		// (whether through Form.Scale or child scaling) leaves the card and dialog single-scaled
		protected override void OnLayout(LayoutEventArgs levent)
		{
			if (!this._layingOutCards && this.DefaultCoreAffinityPicker != null && this._coresCard != null && this._coresContent != null)
			{
				this._layingOutCards = true;
				try
				{
					this.DefaultCoreAffinityPicker.PerformLayout();
					Size limitMax = new Size(this.DefaultCoreAffinityPicker.Width, 0);
					if (this.CoresLimitLabel.MaximumSize != limitMax)
					{
						this.CoresLimitLabel.MaximumSize = limitMax;
					}

					this._coresContent.PerformLayout();
					this.SizeCards();
				}
				finally
				{
					this._layingOutCards = false;
				}
			}

			base.OnLayout(levent);
		}

		// "Allows N of M cores" under the picker, while the mask leaves cores out
		private void ShowAllowed()
		{
			int total = this.DefaultCoreAffinityPicker.ProcessorCount;
			int allowed = CoreAffinityMask.AllowedCount(this.DefaultCoreAffinityPicker.Value, total);
			bool leavesOut = allowed < total;
			if (leavesOut)
			{
				this.CoresAllowedLabel.Text = LocalizationExtensions.Format(this.T("CoresAllowedLabel", "Allows {0} of {1} cores"), "Allows {0} of {1} cores", allowed, total);
			}

			this.CoresAllowedLabel.Visible = leavesOut;
			this.SizeCards();
		}

		private void UpdatePickerEnabled()
		{
			bool enabled = this.CoreAffinityCheckBox.Checked;
			this.DefaultCoreAffinityLabel.Enabled = enabled;
			this.DefaultCoreAffinityPicker.Enabled = enabled;
		}

		// The main window's values into the controls; nothing is reported while it does. A control is set only when it differs
		private void Fill()
		{
			this._filling++;
			try
			{
				if (this.CoreAffinityCheckBox.Checked != this._owner.CoreAffinity)
				{
					this.CoreAffinityCheckBox.Checked = this._owner.CoreAffinity;
				}

				this.UpdatePickerEnabled();

				string mask = this._owner.DefaultCoreAffinity ?? string.Empty;
				if (this.DefaultCoreAffinityPicker.Value != mask)
				{
					this.DefaultCoreAffinityPicker.Value = mask;
				}

				this.ShowAllowed();
			}
			finally
			{
				this._filling--;
			}
		}

		// The presenter pushed the profile's values (a profile was switched to, or the file was reloaded)
		internal void ShowValues()
		{
			this.Fill();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
