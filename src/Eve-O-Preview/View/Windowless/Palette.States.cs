using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The state looks the drawings give for the states no page draws (README section 2: hover, pressed, keyboard focus, open-list rows, scroll
	/// bars, drags, the tooltip), per element kind and variant: the variant is the rest look the state changes (a button's style, a selected or
	/// alternate row, a chip that is on). Every value is the browser's computed style of the drawn specimen, dark and light, with its line: 00
	/// = 00-shared-states-and-pickers.html. Generated from states.spec and states.computed.tsv; never edited by hand
	/// </summary>
	public sealed partial class Palette
	{
		private static readonly Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook> VariantLooks = new Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook>
		{
			// 00:2569, light 00:2726 (.btn.hov)
			[(ElementKind.Button, "Normal", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Border = S(118, 118, 124, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2570, light 00:2727 (.btn.prs)
			[(ElementKind.Button, "Normal", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Border = S(88, 88, 94, 132, 140, 152), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2575, light 00:2732 (.btn.pri.hov)
			[(ElementKind.Button, "Primary", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2576, light 00:2733 (.btn.pri.prs)
			[(ElementKind.Button, "Primary", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:2581, light 00:2738 (.btn.danger.hov)
			[(ElementKind.Button, "Danger", StateSlot.Hover)] = new StateLook { Fill = S(88, 48, 52, 252, 204, 204), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 228, 230, 153, 27, 27) },
			// 00:2582, light 00:2739 (.btn.danger.prs)
			[(ElementKind.Button, "Danger", StateSlot.Pressed)] = new StateLook { Fill = S(58, 30, 34, 248, 182, 182), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:2605, light 00:2762 (.tb-btn.hov)
			[(ElementKind.Button, "Bare", StateSlot.Hover)] = new StateLook { Fill = S(52, 52, 56, 216, 220, 226), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2606, light 00:2763 (.tb-btn.prs)
			[(ElementKind.Button, "Bare", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 202, 208, 216), Text = S(210, 210, 214, 26, 26, 26) },
			// 00:2605, light 00:2762 (.wb.close.hov)
			[(ElementKind.Button, "WindowClose", StateSlot.Hover)] = new StateLook { Fill = S(196, 43, 28, 196, 43, 28), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:2606, light 00:2763 (.wb.close.prs)
			[(ElementKind.Button, "WindowClose", StateSlot.Pressed)] = new StateLook { Fill = S(162, 34, 22, 162, 34, 22), Text = S(255, 232, 232, 255, 232, 232) },
			// 00:2611, light 00:2768 (.nav-it.hov)
			[(ElementKind.MenuItem, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(38, 38, 42, 228, 232, 238), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2617, light 00:2774 (.nav-it.sel.hov)
			[(ElementKind.MenuItem, "Selected", StateSlot.Hover)] = new StateLook { Fill = S(52, 52, 56, 220, 226, 234), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2698, light 00:2855 (.tb.hov)
			[(ElementKind.TextField, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2699, light 00:2856 (.tb.prs)
			[(ElementKind.TextField, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2698, light 00:2855 (.cmb.hov)
			[(ElementKind.DropDown, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2699, light 00:2856 (.cmb.prs)
			[(ElementKind.DropDown, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2686, light 00:2843 (.keybox.hov)
			[(ElementKind.KeyBox, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146) },
			// 00:2687, light 00:2844 (.keybox.prs)
			[(ElementKind.KeyBox, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:5292, light 00:5516 (.keybox.reg-err)
			[(ElementKind.KeyBox, "Refused", StateSlot.Refused)] = new StateLook { Fill = S(72, 40, 44, 254, 226, 226), Border = S(164, 84, 90, 220, 38, 38), Text = S(252, 212, 216, 185, 28, 28) },
			// 00:5293, light 00:5517 (.keybox.reg-err.hov)
			[(ElementKind.KeyBox, "Refused", StateSlot.Hover)] = new StateLook { Fill = S(88, 48, 52, 252, 204, 204), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 228, 230, 153, 27, 27) },
			// 00:5294, light 00:5518 (.keybox.reg-err.prs)
			[(ElementKind.KeyBox, "Refused", StateSlot.Pressed)] = new StateLook { Fill = S(58, 30, 34, 248, 182, 182), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:5292, light 00:5516 (.kx)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Refused)] = new StateLook { Text = S(252, 212, 216, 185, 28, 28) },
			// 00:5296, light 00:5520 (.kx.hov)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Hover)] = new StateLook { Fill = S(116, 56, 62, 248, 182, 182), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 255, 255, 127, 29, 29) },
			// 00:5297, light 00:5521 (.kx.prs)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Pressed)] = new StateLook { Fill = S(52, 26, 30, 242, 154, 154), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:2883, light 00:2924 (.prow.hov)
			[(ElementKind.ListRow, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(44, 48, 54, 240, 245, 250) },
			// 00:2883, light 00:2924 (.prow.prs)
			[(ElementKind.ListRow, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(36, 56, 72, 214, 234, 248) },
			// 00:2883, light 00:2924 (.prow.sel.hov)
			[(ElementKind.ListRow, "Selected", StateSlot.Hover)] = new StateLook { Fill = S(36, 78, 106, 206, 234, 252) },
			// 00:2883, light 00:2924 (.prow.sel.prs)
			[(ElementKind.ListRow, "Selected", StateSlot.Pressed)] = new StateLook { Fill = S(24, 58, 80, 186, 224, 248) },
			// 00:2883, light 00:2924 (.prow.alt.hov)
			[(ElementKind.ListRow, "Alternate", StateSlot.Hover)] = new StateLook { Fill = S(44, 48, 54, 240, 245, 250) },
			// 00:2883, light 00:2924 (.prow.alt.prs)
			[(ElementKind.ListRow, "Alternate", StateSlot.Pressed)] = new StateLook { Fill = S(36, 56, 72, 214, 234, 248) },
			// 00:4577, light 00:4704 (.ms-x-btn.hov)
			[(ElementKind.Button, "DialogClose", StateSlot.Hover)] = new StateLook { Fill = S(196, 43, 28, 196, 43, 28), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:4578, light 00:4705 (.ms-x-btn.prs)
			[(ElementKind.Button, "DialogClose", StateSlot.Pressed)] = new StateLook { Fill = S(162, 34, 22, 162, 34, 22), Text = S(255, 232, 232, 255, 232, 232) },
			// 00:3246, light 00:3429 (.dd-item.hov)
			[(ElementKind.ListRow, "Popup", StateSlot.Hover)] = new StateLook { Fill = S(52, 56, 64, 238, 243, 248), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:3524, light 00:3576 (.thumb)
			[(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbHover)] = new StateLook { Fill = S(124, 124, 134, 142, 142, 152) },
			// 00:3528, light 00:3580 (.thumb)
			[(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbDragged)] = new StateLook { Fill = S(56, 189, 248, 2, 132, 199) },
			// 00:4357, light 00:4368 (.tt-tip)
			[(ElementKind.Label, "Tooltip", StateSlot.Tooltip)] = new StateLook { Fill = S(24, 24, 28, 255, 255, 255), Border = S(106, 106, 114, 148, 148, 156), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2686, light 00:2843 (.kx.hov)
			[(ElementKind.KeyBox, "Clear", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Border = S(118, 118, 124, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2687, light 00:2844 (.kx.prs)
			[(ElementKind.KeyBox, "Clear", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Border = S(88, 88, 94, 132, 140, 152), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2674, light 00:2831 (.chip.hov)
			[(ElementKind.Chip, "Off", StateSlot.Hover)] = new StateLook { Fill = S(58, 58, 64, 232, 236, 242), Border = S(108, 108, 116, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2675, light 00:2832 (.chip.prs)
			[(ElementKind.Chip, "Off", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 218, 226, 236), Border = S(74, 74, 80, 132, 140, 152), Text = S(210, 210, 216, 15, 23, 42) },
			// 00:2674, light 00:2831 (.chip.on.hov)
			[(ElementKind.Chip, "On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 112, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2675, light 00:2832 (.chip.on.prs)
			[(ElementKind.Chip, "On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:2680, light 00:2837 (.ck.hov)
			[(ElementKind.CheckBox, "Glyph", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(138, 138, 146, 2, 132, 199) },
			// 00:2681, light 00:2838 (.ck.prs)
			[(ElementKind.CheckBox, "Glyph", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:2680, light 00:2837 (.ck.hov)
			[(ElementKind.CheckBox, "Glyph.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:2681, light 00:2838 (.ck.prs)
			[(ElementKind.CheckBox, "Glyph.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(224, 242, 254, 255, 255, 255) },
			// 00:2680, light 00:2837 (.cb.hov)
			[(ElementKind.CheckBox, "Filled", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:2681, light 00:2838 (.cb.prs)
			[(ElementKind.CheckBox, "Filled", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:2680, light 00:2837 (.cb.hov)
			[(ElementKind.CheckBox, "Filled.On", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:2681, light 00:2838 (.cb.prs)
			[(ElementKind.CheckBox, "Filled.On", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:2704, light 00:2861 (.sw.hov)
			[(ElementKind.ColorTile, "Wide", StateSlot.Hover)] = new StateLook { Border = S(220, 220, 226, 36, 36, 40), Outline = S(125, 211, 252, 2, 132, 199) },
			// 00:2705, light 00:2862 (.sw.prs)
			[(ElementKind.ColorTile, "Wide", StateSlot.Pressed)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199), Outline = S(56, 189, 248, 2, 132, 199) },
			// 00:2704, light 00:2861 (.swatch.hov)
			[(ElementKind.ColorTile, "Small", StateSlot.Hover)] = new StateLook { Border = S(220, 220, 226, 36, 36, 40), Outline = S(125, 211, 252, 2, 132, 199) },
			// 00:2705, light 00:2862 (.swatch.prs)
			[(ElementKind.ColorTile, "Small", StateSlot.Pressed)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199), Outline = S(56, 189, 248, 2, 132, 199) },
			// 00:2710, light 00:2867 (.sl.hov)
			[(ElementKind.Slider, "Flat", StateSlot.Hover)] = new StateLook { Fill = S(255, 255, 255, 240, 249, 255), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:2711, light 00:2868 (.sl.prs)
			[(ElementKind.Slider, "Flat", StateSlot.Pressed)] = new StateLook { Fill = S(186, 230, 253, 224, 242, 254), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:2710, light 00:2867 (.sld.hov)
			[(ElementKind.Slider, "Knob", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(255, 255, 255, 255, 255, 255) },
			// 00:2711, light 00:2868 (.sld.prs)
			[(ElementKind.Slider, "Knob", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(186, 230, 253, 224, 242, 254) },
			// 00:2599, light 00:2756 (.hov)
			[(ElementKind.NumberBox, "Arrow", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2600, light 00:2757 (.prs)
			[(ElementKind.NumberBox, "Arrow", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2625, light 00:2782 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Raised.Selected", StateSlot.Hover)] = new StateLook { Fill = S(46, 46, 50, 222, 230, 238), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2626, light 00:2783 (.tab.hov)
			[(ElementKind.TabStrip, "Raised.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2627, light 00:2784 (.tab.prs)
			[(ElementKind.TabStrip, "Raised.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2636, light 00:2793 (.tab.hov)
			[(ElementKind.TabStrip, "Underline.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2637, light 00:2794 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Underline.Selected", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2638, light 00:2795 (.tab.prs)
			[(ElementKind.TabStrip, "Underline.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2642, light 00:2799 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Line.Selected", StateSlot.Hover)] = new StateLook { Fill = S(46, 46, 50, 222, 230, 238), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2643, light 00:2800 (.tab.hov)
			[(ElementKind.TabStrip, "Line.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2644, light 00:2801 (.tab.prs)
			[(ElementKind.TabStrip, "Line.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2654, light 00:2811 (.opt.hov)
			[(ElementKind.Segmented, "Fill.Option", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 242, 244, 248), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2655, light 00:2812 (.opt.prs)
			[(ElementKind.Segmented, "Fill.Option", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 220, 226, 234), Text = S(220, 220, 224, 26, 26, 26) },
			// 00:2655, light 00:2812 (.opt.sel.hov)
			[(ElementKind.Segmented, "Fill.Selected", StateSlot.Hover)] = new StateLook { Fill = S(38, 82, 110, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2657, light 00:2814 (.opt.sel-off.hov)
			[(ElementKind.Segmented, "Fill.Off", StateSlot.Hover)] = new StateLook { Fill = S(62, 62, 68, 242, 245, 249), Border = S(116, 116, 124, 142, 146, 154), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2658, light 00:2815 (.opt.sel-off.prs)
			[(ElementKind.Segmented, "Fill.Off", StateSlot.Pressed)] = new StateLook { Fill = S(42, 42, 46, 228, 232, 238), Border = S(84, 84, 90, 132, 138, 146), Text = S(216, 216, 220, 26, 26, 26) },
			// 00:2666, light 00:2823 (.opt.hov)
			[(ElementKind.Segmented, "Inline.Option", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 246, 248, 250), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2667, light 00:2824 (.opt.sel.hov)
			[(ElementKind.Segmented, "Inline.Selected", StateSlot.Hover)] = new StateLook { Fill = S(38, 82, 110, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2667, light 00:2824 (.opt.prs)
			[(ElementKind.Segmented, "Inline.Option", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 224, 228, 236), Text = S(220, 220, 224, 26, 26, 26) },
			// 00:4730, light 00:4911 (.tgl02.hov)
			[(ElementKind.Toggle, "Small.Off", StateSlot.Hover)] = new StateLook { Fill = S(74, 74, 82, 192, 196, 204), Border = S(124, 124, 132, 142, 148, 158) },
			// 00:4731, light 00:4912 (.tgl02.prs)
			[(ElementKind.Toggle, "Small.Off", StateSlot.Pressed)] = new StateLook { Fill = S(50, 50, 56, 176, 184, 196), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:4737, light 00:4918 (.tgl02.on.hov)
			[(ElementKind.Toggle, "Small.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4738, light 00:4919 (.tgl02.on.prs)
			[(ElementKind.Toggle, "Small.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4744, light 00:4925 (.tgl07.hov)
			[(ElementKind.Toggle, "Large.Off", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 80, 200, 202, 210), Border = S(124, 124, 132, 144, 148, 156) },
			// 00:4745, light 00:4926 (.tgl07.prs)
			[(ElementKind.Toggle, "Large.Off", StateSlot.Pressed)] = new StateLook { Fill = S(48, 48, 54, 184, 190, 200), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:4751, light 00:4932 (.tgl07.on.hov)
			[(ElementKind.Toggle, "Large.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4752, light 00:4933 (.tgl07.on.prs)
			[(ElementKind.Toggle, "Large.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4758, light 00:4939 (.rb03.hov)
			[(ElementKind.Radio, "Plain.Off", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:4759, light 00:4940 (.rb03.prs)
			[(ElementKind.Radio, "Plain.Off", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:4765, light 00:4946 (.rb03.hov)
			[(ElementKind.Radio, "Plain.On", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4766, light 00:4947 (.rb03.prs)
			[(ElementKind.Radio, "Plain.On", StateSlot.Pressed)] = new StateLook { Fill = S(30, 68, 92, 224, 242, 254), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4794, light 00:4975 (.acc-hdr.hov)
			[(ElementKind.Accordion, "Closed", StateSlot.Hover)] = new StateLook { Fill = S(54, 54, 60, 228, 232, 238) },
			// 00:4795, light 00:4976 (.acc-hdr.prs)
			[(ElementKind.Accordion, "Closed", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 216, 224, 234) },
			// 00:4801, light 00:4982 (.acc-hdr.hov)
			[(ElementKind.Accordion, "Open", StateSlot.Hover)] = new StateLook { Fill = S(36, 70, 92, 206, 234, 252) },
			// 00:4802, light 00:4983 (.acc-hdr.prs)
			[(ElementKind.Accordion, "Open", StateSlot.Pressed)] = new StateLook { Fill = S(24, 48, 64, 186, 224, 248) },
			// 00:4887, light 00:5068 (.opt.sel.prs)
			[(ElementKind.Segmented, "Fill.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:4888, light 00:5069 (.tab.sel.prs)
			[(ElementKind.TabStrip, "Line.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 210, 222, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:4889, light 00:5070 (.opt.sel.prs)
			[(ElementKind.Segmented, "Inline.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:3994, light 00:4049 (.dnd-line)
			[(ElementKind.ListBox, "Reorder", StateSlot.DropPlace)] = new StateLook { Fill = S(56, 189, 248, 2, 132, 199) },
			// 00:3834, light 00:3900 (.tbox.drop-active)
			[(ElementKind.ListBox, "Target", StateSlot.DropPlace)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199) },
			// 00:8326, light 00:8528 (.cmb.dis)
			[(ElementKind.DropDown, "Plain", StateSlot.Disabled)] = new StateLook { Fill = S(42, 42, 44, 236, 236, 238), Border = S(64, 64, 68, 206, 206, 210), Text = S(118, 118, 126, 126, 126, 132) },
			// 00:8326, light 00:8528 (.cmb.dis)
			[(ElementKind.DropDown, "Arrow", StateSlot.Disabled)] = new StateLook { Text = S(96, 96, 102, 90, 90, 96) },
			// 00:7094, light 00:7111 (.keybox.unset.dis)
			[(ElementKind.KeyBox, "Plain", StateSlot.Disabled)] = new StateLook { Fill = S(42, 42, 44, 236, 236, 238), Border = S(62, 62, 66, 206, 206, 210), Text = S(116, 116, 122, 126, 126, 132) },
			// 00:3643, light 00:3707 (.st-row.ghost)
			[(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay)] = new StateLook { Fill = S(28, 32, 36, 240, 246, 252), Border = S(74, 86, 98, 164, 192, 214), Text = S(122, 128, 136, 138, 148, 158) },
			// 00:6124, light 00:6316 (.src-row.s07.ghost)
			[(ElementKind.ListRow, "Faded", StateSlot.DragUnderWay)] = new StateLook { Border = S(76, 118, 146, 164, 192, 214) },
			// 00:3682, light 00:3745 (.st-row.dragged)
			[(ElementKind.ListRow, "Float", StateSlot.DragUnderWay)] = new StateLook { Fill = S(30, 68, 92, 224, 242, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:5098, light 00:5322 (.num.n01.hov)
			[(ElementKind.NumberBox, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146) },
			// 00:5099, light 00:5323 (.num.n01.prs)
			[(ElementKind.NumberBox, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:5132, light 00:5356 (.hov)
			[(ElementKind.NumberBox, "CompactArrow", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:5133, light 00:5357 (.prs)
			[(ElementKind.NumberBox, "CompactArrow", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Text = S(224, 224, 228, 15, 23, 42) },
		};

		// A state colour: its dark and its light value
		private static Ink S(int r, int g, int b, int lr, int lg, int lb) => Ink.State(Color.FromArgb(r, g, b), Color.FromArgb(lr, lg, lb));
	}
}
