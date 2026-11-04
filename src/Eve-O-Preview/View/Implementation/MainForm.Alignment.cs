using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the alignment rule of the settings pages. Three parts, so that a control stands where its neighbours above and below stand:
	//  1. The cards of a page share one left edge (Ui.PageContentInset from the page's padding, the intro line and loose controls too)
	//  2. Everything that starts a row inside a card starts at the same left edge (the card's frame plus the card's padding and 2 px)
	//  3. The rows of a card that are a label and its input share one label column: all the labels are as wide as the widest label of
	//     the cards stacked in the same page column (FitAndBalanceCards), so the inputs of the cards above and below each other stand
	//     at one x whatever the label texts of the language are. A card that would not fit its column with the wider labels keeps its
	//     own widest label's width, and failing that the width of the texts. The global hotkeys' rows do the same with their own
	//     fixed-width labels (MainForm.ProfileGeneral.Hotkeys.cs) and are left out of the shared column
	//  4. Vertical spacing, each set in one place: stacked cards are Ui.GroupGap apart (the card margin, StyleV6GroupBox) and the check
	//     boxes and radio buttons of a card's rows Ui.RowGap apart (SetV6RowGap)
	public partial class MainForm
	{
		// The room a label column keeps beyond the widest text (the measure of a text is not the width the control gets)
		private const int LabelColumnSlack = 6;

		/// <summary>
		/// The first labels of the rows of a card that are a label and its input: a left-to-right flow whose first control is a label and whose
		/// second is not. A row of a card inside the card, and a column of controls (top-down flow), is not one
		/// </summary>
		internal static List<Label> LabelColumnOf(Control card)
		{
			List<Label> labels = new List<Label>();
			MainForm.CollectLabelRows(card, labels);
			return labels;
		}

		private static void CollectLabelRows(Control parent, List<Label> labels)
		{
			foreach (Control child in parent.Controls)
			{
				if (child is GroupBox)
				{
					continue;
				}

				if (child is FlowLayoutPanel flow)
				{
					if (flow.FlowDirection == FlowDirection.LeftToRight && flow.Controls.Count >= 2 && flow.Controls[0] is Label label && !(flow.Controls[1] is Label))
					{
						labels.Add(label);
					}
					else if (flow.FlowDirection == FlowDirection.TopDown || flow.FlowDirection == FlowDirection.BottomUp)
					{
						MainForm.CollectLabelRows(flow, labels);
					}
				}
				else if (child is Panel && !(child is TableLayoutPanel))
				{
					MainForm.CollectLabelRows(child, labels);
				}
			}
		}

		private int LabelNeed(Label label)
		{
			return TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width
				+ this.LogicalToDeviceUnits(LabelColumnSlack);
		}

		// The labels with a width of their own (the global hotkeys') are set with their card's rows, UpdateGlobalHotkeysCardLayout
		private static List<Label> SizedLabelColumnOf(GroupBox card)
		{
			return MainForm.LabelColumnOf(card).Where(label => label.AutoSize).ToList();
		}

		/// <summary>The width the widest label text of a card's label rows needs (0 for a card without any)</summary>
		private int LabelColumnNeed(GroupBox card)
		{
			List<Label> labels = MainForm.SizedLabelColumnOf(card);
			return labels.Count == 0 ? 0 : labels.Max(this.LabelNeed);
		}

		/// <summary>
		/// Gives the labels of a card's label rows the width of the widest of them, or sharedColumn when that is wider (the widest label of
		/// the cards stacked in the same page column, so their inputs stand in one column too), so the inputs stand in one column. When the
		/// card with that column is wider than maxCardWidth, the card's own widest label is tried, and then the labels are left at the width
		/// of their texts. Run before the card's width is measured
		/// </summary>
		private void AlignLabelColumn(GroupBox card, int maxCardWidth, int sharedColumn)
		{
			List<Label> labels = MainForm.SizedLabelColumnOf(card);
			if (labels.Count == 0 || (labels.Count < 2 && sharedColumn == 0))
			{
				this.SetLabelColumn(labels, 0);
				return;
			}

			int own = labels.Max(this.LabelNeed);
			int column = Math.Max(own, sharedColumn);
			if (this.LabelColumnFits(card, labels, column, maxCardWidth))
			{
				this.SetLabelColumn(labels, column);
			}
			else
			{
				this.SetLabelColumn(labels, labels.Count >= 2 && this.LabelColumnFits(card, labels, own, maxCardWidth) ? own : 0);
			}
		}

		// The widest row with the label width, summed from the controls themselves: a row's own preferred width is capped by its
		// maximum size (the hotkey rows), so it would not tell that the column no longer fits
		private bool LabelColumnFits(GroupBox card, List<Label> labels, int column, int maxCardWidth)
		{
			int frame = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int widest = labels.Max(label =>
			{
				Control row = label.Parent;
				return column + label.Margin.Horizontal + row.Margin.Horizontal + row.Padding.Horizontal
					+ row.Controls.Cast<Control>().Skip(1).Sum(input => (input.AutoSize ? input.GetPreferredSize(Size.Empty).Width : input.Width) + input.Margin.Horizontal);
			});
			return widest + frame <= maxCardWidth;
		}

		// width 0: every label is as wide as its own text
		private void SetLabelColumn(List<Label> labels, int width)
		{
			foreach (Label label in labels)
			{
				Size minimum = new Size(width, 0);
				if (label.MinimumSize != minimum)
				{
					label.MinimumSize = minimum;
				}
			}
		}
	}
}
