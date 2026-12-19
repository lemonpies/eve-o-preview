using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View
{
	// the cards of a two-column page are divided between the two columns so that the taller column is as short as it can be (it was each card
	// into the shorter column at that point)
	public partial class MainForm
	{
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
	}
}
