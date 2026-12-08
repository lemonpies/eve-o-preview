using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// Between a page's default form and its 1280 x 800 form (decision B5, 2026-12-07T13:45Z; step 6): as the settings window is dragged wider
	/// than the language's default width, each fixed column (a CSS width in px the 1280 form sets apart: 01's .col-left 354 to 430, 03's search
	/// box, 06's .col-list, 02's sliders) grows evenly from its width at the default size to its 1280 width, reached at 1280; the content grows
	/// to its page's cap (its recorded max-width) and the flexible column takes the rest, as the layout already lays them out. A column is
	/// paired with the 1280 form's by its node path (the names of it and its ancestors), so a form that shows other content pairs nothing it
	/// doesn't share; a column the other form lacks keeps its own width
	/// </summary>
	public sealed class FormBlend
	{
		/// <summary>The 1280 x 800 form's width (the maximized stand-in each page draws).</summary>
		public const float WideWidth = 1280f;

		private readonly Dictionary<string, float> _wide;

		/// <summary>The blend of a view toward its wide form, from the language's default window width.</summary>
		public FormBlend(ViewData view, ViewData wide, float defaultWidth)
		{
			this.DefaultWidth = defaultWidth;
			Dictionary<string, ElementData> wideByPath = FormBlend.ByPath(wide.Root);
			this._wide = new Dictionary<string, float>();
			foreach (KeyValuePair<string, ElementData> own in FormBlend.ByPath(view.Root))
			{
				if (wideByPath.TryGetValue(own.Key, out ElementData other) && ElementData.Px(own.Value.SpecW) is float from && ElementData.Px(other.SpecW) is float to && Math.Abs(to - from) > 0.01f)
				{
					this._wide[own.Value.Name] = to;
				}
			}
		}

		/// <summary>The language's default window width, where the blend starts.</summary>
		public float DefaultWidth { get; }

		/// <summary>The fixed columns the blend widens, by node name, with their 1280 widths.</summary>
		public IReadOnlyDictionary<string, float> WideWidths => this._wide;

		/// <summary>How far a window width is along the blend: 0 at the default width (and below), 1 at 1280 (and past it).</summary>
		public float Along(float width)
		{
			return WideWidth <= this.DefaultWidth ? 1f : Math.Max(0f, Math.Min(1f, (width - this.DefaultWidth) / (WideWidth - this.DefaultWidth)));
		}

		/// <summary>
		/// A node's width need at a window width: a fixed column's need (its width at the default size, a translation's growth included) moved
		/// evenly toward its 1280 width, never below the need; any other node's need as it is
		/// </summary>
		public float Width(string node, float need, float width)
		{
			return this._wide.TryGetValue(node, out float wide) ? need + ((Math.Max(wide, need) - need) * this.Along(width)) : need;
		}

		/// <summary>The record's 1280 form of a page view: the stand-in that shares the most node paths with it (02's tabs are drawn crosswise), or null.</summary>
		public static ViewData WideFormOf(LayoutData record, ViewData view)
		{
			HashSet<string> paths = new HashSet<string>(FormBlend.ByPath(view.Root).Keys, StringComparer.Ordinal);
			return record.Views.Where(v => v.Kind == "standin")
				.Select(v => (View: v, Shared: FormBlend.ByPath(v.Root).Keys.Count(paths.Contains)))
				.Where(p => p.Shared > 0)
				.OrderByDescending(p => p.Shared)
				.Select(p => p.View)
				.FirstOrDefault();
		}

		// Every node below the root by its path, its own name last (a name the path repeats is the first one's); the root itself is the
		// form's frame, named by its form (01's "frame" and "frame.w1280"), so the paths start below it
		private static Dictionary<string, ElementData> ByPath(ElementData root)
		{
			Dictionary<string, ElementData> byPath = new Dictionary<string, ElementData>(StringComparer.Ordinal);
			foreach (ElementData child in root.Children)
			{
				FormBlend.Walk(child, string.Empty, byPath);
			}

			return byPath;
		}

		private static void Walk(ElementData node, string above, Dictionary<string, ElementData> byPath)
		{
			string path = above + "/" + node.Name;
			if (!byPath.ContainsKey(path))
			{
				byPath[path] = node;
			}

			foreach (ElementData child in node.Children)
			{
				FormBlend.Walk(child, path, byPath);
			}
		}
	}
}
