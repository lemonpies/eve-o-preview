using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list row built from the record's row template (the tooling review's P2-2; PageFromData.Built.Templates, RowTemplate): each part of the
	/// template, interactive ones included, as its kind, placed where its variant's drawn row draws it, and shown only in a row of a variant
	/// that draws it (from the tools' T3). A part keeps its left offset; a text part grows with the row (it ends as far from the row's right as
	/// drawn), a part on the row's right half that isn't a text keeps its right offset (a pill, a button). The row is as high as its variant's
	/// drawn row and carries that row's own text where it has one (06's plain and hovered drop-down rows). The page sets each part's value by
	/// its key (Part, SetText)
	/// </summary>
	public sealed class TemplateRowElement : ListRowElement
	{
		private readonly RowTemplate _template;
		private readonly LayoutTexts _texts;
		private readonly string _language;
		private readonly List<(Element Part, RowTemplatePart Data)> _parts = new List<(Element Part, RowTemplatePart Data)>();
		private int _variant;
		private float? _ownViewRowWidth;

		// The text the variant gave the row (its drawn row's own text), so a text the page set since is told from it
		private string _variantText = string.Empty;

		/// <summary>A row of one drawn row, every part of it drawn (RowTemplate.OfRow).</summary>
		public TemplateRowElement(string name, string accessibleName, ElementData template, LayoutTexts texts, string language)
			: this(name, accessibleName, RowTemplate.OfRow(template ?? throw new ArgumentNullException(nameof(template))), 0, texts, language)
		{
		}

		/// <summary>A row of a list's template, drawn as one of its variants (RowTemplate.Variants).</summary>
		public TemplateRowElement(string name, string accessibleName, RowTemplate template, int variant, LayoutTexts texts, string language)
			: base(name, accessibleName)
		{
			this._template = template ?? throw new ArgumentNullException(nameof(template));
			this._texts = texts ?? LayoutPass.LocaleText;
			this._language = language;
			Dictionary<string, Element> built = new Dictionary<string, Element>();
			foreach (RowTemplatePart part in template.Parts)
			{
				if (TemplateRowElement.LeftOut(part))
				{
					continue;
				}

				Element element = PageFromData.Create(part.Data, this._texts, language);
				if (element == null)
				{
					continue;
				}

				// Under the nearest part it stands in that is an element: a box that draws nothing hands its parts to the one above it
				string above = part.Above.FirstOrDefault(built.ContainsKey);
				(above == null ? this : built[above]).Add(element);
				built[part.Name] = element;
				this._parts.Add((element, part));
			}

			this.Variant = variant;
		}

		/// <summary>The row's parts, in the template's order (those its variant doesn't draw hidden).</summary>
		public IReadOnlyList<Element> Parts => this._parts.Select(p => p.Part).ToList();

		/// <summary>
		/// The width the page's own view draws its rows at, where the row's drawn row comes from a view of another size (the Status markers
		/// tab's 1280 x 800 stand-in for the rows its own view leaves out): a text grows by the row's width beyond this, not beyond the
		/// other view's, so a name is as wide as the rows drawn in the page's own view give theirs. Null: the drawn row's own width
		/// </summary>
		public float? OwnViewRowWidth
		{
			get => this._ownViewRowWidth;
			set
			{
				this._ownViewRowWidth = value;
				this.BoundsChanged();
			}
		}

		/// <summary>The variant the row is drawn as: the parts it shows, its height and its own text are that variant's drawn row's (a text the page set stays).</summary>
		public int Variant
		{
			get => this._variant;
			set
			{
				if (value < 0 || value >= this._template.Variants.Count)
				{
					throw new ArgumentOutOfRangeException(nameof(value), value, "the template has " + this._template.Variants.Count + " variants");
				}

				this._variant = value;
				ElementData row = this._template.Variants[value];
				foreach ((Element part, RowTemplatePart data) in this._parts)
				{
					// A part drawn hidden (R-46) stays hidden in every variant
					part.Visible = data.In.Contains(value) && !data.Data.Hidden;
				}

				this.DrawnHeight = row.Box.Height;
				this.OwnText = PageFromData.RowTextOf(row);
				// The drawn row's own text, unless the page set the row's text: that stays (the nit)
				bool pageText = this.Text != this._variantText;
				this._variantText = this.OwnText != null ? PageFromData.TextOf(row, this._texts, this._language) : string.Empty;
				if (!pageText)
				{
					this.Text = this._variantText;
				}

				this.BoundsChanged();
				this.List?.LayoutRows();
				this.Invalidate();
			}
		}

		/// <summary>
		/// A part by its key: the record's id or name ("pname:808d7dca8a"), its name in every row ("pmain/pname"), or its name without the
		/// sample's number ("pico" for "pico#0"); null where the template draws none
		/// </summary>
		public Element Part(string key)
		{
			return this._parts.FirstOrDefault(p => p.Data.Data.Key == key || p.Data.Data.Name == key || p.Data.Name == key).Part
				?? this._parts.FirstOrDefault(p => TemplateRowElement.Stem(p.Data.Data.Name) == key).Part;
		}

		/// <summary>Sets a part's text (a value the page gives: user data, cut with its tooltip where it doesn't fit).</summary>
		public void SetText(string key, string text)
		{
			Element part = this.Part(key) ?? throw new KeyNotFoundException(this._template.Variants[this._variant].Name + " draws no part " + key);
			part.Text = text;
			if (part is LabelElement label)
			{
				label.UserData = true;
				// the page's text, not the recorded sample's laid lines: the label places it itself (AlignedBox: page 04's count "0" painted
				// at the sample's lines, above and left of its pill)
				label.LayoutLines = null;
			}
		}

		protected override void BoundsChanged()
		{
			List<(Element Part, RectangleF Box, ElementData Row, ElementData Data)> placed = new List<(Element Part, RectangleF Box, ElementData Row, ElementData Data)>();
			foreach ((Element part, RowTemplatePart template) in this._parts)
			{
				// Each part where the row's own variant draws it, else where the drawn row its data is from draws it
				ElementData own = this._template.PartIn(template, this._variant);
				ElementData row = own != null ? this._template.Variants[this._variant] : template.Row;
				RectangleF drawn = row.Box;
				float grown = this.Bounds.Width - (this._ownViewRowWidth ?? drawn.Width);
				ElementData data = own ?? template.Data;
				RectangleF box = data.Box;
				float left = box.X - drawn.X;
				// a filled pill (a label the record fills: 04's .cbadge) keeps its drawn width at its side, as a box does, and takes the room a
				// longer count needs (PillWidth); another text stretches with the row (the pill grew by the gutter's width in a list without one)
				bool text = TemplateRowElement.Grows(template);
				bool right = !text && box.X + (box.Width / 2f) > drawn.X + (drawn.Width / 2f);
				float width = text ? Math.Max(0f, box.Width + grown) : this.PillWidth(part, data, box.Width);
				float x = right ? this.Bounds.Right - (drawn.Right - box.X) - (width - box.Width) : this.Bounds.X + left;
				// a pill or a text centred in a cell of its own (the Status markers' rank) longer than drawn grows about its centre
				x -= (!text && !right && (data.Parent?.Justify == "center")) ? (width - box.Width) / 2f : 0f;
				part.Bounds = new RectangleF(x, this.Bounds.Y + (box.Y - drawn.Y), width, box.Height);
				// the drawn boxes from their own row's corner: a part another drawn row lends (04's star on an alternate row) stands on the line it is shown on
				box.Offset(-drawn.X, -drawn.Y);
				placed.Add((part, box, row, data));
			}

			this.WidenCutTexts(placed);
		}

		// A text part that grows with the row (not a button, not a filled pill)
		// (not a text centred in a cell of its own: that keeps its drawn width and grows about its centre, as a pill does)
		private static bool Grows(RowTemplatePart template)
		{
			return template.Data.Text != null && template.Data.Kind != nameof(ElementKind.Button) && !template.Data.Tokens.ContainsKey("fill")
				&& (template.Data.Parent?.Justify != "center");
		}

		// A filled pill that shows a text the page gave on one line (04's count) is as wide as that text and the pill's own padding need, never
		// narrower than drawn: a count of two or three digits is no longer cut to "2…" in the room of one
		private float PillWidth(Element part, ElementData data, float drawn)
		{
			if (!(part is LabelElement { UserData: true, Wrap: false } label) || string.IsNullOrEmpty(label.Text))
			{
				return drawn;
			}

			return Math.Max(drawn, this.TextWidthOf(label) + data.PadAt(1) + data.PadAt(3) + data.BorderAt(1) + data.BorderAt(3));
		}

		// The width of a label's one-line text at its canvas's scale, in the engine's units
		private float TextWidthOf(LabelElement label)
		{
			Canvas canvas = label.Canvas;
			float scale = canvas?.EngineScale ?? 1f;
			string language = canvas?.Language ?? this._language ?? EngineFonts.CurrentLanguage;
			return MockupText.Width(label.Text, EngineFonts.Get(label.Font, scale, language), label.LetterSpacing * scale) / scale;
		}

		// A text the page gave a part (user data: a name, a key of the player's) that its drawn width cuts takes the room up to the nearest part
		// shown on its right on its line, the row's gap between them kept (the drawn gap, where it is less: the sample's own words leave
		// a wide one before a pill), else up to the row's inside (its right padding and border), so it is cut only where the row ends (in place
		// of the Keys… window's own widening). A part that follows the text inside a growing box of its own (a status row's mark, after its name) keeps
		// its gap to the text and moves along with its end. A recorded text keeps its drawn bounds
		private void WidenCutTexts(List<(Element Part, RectangleF Box, ElementData Row, ElementData Data)> placed)
		{
			foreach ((Element part, RectangleF box, ElementData row, ElementData data) in placed)
			{
				if (!(part is LabelElement { UserData: true } label) || !part.Visible || !TemplateRowElement.Grows(this._parts.First(p => ReferenceEquals(p.Part, part)).Data) || !label.IsCut)
				{
					continue;
				}

				float room = this.Bounds.Right - (row.PadAt(1) + row.BorderAt(1));
				List<(Element Part, float Gap)> followers = new List<(Element Part, float Gap)>();
				foreach ((Element other, RectangleF otherBox, ElementData _, ElementData otherData) in placed)
				{
					if (ReferenceEquals(other, part) || !other.Visible || otherBox.X < box.Right || otherBox.Top >= box.Bottom || otherBox.Bottom <= box.Top)
					{
						continue;
					}

					float gap = Math.Max(0f, Math.Min(otherBox.X - box.Right, TemplateRowElement.GapBetween(data, otherData)));
					if (TemplateRowElement.Follows(data, otherData))
					{
						followers.Add((other, gap));
					}
					else
					{
						room = Math.Min(room, other.Bounds.Left - gap);
					}
				}

				RectangleF bounds = part.Bounds;
				float behind = followers.Sum(f => f.Gap + f.Part.Bounds.Width);
				float width = room - behind - bounds.X;
				if (width <= bounds.Width)
				{
					continue;
				}

				part.Bounds = new RectangleF(bounds.X, bounds.Y, width, bounds.Height);
				float end = bounds.X + width;
				foreach ((Element follower, float gap) in followers.OrderBy(f => f.Part.Bounds.X))
				{
					RectangleF at = follower.Bounds;
					follower.Bounds = new RectangleF(end + gap, at.Y, at.Width, at.Height);
					end = follower.Bounds.Right;
				}
			}
		}

		// Whether a part stands after the text in a box that grows with the row and holds them both (a status row's mark, in the name's box): its
		// place is the text's end, not the row's edge. A part placed out of that box's flow (04's star, under the member count) has its own place
		private static bool Follows(ElementData text, ElementData part)
		{
			return text.Parent != null && text.Parent.Grow > 0f && TemplateRowElement.Ancestors(part).Contains(text.Parent)
				&& !TemplateRowElement.Ancestors(part).TakeWhile(a => a != text.Parent).Prepend(part).Any(a => a.IsAbsolute);
		}

		// The gap the nearest row both parts stand in puts between its items (CSS gap), or no limit where none is drawn
		private static float GapBetween(ElementData first, ElementData second)
		{
			HashSet<ElementData> above = new HashSet<ElementData>(TemplateRowElement.Ancestors(first));
			ElementData both = TemplateRowElement.Ancestors(second).FirstOrDefault(above.Contains);
			return both?.Gap?[1] ?? float.MaxValue;
		}

		private static IEnumerable<ElementData> Ancestors(ElementData data)
		{
			for (ElementData walk = data.Parent; walk != null; walk = walk.Parent)
			{
				yield return walk;
			}
		}

		// Left out with everything under it, as PageFromData.Add leaves them: the mock-up document's furniture, a part its element draws
		private static bool LeftOut(RowTemplatePart part)
		{
			for (ElementData data = part.Data; data != null && data != part.Row; data = data.Parent)
			{
				if (data.Furniture || data.DrawnBy != null)
				{
					return true;
				}
			}

			return false;
		}

		private static string Stem(string name)
		{
			int number = name.LastIndexOf('#');
			return number > 0 ? name.Substring(0, number) : name;
		}
	}

	/// <summary>
	/// A list's rows by key (the tooling review's P2-2): the page sets its items, each made and filled by the page; the selection stays on the
	/// same key across a refill, and the rows are shaded by the page's rule (06: the third row on, every other one)
	/// </summary>
	public sealed class KeyedRows
	{
		private readonly ListBoxElement _list;
		private readonly Func<string, ListRowElement> _make;
		private readonly Func<int, bool> _shaded;
		private readonly List<string> _keys = new List<string>();

		public KeyedRows(ListBoxElement list, Func<string, ListRowElement> make, Func<int, bool> shaded = null)
		{
			this._list = list ?? throw new ArgumentNullException(nameof(list));
			this._make = make ?? throw new ArgumentNullException(nameof(make));
			this._shaded = shaded ?? (index => false);
		}

		public IReadOnlyList<string> Keys => this._keys;

		/// <summary>The selected row's key, or null; setting a key the list doesn't hold selects nothing.</summary>
		public string SelectedKey
		{
			get => this._list.SelectedIndex >= 0 && this._list.SelectedIndex < this._keys.Count ? this._keys[this._list.SelectedIndex] : null;
			set => this._list.SelectedIndex = value == null ? -1 : this._keys.IndexOf(value);
		}

		/// <summary>The row of a key, or null.</summary>
		public ListRowElement RowOf(string key)
		{
			int index = this._keys.IndexOf(key);
			return index < 0 ? null : this._list.Rows[index];
		}

		/// <summary>
		/// Sets the items: one row each, made by the page, in this order; the row selected before stays selected where its key is still there,
		/// and the list stays scrolled where the player left it (ListBoxElement.Refill)
		/// </summary>
		public void SetItems(IEnumerable<string> keys)
		{
			string selected = this.SelectedKey;
			this._keys.Clear();
			this._keys.AddRange(keys);
			List<ListRowElement> rows = new List<ListRowElement>(this._keys.Count);
			foreach (string key in this._keys)
			{
				ListRowElement row = this._make(key);
				row.Alternate = this._shaded(rows.Count);
				rows.Add(row);
			}

			this._list.Refill(rows, selected == null ? -1 : this._keys.IndexOf(selected));
		}
	}
}
