using System;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The Select colour window's parts in a record (00-shared-states-and-pickers.html's part-select-colour and the dialogs of
	/// all-pages-cut-name-tooltip-and-colour-palette-states.html; kinds.tsv's ColorField .cp-sv, HueBar .cp-hue and ColorPreset .cp-sw; 09:07Z):
	/// each is built as the picker's own part, and the parts of one view share one picker. The picker opens with the colour of the palette cell
	/// the record draws chosen (.cp-sw.sel), else the first cell's. A cell's colour is its grid place's (Palette.PickerPresets; kinds.tsv: "by
	/// its grid place, a fixed colour"). The reticle and the hue mark are drawn by their parts (drawnBy), not built
	/// </summary>
	public static partial class PageFromData
	{
		private static Element PickerPart(ElementData data, Built built)
		{
			ColorPickerBody picker = built?.Picker ?? PageFromData.NewPicker(data);
			if (built != null)
			{
				built.Picker = picker;
			}

			switch (data.Kind)
			{
				case nameof(ElementKind.ColorField):
					// The reticle where the record draws it (.cp-ret: its middle in the field's inside, inside the 1 px border); with the
					// sample data only: a live picker places it by its colour (drift C11)
					ColorPickerBody.ColorFieldElement field = new ColorPickerBody.ColorFieldElement(picker, data.Name);
					ElementData reticle = PageFromData.DrawnParts(data).FirstOrDefault(d => d.Name.Split('#')[0] == "cp-ret");
					if (reticle != null && built != null && built.SampleRows && data.Box.Width > 2f && data.Box.Height > 2f)
					{
						field.DrawReticleAt(new PointF(
							(reticle.Box.X + (reticle.Box.Width / 2f) - data.Box.X - 1f) / (data.Box.Width - 2f),
							(reticle.Box.Y + (reticle.Box.Height / 2f) - data.Box.Y - 1f) / (data.Box.Height - 2f)));
					}

					return field;
				case nameof(ElementKind.HueBar):
					return new ColorPickerBody.HueBarElement(picker, data.Name);
				default:
					int index = PageFromData.PresetIndex(data);
					return new ColorPickerBody.PresetElement(picker, index, Palette.PickerPresets[index], data.Name);
			}
		}

		// The picker of a part's view: opened with the colour of the cell its record draws chosen
		private static ColorPickerBody NewPicker(ElementData data)
		{
			ElementData root = data;
			while (root.Parent != null)
			{
				root = root.Parent;
			}

			ElementData chosen = root.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.ColorPreset) && PageFromData.DrawnIn(d, ElementStates.Selected));
			return new ColorPickerBody(Palette.PickerPresets[chosen == null ? 0 : PageFromData.PresetIndex(chosen)], new ColorPickerTexts());
		}

		// A palette cell's grid place: its place among the cells of its grid
		private static int PresetIndex(ElementData data)
		{
			int index = data.Parent == null ? 0 : data.Parent.Children.Where(c => c.Kind == nameof(ElementKind.ColorPreset)).ToList().IndexOf(data);
			return Math.Max(0, index) % Palette.PickerPresets.Length;
		}
	}
}
