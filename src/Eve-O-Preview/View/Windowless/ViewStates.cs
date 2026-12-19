using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EveOPreview.View.Windowless.Layout;
using Newtonsoft.Json;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A window's states, each a view its mock-up draws (06's import preview, the 19 views of its window): one set of elements for all of them, laid out as the
	/// view of the state shown. The elements of the first view are built as PageFromData builds it; an element another view draws and the first doesn't (a refusal
	/// line, a third footer hint, the Opt-out settings switch, the Source drop-down, the profile list) is built once, from the first view that draws it, and shown
	/// only while a view that draws it is shown. An element is the same in every view by its place: its key without the record's number (ElementData.Key,
	/// "tscroll" for "tscroll#1"), and how many of its siblings before it share that key, down from the root (Places). Showing another view keeps every element
	/// (the keyboard focus and a text field's caret stay), lays them out as that view, so the window takes that view's size (DialogWindow.HostStates), and hides
	/// the elements it doesn't draw, and draws each scroll bar's thumb as that view draws it. A table's recorded body rows are never built: its rows are the
	/// page's (TableRows); a drop-down's list another view draws open is the drop-down's own open state, never built as an element
	/// </summary>
	public sealed partial class ViewStates
	{
		private readonly Canvas _canvas;
		private readonly LayoutTexts _texts;
		private readonly IReadOnlyList<ViewData> _views;

		// Each view's elements by their place (Identity), and each place's name in it
		private readonly Dictionary<ViewData, Dictionary<string, ElementData>> _places = new Dictionary<ViewData, Dictionary<string, ElementData>>();

		// Each built element's record, by place: the view it was built from and its data there
		private readonly Dictionary<Element, string> _placeOf = new Dictionary<Element, string>();

		// The elements a shown view doesn't draw, hidden by the states (only these are shown again)
		private readonly HashSet<Element> _hidden = new HashSet<Element>();

		private readonly Dictionary<string, TableRows> _tables = new Dictionary<string, TableRows>();

		// The boxes a page put on the canvas (PageFromData.Attach), put again in every view laid out
		private readonly List<(ElementData Put, string Under, string After, Dictionary<Element, LayoutLink> Links)> _attached =
			new List<(ElementData Put, string Under, string After, Dictionary<Element, LayoutLink> Links)>();

		// The states each canvas runs on (Of)
		private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Canvas, ViewStates> OnCanvas =
			new System.Runtime.CompilerServices.ConditionalWeakTable<Canvas, ViewStates>();

		// Holds open (Hold), and whether a layout waits for the last to end
		private int _holds;
		private bool _laidOutAtEnd;

		private ViewStates(Canvas canvas, IReadOnlyList<ViewData> views, LayoutTexts texts)
		{
			this._canvas = canvas;
			this._views = views;
			this._texts = texts ?? LayoutPass.LocaleText;
		}

		/// <summary>What was built: the elements by their keys (those of the first view, and of the other views' elements by their own keys).</summary>
		public PageFromData.Built Built { get; private set; }

		/// <summary>The view shown.</summary>
		public ViewData Shown { get; private set; }

		internal Canvas Canvas => this._canvas;

		internal LayoutTexts Texts => this._texts;

		/// <summary>
		/// Builds a window's states on a canvas: the elements of every view of views (a page's views of one window), shown as the view named
		/// first. The canvas's LayoutWindow, where set ("page/view"), follows the view shown
		/// </summary>
		public static ViewStates Build(Canvas canvas, IReadOnlyList<ViewData> views, string first, LayoutTexts texts = null)
		{
			ViewData shownFirst = views.FirstOrDefault(v => v.Name == first) ?? throw new KeyNotFoundException("no view " + first + " among the states");
			views = ViewStates.WithScrollBodies(views, out string starting);
			// The view the elements are built from: the one that draws a table's scroll body where a state of the window draws none (WithScrollBodies)
			ViewData start = views.First(v => v.Name == (starting ?? shownFirst.Name));
			ViewStates states = new ViewStates(canvas, views, texts);
			ViewStates.OnCanvas.AddOrUpdate(canvas, states);
			foreach (ViewData view in views)
			{
				states._places[view] = ViewStates.Places(view);
				// The drawn scroll PageFromData takes of a view after building it (TakeDrawnScroll) is taken of the view it builds only: no other
				// view may draw one. A part's see-through look (TakePartOpacity) is taken of every view below
				ElementData taken = view == start ? null : view.Elements.FirstOrDefault(e => e.Scrolled.HasValue);
				if (taken != null)
				{
					throw new NotSupportedException(view.Name + ": " + taken.Name + " is drawn scrolled in a state other than the first, which the states don't carry");
				}
			}

			PageFromData.Built built = PageFromData.Build(canvas, start, texts, false, ViewStates.LeftOut);
			states.Built = built;
			states.TakeBuilt(start);
			List<string> order = states._places[start].Keys.ToList();
			foreach (ViewData view in views.Where(v => v != start))
			{
				states.AddDrawnOnlyIn(view, order);
			}

			// A part another state draws see-through in its greyed owner (02's .csw and .cd): the element at the place draws it so
			foreach (ViewData view in views.Where(v => v != start))
			{
				Dictionary<ElementData, string> placeOf = states._places[view].ToDictionary(p => p.Value, p => p.Key);
				PageFromData.TakePartOpacity(view, built, owner => placeOf.TryGetValue(owner, out string place) ? states.ElementAt(place) : null);
			}

			// Reading order: each element where its own view's document has it (an element of another view after the place before it there)
			Dictionary<string, int> rank = order.Select((place, i) => (place, i)).ToDictionary(p => p.place, p => p.i);
			foreach (KeyValuePair<Element, string> made in states._placeOf.Where(m => m.Key.DocumentIndex.HasValue))
			{
				made.Key.DocumentIndex = rank[made.Value];
			}

			// An element the first view draws enabled and another greyed takes the greyed record's look, for the page to grey it
			// (PageFromData.TakeDisabledLook); the first record that gives it one
			foreach (ViewData view in views)
			{
				foreach (KeyValuePair<string, ElementData> place in states._places[view])
				{
					if (states.ElementAt(place.Key) is Element made && !PageFromData.HasDisabledLook(made))
					{
						PageFromData.TakeDisabledLook(made, place.Value);
					}
				}
			}

			states.ShowView(first);
			return states;
		}

		/// <summary>The states a canvas runs on (the last Build on it), or null.</summary>
		internal static ViewStates Of(Canvas canvas)
		{
			return canvas != null && ViewStates.OnCanvas.TryGetValue(canvas, out ViewStates states) ? states : null;
		}

		/// <summary>
		/// The canvas runs on no states any more: a canvas that shows one page after another (07's wizard, its steps on its dialog's canvas) lets
		/// a page's states go before the next page is built, so a page built from one view attaches into that view, not into the last states
		/// </summary>
		internal static void Release(Canvas canvas)
		{
			ViewStates.OnCanvas.Remove(canvas);
		}

		/// <summary>
		/// A box a page put on the canvas (PageFromData.Attach): kept, and put in every view the states lay out where Attach put it
		/// (PageFromData.PutUnder: under the node of the key under, after its child of the key after), its elements linked to its nodes; shown
		/// or hidden as the page sets its elements (a hidden one gives its room up, Canvas.HiddenNodes). Lays the states out
		/// </summary>
		internal void Attach(ElementData put, string under, string after, Dictionary<Element, LayoutLink> links)
		{
			this._attached.Add((ViewStates.Copy(put), under, after, links));
			this.LayOut();
		}

		/// <summary>An element by its key, as PageFromData built it (Built.Elements), or null.</summary>
		public Element Find(string key)
		{
			return this.Built.Elements.TryGetValue(key, out Element element) ? element : null;
		}

		/// <summary>
		/// The runtime rows of a table drawn in a scrolling frame (06's .tbox and .tbox.plist-tbl), by the frame's key: made once, and laid out in
		/// every view that draws the table
		/// </summary>
		public TableRows Table(string key)
		{
			if (this._tables.TryGetValue(key, out TableRows rows))
			{
				return rows;
			}

			string place = this._placeOf.FirstOrDefault(p => this.Built.Elements.TryGetValue(key, out Element e) && ReferenceEquals(e, p.Key)).Value
				?? throw new KeyNotFoundException("no table frame " + key + " among the states' elements");
			rows = new TableRows(this, key, place);
			this._tables[key] = rows;
			return rows;
		}

		/// <summary>
		/// The window shows the mock-up's sample data (the layout tools' pictures of its states, never EVE-O): each scroll bar beside a table's
		/// rows draws its thumb where the state's record draws it until it scrolls (ScrollBarElement.DrawAsRecordedUntilScrolled)
		/// </summary>
		internal void ShowsSampleData()
		{
			foreach (ScrollBarElement bar in this.Built.Elements.Values.OfType<ScrollBarElement>())
			{
				bar.DrawAsRecordedUntilScrolled();
			}
		}

		/// <summary>
		/// Holds the layout until the hold is disposed: a page that shows another state and sets its tables' rows for it (a tab's columns and
		/// its rows: 06's Unchanged draws no band, its Summary does) lays them out once, together, as the hold ends
		/// </summary>
		public IDisposable Hold()
		{
			this._holds++;
			return new Held(this);
		}

		private sealed class Held : IDisposable
		{
			private ViewStates _states;

			public Held(ViewStates states)
			{
				this._states = states;
			}

			public void Dispose()
			{
				ViewStates states = this._states;
				this._states = null;
				if (states != null && --states._holds == 0 && states._laidOutAtEnd)
				{
					states._laidOutAtEnd = false;
					states.LayOut();
				}
			}
		}

		/// <summary>The view's element at a place, or null where the view draws none there.</summary>
		internal ElementData At(ViewData view, string place)
		{
			return this._places[view].TryGetValue(place, out ElementData data) ? data : null;
		}

		/// <summary>The built element at a place, or null.</summary>
		internal Element ElementAt(string place)
		{
			return this._placeOf.FirstOrDefault(p => p.Value == place).Key;
		}

		internal IEnumerable<ViewData> Views => this._views;

		/// <summary>Lays the shown view out again (its tables' rows changed).</summary>
		internal void LayOut()
		{
			if (this._holds > 0)
			{
				this._laidOutAtEnd = true;
				return;
			}

			ViewData shown = this.Shown;
			ViewData laid = ViewStates.Copy(shown);
			Dictionary<Element, LayoutLink> links = new Dictionary<Element, LayoutLink>();
			foreach (KeyValuePair<Element, string> made in this._placeOf)
			{
				ElementData data = this.At(shown, made.Value);
				if (data == null)
				{
					if (made.Key.Visible)
					{
						made.Key.Visible = false;
						this._hidden.Add(made.Key);
					}

					continue;
				}

				if (this._hidden.Remove(made.Key))
				{
					made.Key.Visible = true;
				}

				if (made.Key is ScrollBarElement bar)
				{
					// The bar as this view draws it: its thumb's length, and whether it fills the track at rest (.thumb.full)
					PageFromData.TakeDrawnThumb(bar, data);
					links[bar] = new LayoutLink { Node = data.Name };
					continue;
				}

				links[made.Key] = PageFromData.Link(data);
			}

			foreach (TableRows table in this._tables.Values)
			{
				table.Compose(shown, laid, links);
			}

			this.CollapseAsShown(shown, laid, links);

			// the boxes the page put on the canvas, where it put them; one whose place the view shown doesn't draw is left out
			foreach ((ElementData put, string under, string after, Dictionary<Element, LayoutLink> attachedLinks) in this._attached)
			{
				if (PageFromData.PutUnder(laid, ViewStates.Copy(put), under, after) == null)
				{
					continue;
				}

				foreach (KeyValuePair<Element, LayoutLink> link in attachedLinks)
				{
					links[link.Key] = link.Value;
				}
			}

			laid.Root.Link(null);
			foreach (ElementData table in laid.Elements.Where(e => e.Collapse))
			{
				table.CollapseCellBorders();
			}

			if (this._canvas.LayoutWindow != null)
			{
				// A view made in code from a drawn one takes the drawn view's row (ViewData.SizedBy)
				this._canvas.LayoutWindow = shown.SizedBy ?? shown.Page + "/" + shown.Name;
			}

			this._canvas.UseLayout(laid, this._texts, links);
		}

		// A cell whose collapsed sides are its record's as the view shown draws them: a label, a box or an icon cell (03's place-tbl .c)
		private static bool DrawsCellSides(Element element) => element is LabelElement || element is BoxElement || element is IconElement;

		// Each collapsed table of the view shown takes its cells' borders as the view draws them (a header cell's sides differ by tab:
		// PageFromData.DrawnSides), the table's own last, in the view's order, its runtime rows' cells (TableRows) with them
		private void CollapseAsShown(ViewData shown, ViewData laid, Dictionary<Element, LayoutLink> links)
		{
			Dictionary<ElementData, string> placeOf = this._places[shown].ToDictionary(p => p.Value, p => p.Key);
			Dictionary<string, int> document = laid.Elements.Select((e, i) => (e.Name, i)).ToDictionary(p => p.Name, p => p.i);
			int? Rank(Element cell) => cell.Visible && links.TryGetValue(cell, out LayoutLink link) && document.TryGetValue(link.Node, out int at) ? at : (int?)null;
			foreach (ElementData table in shown.Elements.Where(e => e.Collapse))
			{
				if (!(this.ElementAt(placeOf[table]) is BoxElement box) || box.CollapsedBorders == null)
				{
					continue;
				}

				List<(Element Element, (float Width, Token Ink)?[] Sides)> borders = new List<(Element Element, (float Width, Token Ink)?[] Sides)>();
				foreach (ElementData cell in table.Descendants().Where(d => d.IsTableCell && d.Table == table && placeOf.ContainsKey(d)))
				{
					if (this.ElementAt(placeOf[cell]) is Element element && ViewStates.DrawsCellSides(element) && PageFromData.DrawnSides(cell) is var sides && sides != null)
					{
						borders.Add((element, sides));
					}
				}

				// A cell the states don't build as a box or a label (a bare button's look, TakeSides) and the runtime rows' cells keep theirs
				borders.AddRange(box.CollapsedBorders.Where(b => !ReferenceEquals(b.Element, box) && (!this._placeOf.ContainsKey(b.Element) || !ViewStates.DrawsCellSides(b.Element))));
				if (PageFromData.DrawnSides(table) is var own && own != null)
				{
					borders.Add((box, own));
				}

				box.CollapsedBorders = borders;
				PageFromData.OrderCollapsed(box, Rank);
			}
		}

		/// <summary>
		/// A table is one table across a window's states whether or not a state draws its scroll body: where a view draws a framed list's scroll
		/// body (.tbox .tscroll with its bar) and another view of the same window draws the same list without it (the grid straight in the frame),
		/// that view's copy gets a body of the same kind round the grid, the size of the grid, so every view has the same places (frame, body, grid,
		/// header, rows); the bar stays in the view that draws it, and the frame's key loses the ".scroll" class that view's record gave it
		/// ("tbox.scroll@id" is "tbox@id"). The elements are built from the view that draws the body (starting). Views with no such pair are
		/// returned as they are
		/// </summary>
		private static IReadOnlyList<ViewData> WithScrollBodies(IReadOnlyList<ViewData> views, out string starting)
		{
			starting = null;
			ViewData donor = views.FirstOrDefault(v => v.Elements.Any(PageFromData.ScrollsInFrame));
			if (donor == null)
			{
				return views;
			}

			ElementData body = donor.Elements.First(PageFromData.ScrollsInFrame);
			string framePlace = ViewStates.Places(donor).First(p => p.Value == body.Parent).Key.Replace(".scroll@", "@", StringComparison.Ordinal);
			List<ViewData> result = new List<ViewData>();
			bool changed = false;
			foreach (ViewData view in views)
			{
				ElementData frame = ReferenceEquals(view, donor) ? null : (ViewStates.Places(view).TryGetValue(framePlace, out ElementData at) ? at : null);
				bool bare = frame != null && !frame.Children.Any(c => ViewStates.Stem(c) == ViewStates.Stem(body)) && frame.Children.Any(c => c.Layout == "table");
				bool scrollKey = view.Elements.Any(e => e.Id != null && e.Id.Contains(".scroll@", StringComparison.Ordinal));
				if (!bare && !(ReferenceEquals(view, donor) && scrollKey))
				{
					result.Add(view);
					continue;
				}

				ViewData copy = ViewStates.Copy(view);
				foreach (ElementData scrolling in copy.Elements.Where(e => e.Id != null && e.Id.Contains(".scroll@", StringComparison.Ordinal)))
				{
					scrolling.Id = scrolling.Id.Replace(".scroll@", "@", StringComparison.Ordinal);
				}

				if (bare)
				{
					ElementData own = ViewStates.Places(copy)[framePlace];
					ElementData grid = own.Children.First(c => c.Layout == "table");
					ElementData wrapper = ViewStates.Copy(body);
					wrapper.Children = new List<ElementData> { grid };
					wrapper.BoxValues = (float[])grid.BoxValues.Clone();
					own.Children = own.Children.Select(c => ReferenceEquals(c, grid) ? wrapper : c).ToList();
				}

				copy.Root.Link(null);
				result.Add(copy);
				changed = true;
			}

			if (!changed)
			{
				return views;
			}

			starting = donor.Name;
			return result;
		}

		// The records the states never build: a table's recorded body rows (TableRows makes them)
		internal static bool LeftOut(ElementData data)
		{
			return data.Layout == "trow" && data.Parent != null && ViewStates.Stem(data.Parent) == "tbody";
		}

		// What another view draws that isn't built yet: built once, from this view, under the element of the nearest place above it that has one
		private void AddDrawnOnlyIn(ViewData view, List<string> order)
		{
			Dictionary<string, ElementData> places = this._places[view];
			Dictionary<ElementData, string> placeOf = places.ToDictionary(p => p.Value, p => p.Key);
			// The elements built here take their reading order from this view (PageFromData.Add), ranked with the others' as Build ends
			this.Built.Document = view.Elements.Select((e, i) => (e, i)).ToDictionary(p => p.e, p => p.i);
			string before = null;
			HashSet<string> addedHere = new HashSet<string>(StringComparer.Ordinal);
			foreach (ElementData data in view.Elements.Skip(1))
			{
				if (ViewStates.NeverAdded(data))
				{
					continue;
				}

				string place = placeOf[data];
				if (order.Contains(place))
				{
					before = place;
					continue;
				}

				order.Insert(before == null ? 0 : order.IndexOf(before) + 1, place);
				before = place;
				bool withParent = data.Parent != null && addedHere.Contains(placeOf[data.Parent]);
				addedHere.Add(place);
				if (withParent)
				{
					// Under a place added with its parent: PageFromData.Add built it with the parent
					continue;
				}

				ElementData clash = data.Descendants().FirstOrDefault(d => !ViewStates.NeverAdded(d) && this.Built.Elements.ContainsKey(d.Key));
				if (clash != null)
				{
					throw new InvalidDataException(view.Name + ": " + clash.Key + " is drawn only in this view, but an element of that key is built already");
				}

				Element parent = this.Root;
				for (ElementData above = data.Parent; above != null; above = above.Parent)
				{
					Element made = this.ElementAt(placeOf[above]);
					if (made != null)
					{
						parent = made;
						break;
					}
				}

				PageFromData.Add(parent, data, this.Built, this._texts, this._canvas.Language);
				this.CollapseAdded(view, this.TakeBuilt(view));
			}
		}

		// A collapsed table's cells built from another view (a tab's header cells, a table only another view draws, its rows left out): the
		// table takes their borders, as PageFromData takes a built view's (TakeCollapsedBorders)
		private void CollapseAdded(ViewData view, List<Element> added)
		{
			Dictionary<string, ElementData> places = this._places[view];
			foreach (IGrouping<ElementData, Element> cells in added.Where(e => places[this._placeOf[e]].IsTableCell && places[this._placeOf[e]].Table.Collapse)
				.GroupBy(e => places[this._placeOf[e]].Table))
			{
				string table = places.First(p => p.Value == cells.Key).Key;
				if (this.ElementAt(table) is BoxElement box)
				{
					PageFromData.CollapseRuntimeCells(box, Array.Empty<Element>(), cells);
				}
			}
		}

		private Element Root => this._canvas.Root;

		// The elements built since the last call, each at its record's place in the view it was built from
		private List<Element> TakeBuilt(ViewData view)
		{
			Dictionary<string, ElementData> places = this._places[view];
			Dictionary<string, string> placeByName = places.ToDictionary(p => p.Value.Name, p => p.Key);
			List<Element> added = this.Built.Links.Keys.Where(e => !this._placeOf.ContainsKey(e)).ToList();
			foreach (Element element in added)
			{
				this._placeOf[element] = placeByName[this.Built.Links[element].Node];
			}

			return added;
		}

		// Never built from another view: what PageFromData.Add leaves out (the document's furniture, a part its element draws), a table's body
		// rows, and a drop-down's list drawn open (the drop-down's own open state, which it shows itself: its records in every view are its
		// Records), with everything under them. A cut text's drawn tooltip goes to PageFromData.Add, which gives its look to the text (TakeTip)
		private static bool NeverAdded(ElementData data)
		{
			for (ElementData walk = data; walk != null; walk = walk.Parent)
			{
				string classes = " " + (walk.Classes ?? string.Empty) + " ";
				if (walk.Furniture || walk.DrawnBy != null || ViewStates.LeftOut(walk) || classes.Contains(" dd-popup ", StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Every element of a view by its place: the places of the elements above it and its own key without the record's number, with how many
		/// of its siblings before it share that key ("/ms-body[0]/tbox[0]/tscroll[0]")
		/// </summary>
		internal static Dictionary<string, ElementData> Places(ViewData view)
		{
			Dictionary<string, ElementData> places = new Dictionary<string, ElementData>(StringComparer.Ordinal);
			ViewStates.Place(view.Root, string.Empty, places);
			return places;
		}

		private static void Place(ElementData data, string place, Dictionary<string, ElementData> places)
		{
			places[place] = data;
			Dictionary<string, int> seen = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (ElementData child in data.Children)
			{
				string stem = ViewStates.Stem(child);
				seen[stem] = seen.TryGetValue(stem, out int count) ? count + 1 : 0;
				ViewStates.Place(child, place + "/" + stem + "[" + seen[stem].ToString(System.Globalization.CultureInfo.InvariantCulture) + "]", places);
			}
		}

		/// <summary>An element's key without the record's number ("tscroll" for "tscroll#1").</summary>
		internal static string Stem(ElementData data)
		{
			string key = data.Key;
			int hash = key.LastIndexOf('#');
			return hash > 0 && hash < key.Length - 1 && key.Substring(hash + 1).All(char.IsDigit) ? key.Substring(0, hash) : key;
		}

		/// <summary>A view's own copy, which the states lay out with their tables' runtime rows (the recorded view stays as it was read).</summary>
		internal static ViewData Copy(ViewData view)
		{
			ViewData copy = JsonConvert.DeserializeObject<ViewData>(JsonConvert.SerializeObject(view, ViewStates.RecordedOnly));
			copy.Page = view.Page;
			copy.SizedBy = view.SizedBy;
			copy.Root.Link(null);
			return copy;
		}

		/// <summary>A record's own copy (a table row's template, TableRows): its recorded members only, as LayoutData.Parse reads them.</summary>
		internal static T Copy<T>(T record)
		{
			return JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(record, ViewStates.RecordedOnly));
		}

		// Only the members the record file holds ([JsonProperty]): what LayoutData.Parse works out after reading (the links up, a collapsed
		// table's cell borders) is worked out again on the copy, and a member worked out from others is never written
		private static readonly JsonSerializerSettings RecordedOnly = new JsonSerializerSettings { ContractResolver = new RecordedMembers() };

		private sealed class RecordedMembers : Newtonsoft.Json.Serialization.DefaultContractResolver
		{
			protected override IList<Newtonsoft.Json.Serialization.JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
			{
				return base.CreateProperties(type, MemberSerialization.OptIn);
			}
		}
	}
}
