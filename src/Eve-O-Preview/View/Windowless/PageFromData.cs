using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A view's element tree from its layout data (README sections 6 and 10): one drawn element per mock-up element, of the kind kinds.tsv
	/// gave it, named as the data names it, so a page's code only binds behaviour to elements by name. A kind draws the parts its row says
	/// it draws (a button its icon and text, a drop-down its value and arrow); those are not elements of their own. A list's row template
	/// comes from the data (Templates), never its sample rows: the page adds its real rows, the pictures the mock-up's sample data. The
	/// mock-up document's own furniture is never built
	/// </summary>
	public static partial class PageFromData
	{
		/// <summary>What Build made: the elements by name and each list's row template (its drawn rows' variants and their parts, RowTemplate).</summary>
		public sealed class Built
		{
			/// <summary>The built elements by their stable ids (a page's names file, P1-3), or by name where the record gives no id.</summary>
			public Dictionary<string, Element> Elements { get; } = new Dictionary<string, Element>();

			public Dictionary<string, RowTemplate> Templates { get; } = new Dictionary<string, RowTemplate>();

			public Dictionary<Element, LayoutLink> Links { get; } = new Dictionary<Element, LayoutLink>();

			/// <summary>
			/// Whether the mock-up's sample data was fed (the pictures only, README 8 point 8): its sample rows, and the drawn places of the parts
			/// a user moves (a reticle, a list's thumb), which a live window places by its state (drift C11)
			/// </summary>
			public bool SampleRows { get; set; }

			/// <summary>The page whose view was built (ViewData.Page), or none.</summary>
			public string Page { get; set; }

			// The picker the view's Select colour parts share (PageFromData.PickerPart), made with the first of them
			internal ColorPickerBody Picker { get; set; }

			// Each recorded element's place in the view's document, depth first (Element.DocumentIndex)
			internal Dictionary<ElementData, int> Document { get; set; }

			// The records left out of the build with everything under them (ViewStates: a table's recorded body rows, which TableRows makes)
			internal Func<ElementData, bool> LeaveOut { get; set; }
		}

		/// <summary>
		/// Builds a view's elements on a canvas (under its root) and lays them out in the canvas's language. sampleRows: the mock-up's own list
		/// rows are built too, as drawn (the layout tools' pictures, which show the mock-up's sample data, README 8.8); a page never asks for them
		/// </summary>
		public static Built Build(Canvas canvas, ViewData view, LayoutTexts texts = null, bool sampleRows = false)
		{
			return PageFromData.Build(canvas, view, texts, sampleRows, null);
		}

		// leaveOut: the records left out with everything under them (Built.LeaveOut), or none
		internal static Built Build(Canvas canvas, ViewData view, LayoutTexts texts, bool sampleRows, Func<ElementData, bool> leaveOut)
		{
			LayoutTexts source = texts ?? LayoutPass.LocaleText;
			Built built = new Built { SampleRows = sampleRows, Page = view.Page, LeaveOut = leaveOut };
			built.Document = view.Elements.Select((e, i) => (e, i)).ToDictionary(p => p.e, p => p.i);
			// The window's rounded edge, as the mock-up's window cuts it (its radius with overflow hidden): outside it the canvas shows the
			// window's border colour, as DialogWindow's canvas does
			if (view.Root.Radius != null && view.Root.Radius[0] > 0f)
			{
				canvas.WindowRadius = view.Root.Radius[0];
				canvas.Background = PageFromData.TokenOf(view.Root, "border") ?? PageFromData.TokenOf(view.Root, "fill") ?? canvas.Background;
			}

			PageFromData.Add(canvas.Root, view.Root, built, source, canvas.Language);
			// The view's root alone is the window's own box: a runtime table row's nodes hold no parent either as they are built (TableRows.Make)
			if (built.Elements.TryGetValue(view.Root.Key, out Element root) && root is BoxElement window)
			{
				window.IsWindowBox = window.Radius > 0f;
			}

			PageFromData.TakeDrawnScroll(view, built);
			PageFromData.TakePartOpacity(view, built);
			PageFromData.TakeCollapsedBorders(view, built);
			canvas.UseLayout(view, source, built.Links);
			return built;
		}

		internal static void Add(Element parent, ElementData data, Built built, LayoutTexts texts, string language)
		{
			// a number box's undrawn arrow column is the box's to draw (NumberColumnChild)
			if (data.Furniture || data.DrawnBy != null || PageFromData.NumberColumnChild(data) || (built.LeaveOut?.Invoke(data) ?? false))
			{
				return;
			}

			if (PageFromData.HasClass(data, "tt-tip"))
			{
				PageFromData.TakeTip(data, built);
				return;
			}

			ElementData list = null;
			if (data.Kind == nameof(ElementKind.ListRow) && data.Parent != null)
			{
				// The row template, never the sample rows (README 8.8): every row variant the list draws and their parts (RowTemplate)
				list = data.Parent;
				while (list != null && list.Kind != nameof(ElementKind.ListBox))
				{
					list = list.Parent;
				}

				// A row under a list is its template, its sample rows left out; a row under a plain box (01's hk-row under hk-list) is built as
				// the page draws it
				if (list != null)
				{
					if (!built.Templates.ContainsKey(list.Name))
					{
						built.Templates[list.Name] = RowTemplate.Of(list);
					}

					if (!built.SampleRows)
					{
						return;
					}
				}
			}

			Element element = PageFromData.Create(data, texts, language, built);
			// A sample row as high as it is drawn: a list's rows differ (06's alternate row, 04's and 07's header rows); with its bottom
			// line where its record draws one (06's specimen's last row draws none)
			if (element is ListRowElement sample)
			{
				// Under a plain box (01's hk-row under hk-list) the row is as high as its layout makes it, but draws its record's look as it does
				// under a list: its fill and line as recorded, and no strip of its own (1225 K2)
				if (list != null)
				{
					sample.DrawnHeight = data.Box.Height;
				}

				sample.BottomLine = data.Border != null && data.Border[2] > 0f;
				// The fill and line its record names, in the state it draws it in (00's font picker rows show the list's back at rest, their
				// lines and strip as drawn); a drop-down's drawn row keeps its own (PopupRow)
				if (!sample.PopupRow)
				{
					sample.Recorded = new RowRecordLook
					{
						Selected = data.State != null && data.State.Contains(nameof(ElementStates.Selected), StringComparison.Ordinal),
						Fill = PageFromData.TokenOf(data, "fill"),
						Line = PageFromData.TokenOf(data, "border"),
						OwnStrip = list != null && list.Descendants().Any(d => d.Kind == nameof(ElementKind.ListRow) && d.Shadow != null && d.Shadow.Inset && d.Shadow.X > 0f),
					};
				}
			}

			if (element == null)
			{
				foreach (ElementData child in PageFromData.InPaintOrder(data))
				{
					PageFromData.Add(parent, child, built, texts, language);
				}

				PageFromData.AddScrollBar(parent, data, built);
				return;
			}

			element.Shadow = PageFromData.ShadowOf(data);
			PageFromData.TakeLookVariant(element, data, built);
			element.DocumentIndex = built.Document != null && built.Document.TryGetValue(data, out int place) ? place : (int?)null;
			element.Positioned = data.IsAbsolute;
			parent.Add(element);
			if (parent is NineCellElement nine && NineCellElement.PartOf(data) is NinePart part)
			{
				nine.TakePart(element, part);
			}

			// The cycle group mark's icon under the drawing's halo (.dprev-cyc svg: drop-shadow(0 0 1px rgba(0, 0, 0, 0.9)), 02 173; the tools'
			// 1175 log, 2026-12-08T22:57Z), in its ghost and dragged looks too, which paint the mark's children
			if (element is IconElement cycleIcon && parent.Parent is NineCellElement cycleCanvas && cycleCanvas.Parts.Contains(parent)
				&& cycleCanvas.KindOf(parent) == NinePart.CycleMark)
			{
				cycleIcon.Halo = Token.CycleMarkHalo;
				cycleIcon.HaloBlur = NineCellElement.CycleHaloBlur;
			}

			built.Elements[data.Key] = element;
			built.Links[element] = PageFromData.Link(data);
			foreach (ElementData child in PageFromData.InPaintOrder(data))
			{
				PageFromData.Add(element, child, built, texts, language);
			}

			PageFromData.AddScrollBar(element, data, built);

			// A closed section shows its body only once it opens (AccordionElement.AddToBody)
			if (element is AccordionElement accordion)
			{
				foreach (Element child in accordion.Children)
				{
					child.Visible = accordion.Open;
				}
			}
		}

		/// <summary>
		/// Whether a drop-down draws its pressed look while its list is open: as the element's own records across its page's views draw it
		/// open (drift C10; the page wins over 00's shared .cmb.prs): pressed where one of them draws it so (.prs: 06's profile icon list),
		/// plain where they draw it open without (06's import preview, view 18, so its view 17 opens plain too; 01's refused-key .cmb.open).
		/// A drop-down its page never draws open opens as 00 draws it, pressed
		/// </summary>
		private static bool PressedWhileOpenOf(ElementData data)
		{
			List<ElementData> open = (data.Records ?? new[] { data }).Where(PageFromData.DrawnOpen).ToList();
			return open.Count == 0 || open.Any(r => PageFromData.HasClass(r, "prs"));
		}

		// The border token of the element's record drawn open (state Open or class open), which it paints while open in its plain look: 01's
		// refused-key .cmb.open draws the accent. Not a record that is only drawn beside its own list (OwnListDrawn: 06's import preview stays plain)
		private static Token? OpenBorderOf(ElementData data)
		{
			return (data.Records ?? new[] { data })
				.Where(r => r.State == nameof(ElementStates.Open) || PageFromData.HasClass(r, "open"))
				.Select(r => PageFromData.TokenOf(r, "border")).FirstOrDefault(t => t.HasValue);
		}

		// A drop-down's record drawn open: in its open or pressed state, or with its own list drawn open (OwnListDrawn)
		private static bool DrawnOpen(ElementData data)
		{
			return data.State == nameof(ElementStates.Open) || PageFromData.HasClass(data, "open") || PageFromData.HasClass(data, "prs")
				|| PageFromData.OwnListDrawn(data);
		}

		// Its own open list: a .dd-popup after it among its siblings, before the next drop-down there, as the box and the list it opens stand
		// side by side (06's view 18: .cmb and its .dd-popup in .src-pick-row). Another drop-down's open list in the view is not its own
		// (review, finding 2)
		private static bool OwnListDrawn(ElementData data)
		{
			if (data.Parent == null)
			{
				return false;
			}

			return data.Parent.Children.SkipWhile(c => !ReferenceEquals(c, data)).Skip(1)
				.TakeWhile(c => c.Kind != nameof(ElementKind.DropDown))
				.Any(c => PageFromData.HasClass(c, "dd-popup"));
		}

		// A node's children in the order they are painted: an absolutely placed child over its in-flow siblings, as CSS paints a positioned
		// element (the top bar's search results popup over the page, shell-top-bar-search.html 265-266; E16). The canvas paints a positioned
		// element over the in-flow elements of other parents too (Element.Positioned, Canvas.Positioned.cs); this order holds where it is
		// painted in place (a see-through layer, a part its owner paints). z-index isn't recorded
		private static IEnumerable<ElementData> InPaintOrder(ElementData data)
		{
			return data.Children.Where(c => !c.IsAbsolute).Concat(data.Children.Where(c => c.IsAbsolute));
		}

		internal static LayoutLink Link(ElementData data)
		{
			LayoutLink link = new LayoutLink { Node = data.Name };
			List<ElementData> drawn = data.Descendants().Skip(1).Where(d => d.DrawnBy == data.Name).ToList();
			if (data.Text != null)
			{
				link.TextNode = data.Name;
			}
			else
			{
				link.TextNode = drawn.FirstOrDefault(d => d.Text != null)?.Name;
			}

			if (data.Kind == nameof(ElementKind.Segmented) || data.Kind == nameof(ElementKind.TabStrip))
			{
				link.TextNode = null;
				// a strip's tabs only (Tabs): a tab's badge is drawn in its tab, and a text another element draws is that element's
				link.PartTexts.AddRange(data.Kind == nameof(ElementKind.TabStrip)
					? PageFromData.TabTexts(data).Where((d, i) => i == 0 || !PageFromData.HasClass(d, TabBadgeClass)).Select(d => d.Name)
					: data.Descendants().Skip(1).Where(d => d.Text != null).Select(d => d.Name));
			}

			// A section's value beside its title (AccordionElement.TakeLayoutParts)
			if (data.Kind == nameof(ElementKind.Accordion))
			{
				link.PartTexts.AddRange(drawn.Where(d => d.Text != null).Skip(1).Select(d => d.Name));
			}

			foreach (ElementData part in drawn.Where(d => d.Text == null))
			{
				string key = part.Classes?.Split(' ')[0] ?? part.Layout;
				key = part.Classes == null ? PageFromData.Tag(part) : key;
				if (!link.Places.ContainsKey(key))
				{
					link.Places[key] = part.Name;
				}
			}

			return link;
		}

		// An element without a class is named by its tag (svg, span): the key a kind looks its part up by
		private static string Tag(ElementData data)
		{
			string name = data.Name;
			int end = name.IndexOfAny(new[] { ':', '#', '.' });
			return end < 0 ? name : name.Substring(0, end);
		}

		private static Token? TokenOf(ElementData data, string channel)
		{
			return data.Tokens.TryGetValue(channel, out string name) && Enum.TryParse(name, out Token token) ? token : (Token?)null;
		}

		internal static string TextOf(ElementData data, LayoutTexts texts, string language)
		{
			ElementData node = data.Text != null ? data : data.Descendants().FirstOrDefault(d => d.Text != null && d.DrawnBy == data.Name);
			if (node == null)
			{
				return string.Empty;
			}

			string text = texts(node, language);
			return TextRuns.StripMarkers(text).Trim();
		}

		/// <summary>
		/// The shadow the data records (E21), or null. A zero-offset inset shadow drawn in the keyboard-focus state is the focus mark (00's .foc-in
		/// and .nav-it.foc), which the canvas draws only after a key that moves the focus (Canvas.PaintFocus), so it isn't the box's; an offset one
		/// (a selection bar, 00:572) is the box's in every state (the batch-1 review's N7). The engine draws hard shadows only: a blurred one, or
		/// one whose token the engine doesn't have, is a gap in the data, refused here and so by the layout tests that build every recorded page
		/// </summary>
		private static BoxShadow ShadowOf(ElementData data)
		{
			ShadowData shadow = data.Shadow;
			// The state may name several ("Focused, Selected": the side menu's selected item with the focus)
			bool focusMark = shadow != null && shadow.Inset && shadow.X == 0f && shadow.Y == 0f;
			if (shadow == null || (focusMark && Enum.TryParse(data.State, out ElementStates states) && (states & ElementStates.Focused) != 0))
			{
				return null;
			}

			if (shadow.Blur != 0f || !Enum.TryParse(shadow.Token, out Token token))
			{
				throw new NotSupportedException($"{data.Name}: a shadow the engine doesn't draw (blur {shadow.Blur}, token {shadow.Token})");
			}

			return new BoxShadow(shadow.X, shadow.Y, shadow.Spread, shadow.Inset, token) { Radius = data.Radius?[0] ?? 0f, Border = data.Border };
		}

		private static IconName? IconOf(ElementData data)
		{
			ElementData icon = data.Icon != null ? data : data.Descendants().Skip(1).FirstOrDefault(d => d.Icon != null && d.DrawnBy == data.Name);
			return icon != null && Enum.TryParse(icon.Icon, out IconName name) ? name : (IconName?)null;
		}

		/// <summary>
		/// The element of a node's kind, or null for a layout box that draws nothing (its children go to its parent element). Sides drawn apart
		/// (borderSides) are drawn by a box and a label only: on any other element they are a gap in the data, refused here and so by the layout
		/// tests that build every recorded page (the batch-1 review's N8)
		/// </summary>
		public static Element Create(ElementData data, LayoutTexts texts, string language)
		{
			return PageFromData.Create(data, texts, language, null);
		}

		// built: the build the element is part of (its view's Select colour parts share one picker), or none (an element built alone)
		private static Element Create(ElementData data, LayoutTexts texts, string language, Built built)
		{
			Element element = PageFromData.CreateOfKind(data, texts, language, built);
			// The disabled look its own record draws (PageFromData.DisabledLooks.cs)
			PageFromData.TakeDisabledLook(element, data);
			Type type = element?.GetType();
			if (data.BorderSides != null && type != typeof(LabelElement) && type != typeof(BoxElement) && type != typeof(ScrollBoxElement) && type != typeof(NineCellElement))
			{
				throw new NotSupportedException($"{data.Name}: sides drawn apart (borderSides) on a {type?.Name ?? "box that draws nothing"}, which doesn't draw them");
			}

			// Drawn hidden (R-46): its room laid out, nothing of it drawn. A hidden node that builds no element would leave its parts drawn
			if (data.Hidden)
			{
				if (element == null && data.Children.Count > 0)
				{
					throw new NotSupportedException($"{data.Name}: drawn hidden, but it builds no element to hide its parts with");
				}

				if (element != null)
				{
					element.Visible = false;
				}
			}

			// Drawn see-through (R-48): a disabled colour tile draws its own (the colour and the border apart), any other element (a marker
			// tile too: its symbol is its child) is drawn with its children on a layer at the opacity
			if (data.Opacity != null)
			{
				(float Dark, float Light) opacity = (data.Opacity[0], data.Opacity[1]);
				if (element == null)
				{
					throw new NotSupportedException($"{data.Name}: drawn see-through, but it builds no element to draw it with");
				}

				if (element is ColorTileElement tile && tile.Style != TileStyle.Marker && !tile.Enabled)
				{
					tile.DisabledOpacity = opacity;
				}
				else
				{
					element.Opacity = opacity;
				}
			}

			return element;
		}

		private static Element CreateOfKind(ElementData data, LayoutTexts texts, string language, Built built)
		{
			string text = PageFromData.TextOf(data, texts, language);
			Token textToken = PageFromData.TokenOf(data, "text") ?? Token.Text;
			FontRole role = TextRuns.RoleOf(data.Text?.Role);
			if (data.Glyph != null && data.Kind == nameof(ElementKind.Label) && data.Icon == null
				&& (PageFromData.TokenOf(data, "fill") != null || PageFromData.TokenOf(data, "border") != null))
			{
				// A glyph label its record fills or borders (07's done step: "✓" in its round badge) draws as a box with a glyph does: the glyph
				// in its text token over its fill and borders
				return PageFromData.Box(data);
			}

			if (data.Glyph != null && (data.Kind == nameof(ElementKind.Label) || data.Kind == nameof(ElementKind.Icon)) && data.Icon == null)
			{
				// The glyph rule: a symbols-only text no IconName and no kind draws
				return new GlyphElement(data.Name, data.Glyph, data.GlyphPx, data.GlyphBold, textToken)
				{
					Spacing = data.GlyphSpacing ?? 0f,
					Insets = Enumerable.Range(0, 4).Select(side => data.PadAt(side) + data.BorderAt(side)).ToArray(),
				};
			}

			switch (data.Kind)
			{
				case nameof(ElementKind.Label) when string.IsNullOrEmpty(text) && data.Icon != null && Enum.TryParse(data.Icon, out IconName symbol):
					// A label whose one symbol the icon table names, with no text of its own (02's "×" between a width and a height): that
					// glyph in the label's colour, at its own size in the label's line box
					return new IconElement(data.Name, symbol, textToken) { AtGlyphSize = true };
				case nameof(ElementKind.Label):
					// Its own box as the record draws it (the record is the drawing: .sbadge, .nsp, .g.on, a table's header cell, 02's dashed
					// Dummy canvas labels; coordinator 2026-12-08T05:59Z), with its border as a box's, and its text's outline (tokens.outline)
					(Token? boxBorder, (float Width, Token Ink)?[] boxSides) = PageFromData.BorderOf(data, PageFromData.TokenOf(data, "border"));
					return new LabelElement(data.Name, text, role, textToken)
					{
						BoxFill = PageFromData.TokenOf(data, "fill"),
						BoxBorder = boxBorder,
						BoxSides = boxSides,
						BoxRadius = data.Radius?[0] ?? 0f,
						BoxDashed = data.BorderStyle == "dashed",
						Outline = PageFromData.TokenOf(data, "outline"),
						// Only a label with a text of its own has inline chips to cut to its line: a cell that holds parts alone (02's .c-nm, its
						// symbol tile at the row's right) never clips them, in a row wider than drawn they stand past its drawn box
						ClipsChips = data.Clip && data.Text != null,
						Wrap = data.Text?.Reflows == true,
						Strike = data.Text?.Strike == true,
						Italic = data.Text?.Italic == true,
						LetterSpacing = data.Text?.LetterSpacing ?? 0f,
						UserData = data.Text != null && data.Text.Sample && data.Text.Ellipsis,
						// A mock-up text the record draws past its room is cut there with "…", as drawn (00's imp-st#2)
						DrawnCutInset = data.DrawnPastRoom && !data.Text.Sample ? data.PadAt(1) + data.BorderAt(1) : (float?)null,
						// A label the record marks as taking the focus: its style (the tools' controls.tsv FocusOuter)
						TakesFocus = data.Style == "FocusOuter",
						// Runs in their own recorded colour (a search result's page and separator, shell-top-bar-search.html 277-281)
						RunInks = PageFromData.RunInks(data),
						CutRun = data.Text?.Runs.Select(r => data.Children.FirstOrDefault(c => c.Name == r)).FirstOrDefault(c => c != null && c.RunEllipsis)?.Name,
					};
				case nameof(ElementKind.Icon):
					if (data.Stroke != null)
					{
						return PageFromData.DashedFrame(data);
					}

					if (data.Icon == "Logo")
					{
						return new LogoElement(data.Name);
					}

					if (data.Picture != null && Enum.TryParse(data.Picture, out PictureName picture))
					{
						return new PictureElement(data.Name, picture);
					}

					IconName? icon = PageFromData.IconOf(data);
					return icon.HasValue ? new IconElement(data.Name, icon.Value, textToken) : null;
				case nameof(ElementKind.Separator):
					return new SeparatorElement(data.Name) { Ink = PageFromData.TokenOf(data, "border") ?? Token.Separator };
				case nameof(ElementKind.Pill):
					return new PillElement(data.Name, text);
				case nameof(ElementKind.Swatch):
					return new SwatchElement(data.Name, PageFromData.TokenOf(data, "fill") ?? Token.SwatchGrey, data.Radius?[0] ?? 0f);
				case nameof(ElementKind.Button):
					ButtonElement button = new ButtonElement(data.Name, text, Enum.TryParse(data.Style, out ButtonStyle style) ? style : ButtonStyle.Normal)
					{
						Small = PageFromData.Descendant(data)?.Text?.Role == nameof(FontRole.Small),
						Icon = PageFromData.IconOf(data),
						// A glyph button (the title bar's "−" and "×", a dialog's close) draws its glyph at the glyph's own size
						BareIconSize = data.Icon == nameof(IconName.Cross) || data.Icon == nameof(IconName.Minimize) ? IconRegistry.CrossWidth : 12f,
						Enabled = data.State != nameof(ElementStates.Disabled),
						// A button whose only content is a glyph of the glyph rule (00's small "▲" button)
						Glyph = data.Icon == null ? data.Glyph : null,
						GlyphPx = data.GlyphPx,
						GlyphBold = data.GlyphBold,
						RecordedLook = PageFromData.RecordedLookOf(data, style),
						DrawnRadius = (style == ButtonStyle.Primary || style == ButtonStyle.Danger) && data.Radius != null && data.Radius[0] != ButtonElement.ButtonRadius
							? data.Radius[0] : (float?)null,
						// Its "▼" where the browser draws the glyph the drawing writes (a .btn.mv), from the button's top left
						ArrowPlace = data.Icon == nameof(IconName.DropArrow) && data.IconGlyph?.Box is float[] arrow
							? new RectangleF(arrow[0], arrow[1], arrow[2], arrow[3]) : (RectangleF?)null,
					};
					return button;
				case nameof(ElementKind.TextField):
					// A box drawn with its placeholder (.tb.ph, a cell's .clbl-field.empty) or with a value (the rename dialog's name); its text where its
					// border and padding put it, where that is not TextInset (a cell's is its GridCell's)
					float? inset = data.Pad != null && data.Border != null && !PageFromData.HasClass(data, "clbl-field") && data.Pad[3] + data.Border[3] != TextFieldElement.TextInset
						? data.Pad[3] + data.Border[3] : (float?)null;
					return PageFromData.HasClass(data, "ph") || (PageFromData.HasClass(data, "clbl-field") && PageFromData.HasClass(data, "empty"))
						? new TextFieldElement(data.Name, string.Empty, text) { PlaceholderFromLayout = true, DrawnInset = inset }
						: new TextFieldElement(data.Name, text, string.Empty) { DrawnRole = data.Text?.Role == nameof(FontRole.Small) ? FontRole.Small : (FontRole?)null, DrawnInset = inset, IsSearchBox = PageFromData.HasClass(data, "searchbox") };
				case nameof(ElementKind.ListRow):
					// A row that carries its own text draws it as the record does (00's font picker rows), not as its accessible name only
					RowTextLook own = PageFromData.RowTextOf(data);
					return new ListRowElement(data.Name, text) { OwnText = own, Text = own != null ? text : null, PopupRow = PageFromData.HasClass(data, "dd-item") };
				case nameof(ElementKind.KeyBox):
					// Its unset words from an unset specimen only (.keybox.unset); a set one draws its sample key
					bool unset = data.Classes != null && data.Classes.Split(' ').Contains("unset");
					return new KeyBoxElement(data.Name) { UnsetText = unset ? text : string.Empty, UnsetFromLayout = unset };
				case nameof(ElementKind.DropDown):
					// Drawn disabled (02's colour combos of a setting that is off): built disabled, drawn in its disabled look and its colour square
					// as the record draws it
					DropDownElement dropDown = new DropDownElement(data.Name)
					{
						Enabled = data.State != nameof(ElementStates.Disabled),
						Radius = data.Radius?[0] ?? DropDownElement.BoxRadius,
						// Its "▼"'s colour as the record draws it, and its look while open as its own records draw it open (PressedWhileOpenOf)
						ArrowInk = PageFromData.DrawnParts(data).Where(d => PageFromData.HasClass(d, "ca")).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(),
						PressedWhileOpen = PageFromData.PressedWhileOpenOf(data),
						OpenBorder = PageFromData.OpenBorderOf(data),
						// Its value as the record draws a name: a sample text that draws an ellipsis (01's Accounts rows), cut before the arrow
						CutValue = PageFromData.DrawnParts(data).Any(d => PageFromData.HasClass(d, "cv") && d.Text != null && d.Text.Sample && d.Text.Ellipsis),
						ArrowGap = PageFromData.DrawnParts(data).Where(d => PageFromData.HasClass(d, "ca")).Select(d => d.MarginAt(3)).FirstOrDefault(),
						SmallArrow = PageFromData.DrawnParts(data).Any(d => PageFromData.HasClass(d, "ca") && d.Glyph == "▾"),
					};
					return dropDown;
				case nameof(ElementKind.ListBox):
					// The list's row height is its first drawn row's; a sample row or a template row is as high as its own drawn row
					// (ListRowElement.DrawnHeight)
					ElementData row = data.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.ListRow));
					if (row == null)
					{
						return PageFromData.FramedBox(data);
					}

					ListBoxElement list = new ListBoxElement(data.Name, row.Box.Height)
					{
						// The frame the data draws (the search results popup's PopupBack, PopupBorder), else the list's own
						FrameFill = PageFromData.TokenOf(data, "fill"),
						FrameBorder = PageFromData.TokenOf(data, "border"),
						// No frame where the data draws no border (06's .dd-list in its .dd-popup), and the rows' padding it draws
						Edge = (data.Border?.Any(w => w > 0f) ?? false) || data.BorderSides != null ? 1f : 0f,
						RowsPad = data.PadAt(0),
						// Its gutter where the record draws it (.vsb: 04's src-box), in every build: it stays while the list has rows (E4)
						DrawnGutter = PageFromData.DrawnParts(data).Any(d => d.Name.Split('#')[0] == "vsb"),
					};

					// The thumb where the record draws it in its gutter (00's .vsb .thumb), with the sample data only: a live list places it by
					// its scroll (drift C11)
					ElementData thumb = PageFromData.DrawnParts(data).FirstOrDefault(d => d.Name.Split('#')[0] == "thumb" && d.Parent != null);
					if (thumb != null && built != null && built.SampleRows)
					{
						list.DrawThumbAt(thumb.Box.Y - thumb.Parent.Box.Y, thumb.Box.Height);
					}

					return list;
				case nameof(ElementKind.SideMenu):
					return new SideMenuElement(data.Name);
				case nameof(ElementKind.MenuItem):
					MenuItemElement item = new MenuItemElement(data.Name, text, PageFromData.IconOf(data) ?? IconName.MenuGeneral);
					if (data.Parent?.Kind != nameof(ElementKind.SideMenu))
					{
						// an item drawn outside a side menu (03's specimen nav demo): its drawn state and colours
						item.DrawnSelected = data.State == nameof(ElementStates.Selected);
						item.DrawnText = PageFromData.TokenOf(data, "text");
						item.DrawnIcon = PageFromData.DrawnParts(data).Where(d => d.Kind == nameof(ElementKind.Icon)).Select(d => PageFromData.TokenOf(d, "text")).FirstOrDefault(t => t.HasValue);
					}

					return item;
				case nameof(ElementKind.CheckBox):
					// The box at the label's first line where the drawing aligns it so (01's and 07's .ck: align-items flex-start; 03's and 06's .cb,
					// recorded "flow-start": each draws its box 1 px below the row's top, 06's import dialog at 213.25 in a row at 212.25, where
					// centred it stood at 212.75 and its tick 1 px high), else centred on the label; with no alignment recorded, the style's
					CheckBoxElement box = new CheckBoxElement(data.Name, text, Enum.TryParse(data.Style, out CheckBoxStyle check) ? check : CheckBoxStyle.Glyph);
					if (data.Align != null)
					{
						box.AlignTop = data.Align == "flex-start" || data.Align == "start" || data.Align == "flow-start";
					}

					// The ring on the box only where the drawing focuses its box and not the check box (04's .cb .box.foc-out)
					box.RingOnBox = !PageFromData.DrawnIn(data, ElementStates.Focused) && PageFromData.DrawnParts(data).Any(d => PageFromData.DrawnIn(d, ElementStates.Focused));

					// The colours the record draws the box with, in the state it draws it (a table cell's check box: .cell-cb); where the check box
					// names none, its drawn box part's, in the part's state or its own (02's .ck draws its box as .g, its border PreviewsCkGBorder),
					// else its ticked glyph part's where that draws a look of its own (OwnTickPart: 07's locked .ck.lock)
					ElementData drawnBox = PageFromData.DrawnParts(data).FirstOrDefault(d => d.Kind == nameof(ElementKind.Box) && (d.Tokens.ContainsKey("fill") || d.Tokens.ContainsKey("border")))
						?? PageFromData.OwnTickPart(data, box.Style);
					ElementData colours = PageFromData.TokenOf(data, "fill").HasValue || PageFromData.TokenOf(data, "border").HasValue || PageFromData.TokenOf(data, "text").HasValue ? data : drawnBox ?? data;
					Token? drawnBack = PageFromData.TokenOf(colours, "fill"), drawnBorder = PageFromData.TokenOf(colours, "border"), drawnTick = PageFromData.TokenOf(colours, "text");
					if (drawnBack.HasValue || drawnBorder.HasValue || drawnTick.HasValue)
					{
						box.DrawnLook = (PageFromData.DrawnIn(data, ElementStates.Checked) || PageFromData.DrawnIn(colours, ElementStates.Checked),
							PageFromData.DrawnIn(data, ElementStates.Disabled) || PageFromData.DrawnIn(colours, ElementStates.Disabled), drawnBack, drawnBorder, drawnTick);
					}

					// The mark the record draws in the ticked box ("■" or "✓", its size and weight)
					if (!string.IsNullOrEmpty(data.Glyph) && data.GlyphPx > 0f)
					{
						box.Mark = (data.Glyph, data.GlyphPx, data.GlyphBold);
					}

					return box;
				case nameof(ElementKind.Segmented):
					// Drawn disabled (02's Static | Pulse bars with Status markers off): built disabled, in the greyed bar's look
					return new SegmentedElement(data.Name, PageFromData.Parts(data, texts, language), Enum.TryParse(data.Style, out SegmentedStyle seg) ? seg : SegmentedStyle.Fill)
					{
						Enabled = data.State != nameof(ElementStates.Disabled),
					};
				case nameof(ElementKind.TabStrip):
					return new TabStripElement(data.Name, PageFromData.Tabs(data, texts, language), Enum.TryParse(data.Style, out TabStyle tab) ? tab : TabStyle.Raised);
				case nameof(ElementKind.Chip):
					// Drawn disabled (02's chips of a dummy preview that is off): built disabled, its dot as the record draws it
					return new ChipElement(data.Name, text, Color.Empty) { Enabled = data.State != nameof(ElementStates.Disabled) };
				case nameof(ElementKind.Slider):
					SliderStyle sliderStyle = Enum.TryParse(data.Style, out SliderStyle slider) ? slider : SliderStyle.Flat;
					return new SliderElement(data.Name, sliderStyle)
					{
						KnobLag = sliderStyle == SliderStyle.Knob ? PageFromData.KnobLagOf(data) : null,
						// the track its .tr draws live where it is not the style's (07's wizard sliders)
						LiveTrack = sliderStyle == SliderStyle.Flat && data.State != nameof(ElementStates.Disabled)
							? PageFromData.DrawnOtherwise(PageFromData.DrawnParts(data).FirstOrDefault(d => PageFromData.HasClass(d, "tr")), "fill", Token.SliderTrack) : null,
					};
				case nameof(ElementKind.ColorTile):
					TileStyle tileStyle = Enum.TryParse(data.Style, out TileStyle tile) ? tile : TileStyle.Wide;
					if (tileStyle == TileStyle.Marker)
					{
						// Its box as the record draws it; its symbol is its child
						return new MarkerTileElement(data.Name, PageFromData.TokenOf(data, "fill") ?? Token.PreviewsCNmMswBack, PageFromData.TokenOf(data, "border") ?? Token.PreviewsCNmMswBorder)
						{
							Enabled = data.State != nameof(ElementStates.Disabled),
						};
					}

					return new ColorTileElement(data.Name, Color.Empty, tileStyle)
					{
						// Drawn disabled (02's tile of a display that is off): built disabled, drawn see-through as the record draws it
						Enabled = data.State != nameof(ElementStates.Disabled),
						// its border drawn disabled where it is not the style's (07's wizard tile)
						DisabledBorder = tileStyle == TileStyle.Wide && data.State == nameof(ElementStates.Disabled)
							? PageFromData.DrawnOtherwise(data, "border", Token.TileDisabledBorder) : null,
					};
				case nameof(ElementKind.MarkerSlot):
					// Its corner marks in its mark colour; where the record names none on the slot, its icon's (the slot's colour is the icon's
					// currentColor: 02's .mk-slot.t-red svg draws PreviewsMswMkSlotTRedText)
					Token? slotIcon = data.Children.Where(c => c.Kind == nameof(ElementKind.Icon) && c.DrawnBy == null).Select(c => PageFromData.TokenOf(c, "text")).FirstOrDefault(t => t.HasValue);
					return new MarkerSlotElement(data.Name, PageFromData.TokenOf(data, "mark") ?? slotIcon ?? textToken);
				case nameof(ElementKind.ColorField):
				case nameof(ElementKind.HueBar):
				case nameof(ElementKind.ColorPreset):
					return PageFromData.PickerPart(data, built);
				case nameof(ElementKind.NumberBox):
					return PageFromData.NumberBox(data, text);
				case nameof(ElementKind.Toggle):
					return PageFromData.Toggle(data);
				case nameof(ElementKind.Radio):
					return PageFromData.Radio(data);
				case nameof(ElementKind.Accordion):
					return PageFromData.Accordion(data, texts, language);
				default:
					// An inline run with words its record underlines is a link over its run (D3)
					return LinkElement.IsLinkRun(data) ? new LinkElement(data.Name) : PageFromData.Box(data);
			}
		}

		/// <summary>
		/// How a row draws the text it carries itself (the record's row text: no label of its own holds it), or null for a row whose parts draw
		/// its texts: the role, the colour the record names (a state's look where it names "state"), the text's place in the row and its line
		/// box as drawn, a font's name drawn in that font (style SampleFont), cut where the record cuts it
		/// </summary>
		internal static RowTextLook RowTextOf(ElementData row)
		{
			TextData text = row.Text;
			if (text == null)
			{
				return null;
			}

			RectangleF box = row.Box;
			float[] line = text.Lines.FirstOrDefault() ?? throw new NotSupportedException($"{row.Name}: a row's own text with no drawn line");
			return new RowTextLook
			{
				Role = TextRuns.RoleOf(text.Role),
				Ink = PageFromData.TokenOf(row, "text"),
				OwnFamily = row.Style == "SampleFont",
				At = new PointF(line[0] - box.X, line[1] - box.Y),
				LineHeight = text.LineHeight ?? (line[3] - line[1]),
				RightInset = row.PadAt(1) + row.BorderAt(1),
				Cut = text.Ellipsis,
				Italic = text.Italic,
			};
		}

		// Each run's own text token, where its inline element records one (null: none does)
		private static IReadOnlyDictionary<string, Token> RunInks(ElementData data)
		{
			Dictionary<string, Token> inks = new Dictionary<string, Token>();
			foreach (string run in data.Text?.Runs ?? new List<string>())
			{
				ElementData inline = data.Children.FirstOrDefault(c => c.Name == run);
				if (inline != null && PageFromData.TokenOf(inline, "text") is Token ink)
				{
					inks[run] = ink;
				}
			}

			return inks.Count > 0 ? inks : null;
		}

		private static ElementData Descendant(ElementData data)
		{
			return data.Text != null ? data : data.Descendants().FirstOrDefault(d => d.Text != null && d.DrawnBy == data.Name);
		}

		private static List<string> Parts(ElementData data, LayoutTexts texts, string language)
		{
			return data.Descendants().Skip(1).Where(d => d.Text != null)
				.Select(d => TextRuns.StripMarkers(texts(d, language)).Trim())
				.ToList();
		}

		// The class of a count the record draws in a tab beside its text (07's wizard "Status markers" tab and its 14)
		private const string TabBadgeClass = "tab-badge";

		// The texts under a strip that are its own: not one another element under it draws (a button beside the tabs: 02's and 07's "Open
		// dummy preview", its button's text, no tab)
		private static List<ElementData> TabTexts(ElementData data)
		{
			return data.Descendants().Skip(1).Where(d => d.Text != null && (d.DrawnBy == null || d.DrawnBy == data.Name)).ToList();
		}

		// A strip's tabs, one per text of its own in order; a badge's text after a tab's is that tab's badge (TabItem.Badge), drawn in it
		// beside its text, never a tab of its own
		private static List<TabItem> Tabs(ElementData data, LayoutTexts texts, string language)
		{
			List<ElementData> nodes = PageFromData.TabTexts(data);
			List<TabItem> tabs = new List<TabItem>();
			for (int i = 0; i < nodes.Count; i++)
			{
				string text = TextRuns.StripMarkers(texts(nodes[i], language)).Trim();
				if (i > 0 && PageFromData.HasClass(nodes[i], TabBadgeClass))
				{
					tabs[tabs.Count - 1].Badge = text;
				}
				else
				{
					tabs.Add(new TabItem(text));
				}
			}

			return tabs;
		}

		// A table row the drawing gives an id of its own and no look (02's and 07's wh-row): an element that draws nothing, so the page shows and
		// hides the row as one, its room with it (FloorFlow.TakeRow). Any other row's id is made from its tag ("tr#3") or its class
		private static bool IsNamedRow(ElementData data)
		{
			return data.Layout == "trow" && data.Classes == null && data.Id != null && PageFromData.Tag(data) != "tr";
		}

		// A step of the setup wizard's bar, which draws nothing while it is neither done nor the one shown: an element all the same, so the wizard
		// can make a step reached before a click away (SetupWizardWindow.BindStepBar)
		private static bool IsWizardStep(ElementData data) => PageFromData.HasClass(data, "wstep");

		// A layout box: drawn only where it fills or borders (a card, a bar, the window); a box that draws nothing is no element of its own,
		// unless it is drawn see-through (02's marker slots at 30 %): its element draws its children on one layer at its opacity
		private static Element Box(ElementData data)
		{
			Token? fill = PageFromData.TokenOf(data, "fill");
			Token? border = PageFromData.TokenOf(data, "border");
			bool root = data.Parent == null;
			bool scrolls = data.ScrollPastCeiling || PageFromData.ScrollsInFrame(data);
			// A collapsed table is one: it paints its cells' borders over them (TakeCollapsedBorders)
			bool glyph = data.Glyph != null && data.Icon == null;
			if (fill == null && border == null && data.Shadow == null && data.BorderSides == null && !root && !scrolls && data.Text == null
				&& data.Opacity == null && !data.Collapse && !glyph && !PageFromData.IsNamedRow(data)
				&& !PageFromData.IsWizardStep(data))
			{
				return null;
			}

			// A body that scrolls past the ceiling, or in a framed list that draws its scroll bar, is an element of its own, which shows its
			// children inside it only and scrolls them (ScrollBoxElement); a box with a text of its own draws it (06's footer)
			BoxElement box = scrolls ? new ScrollBoxElement(data.Name, data.PadAt(2))
				: PageFromData.HasClass(data, NineCellElement.CanvasClass) ? new NineCellElement(data.Name, data.Border?[0] ?? 0f)
				: new BoxElement(data.Name);
			box.Fill = fill;
			box.Dashed = data.BorderStyle == "dashed";
			box.Radius = data.Radius?[0] ?? 0f;
			// A box its record clips (overflow: hidden) shows its children inside its rounded inside only (06 view 18's .dd-popup, radius 6,
			// cuts its current row's top corners), as a framed list does (FramedBox)
			if (data.Clip && !box.Clips)
			{
				box.Clips = true;
				box.ClipCorner = box.Radius;
			}

			box.TextInk = data.Text != null ? PageFromData.TokenOf(data, "text") ?? Token.Text : (Token?)null;
			// a user-data text drawn with its ellipsis (a table cell's name) is cut inside the room its box leaves it
			TextSlot names = data.Text?.Ellipsis == true ? data.Text.Slots.FirstOrDefault(s => s.HoldsNames) : null;
			box.TextCutInset = data.Text != null && data.Text.Ellipsis && !data.Text.Reflows && (data.Text.Sample || names != null) ? data.PadAt(1) + data.BorderAt(1) : (float?)null;
			box.TextNamePart = names?.Source;
			box.TextStrike = data.Text?.Strike == true;
			(box.Border, box.Sides) = PageFromData.BorderOf(data, border);
			if (glyph)
			{
				// A box with a glyph of the glyph rule draws it in its text token over its fill and borders (04's "#" header cell; E3)
				box.Glyph = data.Glyph;
				box.GlyphPx = data.GlyphPx;
				box.GlyphBold = data.GlyphBold;
				box.GlyphInk = PageFromData.TokenOf(data, "text") ?? Token.Text;
				box.GlyphInsets = Enumerable.Range(0, 4).Select(side => data.PadAt(side) + data.BorderAt(side)).ToArray();
				// a glyph label padded on both sides that its record does not centre lays its glyph out from its padding (07's "#" header cell);
				// a box keeps it centred (04's "#" cells), and so does an unpadded badge (07's done-step "✓" circles)
				box.GlyphAtStart = data.Kind == nameof(ElementKind.Label) && data.Justify != "center" && data.PadAt(1) > 0f && data.PadAt(3) > 0f;
			}

			return box;
		}

		/// <summary>
		/// A table the record draws border-collapse: collapse (ElementData.Collapse) takes its cells' borders (a box's or a label's own box, a
		/// solid border only) and paints them over its cells, centred on their edges (BoxElement.CollapsedBorders). A table without the flag is
		/// left as it is: each cell paints its own border inside it
		/// </summary>
		private static void TakeCollapsedBorders(ViewData view, Built built)
		{
			foreach (ElementData table in view.Elements.Where(e => e.Collapse))
			{
				if (!built.Elements.TryGetValue(table.Key, out Element made) || !(made is BoxElement box))
				{
					continue;
				}

				List<(Element, (float Width, Token Ink)?[])> borders = new List<(Element, (float Width, Token Ink)?[])>();
				foreach (ElementData cell in table.Descendants().Where(d => d.IsTableCell && d.Table == table))
				{
					// an icon cell (03's place-tbl .c "×") paints no box of its own: its record's border
					if (built.Elements.TryGetValue(cell.Key, out Element element) && (PageFromData.TakeSides(element) ?? (element is IconElement ? PageFromData.DrawnSides(cell) : null)) is var sides && sides != null)
					{
						borders.Add((element, sides));
					}
				}

				// The table's own border collapses with its outer cells' (03's place-tbl): last, as it loses to a cell's at equal width
				if (PageFromData.TakeSides(box) is var own && own != null)
				{
					borders.Add((box, own));
				}

				box.CollapsedBorders = borders;
			}
		}

		// A cell's solid border, side by side, taken off the cell (null where it draws none). A dashed one stays with its cell, dashed inside its
		// own box (PaintContext.DashedSide): collapsing it would run one dash pattern along the shared edge, which no recorded table draws (no
		// mock-up table's cell is dashed)
		private static (float Width, Token Ink)?[] TakeSides(Element cell)
		{
			switch (cell)
			{
				case BoxElement box when !box.Dashed && (box.Sides != null || box.Border.HasValue):
					(float Width, Token Ink)?[] sides = box.Sides ?? PageFromData.AllSides(box.Border.Value);
					box.Sides = null;
					box.Border = null;
					return sides;
				case LabelElement label when !label.BoxDashed && (label.BoxSides != null || label.BoxBorder.HasValue):
					(float Width, Token Ink)?[] own = label.BoxSides ?? PageFromData.AllSides(label.BoxBorder.Value);
					label.BoxSides = null;
					label.BoxBorder = null;
					return own;
				case ButtonElement button when button.Style == ButtonStyle.Bare && button.RecordedLook is ButtonLook look && (look.Sides != null || look.Border.HasValue):
					// A bare button cell drawn in its record's look (03's .rm)
					(float Width, Token Ink)?[] taken = look.Sides ?? PageFromData.AllSides(look.Border.Value);
					look.Sides = null;
					look.Border = null;
					return taken;
				default:
					return null;
			}
		}

		/// <summary>
		/// A collapsed table cell's solid border as a record draws it (ViewStates: the view shown, where a cell's sides differ by view, 06's
		/// Reason header the last column of one tab and the third of another), side by side, as TakeSides takes it off a built cell; null
		/// where the record draws none, or a dashed one, which stays with its cell
		/// </summary>
		internal static (float Width, Token Ink)?[] DrawnSides(ElementData data)
		{
			if (data.BorderStyle == "dashed")
			{
				return null;
			}

			(Token? border, (float Width, Token Ink)?[] sides) = PageFromData.BorderOf(data, PageFromData.TokenOf(data, "border"));
			return sides ?? (border.HasValue ? PageFromData.AllSides(border.Value) : null);
		}

		private static (float Width, Token Ink)?[] AllSides(Token ink) => new (float Width, Token Ink)?[] { (1f, ink), (1f, ink), (1f, ink), (1f, ink) };

		// A record's border as a box or a label draws it: its sides as drawn where they differ (E24), else one token on the sides that have a
		// width; a 1 px border all round is the box's own (its corners follow the radius), any other border is drawn side by side, a left-only
		// one and wider ones included
		private static (Token? Border, (float Width, Token Ink)?[] Sides) BorderOf(ElementData data, Token? border)
		{
			float[] widths = data.Border ?? new float[4];
			if (data.BorderSides is BorderSides sides)
			{
				return (null, new[] { sides.Top, sides.Right, sides.Bottom, sides.Left }.Select(PageFromData.SideOf).ToArray());
			}

			if (border.HasValue && widths.All(w => w == 1f))
			{
				return (border, null);
			}

			return border.HasValue ? (null, widths.Select(w => w > 0f ? (w, border.Value) : ((float, Token)?)null).ToArray()) : (null, null);
		}

		// One side as the box draws it, or null for none; a side with a width needs a token the engine has, else the data has a gap
		private static (float Width, Token Ink)? SideOf(BorderSide side)
		{
			if (side == null || side.Width <= 0f)
			{
				return null;
			}

			if (!Enum.TryParse(side.Token, out Token token))
			{
				throw new NotSupportedException($"a border side of {side.Width} px with no token the engine has ({side.Token})");
			}

			return (side.Width, token);
		}

		/// <summary>EVE-O's original icon where the mock-up draws its logo (README section 5: top left, whatever the mock-up draws).</summary>
		private sealed class LogoElement : Element
		{
			public LogoElement(string name)
				: base(name)
			{
			}

			public override ElementKind Kind => ElementKind.Icon;

			public override AccessibleRole Role => AccessibleRole.Graphic;

			// The icon at the size it was last drawn: read from its 120 KB resource once per size, not on every paint (performance review M4)
			private Icon _logo;
			private Size _logoSize;

			public override void Paint(PaintContext context)
			{
				Rectangle device = context.Device(this.Bounds);
				// Keyed by the size asked for: the icon file gives its nearest size, which may differ
				if (this._logo == null || this._logoSize != device.Size)
				{
					this._logo?.Dispose();
					this._logo = IconRegistry.Logo(device.Size);
					this._logoSize = device.Size;
				}

				PaintTarget.DrawIcon(context.Graphics, this._logo, device);
			}

			protected override void Detached()
			{
				this._logo?.Dispose();
				this._logo = null;
				base.Detached();
			}
		}
	}
}
