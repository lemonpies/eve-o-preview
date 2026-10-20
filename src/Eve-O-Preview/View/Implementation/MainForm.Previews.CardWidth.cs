using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// A card grows to its content (AutoSize) and ignores a Width set on it, so the width is its minimum and its maximum: the cards of a
		// column are one width, whatever their texts (the General page's cards got the same)
		private static void SetCardWidth(GroupBox card, int width)
		{
			if (card == null)
			{
				return;
			}

			card.MinimumSize = new Size(width, 0);
			card.MaximumSize = new Size(width, 0);
			card.Width = width;
		}
	}
}
