using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Elements another view draws, put on a built page: a line the page's view doesn't draw but one of its mock-up's other views does, shown
	/// only in the state that draws it (the capture refusal line under a key box, T7; drawn in 01's excerpt-3). The donor's box is copied into the page's view where the page puts it, laid out in its flow (FloorFlow.Put:
	/// its parent makes room for it, the boxes above it too), and built as PageFromData builds the page's own elements; it starts hidden, giving
	/// its room up (Canvas.HiddenNodes), until the page shows it
	/// </summary>
	public static partial class PageFromData
	{
		/// <summary>
		/// Puts a donor view's box, with everything under it, on a page built by Build: under the page's node of the key under, after its child
		/// of the key after (first where after is null). text: another record whose text the donor shows in its own box and look (01's refusal
		/// line drawn with another row's words), or null for its own. Returns the donor's element, hidden (an element that draws nothing where
		/// the donor's box is a plain layout box, so the page shows and hides it as one); the page's own elements keep their names and keys, and
		/// a donor node whose name or key the page has takes its own (a name with "~n", a key with "#n")
		/// </summary>
		public static Element Attach(Canvas canvas, Built built, ElementData donor, string under, string after, ElementData text = null)
		{
			ViewData from = canvas.LayoutView ?? throw new InvalidOperationException("the canvas lays out no view built from layout data");
			ElementData refused = donor.Descendants().FirstOrDefault(d => d.Scrolled.HasValue || d.Opacity != null || d.Collapse || d.IsAbsolute);
			if (refused != null)
			{
				throw new NotSupportedException(refused.Name + ": drawn scrolled, see-through, collapsed or out of the flow, which a box put on a page doesn't carry");
			}

			ViewData view = ViewStates.Copy(from);
			if (view.Elements.FirstOrDefault(e => e.Key == under) == null)
			{
				throw new KeyNotFoundException("no node " + under + " on the page");
			}

			ElementData put = ViewStates.Copy(donor);
			put.Link(null);
			if (text != null)
			{
				PageFromData.TakeText(put, text);
			}

			PageFromData.OwnNames(put, view, built);
			ElementData parent = PageFromData.PutUnder(view, put, under, after) ?? throw new KeyNotFoundException("no node " + after + " under " + under);
			view.Root.Link(null);

			// The page's elements in the new view's reading order (Element.DocumentIndex), the donor's among them
			built.Document = view.Elements.Select((e, i) => (e, i)).ToDictionary(p => p.e, p => p.i);
			Dictionary<string, int> order = view.Elements.Select((e, i) => (e.Name, i)).ToDictionary(p => p.Name, p => p.i, StringComparer.Ordinal);
			foreach (KeyValuePair<Element, LayoutLink> link in built.Links)
			{
				if (link.Key.DocumentIndex.HasValue && order.TryGetValue(link.Value.Node, out int at))
				{
					link.Key.DocumentIndex = at;
				}
			}

			Element holder = PageFromData.Holder(canvas, built, parent);
			Element made;
			if (PageFromData.Create(put, canvas.LayoutTexts, canvas.Language, built) == null)
			{
				// A plain layout box (01's padded div round the refusal line): an element that draws nothing, so the page shows and hides the
				// donor's box as one, its room with it
				made = new BoxElement(put.Name) { DocumentIndex = built.Document[put] };
				holder.Add(made);
				built.Elements[put.Key] = made;
				built.Links[made] = PageFromData.Link(put);
				foreach (ElementData child in PageFromData.InPaintOrder(put))
				{
					PageFromData.Add(made, child, built, canvas.LayoutTexts, canvas.Language);
				}
			}
			else
			{
				PageFromData.Add(holder, put, built, canvas.LayoutTexts, canvas.Language);
				made = built.Elements[put.Key];
			}

			made.Visible = false;
			// on a canvas that runs on ViewStates, every later layout of the states (a table refill, a view shown) makes its view again from
			// the states' views; the states keep the box and put it where it is put here, with its elements' links, shown or hidden as the
			// page sets it (ViewStates.Attach)
			ViewStates states = ViewStates.Of(canvas);
			if (states != null)
			{
				Dictionary<Element, LayoutLink> links = new Dictionary<Element, LayoutLink>();
				foreach (Element element in new[] { made }.Concat(made.Descendants()))
				{
					if (built.Links.TryGetValue(element, out LayoutLink link))
					{
						links[element] = link;
					}
				}

				states.Attach(put, under, after, links);
			}
			else
			{
				canvas.UseLayout(view, canvas.LayoutTexts, built.Links);
			}

			return made;
		}

		/// <summary>
		/// Puts a box in a view, under the node of the key under, after its child of the key after (first where after is null), in its flow
		/// (FloorFlow.Put): the one put routine of Attach and of ViewStates' layouts. Returns the parent, or null where the view has no such node
		/// or child
		/// </summary>
		internal static ElementData PutUnder(ViewData view, ElementData put, string under, string after)
		{
			ElementData parent = view.Elements.FirstOrDefault(e => e.Key == under);
			if (parent == null)
			{
				return null;
			}

			int index = 0;
			if (after != null)
			{
				ElementData before = parent.Children.FirstOrDefault(c => c.Key == after);
				if (before == null)
				{
					return null;
				}

				index = parent.Children.IndexOf(before) + 1;
			}

			FloorFlow.Put(parent, put, index);
			return parent;
		}

		// The element the donor's box goes in: the page's element of its parent's node, or of the nearest node above it that builds one
		private static Element Holder(Canvas canvas, Built built, ElementData parent)
		{
			for (ElementData walk = parent; walk != null; walk = walk.Parent)
			{
				Element made = built.Links.FirstOrDefault(l => l.Value.Node == walk.Name).Key;
				if (made != null)
				{
					return made;
				}
			}

			return canvas.Root;
		}

		// The donor's text record replaced by another's (its key, words, slots and runs), in the donor's box: the donor's lines stay the floor
		// its box was drawn with; its name and key take the other text's key where they carry the donor's own ("kmsg.err:d73c85b6a1" becomes
		// "kmsg.err:c220764313")
		private static void TakeText(ElementData put, ElementData text)
		{
			ElementData shows = put.Descendants().Where(d => d.Text != null).ToList() is var texts && texts.Count == 1
				? texts[0]
				: throw new NotSupportedException(put.Name + ": takes another record's text, but draws " + texts.Count + " texts, not one");
			if (text.Text == null || text.Text.Role != shows.Text.Role || text.Text.Reflows != shows.Text.Reflows)
			{
				throw new NotSupportedException(text.Name + ": no text of " + shows.Name + "'s role and wrapping to show in its box");
			}

			TextData taken = ViewStates.Copy(text.Text);
			taken.Lines = shows.Text.Lines.Select(l => (float[])l.Clone()).ToList();
			string was = shows.Text.Key;
			shows.Text = taken;
			if (was != null && taken.Key != null)
			{
				shows.Name = shows.Name.Replace(was, taken.Key, StringComparison.Ordinal);
				shows.Id = shows.Id?.Replace(was, taken.Key, StringComparison.Ordinal);
			}
		}

		/// <summary>
		/// One of the sheet's empty boxes, put under the page's node of the key under, after its child of the key after (first where null), hidden.
		/// runsOf: a row of the sheet whose bold runs the line takes, its own drawn text unchanged (null: the box's own). Returns the box and the
		/// name of its line
		/// </summary>
		public static (Element Box, string Text) AttachEmptyBox(Canvas canvas, Built built, ViewData sheet, string box, string under, string after, string runsOf)
		{
			ElementData donor = sheet.Elements.First(e => e.Name == box);
			ElementData runs = runsOf == null ? null : sheet.Elements.First(e => e.Text?.Key == runsOf);
			if (runs != null)
			{
				donor = ViewStates.Copy(donor);
				ElementData line = donor.Descendants().First(e => e.Text != null);
				line.Text.Runs = new List<string>(runs.Text.Runs);
				line.Children.AddRange(runs.Children.Where(c => runs.Text.Runs.Contains(c.Name)).Select(c => ViewStates.Copy(c)));
				donor.Link(sheet.Elements.First(e => e.Name == box).Parent);
			}

			Element attached = PageFromData.Attach(canvas, built, donor, under, after);
			attached.Visible = false;
			return (attached, attached.Descendants().OfType<LabelElement>().First().Name);
		}

		// A donor node whose name the page's view has takes "~n", whose key the page's view or build has takes "#n" on its stem, so the
		// page finds it by its own key; its DrawnBy parts follow a renamed node (ViewStates.OwnNames). Its Text.Runs keep their names on
		// purpose: a page puts another drawn row's runs into a donor's text by name (CharactersPage.AttachEmpty, CycleGroupsPage.AttachEmpty),
		// and those names are the page's own inline elements (b#0, b#1) the text is drawn with, not the donor's renamed copies
		private static void OwnNames(ElementData put, ViewData view, Built built)
		{
			ViewStates.OwnNames(put, view.Elements.Select(e => e.Name), view.Elements.Select(e => e.Key).Concat(built.Elements.Keys), followRuns: false);
		}
	}
}
