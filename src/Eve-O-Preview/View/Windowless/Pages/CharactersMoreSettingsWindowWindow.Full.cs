using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The More settings window's whole body (M3, M13): no view draws all five sections open, so the window EVE-O shows is a view made from the
	/// drawn ones. Its frame is the App row's view (all five sections closed, the title bar, the sub-bar and the footer), each section's closed
	/// box put back as a view of the page record draws it open (Preview Mode and Custom Preview Settings from Borin Kestrel's, CPU Affinity and
	/// Saved Preview Positions from its CPU Affinity view, Custom Marker Settings from Dorrin Hale's; Saved Preview Positions with no place from
	/// the empty-table record), the core grid holding the machine's cores, the places table the row's places and the Status markers table the
	/// statuses the drawing lists and then those it doesn't. The badge the row's state
	/// draws (Online or Offline) and the App tag only on an application window's row. Every section closes as the window opens; its own width
	/// row is the App row view's (all the window's views share one width per language)
	/// </summary>
	internal sealed partial class CharactersMoreSettingsWindowWindow
	{
		// The id a search hit gives Custom Marker Settings' four overlay ticks (SettingControls.Characters.cs): their ids in the drawn view, which
		// the whole body renames (OwnNames), so they are found by their rows (MarkerTickRows) instead
		private const string MarkerTickHit = "cb.sm#";

		/// <summary>The element a search hit names in a section (null: none, or the hit names the section alone).</summary>
		internal Element SearchTarget(int section, string focus)
		{
			if (focus == null)
			{
				return null;
			}

			if (section == MarkersSection && focus.StartsWith(MarkerTickHit, StringComparison.Ordinal)
				&& int.TryParse(focus.Substring(MarkerTickHit.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int tick) && tick < MarkerTickRows.Length)
			{
				return this.ControlOf<CheckBoxElement>(MarkersSection, MarkerTickRows[tick]);
			}

			return this.Built.Elements.TryGetValue(focus, out Element found) ? found : null;
		}

		/// <summary>The view the whole body is made on: the App row's (its name keeps its window-sizes.tsv row).</summary>
		internal const string FrameView = "dialog-more-settings-general-discord";

		private const string PlacesEmptyRecord = "03-characters-saved-preview-positions-empty";
		private const string OpenModesView = "dialog-more-settings-borin-kestrel";
		private const string OpenCoresView = "dialog-more-settings-borin-kestrel-3a-cpu-affinity-saved-preview-positions-";
		private const string OpenMarkersView = "dialog-more-settings-dorrin-hale";
		private const string CoreRow = "9fd6eaba6f";
		private const string DefaultLayoutRow = "2ae3a9285a";
		private const string ActiveClientRow = "c29495b4de";
		private const int CoreColumns = 6;

		/// <summary>The whole body for a row: its badge, its App tag, the machine's cores and its saved places.</summary>
		internal static ViewData FullView(bool online, bool application, int cores, int places)
		{
			ViewData view = ViewStates.Copy(CharactersMoreSettingsWindowWindow.Data.View(CharactersMoreSettingsWindowWindow.FrameView));
			view.Page = CharactersMoreSettingsWindowWindow.DataName;
			LayoutData page = CharactersPage.Data;
			ElementData[] open =
			{
				CharactersMoreSettingsWindowWindow.SectionIn(page.View(CharactersMoreSettingsWindowWindow.OpenModesView), 0),
				CharactersMoreSettingsWindowWindow.SectionIn(page.View(CharactersMoreSettingsWindowWindow.OpenModesView), 1),
				CharactersMoreSettingsWindowWindow.WithCores(CharactersMoreSettingsWindowWindow.SectionIn(page.View(CharactersMoreSettingsWindowWindow.OpenCoresView), 2), cores),
				places > 0
					? CharactersMoreSettingsWindowWindow.WithPlaces(CharactersMoreSettingsWindowWindow.SectionIn(page.View(CharactersMoreSettingsWindowWindow.OpenCoresView), 3), places)
					: CharactersMoreSettingsWindowWindow.SectionIn(LayoutData.Load(CharactersMoreSettingsWindowWindow.PlacesEmptyRecord).View("excerpt-1"), 3),
				CharactersMoreSettingsWindowWindow.WithStatuses(CharactersMoreSettingsWindowWindow.SectionIn(page.View(CharactersMoreSettingsWindowWindow.OpenMarkersView), 4)),
			};

			for (int i = 0; i < open.Length; i++)
			{
				ElementData closed = CharactersMoreSettingsWindowWindow.SectionIn(view, i);
				ElementData body = closed.Parent;
				int index = body.Children.IndexOf(closed);
				ElementData put = ViewStates.Copy(open[i]);
				put.Link(null);
				put.Id = closed.Id;
				FloorFlow.Take(closed);
				CharactersMoreSettingsWindowWindow.OwnNames(put, view);
				FloorFlow.Put(body, put, index);
				view.Root.Link(null);
			}

			// The badge of the row's state, the frame's Online one swapped for Dorrin Hale's Offline one
			if (!online)
			{
				ElementData badge = view.Elements.First(e => ViewStates.Stem(e).StartsWith("sbadge", StringComparison.Ordinal));
				ElementData offline = ViewStates.Copy(page.View(CharactersMoreSettingsWindowWindow.OpenMarkersView).Elements.First(e => ViewStates.Stem(e).StartsWith("sbadge", StringComparison.Ordinal)));
				offline.Link(null);
				ElementData top = badge.Parent;
				int index = top.Children.IndexOf(badge);
				FloorFlow.Take(badge);
				CharactersMoreSettingsWindowWindow.OwnNames(offline, view);
				FloorFlow.Put(top, offline, index);
				view.Root.Link(null);
			}

			// The App tag only on an application window's row
			if (!application)
			{
				FloorFlow.Take(view.Elements.First(e => ViewStates.Stem(e).StartsWith("prog-tag", StringComparison.Ordinal)));
				view.Root.Link(null);
			}

			view.SizeValues = new[] { view.SizeValues[0], view.Root.Box.Height };
			return view;
		}

		/// <summary>The section box of a view whose title is a section's row (Preview Mode 0 to Custom Marker Settings 4), or null.</summary>
		internal static ElementData SectionIn(ViewData view, int section)
		{
			string title = CharactersMoreSettingsWindowWindow.SectionRows[section];
			return view.Elements.FirstOrDefault(e => e.Kind == nameof(ElementKind.Accordion) && e.Descendants().Any(d => d.Text?.Key == title));
		}

		// CPU Affinity open with a box per core of the machine: the grid's six columns as drawn, as many rows as the cores fill, each box the
		// drawn first box's look, its words "Core {0}" with its number (the window sets each text); the section as much taller as the grid
		private static ElementData WithCores(ElementData drawn, int cores)
		{
			ElementData section = ViewStates.Copy(drawn);
			section.Link(null);
			ElementData grid = section.Descendants().First(e => ViewStates.Stem(e) == "core-grid");
			List<ElementData> boxes = grid.Children.ToList();
			ElementData look = boxes[0];
			int count = Math.Max(1, cores);
			int rows = (count + CoreColumns - 1) / CoreColumns;
			float columnStep = boxes[1].Box.X - boxes[0].Box.X;
			float rowStep = boxes[CoreColumns].Box.Y - boxes[0].Box.Y;
			float rowHeight = look.Box.Height;
			grid.Children = new List<ElementData>();
			for (int i = 0; i < count; i++)
			{
				ElementData box = ViewStates.Copy(look);
				box.Link(null);
				string number = i.ToString(CultureInfo.InvariantCulture);
				CharactersMoreSettingsWindowWindow.Renumber(box, "#core" + number);
				foreach (TextSlot slot in box.Descendants().Where(n => n.Text?.Slots != null).SelectMany(n => n.Text.Slots))
				{
					slot.Source = number;
				}

				CharactersMoreSettingsWindowWindow.MoveAll(box, (i % CoreColumns) * columnStep, (i / CoreColumns) * rowStep);
				grid.Children.Add(box);
			}

			float height = (rows * rowHeight) + ((rows - 1) * (rowStep - rowHeight));
			grid.GridRows = string.Join(" ", Enumerable.Repeat(CharactersMoreSettingsWindowWindow.Px(rowHeight), rows));
			CharactersMoreSettingsWindowWindow.Grow(section, grid, height - grid.Box.Height);
			section.Link(null);
			return section;
		}

		// Saved Preview Positions open with a row per saved place: the drawn rows' looks (the default layout's first, each client's after it),
		// the window sets each row's words; the section as much taller as the rows
		private static ElementData WithPlaces(ElementData drawn, int places)
		{
			ElementData section = ViewStates.Copy(drawn);
			section.Link(null);
			ElementData rows = section.Descendants().First(e => ViewStates.Stem(e) == "tbody");
			List<ElementData> drawnRows = rows.Children.ToList();
			float step = drawnRows[1].Box.Y - drawnRows[0].Box.Y;
			float before = rows.Box.Height;
			rows.Children = new List<ElementData>();
			for (int i = 0; i < places; i++)
			{
				ElementData row = ViewStates.Copy(drawnRows[Math.Min(i, drawnRows.Count - 1)]);
				row.Link(null);
				CharactersMoreSettingsWindowWindow.Renumber(row, "#place" + i.ToString(CultureInfo.InvariantCulture));
				CharactersMoreSettingsWindowWindow.MoveAll(row, 0f, (i * step) - (row.Box.Y - drawnRows[0].Box.Y));
				// the drawn "×" cell is that place's remove button (M10), in the cell's own look
				ElementData remove = row.Children[row.Children.Count - 1];
				remove.Kind = nameof(ElementKind.Button);
				remove.Style = nameof(ButtonStyle.Bare);
				rows.Children.Add(row);
			}

			float height = places * step;
			rows.BoxValues[3] = height;
			ElementData table = rows.Parent;
			table.BoxValues[3] += height - before;
			CharactersMoreSettingsWindowWindow.Grow(section, table, height - before, false);
			section.Link(null);
			return section;
		}

		// Custom Marker Settings open with a row for each status past the drawn ones: the look of the drawn row of its shade, its words the
		// status's own; the drawn last row gets the line under it that the new last row goes without
		private static ElementData WithStatuses(ElementData drawn)
		{
			ElementData section = ViewStates.Copy(drawn);
			section.Link(null);
			ElementData body = section.Descendants().First(e => ViewStates.Stem(e) == "tbody");
			List<ElementData> rows = body.Children.ToList();
			ElementData last = rows[rows.Count - 1];
			ElementData open = ViewStates.Copy(last);
			// The two rows above the last: the look of each shade with the line under it
			int lined = rows.Count - 3;
			CharactersMoreSettingsWindowWindow.TakeLine(last, rows[lined]);
			float step = last.Box.Height;
			for (int i = rows.Count; i < StatusRows.Length; i++)
			{
				ElementData look = rows[lined + ((i - lined) % 2)];
				ElementData row = ViewStates.Copy(look);
				row.Link(null);
				string drawnKey = row.Descendants().First(d => d.Text?.Key != null).Text.Key;
				string english = ProfilesPage.PlainRow(StatusRows[i], LayoutPass.English);
				foreach (ElementData node in row.Descendants())
				{
					node.Name = node.Name.Replace(drawnKey, StatusRows[i]) + "#status" + i.ToString(CultureInfo.InvariantCulture);
					node.Id = node.Id?.Replace(drawnKey, StatusRows[i]);
					if (node.Text?.Key == drawnKey)
					{
						node.Text.Key = StatusRows[i];
						node.Text.Locale = "Windowless.t." + StatusRows[i];
						node.Text.Source = english;
						node.Text.English = english;
					}
				}

				if (i == StatusRows.Length - 1)
				{
					CharactersMoreSettingsWindowWindow.TakeLine(row, open);
				}

				CharactersMoreSettingsWindowWindow.MoveAll(row, 0f, last.Box.Y + ((i - rows.Count + 1) * step) - row.Box.Y);
				body.Children.Add(row);
			}

			float height = (StatusRows.Length - rows.Count) * step;
			body.BoxValues[3] += height;
			ElementData table = body.Parent;
			table.BoxValues[3] += height;
			CharactersMoreSettingsWindowWindow.Grow(section, table, height, false);
			section.Link(null);
			return section;
		}

		// A status row given another's line under it (or none), its cells' contents placed as that row places them (the line moves them)
		private static void TakeLine(ElementData row, ElementData look)
		{
			for (int c = 0; c < row.Children.Count; c++)
			{
				ElementData cell = row.Children[c];
				ElementData like = look.Children[c];
				cell.Border = (float[])like.Border?.Clone();
				foreach ((ElementData node, ElementData drawn) in cell.Descendants().Zip(like.Descendants()).Skip(1))
				{
					TableRows.Move(node, 0f, (drawn.Box.Y - like.Box.Y) - (node.Box.Y - cell.Box.Y));
				}
			}
		}

		// A box inside a section grown by a height: the boxes after it in each column above it moved down, each column and the section taller
		private static void Grow(ElementData section, ElementData grown, float by, bool growOwn = true)
		{
			if (growOwn)
			{
				grown.BoxValues[3] += by;
			}

			for (ElementData child = grown; child != null && child != section; child = child.Parent)
			{
				ElementData parent = child.Parent;
				foreach (ElementData after in parent.Children.Skip(parent.Children.IndexOf(child) + 1))
				{
					CharactersMoreSettingsWindowWindow.MoveAll(after, 0f, by);
				}

				parent.BoxValues[3] += by;
			}
		}

		// A copied box's names and keys made its own: each node's stem with the suffix; the runs and parts that name a node follow it
		private static void Renumber(ElementData copy, string suffix)
		{
			Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (ElementData node in copy.Descendants())
			{
				string stem = ViewStates.Stem(node);
				string own = node.Name;
				int hash = own.LastIndexOf('#');
				string nameStem = hash > 0 && own.Substring(hash + 1).All(char.IsDigit) ? own.Substring(0, hash) : own;
				renamed[own] = nameStem + suffix;
				node.Name = nameStem + suffix;
				node.Id = node.Id == null ? null : stem + suffix;
			}

			ViewStates.FollowNames(copy, renamed);
		}

		private static void MoveAll(ElementData node, float dx, float dy)
		{
			foreach (ElementData each in node.Descendants())
			{
				TableRows.Move(each, dx, dy);
			}
		}

		// A put box's names and keys the view has already: a name takes "~n", a key "#n" on its stem; the runs and parts that name a renamed
		// node follow it (ViewStates.OwnNames)
		private static void OwnNames(ElementData put, ViewData view)
		{
			ViewStates.OwnNames(put, view.Elements.Select(e => e.Name), view.Elements.Select(e => e.Key));
		}

		private static string Px(float value) => Math.Round(value, 4).ToString(CultureInfo.InvariantCulture) + "px";
	}
}
