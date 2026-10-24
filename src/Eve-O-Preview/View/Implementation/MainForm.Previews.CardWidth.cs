using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// A card grows to its content (AutoSize) and ignores a Width set on it, so the width is its minimum: the cards of a
		// column are one width, whatever their texts (the General page's cards got the same)
		private static void SetCardWidth(GroupBox card, int width)
		{
			if (card == null)
			{
				return;
			}

			Size min = new Size(width, 0);
			if (card.MinimumSize != min)
			{
				card.MinimumSize = min;
			}
			if (card.Width != width)
			{
				card.Width = width;
			}
		}
	}
}
