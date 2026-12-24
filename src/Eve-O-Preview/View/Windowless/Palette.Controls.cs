using System;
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
		/// <summary>No paint: a table cell of a row lifted by a drag lets the row's own lifted box show through (.1).</summary>
		internal static readonly Ink SeeThrough = Ink.State(Color.Transparent, Color.Transparent);

		/// <summary>The colour a share f of the way from a to b (a CSS transition between two colours).</summary>
		public static Color Mix(Color a, Color b, float f)
		{
			return Color.FromArgb(
				(int)System.Math.Round(a.A + ((b.A - a.A) * f)),
				(int)System.Math.Round(a.R + ((b.R - a.R) * f)),
				(int)System.Math.Round(a.G + ((b.G - a.G) * f)),
				(int)System.Math.Round(a.B + ((b.B - a.B) * f)));
		}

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
				// 03 194-204, 638-642 and 823. A disabled box's dark look is the plain box's, as 00 E6.2 draws it (00:6542,:6563 on the base rule
				// 00:330-332); 03's .cell-cb.dis (37,37,39 / 56,56,60, 03:224-226) is the grid-cell check box's, a control of its own (checked by
				// the coordinator 2026-12-07)
				[Token.FilledCheckBorder] = Pick(104, 104, 104, 140, 140, 140),
				[Token.FilledCheckOn] = Pick(56, 189, 248, 2, 132, 199),
				[Token.FilledCheckTick] = Pick(20, 24, 28, 255, 255, 255),
				[Token.FilledCheckDisabledText] = Pick(142, 142, 142, 148, 148, 152),
				[Token.FilledCheckDisabledBack] = Pick(54, 54, 54, 232, 232, 234),
				[Token.FilledCheckDisabledBorder] = Pick(104, 104, 104, 196, 196, 200),
				// The ticked greyed box (all-pages-ticked-greyed-check-box.html 118, light 233; v10 C): its tick stays FilledCheckTick
				[Token.FilledCheckDisabledOnBack] = Pick(122, 144, 158, 168, 186, 198),
				[Token.FilledCheckDisabledOnBorder] = Pick(122, 144, 158, 150, 170, 184),
				// The grid cells (GridCell): 03's .cell-cb 218-227 (light 642, 714-716), .clbl-field 336-345 (light 632, 718, 742-744), .hk-cell
				// 348-361 (light 633-634, 719, 745-747); 01's .p03-card cells are 03's (01:340-346). A selected row's unset key cell keeps the
				// selected fill and accent border (tr.sel .hk-cell outranks .hk-cell.unset), as its empty text box keeps the selected border
				[Token.CellCheckBorder] = Pick(104, 104, 104, 148, 148, 154),
				[Token.CellCheckDisabledBack] = Pick(37, 37, 39, 232, 232, 234),
				[Token.CellCheckDisabledBorder] = Pick(56, 56, 60, 196, 196, 200),
				[Token.CellCheckSelectedDisabledBack] = Pick(27, 52, 68, 214, 230, 240),
				[Token.CellCheckSelectedDisabledBorder] = Pick(52, 84, 104, 164, 196, 216),
				[Token.CellBack] = Pick(44, 44, 47, 255, 255, 255),
				[Token.CellKeyBorder] = Pick(72, 72, 76, 184, 184, 184),
				[Token.CellKeyUnsetBack] = Pick(39, 39, 41, 246, 246, 246),
				[Token.CellKeyUnsetBorder] = Pick(58, 58, 62, 196, 196, 196),
				[Token.CellKeyUnsetText] = Pick(146, 146, 152, 102, 102, 102),
				[Token.CellKeyClear] = Pick(150, 150, 156, 102, 102, 108),
				[Token.CellFieldBorder] = Pick(68, 68, 72, 184, 184, 184),
				[Token.CellFieldEmptyBack] = Pick(39, 39, 41, 248, 248, 250),
				[Token.CellFieldEmptyBorder] = Pick(58, 58, 62, 204, 204, 210),
				[Token.CellFieldEmptyText] = Pick(120, 120, 124, 108, 108, 114),
				[Token.CellFieldOffText] = Pick(170, 170, 174, 108, 108, 114),
				[Token.CellSelectedBack] = Pick(24, 54, 74, 255, 255, 255),
				[Token.CellSelectedEmptyBack] = Pick(24, 54, 74, 244, 250, 254),
				[Token.CellSelectedFieldBorder] = Pick(74, 134, 168, 56, 189, 248),
				[Token.CellSelectedMark] = Pick(125, 211, 252, 3, 105, 161),
				[Token.CellSelectedEmptyText] = Pick(156, 196, 218, 88, 124, 148),
				// 07's cells: .cell-cb 442-447 (light 988-990), .clbl-field 449-455 (light 991-992), .hk-cell 476-486 (light 995-996, 1057); its
				// ticked box is the .ck .g box's (CheckOnBack, CheckOnBorder, CheckTick), its empty and unset borders are 03's empty one
				[Token.Cell07CheckDisabledBack] = Pick(42, 42, 46, 236, 236, 240),
				[Token.Cell07CheckDisabledBorder] = Pick(62, 62, 68, 196, 196, 202),
				[Token.Cell07Back] = Pick(46, 46, 50, 255, 255, 255),
				[Token.Cell07Border] = Pick(76, 76, 82, 184, 184, 184),
				[Token.Cell07FieldText] = Pick(236, 236, 240, 26, 26, 26),
				[Token.Cell07FieldEmptyText] = Pick(136, 136, 142, 108, 108, 114),
				[Token.Cell07KeyUnsetBack] = Pick(39, 39, 41, 246, 246, 248),
				[Token.Cell07KeyUnsetText] = Pick(138, 138, 144, 102, 102, 108),
				[Token.Cell07KeyClear] = Pick(146, 146, 152, 102, 102, 108),
				// 03 252 (light 739), drawn by 00 5630 and 5863 ("Sel: Custom rest"); its hovered look is Palette.States' "Gear.Selected.Custom"
				[Token.GearSelectedCustomBack] = Pick(20, 62, 88, 186, 230, 253),
				[Token.GearSelectedCustomBorder] = Pick(125, 211, 252, 2, 132, 199),
				[Token.GearSelectedCustomText] = Pick(255, 255, 255, 3, 105, 161),
				// 02's Dummy canvas while a part is dragged: 00 816-842 (.dprev-ghost, .dprev-drag; the .dprev-snap fill is never drawn) and
				// 1610-1616 (.dprev-cyc and .dprev-syms .ghost and .drag); the canvas stays dark in the light palette (00 1222-1226 and
				// 1898-1900). Alpha: 0.52, 0.45, 0.88, 0.85, 0.92, 0.55 and 0.6 of 255
				[Token.DummyAccent] = Pick(56, 189, 248, 56, 189, 248),
				[Token.DummyGhostBorder] = Color.FromArgb(133, 255, 165, 0),
				[Token.DummyGhostText] = Color.FromArgb(115, 255, 165, 0),
				[Token.DummyDragBack] = Color.FromArgb(224, 14, 18, 28),
				[Token.DummyCycDragBack] = Color.FromArgb(217, 30, 68, 92),
				[Token.DummySymsDragBack] = Color.FromArgb(235, 30, 68, 92),
				[Token.DummyDragShadow] = Pick(16, 16, 18, 16, 16, 18),
				[Token.DummySymsGhostBorder] = Color.FromArgb(140, 125, 211, 252),
				[Token.DummyCycGhostBorder] = Color.FromArgb(153, 125, 211, 252),
				// An inline link (08's support line, D5; accepted): hovered and pressed; at rest the record's CardTitle (125,211,252 /
				// 3,105,161), underlined in every state
				[Token.LinkHoverText] = Pick(186, 230, 253, 7, 89, 133),
				[Token.LinkPressedText] = Pick(56, 189, 248, 12, 74, 110),
				// The tray icon's menu: shell-tray-icon-menu.html 62 and 72 (.sub-arr), 67 and 76 (.dd-sep)
				[Token.TrayMenuArrow] = Pick(172, 172, 178, 90, 90, 96),
				[Token.TrayMenuSeparator] = Pick(58, 58, 64, 220, 220, 226),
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
				// 02-previews-greyed-states-and-picked-file.html .seg.dis, dark and light (07 draws no greyed bar: these serve both)
				[Token.SegmentDisabledBack] = Pick(42, 42, 44, 238, 238, 238),
				[Token.SegmentDisabledBorder] = Pick(64, 64, 68, 204, 204, 204),
				[Token.SegmentDisabledText] = Pick(120, 120, 126, 130, 130, 136),
				[Token.SegmentDisabledSelectedBack] = Pick(42, 58, 68, 236, 242, 246),
				[Token.SegmentDisabledSelectedBorder] = Pick(68, 92, 106, 164, 188, 204),
				[Token.SegmentDisabledSelectedText] = Pick(144, 160, 170, 108, 132, 148),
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
				// from the mock-ups of 2026-12-07 (scratch\coordinator\mockup-v14\input; line numbers are those files'). The number box: 01
				// 462-478 and 622-628, 07 318-328 and 953-956 (02 576 draws the light arrow column 244,244,246 / 204,204,208 / 80,80,86:
				// logged); disabled 02 384-385 and 577-578
				[Token.NumberArrowBack] = Pick(62, 62, 66, 242, 242, 245),
				[Token.NumberArrowLine] = Pick(76, 76, 80, 204, 204, 204),
				[Token.NumberArrowGlyph] = Pick(196, 196, 202, 72, 72, 78),
				[Token.NumberDisabledBack] = Pick(42, 42, 44, 238, 238, 238),
				[Token.NumberDisabledBorder] = Pick(64, 64, 68, 204, 204, 204),
				[Token.NumberDisabledText] = Pick(120, 120, 126, 108, 108, 108),
				[Token.NumberArrowDisabledBack] = Pick(46, 46, 48, 232, 232, 234),
				[Token.NumberArrowDisabledLine] = Pick(62, 62, 66, 204, 204, 204),
				[Token.NumberArrowDisabledGlyph] = Pick(96, 96, 102, 138, 138, 144),
				// 03 163-173, 711-712
				[Token.CompactArrowLine] = Pick(76, 76, 76, 204, 204, 204),
				[Token.CompactArrowGlyph] = Pick(182, 182, 182, 88, 88, 94),
				[Token.CompactNumberDisabledText] = Pick(120, 120, 120, 108, 108, 108),
				// The toggles: 02 236-252 and 612-615, 07 292-304 and 966-968
				[Token.ToggleOffBack] = Pick(62, 62, 68, 208, 210, 216),
				[Token.ToggleOffBorder] = Pick(96, 96, 102, 170, 174, 180),
				[Token.ToggleKnob] = Pick(210, 210, 216, 255, 255, 255),
				[Token.LargeToggleOffBack] = Pick(58, 58, 64, 218, 218, 224),
				[Token.LargeToggleOffBorder] = Pick(96, 96, 102, 174, 174, 180),
				[Token.LargeToggleKnob] = Pick(196, 196, 202, 255, 255, 255),
				[Token.ToggleOnBack] = Pick(30, 68, 92, 2, 132, 199),
				[Token.ToggleOnBorder] = Pick(56, 189, 248, 2, 132, 199),
				[Token.ToggleOnKnob] = Pick(240, 240, 240, 255, 255, 255),
				// 02-previews-greyed-states-and-picked-file.html 106, 117-120, 301 and 307-310 (07 draws no disabled toggle: these serve both, logged)
				[Token.ToggleDisabledText] = Pick(134, 134, 140, 116, 116, 122),
				[Token.ToggleDisabledBack] = Pick(46, 46, 50, 224, 224, 228),
				[Token.ToggleDisabledBorder] = Pick(68, 68, 72, 194, 194, 200),
				[Token.ToggleDisabledKnob] = Pick(104, 104, 110, 246, 246, 248),
				[Token.ToggleDisabledOnBack] = Pick(42, 58, 68, 164, 188, 204),
				[Token.ToggleDisabledOnBorder] = Pick(68, 92, 106, 146, 172, 190),
				[Token.ToggleDisabledOnKnob] = Pick(140, 156, 166, 244, 248, 252),
				// The radios: 03 206-216 and 643-646, 07 277-290 and 958-962
				[Token.RadioBack] = Pick(54, 54, 54, 255, 255, 255),
				[Token.RadioBorder] = Pick(108, 108, 108, 140, 140, 140),
				[Token.RadioOn] = Pick(56, 189, 248, 2, 132, 199),
				[Token.CardRadioBorder] = Pick(110, 110, 116, 148, 148, 154),
				[Token.CardRadioOnBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.CardRadioDot] = Pick(125, 211, 252, 2, 132, 199),
				// The accordion: 03 431-461, 647-656 and 752; disabled 03-characters-more-settings-window.html 273-283 and 405-409
				[Token.AccordionBack] = Pick(37, 37, 39, 245, 245, 245),
				[Token.AccordionBorder] = Pick(62, 62, 66, 204, 204, 204),
				[Token.AccordionOpenBorder] = Pick(74, 118, 144, 2, 132, 199),
				[Token.AccordionHeader] = Pick(44, 44, 48, 238, 238, 238),
				[Token.AccordionOpenHeader] = Pick(30, 58, 76, 224, 242, 254),
				[Token.AccordionOpenLine] = Pick(56, 94, 118, 186, 230, 253),
				[Token.AccordionArrow] = Pick(172, 172, 178, 102, 102, 102),
				[Token.AccordionOpenArrow] = Pick(56, 189, 248, 2, 132, 199),
				[Token.AccordionTitle] = Pick(240, 240, 240, 26, 26, 26),
				[Token.AccordionOpenTitle] = Pick(125, 211, 252, 3, 105, 161),
				[Token.AccordionValue] = Pick(162, 162, 168, 102, 102, 102),
				[Token.AccordionValueSet] = Pick(125, 211, 252, 3, 105, 161),
				[Token.AccordionBody] = Pick(34, 34, 36, 250, 250, 252),
				[Token.AccordionDisabledBack] = Pick(34, 34, 36, 240, 240, 242),
				[Token.AccordionDisabledBorder] = Pick(50, 50, 54, 214, 214, 218),
				[Token.AccordionDisabledHeader] = Pick(37, 37, 40, 236, 236, 239),
				[Token.AccordionDisabledMark] = Pick(88, 88, 94, 174, 174, 180),
				[Token.AccordionDisabledTitle] = Pick(126, 126, 132, 128, 128, 134),
				[Token.AccordionDisabledValue] = Pick(118, 118, 124, 134, 134, 140),
				// The open list and the button menus: 00 731-756 and 1190-1197; the swatch 00 370 and 1075
				[Token.PopupBack] = Pick(36, 36, 40, 255, 255, 255),
				[Token.PopupBorder] = Pick(96, 96, 104, 156, 156, 164),
				[Token.PopupShadow] = Pick(18, 18, 20, 210, 212, 218),
				// A lifted row's 2 px shadow: 00's .st-row.dragged 672 (light 1179), .dnd-float-tr 785 (1212), .src-row.s07.dnd-float 1595 (1890)
				[Token.DragShadow] = Pick(16, 16, 18, 198, 206, 216),
				[Token.PopupText] = Pick(232, 232, 236, 26, 26, 26),
				[Token.PopupCurrentBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.PopupCurrentText] = Pick(240, 240, 240, 3, 105, 161),
				[Token.PopupStrip] = Pick(56, 189, 248, 2, 132, 199),
				[Token.PopupTick] = Pick(125, 211, 252, 2, 132, 199),
				[Token.PopupSwatchBorder] = dark ? Color.FromArgb(71, 255, 255, 255) : Color.FromArgb(64, 0, 0, 0),
				// The press animation: shell-side-menu-press-animation.html 472-473 and 501 (held down), 526-535 (the pulse's dip)
				[Token.NavHeldBack] = Pick(42, 42, 46, 220, 226, 234),
				[Token.NavHeldText] = Pick(240, 240, 240, 26, 26, 26),
				[Token.NavPulseBack] = Pick(40, 40, 44, 214, 220, 228),
				// the focused item's text, 494 and 509
				[Token.NavFocusText] = Pick(240, 240, 240, 26, 26, 26),
				// The colour picker: 00 875-906 and 1242-1249 (alpha: 0.45 and 0.22 of 255)
				[Token.PickerFieldBorder] = Pick(88, 88, 94, 164, 164, 172),
				[Token.PickerCompareBorder] = Pick(96, 96, 102, 164, 164, 172),
				[Token.PickerLabel] = Pick(172, 172, 178, 88, 88, 94),
				[Token.PickerMarkBorder] = Pick(255, 255, 255, 255, 255, 255),
				[Token.PickerMarkShadow] = Pick(0, 0, 0, 0, 0, 0),
				[Token.PickerHueMarkBack] = Color.FromArgb(115, 0, 0, 0),
				[Token.PickerTileBorder] = dark ? Color.FromArgb(56, 255, 255, 255) : Color.FromArgb(56, 0, 0, 0),
				[Token.PickerTileSelectedBorder] = Pick(255, 255, 255, 26, 26, 26),
				// The font picker: 00 909-932 and 1250-1256
				[Token.FontLabel] = Pick(182, 182, 188, 88, 88, 94),
				[Token.FontListBack] = Pick(28, 28, 30, 255, 255, 255),
				[Token.FontListBorder] = Pick(64, 64, 70, 188, 188, 194),
				[Token.FontItemText] = Pick(232, 232, 236, 26, 26, 26),
				[Token.FontItemLine] = Pick(38, 38, 42, 236, 236, 240),
				[Token.FontItemSelectedBack] = Pick(30, 68, 92, 224, 242, 254),
				[Token.FontItemSelectedText] = Pick(240, 240, 240, 3, 105, 161),
				[Token.FontPreviewBack] = Pick(14, 18, 28, 14, 18, 28),
				[Token.FontPreviewText] = Pick(255, 165, 0, 255, 165, 0),
				[Token.MarkerHalo] = Color.FromArgb(242, 0, 0, 0),
				[Token.CycleMarkHalo] = Color.FromArgb(230, 0, 0, 0),
			};
		}

		/// <summary>An opaque colour of its red, green and blue (a colour the user chose: the colour picker's).</summary>
		public static Color Rgb(int red, int green, int blue) => Color.FromArgb(red, green, blue);

		/// <summary>A colour's hue in degrees (0-360), its saturation and its value (0-1), as the colour picker's field and bar show them.</summary>
		public static (float Hue, float Saturation, float Brightness) ToHsv(Color color)
		{
			float r = color.R / 255f, g = color.G / 255f, b = color.B / 255f;
			float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
			float hue = delta == 0f ? 0f : max == r ? 60f * (((g - b) / delta) % 6f) : max == g ? 60f * (((b - r) / delta) + 2f) : 60f * (((r - g) / delta) + 4f);
			return (hue < 0f ? hue + 360f : hue, max == 0f ? 0f : delta / max, max);
		}

		public static Color FromHsv(float hue, float saturation, float brightness)
		{
			float c = brightness * saturation;
			float h = (hue % 360f) / 60f;
			float x = c * (1f - Math.Abs((h % 2f) - 1f));
			(float r, float g, float b) = h < 1f ? (c, x, 0f) : h < 2f ? (x, c, 0f) : h < 3f ? (0f, c, x) : h < 4f ? (0f, x, c) : h < 5f ? (x, 0f, c) : (c, 0f, x);
			float m = brightness - c;
			int Byte(float v) => (int)Math.Round((v + m) * 255f, MidpointRounding.AwayFromZero);
			return Color.FromArgb(Byte(r), Byte(g), Byte(b));
		}

		/// <summary>The colour picker's hue bar, top to bottom (00 890: red, yellow, green, cyan, blue, magenta, red), at even steps.</summary>
		public static readonly Color[] PickerHues =
		{
			Color.FromArgb(255, 0, 0), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 255, 255), Color.FromArgb(0, 0, 255),
			Color.FromArgb(255, 0, 255), Color.FromArgb(255, 0, 0),
		};

		/// <summary>The colour field's white at its left and black at its bottom (00 879-880), and the clear end of the black.</summary>
		public static readonly Color PickerFieldWhite = Color.FromArgb(255, 255, 255);

		public static readonly Color PickerFieldBlack = Color.FromArgb(0, 0, 0);

		public static readonly Color PickerFieldClear = Color.FromArgb(0, 0, 0, 0);

		/// <summary>
		/// The colour picker's 16 preset tiles, in their order (00 4110-4125: .cp-sw): the generated tokens PickerPreset01 to PickerPreset16
		/// (tokens.generated.tsv, the same in both themes), their one source. Read on first use, after the static constructor gave the
		/// palettes their generated values
		/// </summary>
		public static Color[] PickerPresets => Palette.PickerPresetColours.Value;

		private static readonly Lazy<Color[]> PickerPresetColours = new Lazy<Color[]>(() => Array.ConvertAll(new[]
		{
			Token.PickerPreset01, Token.PickerPreset02, Token.PickerPreset03, Token.PickerPreset04, Token.PickerPreset05, Token.PickerPreset06,
			Token.PickerPreset07, Token.PickerPreset08, Token.PickerPreset09, Token.PickerPreset10, Token.PickerPreset11, Token.PickerPreset12,
			Token.PickerPreset13, Token.PickerPreset14, Token.PickerPreset15, Token.PickerPreset16,
		}, token => Palette.Dark[token]));
	}
}
