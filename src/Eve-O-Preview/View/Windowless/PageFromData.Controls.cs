using System;
using System.Collections.Generic;
using System.Drawing;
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

		internal static bool HasClass(ElementData data, string name)
		{
			return data?.Classes != null && data.Classes.Split(' ').Contains(name);
		}

		// A Knob slider's drawn lag (SliderElement.KnobLag): its .fill's width share less its .knob's left share, where it draws both as shares
		private static float? KnobLagOf(ElementData data)
		{
			ElementData knob = data.Descendants().FirstOrDefault(d => d.DrawnBy == data.Name && PageFromData.HasClass(d, "knob"));
			ElementData fill = data.Descendants().FirstOrDefault(d => d.DrawnBy == data.Name && PageFromData.HasClass(d, "fill"));
			float? left = PageFromData.Share(knob?.Abs != null && knob.Abs.Length > 3 ? knob.Abs[3] : null);
			float? width = PageFromData.Share(fill?.SpecW);
			return left.HasValue && width.HasValue ? width - left : null;
		}

		// "82%" as 0.82; null where it is no share
		private static float? Share(string value)
		{
			return value != null && value.EndsWith("%", StringComparison.Ordinal)
				&& float.TryParse(value.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out float percent) ? percent / 100f : (float?)null;
		}

		/// <summary>
		/// The state looks a recorded element takes where 00 draws its class apart (R-124): a small icon button (.btn.ico-xs) takes 04's (00
		/// section 1, "04 .ico-xs"), 07's its own (00's .i07: its hover and pressed are 07's .btn's, its greyed look its own), 03's are its
		/// .btn's (00's .i03); a check box, key box or text box in a table cell (.cell-cb, .hk-cell, .clbl-field) is a grid cell (GridCell,
		/// step 6): 07's look on 07, 03's elsewhere (01's .p03-card cells are 03's), by its row (tr.sel, tr.off); 02's picked file's clear
		/// button (.fx) its own (FileClear)
		/// </summary>
		private static void TakeLookVariant(Element element, ElementData data, Built built)
		{
			string page = built.Page ?? string.Empty;
			if (element is ButtonElement button && PageFromData.HasClass(data, "ico-xs") && button.Style == ButtonStyle.Normal)
			{
				button.LookVariant = page.StartsWith("04-", StringComparison.Ordinal) ? "IconXs" : page.StartsWith("07-", StringComparison.Ordinal) ? "IconXs07" : null;
				return;
			}

			if (element is ButtonElement clear && PageFromData.HasClass(data, "fx") && clear.Style == ButtonStyle.Bare)
			{
				// the picked file's clear button (02's .file-tb .fx): its own hover and press, not a window close button's
				clear.LookVariant = "FileClear";
				return;
			}

			GridCell cell = PageFromData.HasClass(data, "cell-cb") || PageFromData.HasClass(data, "hk-cell") || PageFromData.HasClass(data, "clbl-field")
				? new GridCell(page.StartsWith("07-", StringComparison.Ordinal)) { SelectedRow = PageFromData.InRow(data, "sel"), OffRow = PageFromData.InRow(data, "off") }
				: null;
			switch (element)
			{
				case CheckBoxElement box when cell != null:
					box.Cell = cell;
					break;
				case KeyBoxElement key when cell != null:
					key.Cell = cell;
					break;
				case TextFieldElement field when cell != null:
					field.Cell = cell;
					break;
			}
		}

		// Whether a node stands in a row of a class (a table's tr.sel or tr.off, recorded as its row box's classes)
		private static bool InRow(ElementData data, string rowClass)
		{
			for (ElementData walk = data.Parent; walk != null; walk = walk.Parent)
			{
				if (PageFromData.HasClass(walk, rowClass))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// The look a button's record draws it in (ButtonElement.RecordedLook), one builder for both styles that take one, or null: a Bare
		/// button: its fill and its border all round or its sides, or none where it names no colour (the title bar's buttons, transparent at
		/// rest); its glyph's ink from its drawn icon, else its own; its radius as drawn (none: 0). A Normal button at rest (E1: 04's
		/// .btn.ico-xs, .ico-add, .ico-rem): its fill, border, text ink (its own or its drawn parts') and radius; null where those are the
		/// generic button's tokens and radius (it paints the fixed look; 02's .btn.mv draws the generic colours at radius 4, so it takes a
		/// look). One the record draws disabled (.ico-xs.dis) keeps the look's colours (its disabled colours are TakeDisabledLook's, not a look
		/// at rest) and takes only its radius, where that is not the generic button's. A Danger button at rest whose record names colours of its
		/// own (07's card buttons: SetupCardBtnDanger*): those, each the Danger token where it names none; null where they are the Danger
		/// tokens. Any other style: null
		/// </summary>
		private static ButtonLook RecordedLookOf(ElementData data, ButtonStyle style)
		{
			if (style == ButtonStyle.Danger)
			{
				return PageFromData.DangerLookOf(data);
			}

			bool bare = style == ButtonStyle.Bare;
			if (!bare && style != ButtonStyle.Normal)
			{
				return null;
			}

			float radius = data.Radius?[0] ?? (bare ? 0f : ButtonElement.ButtonRadius);
			if (!bare && data.State == nameof(ElementStates.Disabled))
			{
				return radius == ButtonElement.ButtonRadius ? null : new ButtonLook { Radius = radius };
			}

			Token? fill = PageFromData.TokenOf(data, "fill");
			// A bare button's border as a box draws it, side by side where its sides differ; a Normal button's all round
			(Token? border, (float Width, Token Ink)?[] sides) = bare ? PageFromData.BorderOf(data, PageFromData.TokenOf(data, "border")) : (PageFromData.TokenOf(data, "border"), null);
			Token? parts = PageFromData.DrawnParts(data).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
			// A bare button's glyph takes its drawn icon's ink, else its own where the button is its icon (02's .fx, a picked file's clear button);
			// a Normal button's text its own, else its drawn parts'
			Token? ink = bare ? parts ?? PageFromData.TokenOf(data, "text") : PageFromData.TokenOf(data, "text") ?? parts;
			bool none = bare
				? fill == null && border == null && sides == null
				: (fill ?? Token.ButtonBack) == Token.ButtonBack && (border ?? Token.ButtonBorder) == Token.ButtonBorder && (ink ?? Token.ButtonText) == Token.ButtonText
					&& radius == ButtonElement.ButtonRadius;
			if (none && bare && data.Radius != null && radius != ButtonElement.BareRadius && data.Tokens.Values.Contains("state"))
			{
				// a bare button drawn only in a pointer's state (02's picked file's .fx.hov, .fx.prs: its colours the state's): its radius as drawn
				return new ButtonLook { Radius = radius };
			}

			return none ? null : new ButtonLook { Fill = fill, Border = border, Sides = sides, Radius = radius, Ink = ink };
		}

		// A Danger button's own colours at rest, or null where its record names the Danger tokens (or none) or draws it disabled
		private static ButtonLook DangerLookOf(ElementData data)
		{
			Token? fill = PageFromData.TokenOf(data, "fill"), border = PageFromData.TokenOf(data, "border"), ink = PageFromData.TokenOf(data, "text");
			bool own = (fill ?? Token.DangerBack) != Token.DangerBack || (border ?? Token.DangerBorder) != Token.DangerBorder || (ink ?? Token.DangerText) != Token.DangerText;
			return !own || data.State == nameof(ElementStates.Disabled) ? null
				: new ButtonLook { Fill = fill, Border = border, Ink = ink, Radius = data.Radius?[0] ?? ButtonElement.ButtonRadius };
		}

		// A check box's ticked glyph part (a Label with a glyph that fills or borders, drawn Checked and not greyed), only where its colours are
		// not the style's ticked box in either theme (07's locked .ck.lock draws its .g.on greyed: SetupWizardStatesCkGChecked*); every other
		// such part (01's .ck .g.on, the .cb .box.on) draws the style's colours under other names and gives no look. Null: none
		private static ElementData OwnTickPart(ElementData data, CheckBoxStyle style)
		{
			ElementData part = PageFromData.DrawnParts(data).FirstOrDefault(d => d.Kind == nameof(ElementKind.Label) && d.Glyph != null
				&& (d.Tokens.ContainsKey("fill") || d.Tokens.ContainsKey("border")));
			if (part == null || !(PageFromData.DrawnIn(data, ElementStates.Checked) || PageFromData.DrawnIn(part, ElementStates.Checked))
				|| PageFromData.DrawnIn(data, ElementStates.Disabled) || PageFromData.DrawnIn(part, ElementStates.Disabled))
			{
				return null;
			}

			// the style's ticked box (CheckBoxElement's page look, ticked and live)
			(Token back, Token border, Token tick) = style == CheckBoxStyle.Glyph
				? (Token.CheckOnBack, Token.CheckOnBorder, Token.CheckTick)
				: (Token.FilledCheckOn, Token.FilledCheckOn, Token.FilledCheckTick);
			bool Own(string channel, Token generic) => PageFromData.TokenOf(part, channel) is Token drawn
				&& (Palette.Dark[drawn] != Palette.Dark[generic] || Palette.Light[drawn] != Palette.Light[generic]);
			return Own("fill", back) || Own("border", border) || Own("text", tick) ? part : null;
		}

		// The token a record draws on a channel where its colours are not the kind's own in either theme (the page wins), else null
		private static Token? DrawnOtherwise(ElementData data, string channel, Token own)
		{
			return data != null && PageFromData.TokenOf(data, channel) is Token drawn
				&& (Palette.Dark[drawn] != Palette.Dark[own] || Palette.Light[drawn] != Palette.Light[own]) ? drawn : (Token?)null;
		}

		// The parts a kind draws itself, in reading order

		private static IEnumerable<ElementData> DrawnParts(ElementData data)
		{
			return data.Descendants().Skip(1).Where(d => d.DrawnBy == data.Name);
		}

		/// <summary>
		/// The scroll bar a node draws beside its scrolling body (03's .ms-scroll-wrap with its .vsb and .thumb parts): a ScrollBarElement at the
		/// gutter's place, bound to the body, its thumb inset, as wide and as long as drawn
		/// </summary>
		private static void AddScrollBar(Element parent, ElementData data, Built built)
		{
			ElementData gutter = PageFromData.DrawnParts(data).FirstOrDefault(d => PageFromData.HasClass(d, "vsb"));
			ElementData thumb = gutter == null ? null : PageFromData.DrawnParts(data).FirstOrDefault(d => PageFromData.HasClass(d, "thumb"));
			if (thumb == null && PageFromData.BoxBarOf(data) is { } boxBar)
			{
				PageFromData.AddBarOverBoxes(parent, data, built, boxBar.Gutter, boxBar.Thumb);
				return;
			}

			ElementData body = data.Descendants().FirstOrDefault(d => d.ScrollPastCeiling || PageFromData.ScrollsInFrame(d));
			if (thumb == null || body == null || !(built.Elements.TryGetValue(body.Key, out Element made) && made is ScrollBoxElement scroll))
			{
				return;
			}

			(float Left, float Inset, float Width, float Length, float Radius, float? FullAtRestGap) drawn = PageFromData.ThumbOf(gutter, thumb);
			ScrollBarElement bar = new ScrollBarElement(gutter.Name, scroll, PageFromData.TokenOf(gutter, "fill") ?? Token.ScrollTrack, gutter.Border?[3] > 0f ? PageFromData.TokenOf(gutter, "border") : null,
				PageFromData.TokenOf(thumb, "fill") ?? Token.ScrollThumb, drawn.Left, drawn.Inset, drawn.Width, drawn.Length, drawn.Radius)
			{
				FullAtRestGap = drawn.FullAtRestGap,
			};

			// The full thumb as drawn, with the sample data only: a live bar draws it by the scroll (drift C12)
			if (bar.FullAtRestGap.HasValue && built.SampleRows)
			{
				bar.DrawFullUntilScrolled();
			}

			parent.Add(bar);
			built.Elements[gutter.Key] = bar;
			built.Links[bar] = new LayoutLink { Node = gutter.Name };
		}

		/// <summary>
		/// A drawn bar's thumb (.vsb .thumb): its left in the gutter; its inset from the side its CSS sets: its top, or its bottom where the drawn
		/// thumb of a scrolled state stands at the end (03's borin-kestrel-2, bottom:4px), the box's own place only where neither is set in px; its
		/// size and corner; and the gap under it where the drawing draws it filling the track while nothing scrolls: its CSS sets both its top and
		/// its bottom in px, so it stretches between them (.thumb.full, and the tallest 06's .thumb with top 24px and bottom 2px, drawn over a
		/// 100.5 px table in a 100 px body and a 22.5 px one in 246). A thumb set at one end only is drawn at that end
		/// </summary>
		internal static (float Left, float Inset, float Width, float Length, float Radius, float? FullAtRestGap) ThumbOf(ElementData gutter, ElementData thumb)
		{
			float inset = PageFromData.AbsPx(thumb, 0) ?? PageFromData.AbsPx(thumb, 2) ?? (thumb.Box.Top - gutter.Box.Top);
			return (thumb.Box.Left - gutter.Box.Left, inset, thumb.Box.Width, thumb.Box.Height, thumb.Radius?[0] ?? 0f,
				PageFromData.AbsPx(thumb, 0).HasValue ? PageFromData.AbsPx(thumb, 2) : null);
		}

		/// <summary>
		/// A framed list's clipping body (.tbox .tscroll: 06's import preview table, 01's, 03's, 04's and 07's tables): its list scrolls, holds
		/// no list row (a ListBoxElement scrolls its rows itself) and draws its scroll bar (.vsb with its .thumb), so the body scrolls in it as
		/// a ScrollBoxElement and the bar follows it (AddScrollBar; 1174 log 2026-12-09)
		/// </summary>
		internal static bool ScrollsInFrame(ElementData data)
		{
			ElementData list = data.Parent;
			return PageFromData.ScrollsBesideBoxBar(data) || (data.Clip && list != null && list.Scroll && list.Kind == nameof(ElementKind.ListBox)
				&& !list.Descendants().Any(d => d.Kind == nameof(ElementKind.ListRow))
				&& PageFromData.DrawnParts(list).Any(d => PageFromData.HasClass(d, "vsb"))
				&& PageFromData.DrawnParts(list).Any(d => PageFromData.HasClass(d, "thumb")));
		}

		/// <summary>
		/// The setup wizard's framed table body (07's wizard-2 and wizard-3: .igrid.has-sb .igrid-scroll, the table in it): the frame draws its
		/// scroll bar as boxes of its own beside the body (.sb-v with its .sb-thumb, BoxBarOf), so the body scrolls in the frame as a
		/// ScrollBoxElement, held at its drawn height (FloorFlow), and the frame keeps its drawn viewport (LayoutNode: a ScrollAreaNode)
		/// </summary>
		internal static bool ScrollsBesideBoxBar(ElementData data)
		{
			ElementData frame = data.Parent;
			return data.Clip && frame != null && PageFromData.HasClass(data, "igrid-scroll") && PageFromData.HasClass(frame, "has-sb")
				&& PageFromData.BoxBarOf(frame) != null;
		}

		// The scroll bar a frame draws as boxes of its own (07's .igrid.has-sb: its .sb-v gutter and the .sb-thumb in it), or null
		private static (ElementData Gutter, ElementData Thumb)? BoxBarOf(ElementData frame)
		{
			if (!PageFromData.HasClass(frame, "has-sb"))
			{
				return null;
			}

			ElementData gutter = frame.Children.FirstOrDefault(c => c.DrawnBy == null && PageFromData.HasClass(c, "sb-v"));
			ElementData thumb = gutter?.Children.FirstOrDefault(c => c.DrawnBy == null && PageFromData.HasClass(c, "sb-thumb"));
			return thumb == null ? null : (gutter, thumb);
		}

		/// <summary>
		/// The live bar over a scroll bar a frame draws as boxes (BoxBarOf): the boxes stay as built and drawn, and while the body's rows run past
		/// it a ScrollBarElement over the gutter draws the track and the thumb by the scroll (as long as the drawn thumb), takes the thumb's drag,
		/// a press beside it and the wheel (ScrollBarElement.OverBoxes). While nothing scrolls it is hidden: the boxes show as drawn
		/// </summary>
		private static void AddBarOverBoxes(Element parent, ElementData data, Built built, ElementData gutter, ElementData thumb)
		{
			ElementData body = data.Children.FirstOrDefault(PageFromData.ScrollsBesideBoxBar);
			if (body == null || !(built.Elements.TryGetValue(body.Key, out Element made) && made is ScrollBoxElement scroll)
				|| !built.Elements.TryGetValue(gutter.Key, out Element boxes))
			{
				return;
			}

			(float Left, float Inset, float Width, float Length, float Radius, float? FullAtRestGap) drawn = PageFromData.ThumbOf(gutter, thumb);
			ScrollBarElement bar = new ScrollBarElement(gutter.Name + ScrollBarElement.OverBoxesSuffix, scroll, PageFromData.TokenOf(gutter, "fill") ?? Token.ScrollTrack, null,
				PageFromData.TokenOf(thumb, "fill") ?? Token.ScrollThumb, drawn.Left, drawn.Inset, drawn.Width, drawn.Length, drawn.Radius)
			{
				OverBoxes = boxes,
			};

			parent.Add(bar);
		}

		/// <summary>
		/// A part its owner's kind draws itself, drawn see-through in the record (R-48): draws it at that opacity while disabled, as the record
		/// draws it in a disabled owner (02's .cmb.dis .csw and .chip.dis .cd at 0.35). The side menu's bar is the press animation's own
		/// (MenuItemElement's frames, the drawing's values: EngineRound6StillsTests). Any other is refused: its kind doesn't draw it
		/// see-through. madeOf: the element built for an owner's record (a state of ViewStates other than the one it builds: the element at the
		/// place), or null for the element built of the record itself (built.Elements)
		/// </summary>
		internal static void TakePartOpacity(ViewData view, Built built, Func<ElementData, Element> madeOf = null)
		{
			foreach (ElementData part in view.Elements.Where(e => e.DrawnBy != null && e.Opacity != null))
			{
				ElementData owner = view.Elements.FirstOrDefault(e => e.Name == part.DrawnBy);
				if (owner != null && PageFromData.NeverBuilt(owner, built))
				{
					// No element of its owner is built, nor of it: the mock-up document's own (02's specimen rows), a list's sample row (the
					// template is built in its place, README 8.8) or a record left out (Built.LeaveOut: a table's recorded body rows)
					continue;
				}

				Element made = owner == null ? null : madeOf != null ? madeOf(owner) : built.Elements.TryGetValue(owner.Key, out Element element) ? element : null;
				(float Dark, float Light) opacity = (part.Opacity[0], part.Opacity[1]);
				string stem = part.Name.Split('#')[0];
				// Drawn disabled in its record (built disabled of it, PageFromData.Create); in another state the element at its place may be
				// built of an enabled record, and takes the look for the state that greys it
				bool disabled = owner?.State == nameof(ElementStates.Disabled);
				switch (made)
				{
					case DropDownElement box when stem == "csw" && disabled:
						box.DisabledSquareOpacity = opacity;
						break;
					case ChipElement chip when stem == "cd" && disabled:
						chip.DisabledDotOpacity = opacity;
						break;
					case MenuItemElement _ when stem == "bar":
						break;
					default:
						throw new NotSupportedException($"{part.Name}: drawn see-through by {part.DrawnBy}, whose kind doesn't draw it so");
				}
			}
		}

		// Whether a node is the mock-up document's furniture or stands in it; internal for EngineRound6OpacityTests (test seam), which skips the
		// same nodes
		internal static bool InFurniture(ElementData data) => PageFromData.SelfOrAncestor(data, walk => walk.Furniture);

		// Whether a node or one of its ancestors meets the test
		private static bool SelfOrAncestor(ElementData data, Func<ElementData, bool> test)
		{
			for (ElementData walk = data; walk != null; walk = walk.Parent)
			{
				if (test(walk))
				{
					return true;
				}
			}

			return false;
		}

		// Whether a record is never built as an element of its own, by the rules PageFromData.Add skips records by: the document's furniture, a
		// part its owner draws, a record left out, or a list's sample row (its template is built instead) while sample rows aren't built
		private static bool NeverBuilt(ElementData data, Built built) =>
			PageFromData.SelfOrAncestor(data, walk => walk.Furniture || walk.DrawnBy != null || PageFromData.NumberColumnChild(walk) || (built.LeaveOut?.Invoke(walk) ?? false)
				|| (!built.SampleRows && walk.Kind == nameof(ElementKind.ListRow) && walk.Parent != null && PageFromData.UnderList(walk)));

		// Whether a row stands under a list box (its template's row, PageFromData.Add), not under a plain box (01's hk-row under hk-list)
		private static bool UnderList(ElementData row) => PageFromData.SelfOrAncestor(row.Parent, list => list.Kind == nameof(ElementKind.ListBox));

		/// <summary>
		/// A viewport the view draws scrolled (03's scrolled view: ms-scroll-inner by 101.39 px): the scrolling body in it starts scrolled as
		/// drawn, at its end where the drawing scrolls it to the end of its drawn content (101.39 + 578 = ms-body's contentHeight 679.39), so it
		/// stays at the end in a language whose content is taller or shorter; by the drawn px otherwise
		/// </summary>
		private static void TakeDrawnScroll(ViewData view, Built built)
		{
			foreach (ElementData viewport in view.Elements.Where(e => e.Scrolled.HasValue))
			{
				ElementData body = viewport.Descendants().FirstOrDefault(d => d.ScrollPastCeiling);
				if (body == null || !(built.Elements.TryGetValue(body.Key, out Element made) && made is ScrollBoxElement scroll))
				{
					throw new NotSupportedException($"{viewport.Name}: drawn scrolled, but it holds no scrolling body");
				}

				float drawn = viewport.Scrolled.Value;
				bool atEnd = body.ContentHeight.HasValue && Math.Abs(drawn + viewport.Box.Height - body.ContentHeight.Value) < 0.5f;
				scroll.StartScrolled(drawn, atEnd);
			}
		}

		/// <summary>
		/// A cut name's tooltip the drawing shows open (.tt-tip) is no element of the page: the canvas shows the tip itself while its name is cut
		/// (Canvas.TooltipBounds). The name it belongs to, the nearest sibling before it that is or holds a cut user-data name, takes from it the
		/// tip's drawn max-width (06's 596 px: 06-profiles-import-preview.html 238), its drawn place where the tip belongs to the name itself
		/// (06's Source line: 40 px right of the name's left, 2.25 px under its bottom) and, where the name's text holds the tip's text, that part
		/// as the name the tip shows (06's path, after its fixed "Source:"). A tip with no such name is left out
		/// </summary>
		private static void TakeTip(ElementData tip, Built built)
		{
			List<ElementData> siblings = tip.Parent?.Children ?? new List<ElementData>();
			for (int i = siblings.IndexOf(tip) - 1; i >= 0; i--)
			{
				ElementData name = siblings[i].Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.Label) && d.Text != null && d.Text.Sample && d.Text.Ellipsis);
				if (name == null || !built.Elements.TryGetValue(name.Key, out Element made) || !(made is LabelElement label))
				{
					continue;
				}

				label.TipMaxWidth = ElementData.Px(tip.MaxW);
				if (ReferenceEquals(name, siblings[i]))
				{
					label.TipOffset = new PointF(tip.Box.Left - name.Box.Left, tip.Box.Top - name.Box.Bottom);
				}

				string shown = tip.Text?.Source;
				if (!string.IsNullOrEmpty(shown) && shown != label.Text && label.Text.Contains(shown, StringComparison.Ordinal))
				{
					label.NamePart = shown;
				}

				return;
			}
		}

		/// <summary>
		/// A list's frame with no row of a list under it (.tbox round a table: 01's Login screens dialog, 03's overwrite confirmation and
		/// characters table; od DECIDED 2026-12-08T11:36Z): nothing to select, so a box and no Tab stop, with the frame its record draws (the
		/// .tbox's fill, border and radius 6; none where it draws none, as 04's glist-rows inside its glist) and its children clipped at its
		/// rounded inside. It grows with its table's rows as any box does; the controls in the cells keep their own Tab stops, and a scrolling
		/// one keeps its body and bar (AddScrollBar)
		/// </summary>
		private static BoxElement FramedBox(ElementData data)
		{
			BoxElement frame = new BoxElement(data.Name)
			{
				Fill = PageFromData.TokenOf(data, "fill"),
				Radius = data.Radius?[0] ?? 0f,
				Clips = true,
			};
			frame.ClipCorner = frame.Radius;
			(frame.Border, frame.Sides) = PageFromData.BorderOf(data, PageFromData.TokenOf(data, "border"));
			return frame;
		}

		/// <summary>An absolute box's side (0 top, 1 right, 2 bottom, 3 left) where its CSS sets it in px</summary>
		private static float? AbsPx(ElementData data, int side)
		{
			string value = data.Abs != null && data.Abs.Length > side ? data.Abs[side] : null;
			return value != null && value.EndsWith("px", StringComparison.Ordinal)
				&& float.TryParse(value.Substring(0, value.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out float px) ? px : (float?)null;
		}

		// A number box's arrow column (.ud, .nsp) the record keeps as a child of its own, not drawn by the box (03's specimen): the box draws it
		private static bool NumberColumnChild(ElementData data) =>
			data.DrawnBy == null && data.Parent?.Kind == nameof(ElementKind.NumberBox) && (PageFromData.HasClass(data, "ud") || PageFromData.HasClass(data, "nsp"));

		/// <summary>
		/// A number box (.num, 01 462-478, 02, 03's compact .num with .ud, 07): its arrow column as wide as drawn (07's 14 px), and the value the
		/// mock-up draws (its sample, README 8.8; a page sets its own) with its digits after the point, inside the box's bounds
		/// </summary>
		private static NumberBoxElement NumberBox(ElementData data, string text)
		{
			// its arrow column a drawn part, or a child the record leaves undrawn by it (03's specimen .num's .ud: NumberColumnChild); a .ud column is
			// 03's Compact box whatever style the record names
			ElementData column = PageFromData.DrawnParts(data).FirstOrDefault(d => PageFromData.HasClass(d, "nsp") || PageFromData.HasClass(d, "ud"))
				?? data.Children.FirstOrDefault(PageFromData.NumberColumnChild);
			NumberBoxStyle style = PageFromData.HasClass(column, "ud") ? NumberBoxStyle.Compact : Enum.TryParse(data.Style, out NumberBoxStyle drawnStyle) ? drawnStyle : NumberBoxStyle.Wide;
			NumberBoxElement box = new NumberBoxElement(data.Name, style) { Enabled = !PageFromData.DrawnIn(data, ElementStates.Disabled) };
			if (column != null && column.BoxValues != null && column.Box.Width > 0f)
			{
				box.ArrowColumn = column.Box.Width;
			}
			else if (column == null && data.Kind == nameof(ElementKind.NumberBox) && PageFromData.DrawnParts(data).Any(d => PageFromData.HasClass(d, "nv")))
			{
				// its value drawn with no arrow column beside it (02's size boxes, .num holding its .nv alone): a box with no arrows
				box.ArrowColumn = 0f;
			}

			// The column's look as its record names it, drawn enabled: its fill and line, its glyph its own text colour or its arrows' (00's
			// .nsp span)
			Token? glyph = column == null ? null : PageFromData.TokenOf(column, "text") ?? column.Children.Select(c => PageFromData.TokenOf(c, "text")).FirstOrDefault(t => t.HasValue);
			if (column != null && box.Enabled && style != NumberBoxStyle.Compact && PageFromData.TokenOf(column, "fill") is Token back
				&& PageFromData.TokenOf(column, "border") is Token line && glyph.HasValue)
			{
				box.RecordedArrows = (back, line, glyph.Value);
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

		// The dashed outline an inline svg draws (.dprev-dash-svg): its stroke as the record gives it (StrokeData), in its token's colour; a
		// stroke with no token the engine has is a gap in the data, as a border side's (SideOf)
		private static Element DashedFrame(ElementData data)
		{
			StrokeData stroke = data.Stroke;
			if (!Enum.TryParse(stroke.Token, out Token colour))
			{
				throw new NotSupportedException($"{data.Name}: a stroke of {stroke.Width} px with no token the engine has ({stroke.Token})");
			}

			float dash = stroke.Dash != null && stroke.Dash.Length > 0 ? stroke.Dash[0] : 0f;
			float gap = stroke.Dash != null && stroke.Dash.Length > 1 ? stroke.Dash[1] : dash;
			return new DashedFrameElement(data.Name, stroke.Width, dash, gap, stroke.Inset, stroke.Radius, colour);
		}
	}
}
