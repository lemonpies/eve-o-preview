using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview
{
	// The message of a second start (SecondStart): "EVE-O Preview is already running", the running copy's version and folder when
	// it told them, and two buttons: Show it (the running copy comes to the front) and Close (nothing changes). A small window of
	// the second process, which ends when it closes; nothing of the running copy is touched before Show it is chosen.
	internal sealed class SecondStartDialog : Form
	{
		internal const string HeadlineLabelName = "HeadlineLabel";
		internal const string DetailsLabelName = "DetailsLabel";
		internal const string ShowButtonName = "ShowButton";
		internal const string CloseButtonName = "CloseButton";

		// The width the text wraps at, before the window's scaling
		private const int TextWidth = 420;

		private readonly Font _headlineFont;

		internal SecondStartDialog(SecondStartPrompt prompt)
		{
			this.Text = prompt.Title;
			this.FormBorderStyle = FormBorderStyle.FixedDialog;
			this.StartPosition = FormStartPosition.CenterScreen;
			this.MinimizeBox = false;
			this.MaximizeBox = false;
			// A window of a process nobody else knows: in the taskbar and on top, so the player who just started EVE-O Preview finds it
			this.ShowInTaskbar = true;
			this.TopMost = true;
			this.AutoScaleMode = AutoScaleMode.Dpi;
			this.AutoScaleDimensions = new SizeF(96F, 96F);
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(16);

			TableLayoutPanel layout = new TableLayoutPanel
			{
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 1,
				Dock = DockStyle.Fill
			};
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

			this._headlineFont = new Font(this.Font, FontStyle.Bold);
			layout.Controls.Add(SecondStartDialog.MakeLabel(SecondStartDialog.HeadlineLabelName, prompt.Headline, this._headlineFont, new Padding(0, 0, 0, 8)));
			if (!string.IsNullOrEmpty(prompt.Details))
			{
				layout.Controls.Add(SecondStartDialog.MakeLabel(SecondStartDialog.DetailsLabelName, prompt.Details, this.Font, new Padding(0, 0, 0, 8)));
			}

			Button showButton = SecondStartDialog.MakeButton(SecondStartDialog.ShowButtonName, prompt.ShowButtonText, DialogResult.Yes);
			Button closeButton = SecondStartDialog.MakeButton(SecondStartDialog.CloseButtonName, prompt.CloseButtonText, DialogResult.Cancel);

			// Right to left: the button added first is the one at the right edge
			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				Anchor = AnchorStyles.Right,
				Margin = new Padding(0, 8, 0, 0)
			};
			buttons.Controls.Add(closeButton);
			buttons.Controls.Add(showButton);
			layout.Controls.Add(buttons);

			this.Controls.Add(layout);
			this.AcceptButton = showButton;
			this.CancelButton = closeButton;

			try
			{
				this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch (Exception)
			{
				// Protects against the exe's icon not being readable (ArgumentException, IOException, or no exe path in a test host): the
				// window then has the default icon, which is all the icon is for
			}
		}

		// The text of a label never reads a '&' as the mark of a shortcut key (a folder may have one in its name) and wraps at TextWidth
		private static Label MakeLabel(string name, string text, Font font, Padding margin)
		{
			return new Label
			{
				Name = name,
				Text = text,
				Font = font,
				AutoSize = true,
				MaximumSize = new Size(SecondStartDialog.TextWidth, 0),
				UseMnemonic = false,
				Margin = margin
			};
		}

		private static Button MakeButton(string name, string text, DialogResult result)
		{
			return new Button
			{
				Name = name,
				Text = text,
				DialogResult = result,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(88, 28),
				UseVisualStyleBackColor = true
			};
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._headlineFont.Dispose();
			}

			base.Dispose(disposing);
		}

		// Shows the message and returns whether Show it was chosen. Closing the window by its close box or Esc counts as Close.
		internal static bool Ask(SecondStartPrompt prompt)
		{
			// The second start is a process of its own that has shown no window yet: the set-up of Program.InitializeWinForms
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
			using (SecondStartDialog dialog = new SecondStartDialog(prompt))
			{
				return SecondStartDialog.ShowChosen(dialog.ShowDialog());
			}
		}

		// Show it closes the dialog with Yes (ShowButtonName's DialogResult); Close, Esc and the close box with anything else
		internal static bool ShowChosen(DialogResult result)
		{
			return result == DialogResult.Yes;
		}
	}
}
