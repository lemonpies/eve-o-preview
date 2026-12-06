using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The colours of the element kinds the final page mock-ups added (the go of 2026-12-06), each from its page's dark rule and `.light` rule
	/// (Request output\NN-*-redesign.html; line numbers are those files'). Where two pages draw the same part in different colours, one value
	/// is taken and the other is in the task's log
	/// </summary>
	public sealed partial class Palette
	{
		/// <summary>A colour laid over at an opacity (CSS "opacity": a disabled colour tile).</summary>
		public static Color WithOpacity(Color color, float opacity)
		{
			return Color.FromArgb((int)System.Math.Round(color.A * opacity, System.MidpointRounding.AwayFromZero), color);
		}

		// Made on each call, so the palettes' constructors never read a field another file may not have set yet
		private static Dictionary<Token, Color> ControlValues(Theme theme)
		{
			bool dark = theme == Theme.Dark;
			Color Pick(int r, int g, int b, int lr, int lg, int lb) => dark ? Color.FromArgb(r, g, b) : Color.FromArgb(lr, lg, lb);
			return new Dictionary<Token, Color>
			{
				// 01 175-185 and 381-386, 07 263-273 and 945-950 (02 590 and 593 draw the light border 136,136,142 and the light disabled border
				// 188,188,194: logged)
				[Token.CheckBack] = Pick(54, 54, 54, 255, 255, 255),
				[Token.CheckBorder] = Pick(104, 104, 108, 148, 148, 154),
				[Token.CheckOnBack] = Pick(30, 68, 92, 2, 132, 199),
				[Token.CheckOnBorder] = Pick(56, 189, 248, 2, 132, 199),
				[Token.CheckTick] = Pick(240, 240, 240, 255, 255, 255),
				[Token.CheckDisabledText] = Pick(134, 134, 140, 108, 108, 108),
				[Token.CheckDisabledBack] = Pick(42, 42, 44, 238, 238, 238),
				[Token.CheckDisabledBorder] = Pick(72, 72, 76, 192, 192, 196),
				[Token.CheckDisabledOnBack] = Pick(56, 72, 82, 186, 198, 206),
				[Token.CheckDisabledOnBorder] = Pick(78, 104, 120, 172, 184, 192),
				[Token.CheckDisabledOnTick] = Pick(156, 170, 178, 255, 255, 255),
				// 03 194-204, 638-642 and 823 (a disabled box's dark look: the box's own, 03 has no dark rule for it)
				[Token.FilledCheckBorder] = Pick(104, 104, 104, 140, 140, 140),
				[Token.FilledCheckOn] = Pick(56, 189, 248, 2, 132, 199),
				[Token.FilledCheckTick] = Pick(20, 24, 28, 255, 255, 255),
				[Token.FilledCheckDisabledText] = Pick(142, 142, 142, 148, 148, 152),
				[Token.FilledCheckDisabledBack] = Pick(54, 54, 54, 232, 232, 234),
				[Token.FilledCheckDisabledBorder] = Pick(104, 104, 104, 196, 196, 200),
				// 02 388-408 and 568-573, 05 220-240 and 318-320 (07 956 draws the light track 206,206,212: logged); the focus outline 00 262 and 604
				[Token.SliderTrack] = Pick(62, 62, 68, 208, 212, 218),
				[Token.SliderFill] = Pick(56, 189, 248, 2, 132, 199),
				[Token.SliderThumb] = Pick(240, 240, 240, 255, 255, 255),
				[Token.SliderThumbBorder] = Pick(56, 189, 248, 2, 132, 199),
				[Token.SliderDisabledTrack] = Pick(48, 48, 52, 224, 224, 228),
				[Token.SliderDisabledFill] = Pick(74, 86, 96, 180, 188, 196),
				[Token.SliderDisabledThumb] = Pick(96, 96, 102, 236, 236, 240),
				[Token.SliderDisabledThumbBorder] = Pick(76, 76, 82, 184, 184, 190),
				[Token.SliderFocusRing] = Pick(125, 211, 252, 2, 132, 199),
				// 03 185-191 and 668-670
				[Token.KnobRail] = Pick(68, 68, 72, 204, 204, 204),
				[Token.KnobFill] = Pick(56, 189, 248, 2, 132, 199),
				[Token.KnobBack] = Pick(56, 189, 248, 2, 132, 199),
				[Token.KnobBorder] = Pick(220, 244, 255, 255, 255, 255),
				// 05 162-180 and 308-311; the selected option is 07's too (07 210-213 and 936)
				[Token.SegmentBack] = Pick(28, 28, 30, 232, 232, 236),
				[Token.SegmentBorder] = Pick(68, 68, 72, 188, 188, 192),
				[Token.SegmentText] = Pick(172, 172, 178, 90, 90, 96),
				[Token.SegmentSelectedBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.SegmentSelectedBorder] = Pick(56, 189, 248, 2, 132, 199),
				[Token.SegmentSelectedText] = Pick(240, 240, 240, 3, 105, 161),
				[Token.SegmentOffBack] = Pick(52, 52, 56, 255, 255, 255),
				[Token.SegmentOffBorder] = Pick(92, 92, 98, 168, 168, 174),
				[Token.SegmentOffText] = Pick(232, 232, 236, 26, 26, 26),
				// 07 200-217 and 934-937
				[Token.InlineSegmentBack] = Pick(42, 42, 46, 230, 230, 234),
				[Token.InlineSegmentBorder] = Pick(78, 78, 84, 188, 188, 194),
				[Token.InlineSegmentText] = Pick(182, 182, 188, 88, 88, 94),
				[Token.InlineSegmentOffBack] = Pick(62, 62, 68, 255, 255, 255),
				[Token.InlineSegmentOffBorder] = Pick(104, 104, 112, 172, 172, 178),
				[Token.InlineSegmentOffText] = Pick(240, 240, 240, 26, 26, 26),
				// 02 117-135 and 564-567; 03 134-142 and 626-628 (04 172-180 and 442-444 the same); 07 336-355, 960-963 and 1055-1056
				[Token.RaisedTabLine] = Pick(56, 56, 60, 204, 204, 204),
				[Token.RaisedTabText] = Pick(172, 172, 178, 90, 90, 96),
				[Token.RaisedTabSelectedText] = Pick(240, 240, 240, 15, 23, 42),
				[Token.RaisedTabSelectedBack] = Pick(39, 39, 42, 232, 238, 244),
				[Token.UnderlineTabLine] = Pick(62, 62, 62, 204, 204, 204),
				[Token.UnderlineTabText] = Pick(182, 182, 182, 102, 102, 102),
				[Token.LineTabLine] = Pick(56, 56, 62, 204, 204, 204),
				[Token.LineTabText] = Pick(168, 168, 174, 102, 102, 102),
				[Token.TabBadgeBack] = Pick(48, 48, 54, 228, 228, 234),
				[Token.TabBadgeText] = Pick(176, 176, 184, 88, 88, 96),
				[Token.TabBadgeSelectedBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.TabBadgeSelectedText] = Pick(186, 230, 253, 3, 105, 161),
				// 02 532-541 and 598-599
				[Token.ChipBack] = Pick(46, 46, 50, 245, 245, 245),
				[Token.ChipBorder] = Pick(76, 76, 82, 188, 188, 188),
				[Token.ChipText] = Pick(224, 224, 230, 26, 26, 26),
				[Token.ChipOnBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.ChipOnBorder] = Pick(56, 189, 248, 2, 132, 199),
				[Token.ChipOnText] = Pick(240, 240, 240, 15, 23, 42),
				// 02 411-415 and 578-579 (07 329-333 and 1039-1040 draws its tile 30 wide, disabled at 48 % with the border 80,80,86: logged);
				// 03 182-183 and 713
				[Token.TileBorder] = Pick(120, 120, 126, 130, 130, 136),
				[Token.TileDisabledBorder] = Pick(76, 76, 80, 176, 176, 182),
				[Token.SmallTileBorder] = Pick(120, 120, 120, 146, 146, 154),
				// 03 283-287 and 749-750, 04 311-318 and 515-516
				[Token.ScrollTrack] = Pick(28, 28, 28, 242, 242, 245),
				[Token.ScrollLine] = Pick(48, 48, 48, 214, 214, 220),
				[Token.ScrollThumb] = Pick(78, 78, 82, 184, 184, 192),
				// all-pages-text-box-selected-text.html 66-72 and 119-120
				[Token.SelectionBack] = Pick(30, 68, 92, 2, 132, 199),
				[Token.SelectionText] = Pick(240, 240, 240, 255, 255, 255),
				[Token.SelectionUnfocusedBack] = Pick(72, 72, 72, 226, 232, 240),
				[Token.SelectionUnfocusedText] = Pick(240, 240, 240, 26, 26, 26),
			};
		}
	}
}
