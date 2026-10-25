using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the cards of a two-column page are as wide as their content (the cards of one column share the width of its widest card, so the edges
	// line up) and each card goes into the column that is shorter at that point (masonry), so a page is balanced with Advanced off and on.
	// Used by Setup, General, Previews and Overlay from their layout methods
	public partial class MainForm
	{
		// The widest a wrapped line of text in a card may be: wrapped check boxes and hints keep this width, so a long text doesn't
		// stretch its card across the page
		internal int CardTextMaxWidth => this.LogicalToDeviceUnits(Ui.CardTextMaxWidth);

		// The width a card needs for its content on one line (at most maxWidth): its widest child plus the card's own frame, and its title. A
		// child placed by position counts by its right edge, a docked or flowing one by its preferred width; one that fills the card
		// (a list) adds nothing, and a grid is as wide as its columns
		private int NaturalCardWidth(GroupBox card, int maxWidth)
		{
			int frame = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int rightPad = Math.Max(0, card.ClientSize.Width - card.DisplayRectangle.Right) + (card.Width - card.ClientSize.Width);
			int inner = Math.Max(1, maxWidth - frame);
			int content = 0;
			foreach (Control child in card.Controls)
			{
				if (child is DataGridView grid)
				{
					int columns = grid.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).Sum(column => column.Width);
					content = Math.Max(content, columns + (grid.RowHeadersVisible ? grid.RowHeadersWidth : 0) + SystemInformation.VerticalScrollBarWidth + 4 + frame);
				}
				else if (child.Dock == DockStyle.Fill && !(child is FlowLayoutPanel) && !(child is TableLayoutPanel))
				{
					continue;
				}
				else if (child.Dock == DockStyle.None && !(child is FlowLayoutPanel))
				{
					content = Math.Max(content, child.Right + rightPad);
				}
				else
				{
					content = Math.Max(content, child.GetPreferredSize(new Size(inner, 0)).Width + child.Margin.Horizontal + frame);
				}
			}

			int title = string.IsNullOrEmpty(card.Text)
				? 0
				: TextRenderer.MeasureText(card.Text, SectionTitleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width
					+ (2 * this.LogicalToDeviceUnits(Ui.CardInnerPadding));
			return Math.Min(maxWidth, Math.Max(content, title));
		}

		/// <summary>
		/// The cards of a page that stacks them in one column (Hotkeys, Profiles, Other programs): all as wide as the widest card needs, not
		/// stretched over the page
		/// </summary>
		private void FitStackedCards(int maxWidth, params GroupBox[] cards)
		{
			GroupBox[] present = cards.Where(card => card != null).ToArray();
			foreach (GroupBox card in present)
			{
				card.MinimumSize = Size.Empty;
				card.MaximumSize = Size.Empty;
			}

			int width = present.Length == 0 ? 0 : present.Max(card => this.NaturalCardWidth(card, maxWidth));
			foreach (GroupBox card in present)
			{
				// A docked card is as high as the dock makes it: a maximum height of 0 would make it 0 high, so the height is left open
				card.MinimumSize = new Size(width, 0);
				card.MaximumSize = new Size(width, short.MaxValue);
			}
		}

		private int NaturalCardHeight(GroupBox card, int width)
		{
			int frameW = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int frameH = Math.Max(0, card.Height - card.DisplayRectangle.Height);
			int content = 0;
			foreach (Control child in card.Controls)
			{
				content = Math.Max(content, child.GetPreferredSize(new Size(Math.Max(1, width - frameW), 0)).Height + child.Margin.Vertical);
			}

			return content + frameH + card.Margin.Vertical;
		}

		/// <summary>
		/// Puts the shown items (cards, in their design order; the caller leaves out what is hidden) into the two flow columns of the table, each into the shorter column, and
		/// gives every card the width of its column's widest card (never above maxCardWidth). The hidden items go to the end of the left
		/// column, so the controls stand the same whether the page was laid out with Advanced on first or off
		/// </summary>
		private void FitAndBalanceCards(TableLayoutPanel table, int maxCardWidth, IList<Control> items, params Control[] hidden)
		{
			FlowLayoutPanel[] columns = { table.GetControlFromPosition(0, 0) as FlowLayoutPanel, table.GetControlFromPosition(1, 0) as FlowLayoutPanel };
			if (columns[0] == null || columns[1] == null)
			{
				return;
			}

			columns[1].Margin = new Padding(this.LogicalToDeviceUnits(Ui.GroupGap / 2), 0, 0, 0);

			List<Control> shown = items.Where(item => item != null).ToList();
			int[] widths = new int[shown.Count];
			int[] heights = new int[shown.Count];
			for (int i = 0; i < shown.Count; i++)
			{
				if (shown[i] is GroupBox card)
				{
					card.MinimumSize = Size.Empty;
					card.MaximumSize = new Size(maxCardWidth, 0);
					widths[i] = this.NaturalCardWidth(card, maxCardWidth);
					heights[i] = this.NaturalCardHeight(card, widths[i]);
				}
				else
				{
					Size preferred = shown[i].GetPreferredSize(Size.Empty);
					widths[i] = Math.Min(maxCardWidth, preferred.Width + shown[i].Margin.Horizontal);
					heights[i] = preferred.Height + shown[i].Margin.Vertical;
				}
			}

			List<int>[] members = { new List<int>(), new List<int>() };
			int[] columnHeight = new int[2];
			for (int i = 0; i < shown.Count; i++)
			{
				int target = columnHeight[1] < columnHeight[0] ? 1 : 0;
				members[target].Add(i);
				columnHeight[target] += heights[i];
			}

			foreach (Control item in hidden.Where(item => item != null))
			{
				if (item.Parent != columns[0])
				{
					columns[0].Controls.Add(item);
				}

				columns[0].Controls.SetChildIndex(item, columns[0].Controls.Count - 1);
			}

			for (int c = 0; c < 2; c++)
			{
				int columnWidth = members[c].Count == 0 ? 0 : members[c].Max(i => widths[i]);
				// The table column is as wide as the widest card with its margins: a column that measures itself from the cards kept the
				// width of an earlier, narrower layout (the card then stuck out of its cell)
				int cell = members[c].Count == 0 ? 0 : members[c].Max(i => columnWidth + shown[i].Margin.Horizontal) + columns[c].Margin.Horizontal;
				if (table.ColumnStyles.Count == 2)
				{
					table.ColumnStyles[c] = new ColumnStyle(SizeType.Absolute, cell);
				}
				for (int k = 0; k < members[c].Count; k++)
				{
					Control item = shown[members[c][k]];
					if (item.Parent != columns[c])
					{
						columns[c].Controls.Add(item);
					}

					columns[c].Controls.SetChildIndex(item, k);
					if (item is GroupBox card)
					{
						MainForm.SetCardWidth(card, columnWidth);
						card.MaximumSize = new Size(columnWidth, 0);
					}
				}
			}
		}
	}
}
