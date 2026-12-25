using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The lines under the table for the keys Bring in left off (B28; nd C11; no record draws them): on both tabs, under the table and above
	/// the footer, in the 06 import preview's footer hint-line look (its .footer-hints column and .hint line, 06-profiles-import-preview),
	/// one line per holder, at most five, then one muted "+ {0} more" line in the look of this window's own muted hint (lt's .hint.mut). The
	/// table keeps its height and the body its 8 px bottom padding (.3): the first line grows the window by the 8 px above it and its
	/// own height, each further line by 06's 2 px between lines and its own height; a line wraps inside the window's width and grows it by
	/// its wrapped height. Each count of lines is a state of the window: its view is the tab's drawn view with the lines put in
	/// (WithKeyLines), sized by the drawn view's row of window-sizes.tsv (ViewData.SizedBy); the size solver counts the five-line state as a
	/// state of the window (SolvedStates)
	/// </summary>
	internal sealed partial class CycleGroupsImportWindow
	{
		/// <summary>The column the lines stand in (the body's last child).</summary>
		internal const string KeyLinesName = "key-lines";

		/// <summary>Each line's node, "key-line#0" to "key-line#5".</summary>
		internal const string KeyLineName = "key-line";

		/// <summary>The lines a state can show: five holders, then the "+ {0} more" line.</summary>
		internal const int MostKeyLines = CycleGroupsImportWindow.KeyLinesShown + 1;

		/// <summary>The holders shown before "+ {0} more".</summary>
		internal const int KeyLinesShown = 5;

		private const string KeyLinesSuffix = "-key-lines-";
		private const string KeyLineRow = "d81f7937b8";
		private const string MoreRow = "9b448c2524";
		private const string SampleHolderRow = "15bcc7687a";
		private const string SampleGroup = "Mining fleet";

		// The 06 import preview's footer hint lines: their column (.footer-hints) and a line (.hint), read once
		private static (ElementData Column, ElementData Line)? _footerHints;

		/// <summary>The view of a state with lines under the table: the drawn view's name and the count ("part-import-file-key-lines-3").</summary>
		internal static string KeyLinesView(string drawn, int lines) => drawn + CycleGroupsImportWindow.KeyLinesSuffix + lines.ToString(CultureInfo.InvariantCulture);

		/// <summary>The drawn views the window shows its key lines on: the config file tab's and the launcher table's.</summary>
		internal static IEnumerable<ViewData> KeyLineBases()
		{
			yield return CycleGroupsImportWindow.Data.Views.First(v => v.Name == CycleGroupsImportWindow.FileName);
			yield return CycleGroupsImportWindow.TableData.Views.First(v => v.Name == CycleGroupsImportWindow.TableName);
		}

		/// <summary>
		/// The states no record draws that the size solver sizes with the window's drawn views: each tab's view with its five key lines; none for
		/// any other view
		/// </summary>
		internal static IEnumerable<ViewData> SolvedStates(string page, ViewData view)
		{
			if (CycleGroupsImportWindow.KeyLineBases().Any(b => b.Page == page && b.Name == view.Name))
			{
				yield return CycleGroupsImportWindow.WithKeyLines(view, CycleGroupsImportWindow.KeyLinesShown);
			}
		}

		/// <summary>
		/// A drawn view with lines under its table (1 to 6; the sixth the muted "+ {0} more"): the body's last child a column of the lines in the
		/// 06 import preview's footer hint look, 8 px above it (GlobalKeyLines.LineGap); the window taller by that room and the column (its lines and
		/// 06's 2 px between them), the body with it, its 8 px bottom padding whole, the table as tall as drawn (.3). Its lines hold a sample
		/// text (keys "F13, F14" of the cycle group "Mining fleet", SampleText); the window sets their texts. Sized by the drawn view's row
		/// (SizedBy)
		/// </summary>
		internal static ViewData WithKeyLines(ViewData drawn, int lines)
		{
			if (lines < 1 || lines > CycleGroupsImportWindow.MostKeyLines)
			{
				throw new ArgumentOutOfRangeException(nameof(lines), lines, "1 to " + CycleGroupsImportWindow.MostKeyLines.ToString(CultureInfo.InvariantCulture) + " key lines");
			}

			(ElementData look, ElementData lineLook) = CycleGroupsImportWindow.FooterHints();
			string muted = CycleGroupsImportWindow.MutedHintInk();
			ViewData view = ViewStates.Copy(drawn);
			view.Name = CycleGroupsImportWindow.KeyLinesView(drawn.Name, lines);
			view.SizedBy = drawn.Page + "/" + drawn.Name;
			ElementData root = view.Root;
			ElementData body = root.Children.First(c => ViewStates.Stem(c) == "ms-body");
			ElementData last = body.Children.Last(c => !c.IsAbsolute);
			float gap = body.Gap?[0] ?? 0f;
			float lineGap = look.Gap?[0] ?? 0f;
			float tall = (lines * lineLook.Box.Height) + ((lines - 1) * lineGap);
			float growth = GlobalKeyLines.LineGap + tall;
			float left = body.Box.X + body.PadAt(3) + body.BorderAt(3);
			float width = body.Box.Width - body.PadAt(1) - body.PadAt(3) - body.BorderAt(1) - body.BorderAt(3);

			ElementData column = ViewStates.Copy(look);
			column.Children = new List<ElementData>();
			column.Name = CycleGroupsImportWindow.KeyLinesName;
			column.Id = null;
			column.Margin = new[] { GlobalKeyLines.LineGap - gap - last.MarginAt(2), 0f, 0f, 0f };
			column.BoxValues = new[] { left, last.Box.Bottom + GlobalKeyLines.LineGap, width, tall };
			column.SpecH = CycleGroupsImportWindow.Px(tall);
			for (int i = 0; i < lines; i++)
			{
				bool more = i == CycleGroupsImportWindow.KeyLinesShown;
				ElementData line = ViewStates.Copy(lineLook);
				line.Children = new List<ElementData>();
				line.Name = CycleGroupsImportWindow.KeyLineName + "#" + i.ToString(CultureInfo.InvariantCulture);
				line.Id = null;
				TableRows.Move(line, left - line.Box.X, column.Box.Y + (i * (lineLook.Box.Height + lineGap)) - line.Box.Y);
				line.BoxValues[2] = width;
				CycleGroupsImportWindow.SampleText(line.Text, more);
				if (more)
				{
					line.Tokens["text"] = muted;
				}

				column.Children.Add(line);
			}

			body.Children.Add(column);
			root.Link(null);
			float height = drawn.Root.Box.Height + growth;
			ViewStates.Lay(root, height, new HashSet<ElementData> { root, body });
			root.SpecH = CycleGroupsImportWindow.Px(height);
			view.SizeValues = new[] { drawn.SizeValues[0], drawn.SizeValues[1] + growth };
			root.Link(null);
			return view;
		}

		// A line's sample text: row d81f7937b8 with the keys and the holder in its slots, or "+ {0} more" (row 9b448c2524) with 1. Each language
		// measures its own words (.2): the keys a list joined by the language's separator, the holder its own row "Cycle group “{0}” (forward)"
		// (15bcc7687a) with the mock-up's sample group name, "Mining fleet" (the record's first launch group). The line reflows as 06's .hint
		// does, so it wraps inside the window's width; it keeps 06's line box moved with the node
		private static void SampleText(TextData text, bool more)
		{
			text.Key = more ? CycleGroupsImportWindow.MoreRow : CycleGroupsImportWindow.KeyLineRow;
			text.Locale = "Windowless.t." + text.Key;
			string keys = "F13, F14";
			string holder = "Cycle group “" + CycleGroupsImportWindow.SampleGroup + "” (forward)";
			text.Source = more ? "+ 1 more" : "Hotkeys that are already used by " + holder + " were not imported: " + keys + ".";
			text.English = text.Source;
			text.Slots = more
				? new List<TextSlot> { new TextSlot { Slot = 0, Source = "1" } }
				: new List<TextSlot>
				{
					new TextSlot
					{
						Slot = 0, Source = keys, List = true,
						Parts = new List<TextPart> { new TextPart { Source = "F13" }, new TextPart { Source = ", ", Key = ListText.SeparatorKey }, new TextPart { Source = "F14" } }
					},
					new TextSlot
					{
						Slot = 1, Source = holder,
						Parts = new List<TextPart>
						{
							new TextPart
							{
								Source = "Cycle group “{0}” (forward)", Key = CycleGroupsImportWindow.SampleHolderRow, Locale = "Windowless.t." + CycleGroupsImportWindow.SampleHolderRow,
								Slots = new List<TextSlot> { new TextSlot { Slot = 0, Source = CycleGroupsImportWindow.SampleGroup } }
							}
						}
					}
				};
			text.Twins = new List<TextAlternate>();
		}

		// 06's .footer-hints column and its first .hint line, from the import preview's record
		private static (ElementData Column, ElementData Line) FooterHints()
		{
			if (CycleGroupsImportWindow._footerHints is (ElementData, ElementData) read)
			{
				return read;
			}

			ElementData column = ProfilesImportPreviewWindow.Data.Views.SelectMany(v => v.Elements).First(e => ViewStates.Stem(e) == "footer-hints" && e.Children.Count > 0);
			ElementData line = column.Children.First(c => (" " + c.Classes + " ").Contains(" hint ", StringComparison.Ordinal) && c.Text != null);
			CycleGroupsImportWindow._footerHints = (column, line);
			return (column, line);
		}

		// The ink of this window's own muted hint (lt's .hint.mut, the launcher tab's line under its table)
		private static string MutedHintInk()
		{
			return CycleGroupsImportWindow.TableData.Views.SelectMany(v => v.Elements)
				.First(e => (" " + e.Classes + " ").Contains(" hint ", StringComparison.Ordinal) && (" " + e.Classes + " ").Contains(" mut ", StringComparison.Ordinal))
				.Tokens["text"];
		}

		private static string Px(float value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture) + "px";

		// The lines shown now: the drawn view of the state with as many lines as KeyLines holds, their texts set (none: the drawn view)
		private string WithKeyLinesShown(string drawn)
		{
			return this.KeyLines.Count == 0 ? drawn : CycleGroupsImportWindow.KeyLinesView(drawn, this.KeyLines.Count);
		}

		private void SetKeyLineTexts()
		{
			for (int i = 0; i < this.KeyLines.Count; i++)
			{
				this.Canvas.SetNodeText(CycleGroupsImportWindow.KeyLineName + "#" + i.ToString(CultureInfo.InvariantCulture), this.KeyLines[i]);
			}
		}

		// The states with key lines: each tab's drawn view with 1 to 6 lines
		private static IEnumerable<ViewData> KeyLineStates()
		{
			return CycleGroupsImportWindow.KeyLineBases().SelectMany(b => Enumerable.Range(1, CycleGroupsImportWindow.MostKeyLines).Select(n => CycleGroupsImportWindow.WithKeyLines(b, n)));
		}
	}
}
