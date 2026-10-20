using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Cores…" window of the Characters page (settings GUI plan 10.11 P13, P14): Enforce Core Affinity, the default mask ("Cores
	// for characters without their own"; a character's own mask is in its "Other…" window) and, Advanced, "Run EVE-O itself at High
	// priority". All three are settings of the profile that were on the Windows and CPU page, with their keys and their save paths.
	// The window is made when the button is clicked and disposed when it closes (plan 9.2 rule 1), so it holds no state: the main
	// window keeps the values (MainForm.CoresWindow.cs) and the window shows them when it is made and while it is open; an edit goes
	// back through the same actions the page had.
	internal sealed class CoresForm : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly ToolTip _toolTip = new ToolTip();
		// Above zero while the controls are filled from the main window's values: their events then report nothing
		private int _filling;

		private CardControl _coresCard;
		private FlowLayoutPanel _coresContent;
		private CardControl _priorityCard;
		private FlowLayoutPanel _priorityContent;

		public CoresForm(MainForm owner)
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
			root.Controls.Add(this.BuildCoresCard());
			root.Controls.Add(this.BuildPriorityCard());
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.FitCoreMaskPicker(this.DefaultCoreAffinityPicker, 300);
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
		public CheckBox EveOPriorityHighCheckBox { get; private set; }
		public Button CloseButton { get; private set; }
		public CardControl CoresCard => this._coresCard;
		public CardControl PriorityCard => this._priorityCard;

		private Control BuildCoresCard()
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
				if (this._filling == 0)
				{
					this._owner.CoreAffinityEdited(this.CoreAffinityCheckBox.Checked);
				}
			};

			this.DefaultCoreAffinityLabel = new Label { Name = "DefaultCoreAffinityLabel", AutoSize = true, Margin = new Padding(0, 0, 0, this.U(4)) };
			this.DefaultCoreAffinityPicker = new CoreMaskPicker { Name = "DefaultCoreAffinityPicker", Margin = Padding.Empty };
			this.DefaultCoreAffinityPicker.Size = new Size(this.U(300), this.U(72));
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

			this._coresContent.Controls.Add(this.CoreAffinityCheckBox);
			this._coresContent.Controls.Add(this.DefaultCoreAffinityLabel);
			this._coresContent.Controls.Add(this.DefaultCoreAffinityPicker);
			this._coresContent.Controls.Add(this.CoresAllowedLabel);
			this._coresCard.Controls.Add(this._coresContent);
			return this._coresCard;
		}

		// The Advanced card
		private Control BuildPriorityCard()
		{
			this._priorityCard = new CardControl { Name = "CoresPriorityGroupBox", Margin = new Padding(0, 0, 0, this.U(8)), Visible = this._owner.ShowAdvancedOptions };
			this._priorityContent = new FlowLayoutPanel
			{
				Name = "CoresPriorityContent",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.EveOPriorityHighCheckBox = new CheckBox { Name = "EveOPriorityHighCheckBox", AutoSize = true, Margin = new Padding(0, this.U(2), 0, this.U(2)) };
			this.EveOPriorityHighCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.EveOPriorityHighEdited(this.EveOPriorityHighCheckBox.Checked);
				}
			};
			this._priorityContent.Controls.Add(this.EveOPriorityHighCheckBox);
			this._priorityCard.Controls.Add(this._priorityContent);
			return this._priorityCard;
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
				MinimumSize = new Size(this.U(84), this.U(26)),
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
			this._priorityCard.Text = this.T("CoresPriorityGroupBox", "EVE-O itself");
			this.CoreAffinityCheckBox.Text = this.T("CoreAffinityCheckBox", "Enforce Core Affinity");
			this.DefaultCoreAffinityLabel.Text = this.T("DefaultCoreAffinityLabel", "Cores for characters without their own");
			this.EveOPriorityHighCheckBox.Text = this.T("EveOPriorityHighCheckBox", "Run EVE-O itself at High priority");
			this.CloseButton.Text = CharacterImportPanel.ImportText("CloseButton", "Close");

			this._toolTip.SetToolTip(this.CoreAffinityCheckBox, this.T("CoreAffinityCheckBox.ToolTip",
				"Keeps every client on the cores chosen below, or on the cores set for that character in its Other… window. Default: Off"));
			string pickerTip = this.T("DefaultCoreAffinityPicker.ToolTip",
				"The cores a client without cores of its own may run on: all cores, or only the ones checked. Default: All cores");
			this._toolTip.SetToolTip(this.DefaultCoreAffinityLabel, pickerTip);
			this._toolTip.SetToolTip(this.DefaultCoreAffinityPicker, pickerTip);
			this._toolTip.SetToolTip(this.EveOPriorityHighCheckBox, this.T("EveOPriorityHighCheckBox.ToolTip",
				"EVE-O runs at High priority so its hotkeys and switches are never delayed by a busy CPU. Read when EVE-O starts. Default: On"));
		}

		// The cards as large as their content needs; again when the allowed-cores line shows or goes
		private void SizeCards()
		{
			SettingsPopup.SizeCardAround(this._coresCard, this._coresContent);
			SettingsPopup.SizeCardAround(this._priorityCard, this._priorityContent);
			int width = Math.Max(this._coresCard.Width, this._priorityCard.Width);
			this._coresCard.Width = width;
			this._priorityCard.Width = width;
		}

		// "Allows N of M cores" under the picker, while the mask leaves cores out
		private void ShowAllowed()
		{
			int total = this.DefaultCoreAffinityPicker.ProcessorCount;
			int allowed = CoreAffinityMask.AllowedCount(this.DefaultCoreAffinityPicker.Value, total);
			bool leavesOut = allowed < total;
			if (leavesOut)
			{
				this.CoresAllowedLabel.Text = string.Format(this.T("CoresAllowedLabel", "Allows {0} of {1} cores"), allowed, total);
			}

			this.CoresAllowedLabel.Visible = leavesOut;
			this.SizeCards();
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

				string mask = this._owner.DefaultCoreAffinity ?? string.Empty;
				if (this.DefaultCoreAffinityPicker.Value != mask)
				{
					this.DefaultCoreAffinityPicker.Value = mask;
				}

				if (this.EveOPriorityHighCheckBox.Checked != this._owner.EveOPriorityHigh)
				{
					this.EveOPriorityHighCheckBox.Checked = this._owner.EveOPriorityHigh;
				}

				this._priorityCard.Visible = this._owner.ShowAdvancedOptions;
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
