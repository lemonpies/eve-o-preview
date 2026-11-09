using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private const string CcpNoticeLabelName = "CcpNoticeLabel";

		// CCP's notice for the EVE symbols the preview markers show (the developer license, section 7.1). It is legal text: English
		// in every language, so it is not in the locale file
		public const string CcpNotice =
			"EVE Online and the EVE logo are the registered trademarks of CCP hf. All rights are reserved worldwide. " +
			"All other trademarks are the property of their respective owners. " +
			"EVE Online, the EVE logo, EVE and all associated logos and designs are the intellectual property of CCP hf. " +
			"All artwork, screenshots, characters, vehicles, storylines, world facts or other recognizable features of the " +
			"intellectual property relating to these trademarks are likewise the intellectual property of CCP hf. " +
			"CCP hf. has granted permission to EVE-O Preview to use EVE Online and all associated logos and designs for " +
			"promotional and information purposes but does not endorse, and is not in any way affiliated with, EVE-O Preview. " +
			"CCP is in no way responsible for the content on or functioning of this program, nor can it be liable for any damage " +
			"arising from the use of this program.";

		private Label CreateCcpNoticeLabel()
		{
			return new Label
			{
				Name = CcpNoticeLabelName,
				Text = CcpNotice,
				AutoSize = true,
				Padding = new Padding(9, 4, 9, 4),
				Margin = new Padding(4, 0, 4, 0),
				Font = new Font(this.Font.FontFamily, 7.5F)
			};
		}
	}
}
