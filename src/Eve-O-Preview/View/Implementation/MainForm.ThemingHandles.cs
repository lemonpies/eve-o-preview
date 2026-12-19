using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// A theme change makes the window's handles again, as Windows takes the dark or light look of a native control (its scroll bars, the title
	// bar) when its handle is made (Program.ApplyColorMode): only the shell and the page in front at once (RecreateWindow); every other built
	// page is taken out of the page host first and keeps its handles and its old styling. A theme switch with every page built made thousands
	// of handles before: the hidden pages were recreated at a theme switch, each control once per level below its page's root
	public partial class MainForm
	{
		private static readonly MethodInfo RecreateHandleMethod =
			typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic);

		// The built pages other than the one in front keep their handles and their styling until their next visit; detaching hidden pages
		// from _pageHost first keeps MainForm.RecreateHandle from destroying their handles. Returns how many there are
		private int LeavePagesForTheirNextVisit()
		{
			UserControl front = this.HostedPage();
			int left = 0;
			this._pageHost?.SuspendLayout();
			try
			{
				for (int i = 0; i < this._pages.Count; i++)
				{
					UserControl p = this._pages[i];
					if (p == front || !this.IsPageBuilt(this._pageLocaleKeys[i]))
					{
						continue;
					}

					if (p.Parent == this._pageHost)
					{
						this._pageHost.Controls.Remove(p);
					}

					this._styledPages.Remove(p);
					left++;
				}
			}
			finally
			{
				this._pageHost?.ResumeLayout(false);
			}

			return left;
		}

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
