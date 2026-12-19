using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// A theme change makes the window's handles again, as Windows takes the dark or light look of a native control (its scroll bars, the title
	// bar) when its handle is made (Program.ApplyColorMode): the window and the controls in it at once (RecreateWindow), each control once
	public partial class MainForm
	{
		private static readonly MethodInfo RecreateHandleMethod =
			typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic);

		// Makes the handle of every control under root, root included, again, each once, and returns how many were made. Recreating a control
		// makes its children's handles again with it, so a control is recreated only when no recreation above it has made its handle already
		// (one that has none is made when it is first needed, in the new theme)
		private static int RemakeHandles(Control root)
		{
			List<Control> controls = new List<Control> { root };
			controls.AddRange(MainForm.GetAllControls(root));
			HashSet<Control> made = new HashSet<Control>();
			EventHandler created = (sender, e) => made.Add((Control)sender);
			foreach (Control control in controls)
			{
				control.HandleCreated += created;
			}

			// Parents come before their children in the list, so a parent's recreation is seen before its children are looked at
			foreach (Control control in controls)
			{
				if (control.IsHandleCreated && !control.IsDisposed && !made.Contains(control))
				{
					RecreateHandleMethod?.Invoke(control, null);
				}
			}

			foreach (Control control in controls)
			{
				control.HandleCreated -= created;
			}

			return made.Count;
		}
	}
}
