using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// what every page lent to the setup wizard does alike, the Characters page (MainForm.CharactersLend.cs) and the Overlay page
	// (MainForm.OverlayLend.cs). Its content leaves the page for the wizard's screen and a line that says where it is takes its place, so
	// the window under the wizard never shows an empty page; the tips on the content go with it, as a ToolTip shows only while its own
	// window is the active one; and both come back the same way when the screen is left
	public partial class MainForm
	{
		// One control of the page goes and another takes its place: the content goes and the line comes when the page is lent, and the other
		// way round when it comes back
		private static void SwapPageContent(Control page, Control leaving, Control coming)
		{
			page.SuspendLayout();
			page.Controls.Remove(leaving);
			page.Controls.Add(coming);
			page.ResumeLayout(true);
		}

		// "This page is open in the setup wizard", in the middle of the page
		private static Label BuildLentLabel(string name, string text)
		{
			return new Label
			{
				Name = name,
				Dock = DockStyle.Fill,
				AutoSize = false,
				TextAlign = ContentAlignment.MiddleCenter,
				Text = text
			};
		}

		// Every tip on a control of the content moves from one ToolTip to the other (nothing when they are the same)
		private static void MoveToolTips(Control content, ToolTip from, ToolTip to)
		{
			if (ReferenceEquals(from, to))
			{
				return;
			}

			foreach (Control control in MainForm.ControlsUnder(content))
			{
				string text = from.GetToolTip(control);
				if (!string.IsNullOrEmpty(text))
				{
					to.SetToolTip(control, text);
					from.SetToolTip(control, null);
				}
			}
		}

		private static IEnumerable<Control> ControlsUnder(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				yield return child;
				foreach (Control below in MainForm.ControlsUnder(child))
				{
					yield return below;
				}
			}
		}
	}
}
