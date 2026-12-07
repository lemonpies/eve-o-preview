using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>Where an element built from layout data takes its place, its text's lines and its drawn parts' places from (PageFromData).</summary>
	public sealed class LayoutLink
	{
		/// <summary>The element's node in the layout data.</summary>
		public string Node { get; set; }

		/// <summary>The node whose text the element shows (itself, or the text inside it its kind draws: a button's label), or null.</summary>
		public string TextNode { get; set; }

		/// <summary>The text nodes of a kind that draws several (a segmented bar's options, a tab strip's tabs).</summary>
		public List<string> PartTexts { get; } = new List<string>();

		/// <summary>The nodes of the parts the kind draws itself, by the mock-up's class or tag (its icon "svg", arrow "ca", dot "dot").</summary>
		public Dictionary<string, string> Places { get; } = new Dictionary<string, string>();
	}

	/// <summary>
	/// The canvas lays a page built from layout data out (README section 3): at its size, in its language, by LayoutPass, and again when the
	/// language or the scale changes. English stands where the mock-up draws it; another language grows as the layout tools say
	/// </summary>
	public partial class Canvas
	{
		private static readonly Regex Markers = new Regex(@"\{/?\d+/?\}", RegexOptions.Compiled);
		private readonly Dictionary<Element, LayoutLink> _links = new Dictionary<Element, LayoutLink>();
		private ViewData _layoutView;
		private LayoutTexts _layoutTexts;

		/// <summary>The view the canvas's elements were built from, or null.</summary>
		public ViewData LayoutView => this._layoutView;

		/// <summary>The last layout: every element's bounds and lines, and its report.</summary>
		public LayoutResult LayoutResult { get; private set; }

		/// <summary>
		/// Whether the view is laid out at the size it needs itself, not at least the canvas's (a dialog that hosts a page's dialog view takes
		/// its own size, DialogWindow.HostView)
		/// </summary>
		internal bool LaysOutAtOwnSize { get; set; }

		/// <summary>
		/// The window the canvas lays a view out for, by its name in window-sizes.tsv ("settings", "page/view"; E8), or null. Set, each layout
		/// chooses its texts' forms at the width it lays out at (LayoutPass.ChooseForms: a second line where the solver would take one) in place
		/// of LayoutForms, and a view laid out at its own size takes the table's width for the language
		/// </summary>
		public string LayoutWindow { get; set; }

		/// <summary>The form each one-line text takes where it doesn't fit (the size solver's choice for the language's size).</summary>
		public Dictionary<string, TextForm> LayoutForms { get; } = new Dictionary<string, TextForm>();

		/// <summary>Lays the canvas's elements out from a view's data (PageFromData calls it once the tree is built).</summary>
		public void UseLayout(ViewData view, LayoutTexts texts, IReadOnlyDictionary<Element, LayoutLink> links)
		{
			this._layoutView = view;
			this._layoutTexts = texts;
			this._links.Clear();
			foreach (KeyValuePair<Element, LayoutLink> link in links)
			{
				this._links[link.Key] = link.Value;
			}

			this.LayOut();
		}

		/// <summary>Lays the elements out again: at the canvas's logical size (at least the view's), in its language.</summary>
		internal void LayOut()
		{
			ViewData view = this._layoutView;
			if (view == null)
			{
				return;
			}

			float scale = this.EngineScale;
			LayoutPass pass = new LayoutPass(view, this._language, this._layoutTexts);
			foreach (KeyValuePair<string, TextForm> form in this.LayoutForms)
			{
				pass.Forms[form.Key] = form.Value;
			}

			float width;
			float height;
			if (this.LaysOutAtOwnSize)
			{
				SizeF? table = this.LayoutWindow != null ? WindowSizes.Of(this.LayoutWindow, this._language) : null;
				width = table?.Width ?? pass.MeasureWidth();
				if (this.LayoutWindow != null)
				{
					pass.ChooseForms(width);
				}

				// Its height as the solver gives it: a body that scrolls past the ceiling stops the window there (review F1)
				height = pass.WindowHeight(width, LayoutPass.CeilingHeight);
			}
			else
			{
				width = Math.Max(view.Size.Width, this.ClientSize.Width / scale);
				// A view whose body scrolls past the ceiling is at least the ceiling's height, not its full drawn height
				bool scrollBody = view.Elements.Any(e => e.ScrollPastCeiling);
				height = Math.Max(scrollBody ? Math.Min(view.Size.Height, LayoutPass.CeilingHeight) : view.Size.Height, this.ClientSize.Height / scale);
				if (this.LayoutWindow != null)
				{
					pass.ChooseForms(width);
				}
			}

			LayoutResult result = pass.Arrange(width, height);
			this.LayoutResult = result;
			foreach (KeyValuePair<Element, LayoutLink> pair in this._links)
			{
				Element element = pair.Key;
				LayoutLink link = pair.Value;
				if (result.Bounds.TryGetValue(link.Node, out RectangleF bounds))
				{
					element.Bounds = bounds;
				}

				if (link.TextNode != null && result.Lines.TryGetValue(link.TextNode, out IReadOnlyList<LayoutLine> lines))
				{
					element.LayoutLines = lines;
					element.TakeLayoutText(Canvas.Plain(pass, view.Find(link.TextNode)));
				}

				if (link.PartTexts.Count > 0)
				{
					element.PartLines = link.PartTexts.Select(p => result.Lines.TryGetValue(p, out IReadOnlyList<LayoutLine> part) ? part : new List<LayoutLine>()).ToList();
				}

				if (link.Places.Count > 0)
				{
					element.LayoutPlaces = link.Places.Where(p => result.Bounds.ContainsKey(p.Value)).ToDictionary(p => p.Key, p => result.Bounds[p.Value]);
				}
			}

			this.LayoutHiddenControls();
			this.Invalidate();
		}

		/// <summary>A node's text in the canvas's language without its markers (what the element shows and a screen reader says).</summary>
		private static string Plain(LayoutPass pass, ElementData node)
		{
			if (node?.Text == null)
			{
				return string.Empty;
			}

			string text = pass.Texts(node, pass.Language);
			return Canvas.Markers.Replace(text ?? string.Empty, string.Empty).Trim();
		}
	}
}
