using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public static class Ui
	{
		public const int Gap = 8;
		public const int Padding = 8;
		public const int NavListWidth = 140;
		public const int TopBarHeight = 36;
		public const int FooterHeight = 24;
		public const int MinimumWindowWidth = 660;
		public const int MinimumWindowHeight = 420;
		public const int DefaultWindowWidth = 720;
		public const int DefaultWindowHeight = 480;

		public static readonly Font Font = SystemFonts.MessageBoxFont ?? new Font("Segoe UI", 9F);
	}
}
