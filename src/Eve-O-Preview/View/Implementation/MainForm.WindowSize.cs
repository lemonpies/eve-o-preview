using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The window's size as the player left it, and the pages' layout batching: the window opens at the shell's size for its language (README
	// section 3) and keeps it until the player resizes it; while a page is built its Layout and Resize handlers lay nothing out
	public partial class MainForm
	{
		private bool _userResizedWindow;
		private bool _updatingAutomaticWindowSize;
		private bool _initialized;
		private bool _batchingPageLayout;

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			this.NoteUserResize();
		}

		protected override void OnResizeEnd(EventArgs e)
		{
			base.OnResizeEnd(e);
			this.NoteUserResize();
		}

		// A size the window took that is not the shell's, after it was built and not set by the window itself, is the player's
		private void NoteUserResize()
		{
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}

			if (this.ClientSize != this.ShellWindowSize())
			{
				this._userResizedWindow = true;
			}
		}

		// True while a page is built: the Layout and Resize handlers of the pages then do not lay a page out for each control (the caller lays
		// the page out once, after)
		private bool BatchingPageLayout => this._batchingPageLayout;

		// Runs a page's construction with the layout handlers off; the caller lays the page out afterwards
		private void WithoutPageLayout(Action build)
		{
			bool before = this._batchingPageLayout;
			this._batchingPageLayout = true;
			try
			{
				build();
			}
			finally
			{
				this._batchingPageLayout = before;
			}
		}

		// Suspends layout on parent and every descendant with children, recording each control suspended so a second pass after new
		// children are added suspends only the new containers and never double-suspends an existing one
		private static void SuspendEveryLayout(Control parent, HashSet<Control> suspended)
		{
			if (suspended.Add(parent))
			{
				parent.SuspendLayout();
			}

			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren)
				{
					SuspendEveryLayout(child, suspended);
				}
			}
		}

		// Lifts the suspension on every control recorded by SuspendEveryLayout without triggering layout
		private static void ResumeEveryLayoutWithoutLayingOut(HashSet<Control> suspended)
		{
			foreach (Control control in suspended)
			{
				if (!control.IsDisposed)
				{
					control.ResumeLayout(false);
				}
			}
		}
	}
}
