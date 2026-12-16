using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The state looks the drawings give for the states no page draws (README section 2: hover, pressed, keyboard focus, open-list rows, scroll
	/// bars, drags, the tooltip), per element kind and variant: the variant is the rest look the state changes (a button's style, a selected or
	/// alternate row, a chip that is on). Every value is the browser's computed style of the drawn specimen, dark and light, with its line: 00
	/// = 00-shared-states-and-pickers.html, A2 = all-pages-cut-name-tooltip-and-colour-palette-states.html. Generated from states.spec and
	/// states.computed.tsv; never edited by hand
	/// </summary>
	public sealed partial class Palette
	{
		private static readonly Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook> VariantLooks = new Dictionary<(ElementKind Kind, string Variant, StateSlot Slot), StateLook>
		{
			// 00:2559, light 00:2716 (.btn.hov)
			[(ElementKind.Button, "Normal", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Border = S(118, 118, 124, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2560, light 00:2717 (.btn.prs)
			[(ElementKind.Button, "Normal", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Border = S(88, 88, 94, 132, 140, 152), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2565, light 00:2722 (.btn.pri.hov)
			[(ElementKind.Button, "Primary", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2566, light 00:2723 (.btn.pri.prs)
			[(ElementKind.Button, "Primary", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:2571, light 00:2728 (.btn.danger.hov)
			[(ElementKind.Button, "Danger", StateSlot.Hover)] = new StateLook { Fill = S(88, 48, 52, 252, 204, 204), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 228, 230, 153, 27, 27) },
			// 00:2572, light 00:2729 (.btn.danger.prs)
			[(ElementKind.Button, "Danger", StateSlot.Pressed)] = new StateLook { Fill = S(58, 30, 34, 248, 182, 182), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:2595, light 00:2752 (.tb-btn.hov)
			[(ElementKind.Button, "Bare", StateSlot.Hover)] = new StateLook { Fill = S(52, 52, 56, 216, 220, 226), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2596, light 00:2753 (.tb-btn.prs)
			[(ElementKind.Button, "Bare", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 202, 208, 216), Text = S(210, 210, 214, 26, 26, 26) },
			// 00:2595, light 00:2752 (.wb.close.hov)
			[(ElementKind.Button, "WindowClose", StateSlot.Hover)] = new StateLook { Fill = S(196, 43, 28, 196, 43, 28), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:2596, light 00:2753 (.wb.close.prs)
			[(ElementKind.Button, "WindowClose", StateSlot.Pressed)] = new StateLook { Fill = S(162, 34, 22, 162, 34, 22), Text = S(255, 232, 232, 255, 232, 232) },
			// 00:2601, light 00:2758 (.nav-it.hov)
			[(ElementKind.MenuItem, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(38, 38, 42, 228, 232, 238), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2607, light 00:2764 (.nav-it.sel.hov)
			[(ElementKind.MenuItem, "Selected", StateSlot.Hover)] = new StateLook { Fill = S(52, 52, 56, 220, 226, 234), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2688, light 00:2845 (.tb.hov)
			[(ElementKind.TextField, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2689, light 00:2846 (.tb.prs)
			[(ElementKind.TextField, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:6520, light 00:6580 (.tb.dis)
			[(ElementKind.TextField, "Plain", StateSlot.Disabled)] = new StateLook { Fill = S(42, 42, 44, 238, 238, 238), Border = S(64, 64, 68, 204, 204, 204), Text = S(120, 120, 120, 108, 108, 108) },
			// 00:2688, light 00:2845 (.cmb.hov)
			[(ElementKind.DropDown, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2689, light 00:2846 (.cmb.prs)
			[(ElementKind.DropDown, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2676, light 00:2833 (.keybox.hov)
			[(ElementKind.KeyBox, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146) },
			// 00:2677, light 00:2834 (.keybox.prs)
			[(ElementKind.KeyBox, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:5274, light 00:5498 (.keybox.reg-err)
			[(ElementKind.KeyBox, "Refused", StateSlot.Refused)] = new StateLook { Fill = S(72, 40, 44, 254, 226, 226), Border = S(164, 84, 90, 220, 38, 38), Text = S(252, 212, 216, 185, 28, 28) },
			// 00:5275, light 00:5499 (.keybox.reg-err.hov)
			[(ElementKind.KeyBox, "Refused", StateSlot.Hover)] = new StateLook { Fill = S(88, 48, 52, 252, 204, 204), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 228, 230, 153, 27, 27) },
			// 00:5276, light 00:5500 (.keybox.reg-err.prs)
			[(ElementKind.KeyBox, "Refused", StateSlot.Pressed)] = new StateLook { Fill = S(58, 30, 34, 248, 182, 182), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:5274, light 00:5498 (.kx)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Refused)] = new StateLook { Text = S(252, 212, 216, 185, 28, 28) },
			// 00:5278, light 00:5502 (.kx.hov)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Hover)] = new StateLook { Fill = S(116, 56, 62, 248, 182, 182), Border = S(204, 102, 108, 185, 28, 28), Text = S(255, 255, 255, 127, 29, 29) },
			// 00:5279, light 00:5503 (.kx.prs)
			[(ElementKind.KeyBox, "RefusedClear", StateSlot.Pressed)] = new StateLook { Fill = S(52, 26, 30, 242, 154, 154), Border = S(146, 72, 78, 153, 27, 27), Text = S(242, 192, 196, 127, 29, 29) },
			// 00:2873, light 00:2914 (.prow.hov)
			[(ElementKind.ListRow, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(44, 48, 54, 240, 245, 250) },
			// 00:2873, light 00:2914 (.prow.prs)
			[(ElementKind.ListRow, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(36, 56, 72, 214, 234, 248) },
			// 00:2873, light 00:2914 (.prow.sel.hov)
			[(ElementKind.ListRow, "Selected", StateSlot.Hover)] = new StateLook { Fill = S(36, 78, 106, 206, 234, 252) },
			// 00:2873, light 00:2914 (.prow.sel.prs)
			[(ElementKind.ListRow, "Selected", StateSlot.Pressed)] = new StateLook { Fill = S(24, 58, 80, 186, 224, 248) },
			// 00:2873, light 00:2914 (.prow.alt.hov)
			[(ElementKind.ListRow, "Alternate", StateSlot.Hover)] = new StateLook { Fill = S(44, 48, 54, 240, 245, 250) },
			// 00:2873, light 00:2914 (.prow.alt.prs)
			[(ElementKind.ListRow, "Alternate", StateSlot.Pressed)] = new StateLook { Fill = S(36, 56, 72, 214, 234, 248) },
			// 00:4559, light 00:4686 (.ms-x-btn.hov)
			[(ElementKind.Button, "DialogClose", StateSlot.Hover)] = new StateLook { Fill = S(196, 43, 28, 196, 43, 28), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:4560, light 00:4687 (.ms-x-btn.prs)
			[(ElementKind.Button, "DialogClose", StateSlot.Pressed)] = new StateLook { Fill = S(162, 34, 22, 162, 34, 22), Text = S(255, 232, 232, 255, 232, 232) },
			// 00:3236, light 00:3419 (.dd-item.hov)
			[(ElementKind.ListRow, "Popup", StateSlot.Hover)] = new StateLook { Fill = S(52, 56, 64, 238, 243, 248), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:3514, light 00:3566 (.thumb)
			[(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbHover)] = new StateLook { Fill = S(124, 124, 134, 142, 142, 152) },
			// 00:3518, light 00:3570 (.thumb)
			[(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbDragged)] = new StateLook { Fill = S(56, 189, 248, 2, 132, 199) },
			// 00:4339, light 00:4350 (.tt-tip)
			[(ElementKind.Label, "Tooltip", StateSlot.Tooltip)] = new StateLook { Fill = S(24, 24, 28, 255, 255, 255), Border = S(106, 106, 114, 148, 148, 156), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2676, light 00:2833 (.kx.hov)
			[(ElementKind.KeyBox, "Clear", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Border = S(118, 118, 124, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2677, light 00:2834 (.kx.prs)
			[(ElementKind.KeyBox, "Clear", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Border = S(88, 88, 94, 132, 140, 152), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2664, light 00:2821 (.chip.hov)
			[(ElementKind.Chip, "Off", StateSlot.Hover)] = new StateLook { Fill = S(58, 58, 64, 232, 236, 242), Border = S(108, 108, 116, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2665, light 00:2822 (.chip.prs)
			[(ElementKind.Chip, "Off", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 218, 226, 236), Border = S(74, 74, 80, 132, 140, 152), Text = S(210, 210, 216, 15, 23, 42) },
			// 00:2664, light 00:2821 (.chip.on.hov)
			[(ElementKind.Chip, "On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 112, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2665, light 00:2822 (.chip.on.prs)
			[(ElementKind.Chip, "On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:2670, light 00:2827 (.ck.hov)
			[(ElementKind.CheckBox, "Glyph", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(138, 138, 146, 2, 132, 199) },
			// 00:2671, light 00:2828 (.ck.prs)
			[(ElementKind.CheckBox, "Glyph", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:2670, light 00:2827 (.ck.hov)
			[(ElementKind.CheckBox, "Glyph.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 255, 255, 255) },
			// 00:2671, light 00:2828 (.ck.prs)
			[(ElementKind.CheckBox, "Glyph.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(224, 242, 254, 255, 255, 255) },
			// 00:2670, light 00:2827 (.cb.hov)
			[(ElementKind.CheckBox, "Filled", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:2671, light 00:2828 (.cb.prs)
			[(ElementKind.CheckBox, "Filled", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:2670, light 00:2827 (.cb.hov)
			[(ElementKind.CheckBox, "Filled.On", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:2671, light 00:2828 (.cb.prs)
			[(ElementKind.CheckBox, "Filled.On", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:2694, light 00:2851 (.sw.hov)
			[(ElementKind.ColorTile, "Wide", StateSlot.Hover)] = new StateLook { Border = S(220, 220, 226, 36, 36, 40), Outline = S(125, 211, 252, 2, 132, 199) },
			// 00:2695, light 00:2852 (.sw.prs)
			[(ElementKind.ColorTile, "Wide", StateSlot.Pressed)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199), Outline = S(56, 189, 248, 2, 132, 199) },
			// 00:2694, light 00:2851 (.swatch.hov)
			[(ElementKind.ColorTile, "Small", StateSlot.Hover)] = new StateLook { Border = S(220, 220, 226, 36, 36, 40), Outline = S(125, 211, 252, 2, 132, 199) },
			// 00:2695, light 00:2852 (.swatch.prs)
			[(ElementKind.ColorTile, "Small", StateSlot.Pressed)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199), Outline = S(56, 189, 248, 2, 132, 199) },
			// A2:275, light A2:293 (.cp-sw.hov)
			[(ElementKind.ColorPreset, "Plain", StateSlot.Hover)] = new StateLook { Border = S(220, 220, 226, 36, 36, 40) },
			// A2:316, light A2:334 (.cp-sw.prs)
			[(ElementKind.ColorPreset, "Plain", StateSlot.Pressed)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199), Outline = S(56, 189, 248, 2, 132, 199) },
			// 00:2700, light 00:2857 (.sl.hov)
			[(ElementKind.Slider, "Flat", StateSlot.Hover)] = new StateLook { Fill = S(255, 255, 255, 240, 249, 255), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:2701, light 00:2858 (.sl.prs)
			[(ElementKind.Slider, "Flat", StateSlot.Pressed)] = new StateLook { Fill = S(186, 230, 253, 224, 242, 254), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:2700, light 00:2857 (.sld.hov)
			[(ElementKind.Slider, "Knob", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(255, 255, 255, 255, 255, 255) },
			// 00:2701, light 00:2858 (.sld.prs)
			[(ElementKind.Slider, "Knob", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(186, 230, 253, 224, 242, 254) },
			// 00:2589, light 00:2746 (.hov)
			[(ElementKind.NumberBox, "Arrow", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2590, light 00:2747 (.prs)
			[(ElementKind.NumberBox, "Arrow", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2615, light 00:2772 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Raised.Selected", StateSlot.Hover)] = new StateLook { Fill = S(46, 46, 50, 222, 230, 238), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2616, light 00:2773 (.tab.hov)
			[(ElementKind.TabStrip, "Raised.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2617, light 00:2774 (.tab.prs)
			[(ElementKind.TabStrip, "Raised.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2626, light 00:2783 (.tab.hov)
			[(ElementKind.TabStrip, "Underline.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2627, light 00:2784 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Underline.Selected", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2628, light 00:2785 (.tab.prs)
			[(ElementKind.TabStrip, "Underline.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2632, light 00:2789 (.tab.sel.hov)
			[(ElementKind.TabStrip, "Line.Selected", StateSlot.Hover)] = new StateLook { Fill = S(46, 46, 50, 222, 230, 238), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2633, light 00:2790 (.tab.hov)
			[(ElementKind.TabStrip, "Line.Tab", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 232, 236, 242), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2634, light 00:2791 (.tab.prs)
			[(ElementKind.TabStrip, "Line.Tab", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 220, 226, 234), Text = S(224, 224, 228, 26, 26, 26) },
			// 00:2644, light 00:2801 (.opt.hov)
			[(ElementKind.Segmented, "Fill.Option", StateSlot.Hover)] = new StateLook { Fill = S(44, 44, 48, 242, 244, 248), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2645, light 00:2802 (.opt.prs)
			[(ElementKind.Segmented, "Fill.Option", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 220, 226, 234), Text = S(220, 220, 224, 26, 26, 26) },
			// 00:2645, light 00:2802 (.opt.sel.hov)
			[(ElementKind.Segmented, "Fill.Selected", StateSlot.Hover)] = new StateLook { Fill = S(38, 82, 110, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2647, light 00:2804 (.opt.sel-off.hov)
			[(ElementKind.Segmented, "Fill.Off", StateSlot.Hover)] = new StateLook { Fill = S(62, 62, 68, 242, 245, 249), Border = S(116, 116, 124, 142, 146, 154), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:2648, light 00:2805 (.opt.sel-off.prs)
			[(ElementKind.Segmented, "Fill.Off", StateSlot.Pressed)] = new StateLook { Fill = S(42, 42, 46, 228, 232, 238), Border = S(84, 84, 90, 132, 138, 146), Text = S(216, 216, 220, 26, 26, 26) },
			// 00:2656, light 00:2813 (.opt.hov)
			[(ElementKind.Segmented, "Inline.Option", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 246, 248, 250), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:2657, light 00:2814 (.opt.sel.hov)
			[(ElementKind.Segmented, "Inline.Selected", StateSlot.Hover)] = new StateLook { Fill = S(38, 82, 110, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:2657, light 00:2814 (.opt.prs)
			[(ElementKind.Segmented, "Inline.Option", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 224, 228, 236), Text = S(220, 220, 224, 26, 26, 26) },
			// 00:4712, light 00:4893 (.tgl02.hov)
			[(ElementKind.Toggle, "Small.Off", StateSlot.Hover)] = new StateLook { Fill = S(74, 74, 82, 192, 196, 204), Border = S(124, 124, 132, 142, 148, 158) },
			// 00:4713, light 00:4894 (.tgl02.prs)
			[(ElementKind.Toggle, "Small.Off", StateSlot.Pressed)] = new StateLook { Fill = S(50, 50, 56, 176, 184, 196), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:4719, light 00:4900 (.tgl02.on.hov)
			[(ElementKind.Toggle, "Small.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4720, light 00:4901 (.tgl02.on.prs)
			[(ElementKind.Toggle, "Small.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4726, light 00:4907 (.tgl07.hov)
			[(ElementKind.Toggle, "Large.Off", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 80, 200, 202, 210), Border = S(124, 124, 132, 144, 148, 156) },
			// 00:4727, light 00:4908 (.tgl07.prs)
			[(ElementKind.Toggle, "Large.Off", StateSlot.Pressed)] = new StateLook { Fill = S(48, 48, 54, 184, 190, 200), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:4733, light 00:4914 (.tgl07.on.hov)
			[(ElementKind.Toggle, "Large.On", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4734, light 00:4915 (.tgl07.on.prs)
			[(ElementKind.Toggle, "Large.On", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4740, light 00:4921 (.rb03.hov)
			[(ElementKind.Radio, "Plain.Off", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:4741, light 00:4922 (.rb03.prs)
			[(ElementKind.Radio, "Plain.Off", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:4747, light 00:4928 (.rb03.hov)
			[(ElementKind.Radio, "Plain.On", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(125, 211, 252, 3, 105, 161) },
			// 00:4748, light 00:4929 (.rb03.prs)
			[(ElementKind.Radio, "Plain.On", StateSlot.Pressed)] = new StateLook { Fill = S(30, 68, 92, 224, 242, 254), Border = S(56, 189, 248, 7, 89, 133) },
			// 00:4776, light 00:4957 (.acc-hdr.hov)
			[(ElementKind.Accordion, "Closed", StateSlot.Hover)] = new StateLook { Fill = S(54, 54, 60, 228, 232, 238) },
			// 00:4777, light 00:4958 (.acc-hdr.prs)
			[(ElementKind.Accordion, "Closed", StateSlot.Pressed)] = new StateLook { Fill = S(36, 36, 40, 216, 224, 234) },
			// 00:4783, light 00:4964 (.acc-hdr.hov)
			[(ElementKind.Accordion, "Open", StateSlot.Hover)] = new StateLook { Fill = S(36, 70, 92, 206, 234, 252) },
			// 00:4784, light 00:4965 (.acc-hdr.prs)
			[(ElementKind.Accordion, "Open", StateSlot.Pressed)] = new StateLook { Fill = S(24, 48, 64, 186, 224, 248) },
			// 00:4869, light 00:5050 (.opt.sel.prs)
			[(ElementKind.Segmented, "Fill.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:4870, light 00:5051 (.tab.sel.prs)
			[(ElementKind.TabStrip, "Line.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(35, 35, 38, 210, 222, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:4871, light 00:5052 (.opt.sel.prs)
			[(ElementKind.Segmented, "Inline.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 3, 105, 161), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:3984, light 00:4039 (.dnd-line)
			[(ElementKind.ListBox, "Reorder", StateSlot.DropPlace)] = new StateLook { Fill = S(56, 189, 248, 2, 132, 199) },
			// 00:3824, light 00:3890 (.tbox.drop-active)
			[(ElementKind.ListBox, "Target", StateSlot.DropPlace)] = new StateLook { Border = S(56, 189, 248, 2, 132, 199) },
			// 00:7076, light 00:7093 (.keybox.unset.dis)
			[(ElementKind.KeyBox, "Plain", StateSlot.Disabled)] = new StateLook { Fill = S(42, 42, 44, 236, 236, 238), Border = S(62, 62, 66, 206, 206, 210), Text = S(116, 116, 122, 126, 126, 132) },
			// 05:1274, light 05:1313 (.kx)
			[(ElementKind.KeyBox, "Clear", StateSlot.Disabled)] = new StateLook { Text = S(96, 96, 102, 146, 146, 152) },
			// 00:3633, light 00:3697 (.st-row.ghost)
			[(ElementKind.ListRow, "Ghost", StateSlot.DragUnderWay)] = new StateLook { Fill = S(28, 32, 36, 240, 246, 252), Border = S(74, 86, 98, 164, 192, 214), Text = S(122, 128, 136, 138, 148, 158) },
			// 00:6106, light 00:6298 (.src-row.s07.ghost)
			[(ElementKind.ListRow, "Faded", StateSlot.DragUnderWay)] = new StateLook { Border = S(76, 118, 146, 164, 192, 214) },
			// 00:3672, light 00:3735 (.st-row.dragged)
			[(ElementKind.ListRow, "Float", StateSlot.DragUnderWay)] = new StateLook { Fill = S(30, 68, 92, 224, 242, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(255, 255, 255, 15, 23, 42), Shadow = (2f, 2f, S(16, 16, 18, 198, 206, 216)) },
			// 00:5080, light 00:5304 (.num.n01.hov)
			[(ElementKind.NumberBox, "Plain", StateSlot.Hover)] = new StateLook { Fill = S(60, 60, 64, 255, 255, 255), Border = S(122, 122, 130, 118, 132, 146) },
			// 00:5081, light 00:5305 (.num.n01.prs)
			[(ElementKind.NumberBox, "Plain", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 246, 250, 254), Border = S(56, 189, 248, 2, 132, 199) },
			// 00:5114, light 00:5338 (.hov)
			[(ElementKind.NumberBox, "CompactArrow", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:5115, light 00:5339 (.prs)
			[(ElementKind.NumberBox, "CompactArrow", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:2577, light 00:2734 (.btn.ico-xs.hov)
			[(ElementKind.Button, "IconXs", StateSlot.Hover)] = new StateLook { Fill = S(62, 62, 68, 232, 236, 242), Border = S(104, 104, 112, 148, 154, 164), Text = S(244, 244, 248, 26, 26, 26) },
			// 00:2578, light 00:2735 (.btn.ico-xs.prs)
			[(ElementKind.Button, "IconXs", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 216, 224, 234), Border = S(70, 70, 76, 132, 140, 152), Text = S(190, 190, 196, 26, 26, 26) },
			// 00:2889, light 00:2930 (.btn.ico-xs.dis)
			[(ElementKind.Button, "IconXs", StateSlot.Disabled)] = new StateLook { Fill = S(39, 39, 42, 238, 238, 240), Border = S(58, 58, 62, 208, 208, 212), Text = S(96, 96, 102, 146, 146, 152) },
			// 00:5622, light 00:5855 (.gear-btn.hov)
			[(ElementKind.Button, "Gear", StateSlot.Hover)] = new StateLook { Fill = S(62, 62, 68, 232, 236, 242), Border = S(104, 104, 112, 148, 154, 164), Text = S(244, 244, 248, 15, 23, 42) },
			// 00:5623, light 00:5856 (.gear-btn.prs)
			[(ElementKind.Button, "Gear", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 216, 224, 234), Border = S(70, 70, 76, 132, 140, 152), Text = S(196, 196, 202, 15, 23, 42) },
			// 00:5626, light 00:5859 (.gear-btn.has-custom.hov)
			[(ElementKind.Button, "Gear.Custom", StateSlot.Hover)] = new StateLook { Fill = S(34, 72, 98, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:5627, light 00:5860 (.gear-btn.has-custom.prs)
			[(ElementKind.Button, "Gear.Custom", StateSlot.Pressed)] = new StateLook { Fill = S(20, 48, 66, 176, 222, 250), Border = S(56, 189, 248, 7, 89, 133), Text = S(186, 230, 253, 12, 74, 110) },
			// 00:5630, light 00:5863 (.gear-btn.has-custom.hov)
			[(ElementKind.Button, "Gear.Selected.Custom", StateSlot.Hover)] = new StateLook { Fill = S(30, 76, 106, 164, 218, 250), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:5640, light 00:5873 (.gear-btn.g07.hov)
			[(ElementKind.Button, "Gear07", StateSlot.Hover)] = new StateLook { Fill = S(64, 64, 70, 232, 236, 242), Border = S(108, 108, 116, 148, 154, 164), Text = S(244, 244, 248, 15, 23, 42) },
			// 00:5641, light 00:5874 (.gear-btn.g07.prs)
			[(ElementKind.Button, "Gear07", StateSlot.Pressed)] = new StateLook { Fill = S(40, 40, 44, 216, 224, 234), Border = S(72, 72, 78, 132, 140, 152), Text = S(196, 196, 202, 15, 23, 42) },
			// 00:5644, light 00:5877 (.gear-btn.g07.has-custom.hov)
			[(ElementKind.Button, "Gear07.Custom", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:5645, light 00:5878 (.gear-btn.g07.has-custom.prs)
			[(ElementKind.Button, "Gear07.Custom", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 7, 89, 133), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:5650, light 00:5883 (.gear-btn.g07.hov)
			[(ElementKind.Button, "Gear07.Selected", StateSlot.Hover)] = new StateLook { Fill = S(64, 64, 70, 232, 236, 242), Border = S(108, 108, 116, 148, 154, 164), Text = S(244, 244, 248, 15, 23, 42) },
			// 00:5651, light 00:5884 (.gear-btn.g07.prs)
			[(ElementKind.Button, "Gear07.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(40, 40, 44, 216, 224, 234), Border = S(72, 72, 78, 132, 140, 152), Text = S(196, 196, 202, 15, 23, 42) },
			// 00:5654, light 00:5887 (.gear-btn.g07.has-custom.hov)
			[(ElementKind.Button, "Gear07.Selected.Custom", StateSlot.Hover)] = new StateLook { Fill = S(38, 84, 114, 198, 232, 252), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 12, 74, 110) },
			// 00:5655, light 00:5888 (.gear-btn.g07.has-custom.prs)
			[(ElementKind.Button, "Gear07.Selected.Custom", StateSlot.Pressed)] = new StateLook { Fill = S(22, 54, 74, 176, 222, 250), Border = S(56, 189, 248, 7, 89, 133), Text = S(224, 242, 254, 12, 74, 110) },
			// 00:5533, light 00:5766 (.hk-cell.hov)
			[(ElementKind.KeyBox, "Cell", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5534, light 00:5767 (.hk-cell.prs)
			[(ElementKind.KeyBox, "Cell", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5542, light 00:5775 (.hk-cell.hov)
			[(ElementKind.KeyBox, "Cell.Selected", StateSlot.Hover)] = new StateLook { Fill = S(30, 68, 92, 244, 250, 255), Border = S(125, 211, 252, 3, 105, 161), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5543, light 00:5776 (.hk-cell.prs)
			[(ElementKind.KeyBox, "Cell.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(20, 48, 66, 232, 246, 254), Border = S(56, 189, 248, 7, 89, 133), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5556, light 00:5789 (.hk-cell.h07.hov)
			[(ElementKind.KeyBox, "Cell07", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5557, light 00:5790 (.hk-cell.h07.prs)
			[(ElementKind.KeyBox, "Cell07", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5563, light 00:5796 (.hk-cell.h07.hov)
			[(ElementKind.KeyBox, "Cell07.Selected", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5564, light 00:5797 (.hk-cell.h07.prs)
			[(ElementKind.KeyBox, "Cell07.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5537, light 00:5770 (.hx.hov)
			[(ElementKind.KeyBox, "CellClear", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:5538, light 00:5771 (.hx.prs)
			[(ElementKind.KeyBox, "CellClear", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:5577, light 00:5810 (.clbl-field.hov)
			[(ElementKind.TextField, "Cell", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5578, light 00:5811 (.clbl-field.prs)
			[(ElementKind.TextField, "Cell", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(240, 240, 240, 26, 26, 26) },
			// 00:5585, light 00:5818 (.clbl-field.hov)
			[(ElementKind.TextField, "Cell.Selected", StateSlot.Hover)] = new StateLook { Fill = S(30, 68, 92, 244, 250, 255), Border = S(125, 211, 252, 3, 105, 161), Text = S(255, 255, 255, 26, 26, 26) },
			// 00:5586, light 00:5819 (.clbl-field.prs)
			[(ElementKind.TextField, "Cell.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(20, 48, 66, 232, 246, 254), Border = S(56, 189, 248, 7, 89, 133), Text = S(224, 242, 254, 26, 26, 26) },
			// 00:5600, light 00:5833 (.clbl-field.h07.hov)
			[(ElementKind.TextField, "Cell07", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(236, 236, 240, 26, 26, 26) },
			// 00:5601, light 00:5834 (.clbl-field.h07.prs)
			[(ElementKind.TextField, "Cell07", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(236, 236, 240, 26, 26, 26) },
			// 00:5608, light 00:5841 (.clbl-field.h07.hov)
			[(ElementKind.TextField, "Cell07.Selected", StateSlot.Hover)] = new StateLook { Fill = S(56, 56, 62, 248, 251, 254), Border = S(112, 112, 120, 118, 132, 146), Text = S(236, 236, 240, 26, 26, 26) },
			// 00:5609, light 00:5842 (.clbl-field.h07.prs)
			[(ElementKind.TextField, "Cell07.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(38, 38, 42, 240, 248, 254), Border = S(56, 189, 248, 2, 132, 199), Text = S(236, 236, 240, 26, 26, 26) },
			// 00:4818, light 00:4999 (.cell-cb.hov)
			[(ElementKind.CheckBox, "Cell", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:4819, light 00:5000 (.cell-cb.prs)
			[(ElementKind.CheckBox, "Cell", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:4825, light 00:5006 (.cell-cb.on.hov)
			[(ElementKind.CheckBox, "Cell.On", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:4826, light 00:5007 (.cell-cb.on.prs)
			[(ElementKind.CheckBox, "Cell.On", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:4841, light 00:5022 (.cell-cb.hov)
			[(ElementKind.CheckBox, "Cell.Selected", StateSlot.Hover)] = new StateLook { Fill = S(66, 66, 72, 242, 247, 252), Border = S(146, 146, 154, 2, 132, 199) },
			// 00:4842, light 00:5023 (.cell-cb.prs)
			[(ElementKind.CheckBox, "Cell.Selected", StateSlot.Pressed)] = new StateLook { Fill = S(44, 44, 48, 224, 242, 254), Border = S(56, 189, 248, 3, 105, 161) },
			// 00:4845, light 00:5026 (.cell-cb.on.hov)
			[(ElementKind.CheckBox, "Cell.Selected.On", StateSlot.Hover)] = new StateLook { Fill = S(96, 206, 250, 3, 105, 161), Border = S(125, 211, 252, 3, 105, 161), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:4846, light 00:5027 (.cell-cb.on.prs)
			[(ElementKind.CheckBox, "Cell.Selected.On", StateSlot.Pressed)] = new StateLook { Fill = S(24, 152, 212, 7, 89, 133), Border = S(56, 189, 248, 7, 89, 133), Text = S(20, 24, 28, 255, 255, 255) },
			// 00:4531, light 00:4658 (.btn.ico-xs.i07.hov)
			[(ElementKind.Button, "IconXs07", StateSlot.Hover)] = new StateLook { Fill = S(72, 72, 76, 232, 236, 242), Border = S(118, 118, 124, 148, 154, 164), Text = S(255, 255, 255, 15, 23, 42) },
			// 00:4532, light 00:4659 (.btn.ico-xs.i07.prs)
			[(ElementKind.Button, "IconXs07", StateSlot.Pressed)] = new StateLook { Fill = S(46, 46, 50, 216, 224, 234), Border = S(88, 88, 94, 132, 140, 152), Text = S(224, 224, 228, 15, 23, 42) },
			// 00:4530, light 00:4657 (.btn.ico-xs.i07.dis)
			[(ElementKind.Button, "IconXs07", StateSlot.Disabled)] = new StateLook { Fill = S(44, 44, 46, 236, 236, 238), Border = S(66, 66, 70, 206, 206, 210), Text = S(118, 118, 126, 126, 126, 132) },
		};

		// A state colour: its dark and its light value
		/// <summary>No paint: a table cell of a row lifted by a drag lets the row's own lifted box show through (.1).</summary>
		internal static readonly Ink SeeThrough = Ink.State(Color.Transparent, Color.Transparent);

		private static Ink S(int r, int g, int b, int lr, int lg, int lb) => Ink.State(Color.FromArgb(r, g, b), Color.FromArgb(lr, lg, lb));
	}
}
