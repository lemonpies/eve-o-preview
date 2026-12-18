using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	partial class MainForm
	{
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				// The window torn down lays out no more: a page disposed leaves the page host, whose scroll bars then go, and the host's new size
				// would lay the window out again (the old pages scroll in the 802 x 498 host)
				this.SuspendLayout();
				this.DisposeChrome();
				if (this._pages != null)
				{
					foreach (UserControl page in this._pages)
					{
						page.Dispose();
					}
				}
				if (components != null)
				{
					components.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		/// <summary>s
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			components = new System.ComponentModel.Container();
			Panel GeneralSettingsPanel;
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
			NotifyIcon = new NotifyIcon(components);
			GeneralTabPage = new UserControl();
			GeneralSettingsPanel = new Panel();
			GeneralTabPage.SuspendLayout();
			GeneralSettingsPanel.SuspendLayout();
			SuspendLayout();
			// 
			// GeneralTabPage
			// 
			GeneralTabPage.AutoScaleMode = AutoScaleMode.Dpi;
			GeneralTabPage.AutoScaleDimensions = new SizeF(96F, 96F);
			GeneralTabPage.AutoScroll = false;
			GeneralTabPage.BackColor = SystemColors.Control;
			GeneralTabPage.Controls.Add(GeneralSettingsPanel);
			GeneralTabPage.Location = new Point(0, 0);
			GeneralTabPage.Margin = new Padding(0);
			GeneralTabPage.MinimumSize = new Size(515, 345);
			GeneralTabPage.Name = "GeneralTabPage";
			GeneralTabPage.Padding = new Padding(4);
			GeneralTabPage.Size = new Size(515, 345);
			GeneralTabPage.TabIndex = 0;
			GeneralTabPage.Text = "Setup";
			// 
			// GeneralSettingsPanel
			// 
			GeneralSettingsPanel.BorderStyle = BorderStyle.FixedSingle;
			GeneralSettingsPanel.Dock = DockStyle.Fill;
			GeneralSettingsPanel.Location = new Point(4, 4);
			GeneralSettingsPanel.Margin = new Padding(4);
			GeneralSettingsPanel.Name = "GeneralSettingsPanel";
			GeneralSettingsPanel.Size = new Size(503, 323);
			GeneralSettingsPanel.TabIndex = 18;
			// 
			// OutlineStyleCombo
			// 
			// 
			// NotifyIcon
			// 
			NotifyIcon.Icon = (Icon)resources.GetObject("NotifyIcon.Icon");
			NotifyIcon.Text = "EVE-O-Preview";
			NotifyIcon.MouseDoubleClick += RestoreMainForm_Handler;
			// 
			// MainForm
			// 
			AutoScaleMode = AutoScaleMode.Dpi;
			AutoScaleDimensions = new SizeF(96F, 96F);
			BackColor = SystemColors.Control;
			FormBorderStyle = FormBorderStyle.None;
			ClientSize = new Size(Ui.DefaultWindowWidth, Ui.DefaultWindowHeight);
			MinimumSize = SizeFromClientSize(new Size(Ui.MinimumWindowWidth, Ui.MinimumWindowHeight));
			Icon = (Icon)resources.GetObject("$this.Icon");
			Margin = new Padding(0);
			Name = "MainForm";
			Text = "EVE-O-Preview";
			TopMost = true;
			FormClosing += MainFormClosing_Handler;
			Load += MainFormResize_Handler;
			Resize += MainFormResize_Handler;
			GeneralTabPage.ResumeLayout(false);
			GeneralSettingsPanel.ResumeLayout(false);
			GeneralSettingsPanel.PerformLayout();
			ResumeLayout(false);

		}

		#endregion
		private NotifyIcon NotifyIcon;
		private UserControl GeneralTabPage;
	}
}
