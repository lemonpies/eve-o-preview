using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A page's layout data: what read from the mock-up in the browser, one file per page (LayoutData\NN-page.layout.json, built in as a
	/// resource). It holds every view the mock-up draws (the page at 930 x 560, the 1280 x 800 stand-in, each dialog, the wizard's steps,
	/// excerpts and the specimen), each as its element tree with the English boxes, the facts the layout needs, token and icon names and text
	/// keys; never a colour value (README section 6)
	/// </summary>
	public sealed partial class LayoutData
	{
		private const string ResourcePrefix = "EveOPreview.Windowless.LayoutData.";
		private const string ResourceSuffix = ".layout.json";

		[JsonProperty("format")]
		public int Format { get; set; }

		[JsonProperty("page")]
		public string Page { get; set; }

		[JsonProperty("source")]
		public string Source { get; set; }

		[JsonProperty("sha256")]
		public string Sha256 { get; set; }

		[JsonProperty("edge")]
		public string Edge { get; set; }

		/// <summary>The approved growth readings (D1-D3) this data was made with; one switched off where a mock-up draws otherwise.</summary>
		[JsonProperty("readings")]
		public List<string> Readings { get; set; } = new List<string>();

		[JsonProperty("views")]
		public List<ViewData> Views { get; set; } = new List<ViewData>();

		/// <summary>The page's rows no view draws (1175's R6-3: each its key and locale key), which the page's code shows by key (FileText).</summary>
		[JsonProperty("texts")]
		public List<TextAlternate> Texts { get; set; } = new List<TextAlternate>();

		/// <summary>A row of the page no view draws, by its key; null where the record lists none.</summary>
		public TextAlternate FileText(string key)
		{
			return this.Texts.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.Ordinal));
		}

		public ViewData View(string name)
		{
			return this.Views.FirstOrDefault(v => v.Name == name) ?? throw new KeyNotFoundException($"{this.Page} has no view {name}");
		}

		public static LayoutData Parse(string json)
		{
			return LayoutData.Linked(JsonConvert.DeserializeObject<LayoutData>(json));
		}

		// A record as read: each view's tree linked, its tables' cell borders collapsed, and each element given its records across the views
		private static LayoutData Linked(LayoutData read)
		{
			LayoutData data = read ?? throw new InvalidDataException("empty layout data");
			foreach (ViewData view in data.Views)
			{
				view.Root.Link(null);
				view.Page = data.Page;
				foreach (ElementData table in view.Root.Descendants().Where(e => e.Collapse))
				{
					table.CollapseCellBorders();
				}
			}

			// Each element's records across the page's views, by its stable id (ElementData.Records)
			foreach (IGrouping<string, ElementData> same in data.Views.SelectMany(v => v.Elements).Where(e => e.Id != null).GroupBy(e => e.Id, StringComparer.Ordinal))
			{
				List<ElementData> records = same.ToList();
				foreach (ElementData record in records)
				{
					record.Records = records;
				}
			}

			return data;
		}

		/// <summary>
		/// A built-in layout data resource (the build gzips them, the name stays), decompressed as it is read; null when the assembly has none
		/// by that name. A resource that doesn't start with the gzip magic bytes is returned as it is (the test assemblies embed the plain files)
		/// </summary>
		public static Stream OpenResource(Assembly assembly, string name)
		{
			Stream stream = assembly.GetManifestResourceStream(name);
			if (stream == null)
			{
				return null;
			}

			int first = stream.ReadByte();
			int second = stream.ReadByte();
			stream.Seek(0, SeekOrigin.Begin);
			return first == 0x1F && second == 0x8B ? new GZipStream(stream, CompressionMode.Decompress) : stream;
		}

		/// <summary>The pages with layout data built in (their resource names), in name order.</summary>
		public static IReadOnlyList<string> Pages(Assembly assembly = null)
		{
			return (assembly ?? typeof(LayoutData).Assembly).GetManifestResourceNames()
				.Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(ResourceSuffix, StringComparison.Ordinal))
				.Select(n => n.Substring(ResourcePrefix.Length, n.Length - ResourcePrefix.Length - ResourceSuffix.Length))
				.OrderBy(n => n, StringComparer.Ordinal)
				.ToList();
		}

		/// <summary>
		/// A page's built-in layout data, read anew from the assembly's resource: streamed from it, never held whole as one text (a large record
		/// would be a string of megabytes on the large object heap). EVE-O's own records are read once and shared (Load)
		/// </summary>
		public static LayoutData Read(string page, Assembly assembly = null)
		{
			Assembly from = assembly ?? typeof(LayoutData).Assembly;
			using (Stream stream = LayoutData.OpenResource(from, ResourcePrefix + page + ResourceSuffix))
			{
				if (stream == null)
				{
					throw new FileNotFoundException($"no layout data for {page}");
				}

				using (StreamReader reader = new StreamReader(stream))
				using (JsonTextReader json = new JsonTextReader(reader))
				{
					// As JsonConvert.DeserializeObject reads a text: the default settings, and nothing after the record
					JsonSerializer serializer = JsonSerializer.CreateDefault();
					serializer.CheckAdditionalContent = true;
					return LayoutData.Linked(serializer.Deserialize<LayoutData>(json));
				}
			}
		}
	}

	/// <summary>One view the mock-up draws, at its own size.</summary>
	public sealed class ViewData
	{
		[JsonProperty("name")]
		public string Name { get; set; }

		/// <summary>page, standin, dialog, wizard, excerpt or specimen.</summary>
		[JsonProperty("kind")]
		public string Kind { get; set; }

		[JsonProperty("size")]
		public float[] SizeValues { get; set; }

		/// <summary>How much wider and taller the importer's two probe layouts were (the browser's distribution of extra room).</summary>
		[JsonProperty("probe")]
		public float[] ProbeValues { get; set; }

		[JsonProperty("lightTwin")]
		public bool LightTwin { get; set; }

		[JsonProperty("lightOnly")]
		public bool LightOnly { get; set; }

		/// <summary>An excerpt: the name of the page element it shows.</summary>
		[JsonProperty("shows")]
		public string Shows { get; set; }

		[JsonProperty("root")]
		public ElementData Root { get; set; }

		/// <summary>The page whose record holds the view ("04-cycle-groups"); none for a view made in code.</summary>
		[JsonIgnore]
		public string Page { get; set; }

		/// <summary>
		/// A view made in code from a drawn one ("page/view"), sized by the drawn view's row of window-sizes.tsv (ViewStates; 04's Import cycle
		/// groups window with lines under its table); null: by its own row
		/// </summary>
		[JsonIgnore]
		public string SizedBy { get; set; }

		public SizeF Size => new SizeF(this.SizeValues[0], this.SizeValues[1]);

		public SizeF Probe => new SizeF(this.ProbeValues[0], this.ProbeValues[1]);

		/// <summary>Whether the view is a window the size solver lays out (not the specimen or an excerpt).</summary>
		public bool IsWindow => this.Kind == "page" || this.Kind == "standin" || this.Kind == "dialog" || this.Kind == "wizard";

		public IEnumerable<ElementData> Elements => this.Root.Descendants();

		public ElementData Find(string name)
		{
			return this.Elements.FirstOrDefault(e => e.Name == name);
		}
	}

	/// <summary>One element of a view as the browser laid it out (logical px at 100 %, in the view's coordinates).</summary>
	public sealed class ElementData
	{
		[JsonProperty("name")]
		public string Name { get; set; }

		/// <summary>
		/// Its stable id (the tooling review's P1-3, 1175's import): the same element has the same id in every view of its window, and a page's
		/// generated names file binds by it; none in a record imported before it
		/// </summary>
		[JsonProperty("id")]
		public string Id { get; set; }

		/// <summary>What a page finds the element by in what PageFromData built: its stable id, or its name where it has none.</summary>
		[JsonIgnore]
		public string Key => this.Id ?? this.Name;

		/// <summary>
		/// The element's records in every view of its page that draws it (the same stable id), this one included; null for an element with no
		/// id or one not read by Parse. A look a view doesn't draw comes from the element's own records in the page's other views (drift C10:
		/// 06's import preview draws its source file's box open in view 18 without .prs, so it opens plain in view 17 too)
		/// </summary>
		[JsonIgnore]
		public IReadOnlyList<ElementData> Records { get; internal set; }

		/// <summary>
		/// A drawn list's whole entry list (list-entries.tsv; 06's profile icon list): each entry with its text key, its English text and
		/// its locale key; the rows the list draws are some of them (the tooling review's P1-7). None on other elements
		/// </summary>
		[JsonProperty("entries")]
		public List<EntryData> Entries { get; set; }

		/// <summary>
		/// A drawn list's rows, one per variant (T3, mockup_growth.py Model._row_variants): the drawn row standing for each, in drawn order;
		/// its row template is built from all of them (RowTemplate), not its first row. None on other elements
		/// </summary>
		[JsonProperty("rowVariants")]
		public List<RowVariant> RowVariants { get; set; }

		/// <summary>The union of those variants' parts, in paint order, each with the variants that draw it (T3). None on other elements.</summary>
		[JsonProperty("rowParts")]
		public List<RowPart> RowParts { get; set; }

		/// <summary>The ElementKind's name, "Box" for a layout box, "-" for the mock-up document's own furniture.</summary>
		[JsonProperty("kind")]
		public string Kind { get; set; }

		/// <summary>row, column, wrap, inline, grid, table, rowgroup, trow, cell, text, icon or leaf.</summary>
		[JsonProperty("layout")]
		public string Layout { get; set; }

		[JsonProperty("box")]
		public float[] BoxValues { get; set; }

		/// <summary>How the box moved and grew in the wider probe (x, y, w, h).</summary>
		[JsonProperty("pw")]
		public float[] ProbeW { get; set; }

		/// <summary>How the box moved and grew in the taller probe (x, y, w, h).</summary>
		[JsonProperty("ph")]
		public float[] ProbeH { get; set; }

		[JsonProperty("style")]
		public string Style { get; set; }

		[JsonProperty("state")]
		public string State { get; set; }

		[JsonProperty("cls")]
		public string Classes { get; set; }

		[JsonProperty("pad")]
		public float[] Pad { get; set; }

		[JsonProperty("border")]
		public float[] Border { get; set; }

		[JsonProperty("margin")]
		public float[] Margin { get; set; }

		[JsonProperty("marginAuto")]
		public bool[] MarginAuto { get; set; }

		/// <summary>The CSS row gap and column gap.</summary>
		[JsonProperty("gap")]
		public float[] Gap { get; set; }

		[JsonProperty("radius")]
		public float[] Radius { get; set; }

		/// <summary>
		/// Its border side by side where the drawn sides differ (01's table header cells: bottom 62,62,62, right 50,50,50; E24), or null:
		/// then Border's widths and tokens.border stand
		/// </summary>
		[JsonProperty("borderSides")]
		public BorderSides BorderSides { get; set; }

		/// <summary>Its border's style as drawn: "dashed" (02's Dummy canvas: its grid lines and its parts; step 6), or null: solid.</summary>
		[JsonProperty("borderStyle")]
		public string BorderStyle { get; set; }

		/// <summary>Its box-shadow (one), or null: drawn by the engine (BoxShadow, E21).</summary>
		[JsonProperty("shadow")]
		public ShadowData Shadow { get; set; }

		/// <summary>The outline an inline svg draws with its one shape's stroke (02's .dprev-dash-svg), or null (DashedFrameElement).</summary>
		[JsonProperty("stroke")]
		public StrokeData Stroke { get; set; }

		[JsonProperty("justify")]
		public string Justify { get; set; }

		[JsonProperty("align")]
		public string Align { get; set; }

		[JsonProperty("alignSelf")]
		public string AlignSelf { get; set; }

		/// <summary>An inline-level box (inline-block, inline-flex): in a block container it keeps its own width, never stretched.</summary>
		[JsonProperty("inline")]
		public bool Inline { get; set; }

		[JsonProperty("grow")]
		public float Grow { get; set; }

		/// <summary>The width as computed ("930px", "100%"), null when auto.</summary>
		[JsonProperty("specW")]
		public string SpecW { get; set; }

		[JsonProperty("specH")]
		public string SpecH { get; set; }

		[JsonProperty("minH")]
		public string MinH { get; set; }

		/// <summary>A CSS max-width in px ("900px": the page host's content cap), or null.</summary>
		[JsonProperty("maxW")]
		public string MaxW { get; set; }

		[JsonProperty("maxH")]
		public string MaxH { get; set; }

		[JsonProperty("gridCols")]
		public string GridCols { get; set; }

		[JsonProperty("gridRows")]
		public string GridRows { get; set; }

		/// <summary>An absolutely placed element's insets as computed (top, right, bottom, left; "auto" where not set).</summary>
		[JsonProperty("abs")]
		public string[] Abs { get; set; }

		/// <summary>
		/// A table drawn border-collapse: collapse (00-shared-states-and-pickers.html 543, table.grid): its cells' borders are centred on the cell
		/// edges and painted after the cells, as the browser paints them (BoxElement.CollapsedBorders); absent, each cell paints its own inside it
		/// </summary>
		[JsonProperty("collapse")]
		public bool Collapse { get; set; }

		[JsonProperty("scroll")]
		public bool Scroll { get; set; }

		[JsonProperty("clip")]
		public bool Clip { get; set; }

		/// <summary>The IconRegistry name of an icon or a font glyph ("Logo" for EVE-O's original icon).</summary>
		[JsonProperty("icon")]
		public string Icon { get; set; }

		/// <summary>A glyph's letter-spacing in logical px, after each character (02's grips "⋮⋮": -1), or null.</summary>
		[JsonProperty("glyphSpacing")]
		public float? GlyphSpacing { get; set; }

		/// <summary>A picture of the icon registry the element shows (PictureName: an official CCP symbol in a marker slot), or null.</summary>
		[JsonProperty("picture")]
		public string Picture { get; set; }

		/// <summary>
		/// A text of symbols only that no IconName and no kind draws (a grip "⋮⋮", a rank "#", a "▲"): the glyph rule draws it as text centred in
		/// the box, at its CSS size and weight (EngineFonts.GlyphFamily)
		/// </summary>
		[JsonProperty("glyph")]
		public string Glyph { get; set; }

		[JsonProperty("glyphPx")]
		public float GlyphPx { get; set; }

		/// <summary>An icon-only button's icon the drawing writes as a text glyph ("▼"): the glyph's own box and CSS size, or null.</summary>
		[JsonProperty("iconGlyph")]
		public IconGlyphData IconGlyph { get; set; }

		[JsonProperty("glyphBold")]
		public bool GlyphBold { get; set; }

		/// <summary>
		/// A body that scrolls once its window reaches the ceiling height (from 03-characters-more-settings-window.html section 1): the window
		/// grows with it up to 672 px; past that the rest stays pinned and this body scrolls in what is left
		/// </summary>
		[JsonProperty("scrollPastCeiling")]
		public bool ScrollPastCeiling { get; set; }

		/// <summary>
		/// Drawn hidden (visibility: hidden): its room is laid out, nothing of it is drawn (04's and 07's grips of the rows that can't be
		/// dragged). Its element is built not visible (PageFromData.Create)
		/// </summary>
		[JsonProperty("hidden")]
		public bool Hidden { get; set; }

		/// <summary>
		/// How opaque the element is drawn, with its children, in the dark and the light theme (02's dimmed and disabled swatches, 02's dummy
		/// preview's symbols at 30 %, the side menu's bar mid-press), or null where it is drawn opaque
		/// </summary>
		[JsonProperty("opacity")]
		public float[] Opacity { get; set; }

		/// <summary>
		/// A viewport drawn scrolled by this many px (03's ms-scroll-inner in its view scrolled to the end), or null: the scrolling body in it
		/// starts scrolled as drawn (PageFromData.TakeDrawnScroll)
		/// </summary>
		[JsonProperty("scrolled")]
		public float? Scrolled { get; set; }

		/// <summary>The drawn height of a scrolling body's content, its padding included, where it is taller than the body (03's ms-body), or null.</summary>
		[JsonProperty("contentHeight")]
		public float? ContentHeight { get; set; }

		/// <summary>The Token of each colour the element draws: fill, border, text ("sample" for a sample value).</summary>
		[JsonProperty("tokens")]
		public Dictionary<string, string> Tokens { get; set; } = new Dictionary<string, string>();

		/// <summary>The element whose kind draws this one itself (a drop-down's value and arrow, a key box's x).</summary>
		[JsonProperty("drawnBy")]
		public string DrawnBy { get; set; }

		[JsonProperty("interactive")]
		public bool Interactive { get; set; }

		[JsonProperty("furniture")]
		public bool Furniture { get; set; }

		[JsonProperty("text")]
		public TextData Text { get; set; }

		/// <summary>An inline element with text inside another element's text (bold, a key chip): the FontRole its own text is drawn in.</summary>
		[JsonProperty("runRole")]
		public string RunRole { get; set; }

		/// <summary>That inline element underlines its own text (08's link, an &lt;a&gt;'s text-decoration underline): its run is drawn underlined.</summary>
		[JsonProperty("runUnderline")]
		public bool RunUnderline { get; set; }

		/// <summary>That inline element cuts its own text with an ellipsis (01's title name, .t-name: overflow hidden, text-overflow ellipsis).</summary>
		[JsonProperty("runEllipsis")]
		public bool RunEllipsis { get; set; }

		/// <summary>Where the text's growth goes: right, left, down or D1-D3 (the approved readings, 2026-12-06), from the CSS or the page spec's growth table.</summary>
		[JsonProperty("growth")]
		public string Growth { get; set; }

		/// <summary>The shared-width group of a D1 label column or the row of D2 equal shares.</summary>
		[JsonProperty("group")]
		public string Group { get; set; }

		[JsonProperty("children")]
		public List<ElementData> Children { get; set; } = new List<ElementData>();

		[JsonIgnore]
		public ElementData Parent { get; private set; }

		[JsonIgnore]
		public RectangleF Box => new RectangleF(this.BoxValues[0], this.BoxValues[1], this.BoxValues[2], this.BoxValues[3]);

		public float PadAt(int side) => this.Pad?[side] ?? 0f;

		/// <summary>
		/// The border widths a cell of a table drawn border-collapse lays its content inside (CSS 2.1 17.6.2): on each side half the widest
		/// border on that edge, its own, the facing side of the cell beside it, or the table's own on an outer edge; null outside such a table.
		/// 06's second header cell sets its text 5.5 px in (5 px padding and half its neighbour's 1 px right border), a header cell centres its
		/// line in 21.5 of its 22 px (half its bottom border), a body cell between two 1 px edges in 25 of its 26 (the 06 groups)
		/// </summary>
		[JsonIgnore]
		public float[] CollapsedBorder { get; private set; }

		public float BorderAt(int side) => this.CollapsedBorder?[side] ?? this.Border?[side] ?? 0f;

		/// <summary>
		/// Whether the mock-up draws the element's one text line past its room (its box less padding and border), cut with its ellipsis
		/// (text-overflow: ellipsis; 00's import table, imp-st#2 "CPU Affinity, Saved Preview Positions", a 180.67 px line in a 178 px room):
		/// the box keeps its drawn width and the text is built cut, as drawn. The line's two ends are each recorded to a step
		/// (LayoutPass.RecordedStep), so a line up to two steps past its room still fits
		/// </summary>
		[JsonIgnore]
		public bool DrawnPastRoom
		{
			get
			{
				if (this.Text == null || !this.Text.Ellipsis || this.Text.Lines.Count != 1)
				{
					return false;
				}

				float room = this.Box.Width - this.PadAt(1) - this.PadAt(3) - this.BorderAt(1) - this.BorderAt(3);
				return this.Text.Lines[0][2] - this.Text.Lines[0][0] > room + (2f * LayoutPass.RecordedStep);
			}
		}

		/// <summary>
		/// A table's cell: a child of a table row, whatever its layout (a td holding only text is recorded as a text, one holding only an icon
		/// as an icon: 503 of 06's 519 cells in collapsed tables are text; the 06 groups)
		/// </summary>
		[JsonIgnore]
		public bool IsTableCell => this.Parent?.Layout == "trow";

		/// <summary>The table an element lies in, the nearest; null outside a table.</summary>
		[JsonIgnore]
		public ElementData Table
		{
			get
			{
				ElementData up = this.Parent;
				while (up != null && up.Layout != "table")
				{
					up = up.Parent;
				}

				return up;
			}
		}

		// Gives every cell of this table drawn border-collapse its CollapsedBorder: two sides share an edge where they lie on one line (within
		// 0.05 px) and overlap along it
		internal void CollapseCellBorders()
		{
			List<ElementData> cells = this.Descendants().Where(d => d.IsTableCell && d.Table == this).ToList();
			float Edge(RectangleF b, int side) => side == 0 ? b.Top : side == 1 ? b.Right : side == 2 ? b.Bottom : b.Left;
			bool Overlap(RectangleF a, RectangleF b, int side) => side % 2 == 0
				? Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left) > 0.05f
				: Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top) > 0.05f;
			foreach (ElementData cell in cells)
			{
				float[] half = new float[4];
				for (int side = 0; side < 4; side++)
				{
					int facing = (side + 2) % 4;
					float edge = Edge(cell.Box, side);
					float widest = cell.Border?[side] ?? 0f;
					foreach (ElementData other in cells)
					{
						if (other != cell && Math.Abs(Edge(other.Box, facing) - edge) <= 0.05f && Overlap(cell.Box, other.Box, side))
						{
							widest = Math.Max(widest, other.Border?[facing] ?? 0f);
						}
					}

					if (Math.Abs(Edge(this.Box, side) - edge) <= 0.05f)
					{
						widest = Math.Max(widest, this.Border?[side] ?? 0f);
					}

					half[side] = widest / 2f;
				}

				cell.CollapsedBorder = half;
			}
		}

		public float MarginAt(int side) => this.Margin?[side] ?? 0f;

		public bool AutoMargin(int side) => this.MarginAuto != null && this.MarginAuto[side];

		/// <summary>Whether the element is placed out of the flow (CSS position absolute or fixed).</summary>
		public bool IsAbsolute => this.Abs != null;

		/// <summary>A fixed size in px ("164px"), or null.</summary>
		public static float? Px(string value)
		{
			if (value != null && value.EndsWith("px", StringComparison.Ordinal)
				&& float.TryParse(value.Substring(0, value.Length - 2), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float px))
			{
				return px;
			}

			return null;
		}

		internal void Link(ElementData parent)
		{
			this.Parent = parent;
			foreach (ElementData child in this.Children)
			{
				child.Link(this);
			}
		}

		public IEnumerable<ElementData> Descendants()
		{
			yield return this;
			foreach (ElementData child in this.Children)
			{
				foreach (ElementData below in child.Descendants())
				{
					yield return below;
				}
			}
		}

		public override string ToString()
		{
			return $"{this.Kind} {this.Name}";
		}
	}

	/// <summary>An element's four border sides as the importer records them where they differ: each its width and its token.</summary>
	public sealed class BorderSides
	{
		[JsonProperty("top")]
		public BorderSide Top { get; set; }

		[JsonProperty("right")]
		public BorderSide Right { get; set; }

		[JsonProperty("bottom")]
		public BorderSide Bottom { get; set; }

		[JsonProperty("left")]
		public BorderSide Left { get; set; }
	}

	/// <summary>One border side: its width in px (solid) and its token, present only where the width is above 0.</summary>
	public sealed class BorderSide
	{
		[JsonProperty("w")]
		public float Width { get; set; }

		[JsonProperty("token")]
		public string Token { get; set; }
	}

	/// <summary>One entry of a drawn list (ElementData.Entries).</summary>
	public sealed class EntryData
	{
		[JsonProperty("key")]
		public string Key { get; set; }

		/// <summary>Its English text.</summary>
		[JsonProperty("src")]
		public string Source { get; set; }

		[JsonProperty("locale")]
		public string Locale { get; set; }

		/// <summary>What a page stores for it (list-entries.tsv's value column, 1175); its text key where the record gives none.</summary>
		[JsonProperty("value")]
		public string Value { get; set; }
	}

	/// <summary>
	/// An element's box-shadow as the importer records it: its offset, blur and spread in px, whether it draws inside the border (inset),
	/// and the token whose dark and light values are its colours
	/// </summary>
	public sealed class ShadowData
	{
		[JsonProperty("x")]
		public float X { get; set; }

		[JsonProperty("y")]
		public float Y { get; set; }

		[JsonProperty("blur")]
		public float Blur { get; set; }

		[JsonProperty("spread")]
		public float Spread { get; set; }

		[JsonProperty("inset")]
		public bool Inset { get; set; }

		[JsonProperty("token")]
		public string Token { get; set; }
	}

	/// <summary>
	/// Where the browser draws a button's glyph icon: its line's box (x, y from the button's top left, width, height, px) and its font size
	/// </summary>
	public sealed class IconGlyphData
	{
		[JsonProperty("box")]
		public float[] Box { get; set; }

		[JsonProperty("px")]
		public float Px { get; set; }
	}

	/// <summary>
	/// The outline an inline svg draws as its one rounded rect's stroke (02-previews-dummy-preview-and-picked-file-states.html 462, 506:
	/// .dprev-dash-svg; 09:44Z): the stroke's width in px, its stroke-dasharray (dash, gap) in px, how far the rect stands inside the svg's
	/// box (its x and y: half the width), its corner radius (rx) and its colour's token
	/// </summary>
	public sealed class StrokeData
	{
		[JsonProperty("width")]
		public float Width { get; set; }

		[JsonProperty("dash")]
		public float[] Dash { get; set; }

		[JsonProperty("inset")]
		public float Inset { get; set; }

		[JsonProperty("radius")]
		public float Radius { get; set; }

		[JsonProperty("token")]
		public string Token { get; set; }
	}

	/// <summary>An element's text: its key in the translations, its markers and its font.</summary>
	public sealed class TextData
	{
		/// <summary>The translation study's key (null for sample data, which stays as the mock-up writes it in every language, README 8.8).</summary>
		[JsonProperty("key")]
		public string Key { get; set; }

		/// <summary>The English text with its markers: {1}...{/1} around an inline element with text, {1/} for one without.</summary>
		[JsonProperty("src")]
		public string Source { get; set; }

		[JsonProperty("en")]
		public string English { get; set; }

		[JsonProperty("sample")]
		public bool Sample { get; set; }

		/// <summary>The FontRole's name.</summary>
		[JsonProperty("role")]
		public string Role { get; set; }

		[JsonProperty("lineHeight")]
		public float? LineHeight { get; set; }

		/// <summary>Each line as the browser laid it out (left, top, right, bottom in the view).</summary>
		[JsonProperty("lines")]
		public List<float[]> Lines { get; set; } = new List<float[]>();

		[JsonProperty("maxContent")]
		public float MaxContent { get; set; }

		/// <summary>Drawn with text-overflow: ellipsis: user data there may end with "…" (README section 2, D5).</summary>
		[JsonProperty("ellipsis")]
		public bool Ellipsis { get; set; }

		[JsonProperty("whiteSpace")]
		public string WhiteSpace { get; set; }

		[JsonProperty("align")]
		public string Align { get; set; }

		/// <summary>The text's element is a flex box: its inline elements stand beside the text, which wraps in its own column.</summary>
		[JsonProperty("flex")]
		public bool Flex { get; set; }

		/// <summary>
		/// A no-break space the drawing writes before the text (01's "&amp;nbsp;+ 3 not seen yet"), kept apart from the source, key and English
		/// text, which stay as they were: the check tools put it before the locale text (LayoutTestKit.Text).
		/// </summary>
		[JsonProperty("lead", NullValueHandling = NullValueHandling.Ignore)]
		public string Lead { get; set; }

		/// <summary>A slot row's values ("Active: {0}" with "Mining ops" in slot 0), as the importer read them (SlotFill).</summary>
		[JsonProperty("slots")]
		public List<TextSlot> Slots { get; set; } = new List<TextSlot>();

		/// <summary>
		/// The text's twins: a row the text becomes for some slot values, as its singular ("{1}=1": one character); the layout takes it
		/// while a page's values match (TextAlternates, the tooling review's P1-5)
		/// </summary>
		[JsonProperty("twins")]
		public List<TextAlternate> Twins { get; set; } = new List<TextAlternate>();

		/// <summary>
		/// The rows no view draws that stand in this text (an undrawn state, a mechanical gap row; P1-5): each with its key, locale key and
		/// when; a page takes one by its when (TextAlternates.Text)
		/// </summary>
		[JsonProperty("alternates")]
		public List<TextAlternate> Alternates { get; set; } = new List<TextAlternate>();

		/// <summary>
		/// A drawn singular twin's plural row (1175's text.singularOf: its key and the twin's when): the text becomes it while a page's slot
		/// values don't meet the when (a count of 5 in "1 member"); its locale key is the row's own (Windowless.t.key) where the record gives none
		/// </summary>
		[JsonProperty("singularOf")]
		public TextAlternate SingularOf { get; set; }

		/// <summary>
		/// The edge the text keeps when its language or a slot's value makes it longer: left, right or centre (1175's decision (b), from the
		/// drawing's CSS; the coordinator's decision (c), 1173's E-r9-3); none in a record imported before it (left)
		/// </summary>
		[JsonProperty("anchor")]
		public string Anchor { get; set; }

		/// <summary>The drawn number of each of the row's inline markers, by the row's own number (SlotFill).</summary>
		[JsonProperty("markers")]
		public Dictionary<int, int> Markers { get; set; } = new Dictionary<int, int>();

		/// <summary>line: one line in the mock-up (it may grow wider or take a second line); reflow: it wraps in its box.</summary>
		[JsonProperty("mode")]
		public string Mode { get; set; }

		/// <summary>
		/// The reading that keeps a one-line text on one line (D6: a row of a list that scrolls), or null; a reflow text wraps whatever it says
		/// (the search rows, which the mock-up lets wrap and grow)
		/// </summary>
		[JsonProperty("oneLine")]
		public string OneLine { get; set; }

		/// <summary>The element of each marker, in marker order (marker 1 is the first).</summary>
		[JsonProperty("runs")]
		public List<string> Runs { get; set; } = new List<string>();

		[JsonProperty("locale")]
		public string Locale { get; set; }

		/// <summary>
		/// A fixed name (the tooling review's P1-7): the product name and the maker's name, drawn the same in every language, never translated
		/// and never sample data (LayoutPass.LocaleText gives its source in every language)
		/// </summary>
		[JsonProperty("fixed")]
		public bool Fixed { get; set; }

		/// <summary>A key-less text composed of parts the importer found (the search result's page, separator and label), each its own row.</summary>
		[JsonProperty("parts")]
		public List<TextPart> Parts { get; set; } = new List<TextPart>();

		/// <summary>
		/// A list of texts that each have a row (03's "Label, Hotkey (F5), Custom Preview"): its parts are the items and, between them, the
		/// reserved separator part (key list-separator), joined in each language by its own separator ((a); ListText)
		/// </summary>
		[JsonProperty("list")]
		public bool List { get; set; }

		/// <summary>Drawn with a line through it (text-decoration line-through: 01's forgotten account name).</summary>
		[JsonProperty("strike")]
		public bool Strike { get; set; }

		/// <summary>Drawn underlined (text-decoration underline): every run of the text.</summary>
		[JsonProperty("underline")]
		public bool Underline { get; set; }

		/// <summary>Drawn in the italic face (font-style italic).</summary>
		[JsonProperty("italic")]
		public bool Italic { get; set; }

		/// <summary>CSS letter-spacing in logical px, after each character (0: none).</summary>
		[JsonProperty("letterSpacing")]
		public float LetterSpacing { get; set; }

		/// <summary>Whether the text is composed of translated parts: it is translated, so it isn't drawn as in English.</summary>
		public bool Composed => this.Parts.Any(p => p.Key != null);

		public bool Reflows => this.Mode == "reflow";
	}

	/// <summary>One part of a composed text: its source and its key (null for a part that stays as written).</summary>
	public sealed class TextPart
	{
		[JsonProperty("src")]
		public string Source { get; set; }

		[JsonProperty("key")]
		public string Key { get; set; }

		/// <summary>
		/// A keyed part's own locale row (Windowless.t.&lt;key&gt;, or the override its element takes; the tools' locale_import walks the parts):
		/// the part's text in each language. Null for a part that stays as written and for a list's separator (ListText.SeparatorKey)
		/// </summary>
		[JsonProperty("locale")]
		public string Locale { get; set; }

		/// <summary>
		/// A slot row's values, as a text's: the part "Hotkey (F5)" is the row "Hotkey ({0})" with F5 in its slot 0, so each language's row
		/// is drawn with them (E17)
		/// </summary>
		[JsonProperty("slots")]
		public List<TextSlot> Slots { get; set; } = new List<TextSlot>();
	}

	/// <summary>
	/// A row standing in a text: a twin (for some slot values), an alternate (TextData.Twins, TextData.Alternates), the plural a drawn twin
	/// is the singular of (TextData.SingularOf), or a page's row no view draws (LayoutData.Texts)
	/// </summary>
	public sealed class TextAlternate
	{
		[JsonProperty("key")]
		public string Key { get; set; }

		[JsonProperty("locale")]
		public string Locale { get; set; }

		/// <summary>A twin's condition ("{1}=1"; several joined with ", "), an alternate's state or reading.</summary>
		[JsonProperty("when")]
		public string When { get; set; }

		/// <summary>An alternate's own twins, as a text's (its singular, "{1}=1"); a page takes one by its slot values (TextAlternates.Alternate)</summary>
		[JsonProperty("twins")]
		public List<TextAlternate> Twins { get; set; }
	}

	/// <summary>
	/// One variant of a list's rows (T3): its drawn row (by id), its classes and states, its own text where the row carries it, how many
	/// drawn rows it stands for, and its parts. Rows with the same classes, parts, part states and kind of text are one variant
	/// </summary>
	public sealed class RowVariant
	{
		/// <summary>The drawn row standing for the variant: its id (ElementData.Key).</summary>
		[JsonProperty("row")]
		public string Row { get; set; }

		/// <summary>The row's first class (or its tag), the same in every variant of a list.</summary>
		[JsonProperty("base")]
		public string Base { get; set; }

		[JsonProperty("classes")]
		public List<string> Classes { get; set; } = new List<string>();

		/// <summary>The ElementStates the variant's classes draw ("Selected", "Hovered").</summary>
		[JsonProperty("states")]
		public List<string> States { get; set; } = new List<string>();

		/// <summary>The row's own text where the row carries it: its key, "sample" or "composed".</summary>
		[JsonProperty("text")]
		public string Text { get; set; }

		/// <summary>Where the rows the variant stands for carry other fixed keys: every one, in drawn order.</summary>
		[JsonProperty("keys")]
		public List<string> Keys { get; set; }

		/// <summary>How many drawn rows the variant stands for.</summary>
		[JsonProperty("rows")]
		public int Rows { get; set; }

		[JsonProperty("parts")]
		public List<RowVariantPart> Parts { get; set; } = new List<RowVariantPart>();
	}

	/// <summary>A part of a variant's row: its name in every row of the list (RowTemplate.PartName), the states it draws, its text's key or kind.</summary>
	public sealed class RowVariantPart
	{
		[JsonProperty("part")]
		public string Part { get; set; }

		[JsonProperty("states")]
		public List<string> States { get; set; } = new List<string>();

		/// <summary>Its text's key, "sample" or "composed"; null for a part with no text.</summary>
		[JsonProperty("text")]
		public string Text { get; set; }

		/// <summary>Where the rows the variant stands for carry other fixed keys in this part: every one, in drawn order.</summary>
		[JsonProperty("keys")]
		public List<string> Keys { get; set; }
	}

	/// <summary>One part of a list's union row (T3): its name and the variants that draw it (indexes into the list's RowVariants).</summary>
	public sealed class RowPart
	{
		[JsonProperty("part")]
		public string Part { get; set; }

		[JsonProperty("in")]
		public List<int> In { get; set; } = new List<int>();
	}

	/// <summary>
	/// One value in a slot row's slot: the slot's number, the value as the mock-up draws it, and its key (null for sample data, which stays as
	/// written); or a value composed of parts (Parts)
	/// </summary>
	public sealed class TextSlot
	{
		[JsonProperty("slot")]
		public int Slot { get; set; }

		[JsonProperty("src")]
		public string Source { get; set; }

		[JsonProperty("key")]
		public string Key { get; set; }

		/// <summary>
		/// A value that is itself composed (the tools' 2026-12-08T22:45Z shape; 06's "Unticked: {0}." whose {0} is a list of keyed rows, and
		/// "Could not read {0} settings: {1}" whose {1} is a list of "{0} (line {1})" rows ending in "+ {0} more"): its parts as a composed
		/// text's (TextData.Parts), each a keyed row with its own slots or a sample, and a list's separator parts (ListText.SeparatorKey).
		/// Such a slot has no key of its own: its value in a language is its parts' (SlotFill.Parts)
		/// </summary>
		[JsonProperty("parts")]
		public List<TextPart> Parts { get; set; } = new List<TextPart>();

		/// <summary>The parts are a list: the separator parts between its items are each language's list separator (as TextData.List).</summary>
		[JsonProperty("list")]
		public bool List { get; set; }

		/// <summary>
		/// The slot holds names (a value the page sets as written, user data, that is no count): its drawn sample is no whole number. a: a text drawn
		/// with an ellipsis that holds names is cut at them and never wraps
		/// </summary>
		public bool HoldsNames => this.Parts.Count == 0 && this.Key == null && !long.TryParse(this.Source, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _);
	}
}
