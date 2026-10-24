using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// A button with a fixed height that is as wide as its text needs in the window's language (at least its designed width): the text
		// changes when the language does, and a translation wider than the button would wrap and be cut. AutoSize would make the height
		// the text's preferred one, which is taller than these rows were designed for
		internal void KeepButtonWide(Button button, int minimumWidth)
		{
			button.MinimumSize = new Size(minimumWidth, 0);

			void Fit()
			{
				int needed = TextRenderer.MeasureText(button.Text, button.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width
					+ this.LogicalToDeviceUnits(16);
				int width = System.Math.Max(button.MinimumSize.Width, needed);
				if (button.Width != width)
				{
					button.Width = width;
				}
			}

			button.TextChanged += (sender, e) => Fit();
			button.FontChanged += (sender, e) => Fit();
			Fit();
		}

		// Buttons of one row that are one width: the widest text of the window's language needs (at least the designed width), whatever the language
		internal void KeepButtonsEqual(Button[] buttons, int minimumWidth)
		{
			void Fit()
			{
				int width = this.LogicalToDeviceUnits(minimumWidth);
				foreach (Button button in buttons)
				{
					int needed = TextRenderer.MeasureText(button.Text, button.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width
						+ this.LogicalToDeviceUnits(16);
					width = System.Math.Max(width, needed);
				}

				foreach (Button button in buttons)
				{
					if (button.Width != width)
					{
						button.Width = width;
					}
				}
			}

			foreach (Button button in buttons)
			{
				button.TextChanged += (sender, e) => Fit();
				button.FontChanged += (sender, e) => Fit();
			}

			Fit();
		}
	}
}
