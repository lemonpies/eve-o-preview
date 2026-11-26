using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// One status effect's bleed as the profile sets it: the reach (the Intensity X), the strength (Intensity Y) and the colour; null is
	// the default look's, GameLogLayout's constants
	public sealed class StatusEffectBleed
	{
		public double? Reach { get; set; }
		public double? Strength { get; set; }
		public Color? Colour { get; set; }

		public StatusEffectBleed Copy()
		{
			return (StatusEffectBleed)this.MemberwiseClone();
		}
	}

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
		// The Overlay page's Status effects list: every effect's bleed, pushed at every load; an edit reports the effect with its bleed as it is now
		IReadOnlyDictionary<GameLogMarkerKind, StatusEffectBleed> StatusEffectBleeds { get; set; }
		Action<GameLogMarkerKind, StatusEffectBleed> StatusEffectBleedChanged { get; set; }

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
