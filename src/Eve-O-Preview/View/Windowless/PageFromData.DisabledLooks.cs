using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The disabled looks records draw, taken by one harvester: from an element's own record (Create), from a state of ViewStates other than
	/// the first that draws the element greyed, and from a companion record of the page (an excerpt, or a whole page drawn greyed:
	/// ExcerptPlaces.MatchCompanion). Each look is shown while the page disables the element, over the engine's disabled look
	/// </summary>
	public static partial class PageFromData
	{
		/// <summary>
		/// The disabled look a record draws for an element, where it draws it disabled: a button's fill, border and text (06's greyed Import in
		/// CharactersMsFootBtnSm*; its text its own or its drawn parts', 05's btn.dis); a drop-down's fill, border, .cv text and .ca "▼" (05's
		/// specimen cmb.dis; README section 2, the page wins over 00-shared); a key box's fill, border and content ink (04's .keybox.unset.dis);
		/// a check box's box, tick and label, ticked or not as drawn (04's .cb.dis); a chip's fill, border and text, on or not as drawn (02's
		/// .chip.dis); a text box's fill, border and text (02's .tb.dis); a label's text, itself or in a disabled row or control
		/// (.frow.dis .fl; Cause 1). Nothing for any other record or element
		/// </summary>
		internal static void TakeDisabledLook(Element made, ElementData drawn)
		{
			switch (made)
			{
				case ButtonElement button when drawn.State == nameof(ElementStates.Disabled):
					button.DisabledFill = PageFromData.TokenOf(drawn, "fill");
					button.DisabledBorder = PageFromData.TokenOf(drawn, "border");
					button.DisabledInk = PageFromData.OwnOrPartsInk(drawn);
					break;
				case DropDownElement dropDown when drawn.State == nameof(ElementStates.Disabled):
					Token? Part(string part) => PageFromData.DrawnParts(drawn).Where(d => PageFromData.HasClass(d, part)).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
					// its text the .cv's, else the text part's where it draws its value in a plain span (03's More settings Zoom direction)
					Token? value = Part("cv") ?? PageFromData.DrawnParts(drawn).Where(d => d.Text != null && !PageFromData.HasClass(d, "ca")).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
					dropDown.DisabledLook = (PageFromData.TokenOf(drawn, "fill"), PageFromData.TokenOf(drawn, "border"), value, Part("ca"));
					break;
				case KeyBoxElement key when drawn.Kind == nameof(ElementKind.KeyBox) && PageFromData.DrawnIn(drawn, ElementStates.Disabled):
					key.DisabledLook = (PageFromData.TokenOf(drawn, "fill"), PageFromData.TokenOf(drawn, "border"), PageFromData.OwnOrPartsInk(drawn));
					break;
				case CheckBoxElement box when drawn.Kind == nameof(ElementKind.CheckBox) && PageFromData.DrawnIn(drawn, ElementStates.Disabled):
					// The box its record draws as a part (.ck .g, .cb .box), else its part drawn ticked, else the record itself (.cell-cb); ticked where
					// the record or a part of it is drawn ticked (.ck.dis .g.on, .cb.dis .box.on); its label the label under it
					ElementData mark = PageFromData.DrawnParts(drawn).FirstOrDefault(d => d.Kind == nameof(ElementKind.Box))
						?? PageFromData.DrawnParts(drawn).FirstOrDefault(d => PageFromData.DrawnIn(d, ElementStates.Checked)) ?? drawn;
					bool ticked = PageFromData.DrawnIn(drawn, ElementStates.Checked) || PageFromData.DrawnParts(drawn).Any(d => PageFromData.DrawnIn(d, ElementStates.Checked));
					Token? label = drawn.Descendants().Skip(1).Where(d => d.DrawnBy == null && d.Kind == nameof(ElementKind.Label)).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
					box.DisabledLook = (ticked, PageFromData.TokenOf(mark, "fill"), PageFromData.TokenOf(mark, "border"), PageFromData.TokenOf(mark, "text"), label);
					break;
				case TextFieldElement field when drawn.Kind == nameof(ElementKind.TextField) && PageFromData.DrawnIn(drawn, ElementStates.Disabled):
					field.DisabledLook = (PageFromData.TokenOf(drawn, "fill"), PageFromData.TokenOf(drawn, "border"), PageFromData.TokenOf(drawn, "text"));
					break;
				case ChipElement chip when drawn.Kind == nameof(ElementKind.Chip) && PageFromData.DrawnIn(drawn, ElementStates.Disabled):
					chip.DisabledLook = (PageFromData.DrawnIn(drawn, ElementStates.Checked), PageFromData.TokenOf(drawn, "fill"), PageFromData.TokenOf(drawn, "border"),
						PageFromData.TokenOf(drawn, "text"));
					break;
				case LabelElement text when drawn.Kind == nameof(ElementKind.Label) && PageFromData.InDisabled(drawn) && PageFromData.TokenOf(drawn, "text") is Token ink:
					text.DisabledInk = ink;
					break;
			}
		}

		/// <summary>Whether an element has taken a disabled look (TakeDisabledLook) already.</summary>
		internal static bool HasDisabledLook(Element made)
		{
			switch (made)
			{
				case ButtonElement button:
					return button.DisabledFill != null || button.DisabledBorder != null || button.DisabledInk != null;
				case DropDownElement dropDown:
					return dropDown.DisabledLook != default;
				case KeyBoxElement key:
					return key.DisabledLook != default;
				case CheckBoxElement box:
					return box.DisabledLook.HasValue;
				case TextFieldElement field:
					return field.DisabledLook != default;
				case ChipElement chip:
					return chip.DisabledLook.HasValue;
				case LabelElement label:
					return label.DisabledInk.HasValue;
				default:
					return false;
			}
		}

		/// <summary>
		/// The disabled looks a companion record of the page draws (an excerpt, by its place on the page; a whole page drawn greyed, by place from
		/// its root: ExcerptPlaces.MatchCompanion): each element of the page the companion draws disabled takes its look (TakeDisabledLook), shown
		/// while the page disables it
		/// </summary>
		public static void TakeDisabledLooks(Canvas canvas, Built built, ViewData companion)
		{
			ViewData page = canvas.LayoutView ?? throw new InvalidOperationException("the canvas lays out no view built from layout data");
			foreach (KeyValuePair<ElementData, ElementData> place in ExcerptPlaces.MatchCompanion(page, companion))
			{
				if (built.Elements.TryGetValue(place.Value.Key, out Element made))
				{
					PageFromData.TakeDisabledLook(made, place.Key);
				}
			}
		}

		// A record's own text colour, or its drawn parts' (05's btn.dis draws IntelBtnText on its span and svg; a key box's keycap and words)
		private static Token? OwnOrPartsInk(ElementData drawn)
		{
			return PageFromData.TokenOf(drawn, "text") ?? PageFromData.DrawnParts(drawn).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
		}

		// Whether a record is drawn disabled, itself or under a record drawn disabled
		private static bool InDisabled(ElementData drawn)
		{
			for (ElementData walk = drawn; walk != null; walk = walk.Parent)
			{
				if (PageFromData.DrawnIn(walk, ElementStates.Disabled))
				{
					return true;
				}
			}

			return false;
		}
	}
}
