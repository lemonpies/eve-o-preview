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
	//  3. The rows of a card that are a label and its input share one label column: all the labels are as wide as the card's widest
	//     label, so the inputs stand in one column whatever the label texts of the language are. A card that would not fit its column
	//     with the wider labels keeps the labels at the width of their texts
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

		/// <summary>
		/// Gives the labels of a card's label rows the width of the widest of them, so their inputs stand in one column. When the card with that
		/// column is wider than maxCardWidth, the labels are left at the width of their texts. Run before the card's width is measured
		/// </summary>
		private void AlignLabelColumn(GroupBox card, int maxCardWidth)
		{
			List<Label> labels = MainForm.LabelColumnOf(card);
			if (labels.Count < 2)
			{
				this.SetLabelColumn(labels, 0);
				return;
			}

			// The widest row with the common label width, summed from the controls themselves: a row's own preferred width is capped by its
			// maximum size (the hotkey rows), so it would not tell that the column no longer fits
			int column = labels.Max(this.LabelNeed);
			int frame = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int widest = labels.Max(label =>
			{
				Control row = label.Parent;
				return column + label.Margin.Horizontal + row.Margin.Horizontal + row.Padding.Horizontal
					+ row.Controls.Cast<Control>().Skip(1).Sum(input => (input.AutoSize ? input.GetPreferredSize(Size.Empty).Width : input.Width) + input.Margin.Horizontal);
			});
			this.SetLabelColumn(labels, widest + frame > maxCardWidth ? 0 : column);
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

				// A label with a fixed width (the global hotkeys' labels) takes the column's width itself, wider or narrower than it was
				if (!label.AutoSize)
				{
					int target = width > 0 ? width : this.LabelNeed(label);
					if (label.Width != target)
					{
						label.Width = target;
					}
				}
			}
		}
	}
}
