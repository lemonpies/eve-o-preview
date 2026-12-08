using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A record's part views (06's part-import-menu and part-profile-icon-list: excerpts of 00's drawn lists) attached to the element each
	/// shows (the tooling review's P2-2): a button's menu takes the drawn list's width and its rows' texts, a drop-down's list its width (its
	/// rows are the page's items). Ends typed widths such as 06's 164 px
	/// </summary>
	public static partial class PageFromData
	{
		/// <summary>Attaches each part view of the record that shows a built element; gives the part views whose element wasn't built.</summary>
		public static IReadOnlyList<string> AttachParts(LayoutData record, Built built, LayoutTexts texts, string language)
		{
			LayoutTexts source = texts ?? LayoutPass.LocaleText;
			List<string> missing = new List<string>();
			foreach (ViewData part in record.Views.Where(v => v.Kind == "excerpt" && v.Name.StartsWith("part-", System.StringComparison.Ordinal) && v.Shows != null))
			{
				Element element = built.Elements.TryGetValue(part.Shows, out Element byKey) ? byKey : built.Elements.Values.FirstOrDefault(e => e.Name == part.Shows);
				ElementData popup = part.Root.Descendants().FirstOrDefault(d => d.Name == "dd-popup");
				if (element == null || popup == null)
				{
					missing.Add(part.Name);
					continue;
				}

				float width = popup.Box.Width;
				if (element is ButtonElement button)
				{
					button.MenuWidth = width;
					button.MenuItems = part.Root.Descendants().Where(d => d.Kind == nameof(ElementKind.ListRow))
						.Select(row => PageFromData.RowText(row, source, language)).ToArray();
				}
				else if (element is DropDownElement drop)
				{
					drop.ListWidth = width;
				}
				else
				{
					missing.Add(part.Name);
				}
			}

			return missing;
		}

		// A drawn list row's text: its own or its first text's, without the markers
		private static string RowText(ElementData row, LayoutTexts texts, string language)
		{
			ElementData text = row.Text != null ? row : row.Descendants().FirstOrDefault(d => d.Text != null);
			return text == null ? string.Empty : PageFromData.Markers.Replace(texts(text, language) ?? string.Empty, string.Empty);
		}
	}
}
