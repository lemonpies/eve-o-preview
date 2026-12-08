using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The controls PageFromData builds from the data's number box, toggle, radio and section (step 2, grouped A1): each as its kind, in the
	/// state the mock-up draws it. The parts a kind draws itself (the arrow column, the track, the circle, the section's header) are no
	/// elements; a label beside a toggle or a radio is a text of its own, laid out where the mock-up draws it, as a check box's label is, and a
	/// press on it acts on its control
	/// </summary>
	public static partial class PageFromData
	{
		// Whether the node is drawn in a state (the data may name several: "Disabled, Checked")
		private static bool DrawnIn(ElementData data, ElementStates state)
		{
			return data != null && Enum.TryParse(data.State, out ElementStates states) && (states & state) != 0;
		}

		private static bool HasClass(ElementData data, string name)
		{
			return data?.Classes != null && data.Classes.Split(' ').Contains(name);
		}

		// The parts a kind draws itself, in reading order
		private static IEnumerable<ElementData> DrawnParts(ElementData data)
		{
			return data.Descendants().Skip(1).Where(d => d.DrawnBy == data.Name);
		}

		/// <summary>
		/// A number box (.num, 01 462-478, 02, 03's compact .num with .ud, 07): its arrow column as wide as drawn (07's 14 px), and the value the
		/// mock-up draws (its sample, README 8.8; a page sets its own) with its digits after the point, inside the box's bounds
		/// </summary>
		private static NumberBoxElement NumberBox(ElementData data, string text)
		{
			NumberBoxStyle style = Enum.TryParse(data.Style, out NumberBoxStyle drawnStyle) ? drawnStyle : NumberBoxStyle.Wide;
			NumberBoxElement box = new NumberBoxElement(data.Name, style) { Enabled = !PageFromData.DrawnIn(data, ElementStates.Disabled) };
			ElementData column = PageFromData.DrawnParts(data).FirstOrDefault(d => PageFromData.HasClass(d, "nsp") || PageFromData.HasClass(d, "ud"));
			if (column != null && column.BoxValues != null && column.Box.Width > 0f)
			{
				box.ArrowColumn = column.Box.Width;
			}

			if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal drawn))
			{
				int point = text.IndexOf('.');
				box.DecimalPlaces = point < 0 ? 0 : text.Length - point - 1;
				box.Minimum = Math.Min(0m, drawn);
				box.Maximum = Math.Max(box.Maximum, drawn);
				box.Number = drawn;
			}

			return box;
		}

		/// <summary>
		/// A toggle (.tgl-wrap with its .tgl, 02 236-252): the wrapper is the toggle, its track a part it draws, on and greyed as the track or the
		/// wrapper is drawn; its label is the wrapper's text of its own
		/// </summary>
		private static ToggleElement Toggle(ElementData data)
		{
			ElementData track = PageFromData.DrawnParts(data).FirstOrDefault(d => d.Kind == nameof(ElementKind.Toggle)) ?? data;
			return new ToggleElement(data.Name, string.Empty, Enum.TryParse(data.Style, out ToggleStyle style) ? style : ToggleStyle.Small)
			{
				On = PageFromData.DrawnIn(track, ElementStates.Checked),
				Enabled = !PageFromData.DrawnIn(data, ElementStates.Disabled) && !PageFromData.DrawnIn(track, ElementStates.Disabled),
			};
		}

		/// <summary>
		/// A radio (.rb with its .rad, 03 206-216): selected where its circle is drawn on (.rad.on); the radios under one box are one group
		/// </summary>
		private static RadioElement Radio(ElementData data)
		{
			ElementData circle = PageFromData.DrawnParts(data).FirstOrDefault();
			return new RadioElement(data.Name, string.Empty, data.Parent?.Name, Enum.TryParse(data.Style, out RadioStyle style) ? style : RadioStyle.Plain)
			{
				Selected = PageFromData.HasClass(circle, "on") || PageFromData.DrawnIn(data, ElementStates.Checked),
				Enabled = !PageFromData.DrawnIn(data, ElementStates.Disabled),
			};
		}

		/// <summary>
		/// A collapsible section (.acc-item, 03 431-461): its header's title and value are parts it draws (the value in the accent's light blue
		/// where drawn .set), open and greyed as drawn; its body is a box of its own, shown while it is open
		/// </summary>
		private static AccordionElement Accordion(ElementData data, LayoutTexts texts, string language)
		{
			List<ElementData> words = PageFromData.DrawnParts(data).Where(d => d.Text != null).ToList();
			ElementData value = words.Skip(1).FirstOrDefault();
			AccordionElement section = new AccordionElement(data.Name, words.Count > 0 ? PageFromData.TextOf(words[0], texts, language) : string.Empty)
			{
				ValueText = value != null ? PageFromData.TextOf(value, texts, language) : null,
				ValueSet = PageFromData.HasClass(value, "set"),
				Enabled = !PageFromData.DrawnIn(data, ElementStates.Disabled),
			};
			section.Open = PageFromData.DrawnIn(data, ElementStates.Open);
			return section;
		}
	}
}
