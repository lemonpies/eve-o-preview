using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		// The gears' chips as the table's records draw them, by the row (selected or not) and the gear (with settings of its own or not)
		private readonly Dictionary<(bool Selected, bool Custom), ButtonLook> _gearLooks = new Dictionary<(bool Selected, bool Custom), ButtonLook>();

		/// <summary>
		/// Whether a selected row's gear with settings has a chip of its own (03's tr.sel .gear-btn.has-custom), turned on by the page; the wizard's
		/// step 2 draws the same gear with settings on every row
		/// </summary>
		internal bool HasSelectedCustomGear { get; set; }

		/// <summary>
		/// Gives a row's gear the chip (fill, border and icon colour) of a character with settings of its own (03's .gear-btn.has-custom) or
		/// without, never the one its row's template happens to draw: the records' alternate rows draw a gear with settings, their plain and
		/// selected rows one without
		/// </summary>
		internal void GiveGearLook(string key, ButtonElement gear, bool custom)
		{
			ButtonLook look = this.GearLookOf(key == this._selected, custom);
			if (look == null || ReferenceEquals(gear.RecordedLook, look))
			{
				return;
			}

			gear.RecordedLook = look;
			gear.Invalidate();
		}

		// The chip of the first recorded gear of that kind in such a row, else in any row; null where no record draws one. No record draws a
		// selected row's gear with settings: where the page has one of its own, its colours are the drawing's (03 252 and 739) on that chip
		private ButtonLook GearLookOf(bool selected, bool custom)
		{
			if (this._gearLooks.TryGetValue((selected, custom), out ButtonLook known))
			{
				return known;
			}

			List<(bool Selected, ElementData Gear)> drawn = this.StatusTemplates()
				.SelectMany(t => t.Row.Descendants().Where(d => PageFromData.HasClass(d, "gear-btn")).Select(d => (Selected: t.Kind == RowKind.Selected, Gear: d)))
				.Where(g => PageFromData.HasClass(g.Gear, "has-custom") == custom)
				.ToList();
			ElementData donor = drawn.Where(g => g.Selected == selected).Concat(drawn).Select(g => g.Gear).FirstOrDefault();
			ButtonLook look = donor == null ? null : (PageFromData.Create(donor, this._states.Texts, this._states.Canvas.Language) as ButtonElement)?.RecordedLook;
			if (look != null && selected && custom && this.HasSelectedCustomGear)
			{
				look = new ButtonLook { Fill = Token.GearSelectedCustomBack, Border = Token.GearSelectedCustomBorder, Ink = Token.GearSelectedCustomText, Radius = look.Radius };
			}

			this._gearLooks[(selected, custom)] = look;
			return look;
		}
	}
}
