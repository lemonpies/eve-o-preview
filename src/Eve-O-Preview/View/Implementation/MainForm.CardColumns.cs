using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the cards of a two-column page are as wide as their content (the cards of one column share the width of its widest card, so the edges
	// line up) and the cards are divided between the two columns so that the taller column is as short as it can be (it was each card into
	// the shorter column at that point), so a page is balanced with Advanced off and on. Used by Setup, General, Previews and Overlay from
	// their layout methods
	public partial class MainForm
	{
		// The widest a wrapped line of text in a card may be: wrapped check boxes and hints keep this width, so a long text doesn't
		// stretch its card across the page
		internal int CardTextMaxWidth => Ui.Px(this, Ui.CardTextMaxWidth);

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
					+ (2 * Ui.Px(this, Ui.CardInnerPadding));
			return Math.Min(maxWidth, Math.Max(content, title));
		}

		private int NaturalCardHeight(GroupBox card, int width)
		{
			int frameW = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int frameH = MainForm.CardFrameHeight(card);
			int content = 0;
			foreach (Control child in card.Controls)
			{
				content = Math.Max(content, child.GetPreferredSize(new Size(Math.Max(1, width - frameW), 0)).Height + child.Margin.Vertical);
			}

			return content + frameH + card.Margin.Vertical;
		}

		// The height of the card's own frame, its title and padding. A card that is not laid out yet is 0 high, and its display rectangle is 0
		// high with it, so the difference says nothing (the page's first layout then measured every card 26 px short, and the cards of a column
		// that came first ended up in the wrong column); a card of the same font and padding, tall enough, tells it
		private static int CardFrameHeight(GroupBox card)
		{
			Rectangle display = card.DisplayRectangle;
			if (display.Height > 0)
			{
				return Math.Max(0, card.Height - display.Height);
			}

			using (GroupBox tall = new GroupBox { Font = card.Font, Padding = card.Padding, Size = new Size(Math.Max(card.Width, 100), 1000) })
			{
				return Math.Max(0, tall.Height - tall.DisplayRectangle.Height);
			}
		}

		// The most cards whose every split between the two columns is tried (2^15 splits with card 0 fixed); a longer list takes the greedy loop
		private const int BestSplitMaxCards = 16;

		/// <summary>
		/// The column (0 or 1) of each card, given the cards' heights in their design order. Of all the ways to divide the cards between the two
		/// columns it takes the one whose taller column is shortest. Among equal ones, the first card stands in column 0, then the fewer cards
		/// stand in column 1, then the split that keeps the earlier cards in column 0. When no split has a shorter taller column than the one
		/// each card into the shorter column makes (the split earlier), that split stays: the heights are measured before the cards of a column
		/// share their label column, so a page that gains nothing keeps the layout it had, as measured. Above BestSplitMaxCards cards each card
		/// goes into the column that is shorter at that point, so the search can never be slow
		/// </summary>
		internal static int[] SplitCardsBetweenColumns(IReadOnlyList<int> heights)
		{
			int count = heights.Count;
			int[] columnOf = MainForm.EachCardIntoTheShorterColumn(heights, out int[] columnHeight);
			if (count > BestSplitMaxCards || count < 2)
			{
				return columnOf;
			}

			int total = heights.Sum();
			int bestMask = 0;
			int bestTaller = int.MaxValue;
			int bestInSecond = int.MaxValue;
			// Card 0 always stays in column 0 (a split and its mirror are the same split); bit k of the mask puts card k + 1 into column 1
			for (int mask = 0; mask < (1 << (count - 1)); mask++)
			{
				int second = 0;
				int inSecond = 0;
				for (int k = 0; k < count - 1; k++)
				{
					if ((mask & (1 << k)) != 0)
					{
						second += heights[k + 1];
						inSecond++;
					}
				}

				int taller = Math.Max(total - second, second);
				// On a full tie the later mask wins: the one whose column 1 holds the later cards, so the earlier cards stay in column 0
				if (taller < bestTaller || (taller == bestTaller && inSecond <= bestInSecond))
				{
					bestMask = mask;
					bestTaller = taller;
					bestInSecond = inSecond;
				}
			}

			if (bestTaller >= Math.Max(columnHeight[0], columnHeight[1]))
			{
				return columnOf;
			}

			for (int k = 0; k < count - 1; k++)
			{
				columnOf[k + 1] = (bestMask & (1 << k)) != 0 ? 1 : 0;
			}

			return columnOf;
		}

		// Each card, in order, into the column that is shorter at that point (the partial-class split); the columns' heights come out too
		private static int[] EachCardIntoTheShorterColumn(IReadOnlyList<int> heights, out int[] columnHeight)
		{
			int[] columnOf = new int[heights.Count];
			columnHeight = new int[2];
			for (int i = 0; i < heights.Count; i++)
			{
				int target = columnHeight[1] < columnHeight[0] ? 1 : 0;
				columnOf[i] = target;
				columnHeight[target] += heights[i];
			}

			return columnOf;
		}

		/// <summary>
		/// Puts the shown items (cards, in their design order; the caller leaves out what is hidden) into the two flow columns of the table, each into
		/// the shorter column, and gives every card the width of its column's widest card (never above maxCardWidth). The hidden items go to
		/// the end of the left column, so the controls stand the same whether the page was laid out with Advanced on first or off
		/// </summary>
		private void FitAndBalanceCards(TableLayoutPanel table, int maxCardWidth, IList<Control> items, params Control[] hidden)
		{
			this.FitAndBalanceCards(table, maxCardWidth, items, false, hidden);
		}

		/// <summary>
		/// The same, and with bestSplit on the cards go into the split that makes the taller column shortest (SplitCardsBetweenColumns; the order
		/// inside a column stays the design order). The Overlay page asks for it. The other pages keep each card into the shorter column: with the
		/// best split the General page's cards ended taller in some languages, and Compatibility no longer stood under Switching, which the page's
		/// layout holds (SettingsWindowTests.CardFit.cs), so those pages stay as they were and none asks more height
		/// </summary>
		private void FitAndBalanceCards(TableLayoutPanel table, int maxCardWidth, IList<Control> items, bool bestSplit, params Control[] hidden)
		{
			FlowLayoutPanel[] columns = { table.GetControlFromPosition(0, 0) as FlowLayoutPanel, table.GetControlFromPosition(1, 0) as FlowLayoutPanel };
			if (columns[0] == null || columns[1] == null)
			{
				return;
			}

			columns[1].Margin = new Padding(Ui.Px(this, Ui.GroupGap / 2), 0, 0, 0);

			List<Control> shown = items.Where(item => item != null).ToList();
			int[] widths = new int[shown.Count];
			int[] heights = new int[shown.Count];
			for (int i = 0; i < shown.Count; i++)
			{
				if (shown[i] is GroupBox card)
				{
					card.MinimumSize = Size.Empty;
					card.MaximumSize = new Size(maxCardWidth, 0);
					// the label column first, so the width measured below is the card with its inputs in one column
					this.AlignLabelColumn(card, maxCardWidth, 0);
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
			int[] columnOf = bestSplit ? MainForm.SplitCardsBetweenColumns(heights) : MainForm.EachCardIntoTheShorterColumn(heights, out int[] _);
			for (int i = 0; i < shown.Count; i++)
			{
				members[columnOf[i]].Add(i);
			}

			// the cards of one column share one label column, so their inputs stand at one x
			for (int c = 0; c < 2; c++)
			{
				int shared = members[c].Select(i => shown[i] as GroupBox).Where(card => card != null).Select(this.LabelColumnNeed).DefaultIfEmpty(0).Max();
				if (shared == 0)
				{
					continue;
				}

				foreach (int i in members[c])
				{
					if (shown[i] is GroupBox card)
					{
						this.AlignLabelColumn(card, maxCardWidth, shared);
						widths[i] = this.NaturalCardWidth(card, maxCardWidth);
					}
				}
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
					// A card keeps the tab index it was given in the column it was first added to; Tab walks one column's controls by that
					// index, so a card moved by the split would stand out of the order it is placed in
					item.TabIndex = k;
					if (item is GroupBox card)
					{
						MainForm.SetCardWidth(card, columnWidth);
						card.MaximumSize = new Size(columnWidth, 0);
					}
				}

				// What stands in the column behind the placed cards (a line under them, the hidden items) follows them in the tab order too
				for (int z = members[c].Count; z < columns[c].Controls.Count; z++)
				{
					columns[c].Controls[z].TabIndex = z;
				}
			}
		}

		// A card grows to its content (AutoSize) and ignores a Width set on it, so the width is its minimum: the cards of a
		// column are one width, whatever their texts (the General page's cards got the same)
		private static void SetCardWidth(GroupBox card, int width)
		{
			if (card == null)
			{
				return;
			}

			Size min = new Size(width, 0);
			if (card.MinimumSize != min)
			{
				card.MinimumSize = min;
			}
			if (card.Width != width)
			{
				card.Width = width;
			}
		}
	}
}
