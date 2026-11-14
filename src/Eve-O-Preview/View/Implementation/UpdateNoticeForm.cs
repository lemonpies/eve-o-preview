using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The start's update notice: a window of EVE-O's own, shown without an owner and not modal, so nothing of the start waits for
	// it, and not kept on top. Open the download page, Later and Skip this version each close it; the close box is Later. The choice
	// is reported once
	internal sealed class UpdateNoticeForm : DialogBase
	{
		private readonly Action<UpdateNoticeChoice> _chosen;
		private bool _reported;

		public UpdateNoticeForm(string name, string why, Action<UpdateNoticeChoice> chosen)
		{
			// DialogBase's constructor suspended the layout
			this._chosen = chosen;
			this.Name = "UpdateNoticeForm";
			this.StartPosition = FormStartPosition.CenterScreen;
			this.ShowInTaskbar = true;
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.LogicalToDeviceUnits(12));
			this.Text = UpdateNoticeForm.T("Title", "A newer version of EVE-O");

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "UpdateNoticeRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = Padding.Empty
			};

			const string template = "A newer version of EVE-O Preview is out: {0}";
			this.MessageLabel = new Label
			{
				Name = "UpdateNoticeMessageLabel",
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(6)),
				Text = LocalizationExtensions.Format(UpdateNoticeForm.T("Message", template), template, name)
			};
			this.WhyLabel = new Label
			{
				Name = "UpdateNoticeWhyLabel",
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(6)),
				Text = why ?? string.Empty,
				Visible = !string.IsNullOrEmpty(why)
			};
			Label hint = new Label
			{
				Name = "UpdateNoticeHintLabel",
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(12)),
				Text = UpdateNoticeForm.T("Hint", "Shown only in the first seconds after EVE-O starts. The check can be turned off in the Preferences and look window.")
			};

			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				Name = "UpdateNoticeButtons",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = Padding.Empty
			};
			this.OpenButton = this.NewButton("UpdateNoticeOpenButton", UpdateNoticeForm.T("OpenButton", "Open the download page"), UpdateNoticeChoice.Open);
			this.LaterButton = this.NewButton("UpdateNoticeLaterButton", UpdateNoticeForm.T("LaterButton", "Later"), UpdateNoticeChoice.Later);
			this.SkipButton = this.NewButton("UpdateNoticeSkipButton", UpdateNoticeForm.T("SkipButton", "Skip this version"), UpdateNoticeChoice.Skip);
			buttons.Controls.Add(this.OpenButton);
			buttons.Controls.Add(this.LaterButton);
			buttons.Controls.Add(this.SkipButton);

			root.Controls.Add(this.MessageLabel);
			root.Controls.Add(this.WhyLabel);
			root.Controls.Add(hint);
			root.Controls.Add(buttons);
			this.Controls.Add(root);
			this.AcceptButton = this.OpenButton;
			this.CancelButton = this.LaterButton;
			this.ResumeLayout(true);
		}

		public Label MessageLabel { get; }
		public Label WhyLabel { get; }
		public Button OpenButton { get; }
		public Button LaterButton { get; }
		public Button SkipButton { get; }

		private static string T(string key, string fallback)
		{
			return LocalizationExtensions.GetString("UpdateNotice." + key, fallback);
		}

		private Button NewButton(string name, string text, UpdateNoticeChoice choice)
		{
			Button button = new Button
			{
				Name = name,
				Text = text,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 0, this.LogicalToDeviceUnits(8), 0)
			};
			button.Click += (sender, e) =>
			{
				this.Report(choice);
				this.Close();
			};
			return button;
		}

		// A button's choice, or Later for the close box and Esc; only the first counts
		internal void Report(UpdateNoticeChoice choice)
		{
			if (this._reported)
			{
				return;
			}

			this._reported = true;
			this._chosen?.Invoke(choice);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			this.Report(UpdateNoticeChoice.Later);
			base.OnFormClosed(e);
		}
	}
}
