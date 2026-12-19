using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the label rows of a card: the rows that are a label and its input, whose labels share one label column
	public partial class MainForm
	{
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
	}
}
