using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list's row template from its record (from the tools' T3): every row variant the list draws (rowVariants, each its drawn row) and the
	/// union of their parts (rowParts). Each part is built from the first variant that draws it and drawn only in rows of the variants that
	/// draw it (06's plist: the selection bar and the Active badge in its Selected row only). A list recorded without variants is one variant,
	/// its first drawn row
	/// </summary>
	public sealed class RowTemplate
	{
		// A part's name in every row of its list (mockup_growth.py Model._part_name): its id without the number, the row label or the text key
		// that set one drawn row's part apart from another's; a ::before or ::after box keeps its pseudo name
		private static readonly Regex PartNameOf = new Regex(@"^(.*?)(?:@[0-9a-f]{10})?(?::[0-9a-f]{10})?(::[a-z-]+)?(?:#\d+)?$", RegexOptions.Compiled);

		private RowTemplate(IReadOnlyList<ElementData> variants, IReadOnlyList<RowTemplatePart> parts)
		{
			this.Variants = variants;
			this.Parts = parts;
		}

		/// <summary>Each variant's drawn row, in the record's order.</summary>
		public IReadOnlyList<ElementData> Variants { get; }

		// Each variant's parts by their names in every row (NamedParts), made the first time a row asks
		private List<Dictionary<string, ElementData>> _partsIn;

		/// <summary>
		/// A part's record as a variant draws it (a row places its parts where its own variant draws them), or null where the variant draws none
		/// of that name
		/// </summary>
		internal ElementData PartIn(RowTemplatePart part, int variant)
		{
			this._partsIn ??= this.Variants.Select(row => RowTemplate.NamedParts(row).GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First().Data)).ToList();
			return this._partsIn[variant].TryGetValue(part.Name, out ElementData data) ? data : null;
		}

		/// <summary>The union of the variants' parts, in paint order.</summary>
		public IReadOnlyList<RowTemplatePart> Parts { get; }

		/// <summary>The variant a drawn row stands for, by the row's key (ElementData.Key); -1 for none.</summary>
		public int VariantOf(string row)
		{
			for (int i = 0; i < this.Variants.Count; i++)
			{
				if (this.Variants[i].Key == row)
				{
					return i;
				}
			}

			return -1;
		}

		/// <summary>A list's template from its record: its variants and their union where the record has them, else its first drawn row.</summary>
		public static RowTemplate Of(ElementData list)
		{
			List<ElementData> drawn = list.Descendants().Skip(1).Where(d => d.Kind == nameof(ElementKind.ListRow)).ToList();
			if (list.RowVariants == null || list.RowParts == null)
			{
				ElementData first = drawn.FirstOrDefault() ?? throw new InvalidDataException($"{list.Name}: a list with no drawn row has no row template");
				return RowTemplate.OfRow(first);
			}

			List<ElementData> rows = list.RowVariants
				.Select(v => drawn.FirstOrDefault(d => d.Key == v.Row) ?? throw new InvalidDataException($"{list.Name}: the row variant {v.Row} is no drawn row of the list"))
				.ToList();
			List<List<(string Name, ElementData Data)>> named = rows.Select(RowTemplate.NamedParts).ToList();
			List<RowTemplatePart> parts = new List<RowTemplatePart>();
			foreach (RowPart part in list.RowParts)
			{
				if (part.In.Count == 0 || part.In.Any(i => i < 0 || i >= rows.Count))
				{
					throw new InvalidDataException($"{list.Name}: the row part {part.Part} names no variant of the list ({string.Join(", ", part.In)})");
				}

				int first = part.In[0];
				(string _, ElementData data) = named[first].FirstOrDefault(p => p.Name == part.Part);
				if (data == null)
				{
					throw new InvalidDataException($"{list.Name}: the row part {part.Part} is not in its first variant's row {rows[first].Key}");
				}

				parts.Add(new RowTemplatePart(part.Part, data, rows[first], RowTemplate.Above(data, named[first], rows[first]), part.In));
			}

			return new RowTemplate(rows, parts);
		}

		/// <summary>One drawn row as a template of one variant, every part of it drawn (a page's row from a variant's own drawn row).</summary>
		public static RowTemplate OfRow(ElementData row)
		{
			List<(string Name, ElementData Data)> named = RowTemplate.NamedParts(row);
			List<int> only = new List<int> { 0 };
			return new RowTemplate(new[] { row }, named.Select(p => new RowTemplatePart(p.Name, p.Data, row, RowTemplate.Above(p.Data, named, row), only)).ToList());
		}

		// A row's parts by their names in every row of its list, in drawn order (mockup_growth.py Model._row_variants: each part's chain of
		// names from the row, a name the row repeats numbered from #1)
		private static List<(string Name, ElementData Data)> NamedParts(ElementData row)
		{
			List<(string Name, ElementData Data)> parts = new List<(string Name, ElementData Data)>();
			Dictionary<string, int> seen = new Dictionary<string, int>();
			foreach (ElementData part in row.Descendants().Skip(1))
			{
				List<string> chain = new List<string>();
				for (ElementData above = part; above != row; above = above.Parent)
				{
					chain.Add(RowTemplate.PartName(above));
				}

				chain.Reverse();
				string path = string.Join("/", chain);
				seen[path] = seen.TryGetValue(path, out int count) ? count + 1 : 1;
				parts.Add((seen[path] == 1 ? path : path + "#" + (seen[path] - 1), part));
			}

			return parts;
		}

		private static string PartName(ElementData data)
		{
			Match match = RowTemplate.PartNameOf.Match(data.Key);
			return match.Groups[1].Value + match.Groups[2].Value;
		}

		// The names of the parts a part stands in, the nearest first (its row's parts, as NamedParts names them)
		private static List<string> Above(ElementData data, List<(string Name, ElementData Data)> named, ElementData row)
		{
			List<string> above = new List<string>();
			for (ElementData parent = data.Parent; parent != null && parent != row; parent = parent.Parent)
			{
				above.Add(named.First(p => p.Data == parent).Name);
			}

			return above;
		}
	}

	/// <summary>One part of a row template: its name in every row, its data (from the first variant that draws it) and that variant's row, the parts it stands in, and the variants that draw it.</summary>
	public sealed class RowTemplatePart
	{
		internal RowTemplatePart(string name, ElementData data, ElementData row, IReadOnlyList<string> above, IReadOnlyList<int> drawnIn)
		{
			this.Name = name;
			this.Data = data;
			this.Row = row;
			this.Above = above;
			this.In = drawnIn;
		}

		/// <summary>Its name in every row of the list ("pmain/pname", "sbadge.active/dot").</summary>
		public string Name { get; }

		public ElementData Data { get; }

		/// <summary>The drawn row its data is from, which places it.</summary>
		public ElementData Row { get; }

		/// <summary>The names of the parts it stands in, the nearest first.</summary>
		public IReadOnlyList<string> Above { get; }

		/// <summary>The variants that draw it.</summary>
		public IReadOnlyList<int> In { get; }
	}
}
