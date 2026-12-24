using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	public sealed partial class TableRows
	{
		/// <summary>Whether a row whose template draws no tag of a status it names (03's "App") gets that tag beside its name.</summary>
		internal bool AddsTags { get; set; }

		/// <summary>
		/// Whether a row whose template draws its gear without the custom mark (03's .gear-btn, the selected and the plain rows') gets the mark
		/// another row's gear draws (.gear-btn.has-custom's accent dot): every row has it, and the page shows it where the character has settings
		/// of its own
		/// </summary>
		internal bool AddsGearDots { get; set; }

		// The selected row's template draws the status of the row the record selects (Online); a selected row of another status (an offline
		// character) keeps that row's look with the badge another row of the table draws for its own status, never the selected row's. A tag
		// (an application window's "App") no record draws on a selected or offline row comes from a row that does
		private Template WithOwnBadge(Template drawn, IReadOnlyList<string> wanted, ViewData shown)
		{
			// an offline member in other groups, selected: the selected row that draws its tag, with its own badge
			if (drawn.Kind == RowKind.Selected)
			{
				drawn = this.SelectedDrawingTags(wanted, shown) ?? drawn;
			}

			List<string> missing = wanted.Where(w => !drawn.Draws.Contains(w)).ToList();
			if (missing.Count == 0 || drawn.Kind == RowKind.Band || drawn.Kind == RowKind.Forgotten)
			{
				return drawn;
			}

			string signature = TableRows.Signature(this.ColumnsIn(shown));
			List<Template> others = this.StatusTemplates().Where(t => t.Signature == signature && t.Kind != RowKind.Selected).ToList();
			ElementData badge = drawn.Kind != RowKind.Selected ? null
				: missing.Select(m => others.SelectMany(t => t.Row.Descendants()).FirstOrDefault(d => d.Text?.Key == m && PageFromData.HasClass(d, "sbadge"))).FirstOrDefault(d => d != null);
			ElementData tagRow = !this.AddsTags ? null
				: missing.Select(m => others.FirstOrDefault(t => t.Row.Descendants().Any(d => d.Text?.Key == m && PageFromData.HasClass(d, "prog-tag")))).FirstOrDefault(t => t != null)?.Row;
			return badge == null && tagRow == null ? drawn
				: new Template { Kind = drawn.Kind, Signature = drawn.Signature, View = drawn.View, Row = drawn.Row, Draws = drawn.Draws, Badge = badge, TagRow = tagRow };
		}

		// The selected row that draws every wanted status that is no status badge, or null when there is no such status or row
		private Template SelectedDrawingTags(IReadOnlyList<string> wanted, ViewData shown)
		{
			string signature = TableRows.Signature(this.ColumnsIn(shown));
			List<Template> columns = this.StatusTemplates().Where(t => t.Signature == signature).ToList();
			List<string> tags = wanted.Where(w => !columns.SelectMany(t => t.Row.Descendants()).Any(d => d.Text?.Key == w && PageFromData.HasClass(d, "sbadge"))).ToList();
			return tags.Count == 0 ? null : columns.FirstOrDefault(t => t.Kind == RowKind.Selected && tags.All(t.Draws.Contains));
		}

		// A row copy given the parts its template borrows from other rows
		private void ApplyOwnParts(ElementData copy, string name, Template template)
		{
			if (template.Badge != null)
			{
				TableRows.SwapBadge(copy, name, template.Badge);
			}

			if (template.TagRow != null)
			{
				TableRows.AddTag(copy, name, template.TagRow);
			}

			if (this.AddsGearDots)
			{
				this.AddGearDot(copy, name);
			}
		}

		// The custom mark put on the copy's gear where its template draws none, from the first row that draws one, at the same place of its gear
		private void AddGearDot(ElementData copy, string name)
		{
			ElementData gear = copy.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "gear-btn"));
			ElementData donor = gear == null || TableRows.GearDot(gear) != null ? null
				: this.StatusTemplates().SelectMany(t => t.Row.Descendants()).FirstOrDefault(d => TableRows.GearDot(d) != null);
			if (donor == null)
			{
				return;
			}

			ElementData dot = TableRows.GearDot(donor);
			gear.Children.Insert(donor.Children.IndexOf(dot), TableRows.Borrow(dot, name, gear.Box.X - donor.Box.X, gear.Box.Y - donor.Box.Y));
		}

		// A gear's custom mark (.gear-btn.has-custom::after), or null where the node is no gear or draws none
		private static ElementData GearDot(ElementData gear)
		{
			return PageFromData.HasClass(gear, "gear-btn") ? gear.Children.FirstOrDefault(c => c.Name.Contains("::after", StringComparison.Ordinal)) : null;
		}

		// A row copy's status badge (and its dot) replaced by a copy of another row's, in the same place of its cell
		private static void SwapBadge(ElementData copy, string name, ElementData donor)
		{
			ElementData old = copy.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "sbadge"));
			ElementData cell = old == null ? null : copy.Descendants().First(d => d.Children.Contains(old));
			if (cell == null)
			{
				return;
			}

			ElementData fresh = TableRows.Borrow(donor, name, old.Box.X - donor.Box.X, old.Box.Y - donor.Box.Y);
			cell.Children[cell.Children.IndexOf(old)] = fresh;
		}

		// The donor row's tag put after the copy's name, the name's box as the donor's (so the tag stands where the donor draws it); the name
		// keeps its own look (an offline row's)
		private static void AddTag(ElementData copy, string name, ElementData donorRow)
		{
			ElementData label = copy.Descendants().FirstOrDefault(d => PageFromData.HasClass(d, "tx"));
			ElementData box = label == null ? null : copy.Descendants().First(d => d.Children.Contains(label));
			ElementData donorTag = donorRow.Descendants().First(d => PageFromData.HasClass(d, "prog-tag"));
			ElementData donorBox = donorRow.Descendants().First(d => d.Children.Contains(donorTag));
			ElementData donorLabel = donorBox.Children.FirstOrDefault(d => PageFromData.HasClass(d, "tx"));
			if (box == null || donorLabel == null)
			{
				return;
			}

			float dx = box.Box.X - donorBox.Box.X;
			float dy = copy.Box.Y - donorRow.Box.Y;
			box.BoxValues[1] = donorBox.Box.Y + dy;
			box.BoxValues[3] = donorBox.Box.Height;
			label.BoxValues = new[] { donorLabel.Box.X + dx, donorLabel.Box.Y + dy, donorLabel.Box.Width, donorLabel.Box.Height };
			if (label.Text != null && donorLabel.Text != null)
			{
				label.Text.MaxContent = donorLabel.Text.MaxContent;
				label.Text.Lines = donorLabel.Text.Lines.Select(line => new[] { line[0] + dx, line[1] + dy, line[2] + dx, line[3] + dy }).ToList();
			}

			box.Children.Insert(box.Children.IndexOf(label) + 1, TableRows.Borrow(donorTag, name, dx, dy));
		}

		// A copy of another row's node for the row named, moved into its place
		private static ElementData Borrow(ElementData donor, string name, float dx, float dy)
		{
			ElementData fresh = ViewStates.Copy(donor);
			TableRows.NameUnder(fresh, name + "/" + fresh.Name, name);
			foreach (ElementData node in fresh.Descendants())
			{
				TableRows.Move(node, dx, dy);
			}

			return fresh;
		}
	}
}
