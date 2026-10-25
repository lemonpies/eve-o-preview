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

		Color[] AlertColors { get; set; }
		Color AgressionColor { get; set; }
		ZoomAnchor AgressionAnchor { get; set; }
		int AlertSeconds { get; set; }
		int AlertThickness { get; set; }
		int AgressionSeconds { get; set; }
		int AgressionSize { get; set; }

		Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		Action<ZoomAnchor> SystemNameLabelAnchorChanged { get; set; }
		Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }
		Action<Color> SystemNameLabelColorChanged { get; set; }
		Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		Action<Font> SystemNameLabelFontChanged { get; set; }

		Action<int, Color> AlertColorSlotChanged { get; set; }
		Action<Color> AgressionColorChanged { get; set; }
		Action<ZoomAnchor> AgressionAnchorChanged { get; set; }
		Action<int> AlertSecondsChanged { get; set; }
		Action<int> AlertThicknessChanged { get; set; }
		Action<int> AgressionSecondsChanged { get; set; }
		Action<int> AgressionSizeChanged { get; set; }
	}
}
