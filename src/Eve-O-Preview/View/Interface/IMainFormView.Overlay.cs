using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Services;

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
		bool ClientLabelEnabled { get; set; }
		Color ClientLabelColor { get; set; }
		Color ClientLabelOutlineColor { get; set; }
		int ClientLabelOutlineSize { get; set; }
		Font ClientLabelFont { get; set; }

		Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		Action<ZoomAnchor> SystemNameLabelAnchorChanged { get; set; }
		Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }
		Action<Color> SystemNameLabelColorChanged { get; set; }
		Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		Action<Font> SystemNameLabelFontChanged { get; set; }
		Action<bool> ClientLabelEnabledChanged { get; set; }
		Action<Color> ClientLabelColorChanged { get; set; }
		Action<Color> ClientLabelOutlineColorChanged { get; set; }
		Action<int> ClientLabelOutlineSizeChanged { get; set; }
		Action<Font> ClientLabelFontChanged { get; set; }
	}
}
