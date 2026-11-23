using System;
using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		int ActiveClientHighlightThickness { get; set; }
		ZoomAnchor SystemNameLabelAnchor { get; set; }
		ZoomAnchor ClientLabelAnchor { get; set; }
		Color SystemNameLabelColor { get; set; }
		Color SystemNameLabelOutlineColor { get; set; }
		int SystemNameLabelOutlineSize { get; set; }
		Font SystemNameLabelFont { get; set; }

		Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		Action<ZoomAnchor> SystemNameLabelAnchorChanged { get; set; }
		Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }
		Action<Color> SystemNameLabelColorChanged { get; set; }
		Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		Action<Font> SystemNameLabelFontChanged { get; set; }
	}
}
