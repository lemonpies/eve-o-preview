using System.Linq;
using System.Windows.Forms;
using EveOPreview.Services.Interop;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The pages are built when they are first needed, not all at the window's first show: the first show builds the shell and the page the
	// window opens on (a window started in the tray none, until it is shown), every other page is built on its first visit (ShowMenuItem),
	// and a test of a window never shown has them all built by the seams that read a page (EnsureShell). The window keeps every value a
	// page shows (M2), so a page built later shows what the presenter pushed before. Hidden to the tray, the window takes its pages down and
	// lets go of the shared layout records nothing holds any more (LayoutData.ReleaseShared); a minimized window does the same
	public partial class MainForm
	{
		// The order the pages were always built in: a page's build may show what an earlier one keeps (the Cycle groups page tells the
		// Previews page how many previews its monitor box shows)
		private static readonly int[] PageBuildOrder =
		{
			SettingsShell.GeneralItem, SettingsShell.PreviewsItem, SettingsShell.ProfilesItem, SettingsShell.IntelItem,
			SettingsShell.CycleGroupsItem, SettingsShell.CharactersItem, SettingsShell.SetupItem, SettingsShell.AboutItem,
		};

		// Several pages built in one go: the item shown is shown once, after the last (each page's build would show it, ShowItemCanvas)
		private bool _buildingPages;

		// The window's first show: the shell, and the page it opens on (the item shown, or the start page, General, for a window that opens
		// on screen); a window started minimized builds its start page when it is restored (MainFormPresenter.ShowStartPage), and one started
		// in the tray builds nothing until its first show (StartInTray)
		private void EnsureShownPage()
		{
			if (this._shellCanvas == null)
			{
				return;
			}

			if (this._shell == null)
			{
				this.BuildShell();
			}

			int item = (this._shownMenuItem >= 0) ? this._shownMenuItem
				: (this.WindowState != FormWindowState.Minimized) ? SettingsShell.GeneralItem
				: -1;
			this.EnsurePage(item);
		}

		// An item's page, built once the shell is, if it isn't yet
		private void EnsurePage(int item)
		{
			if ((this._shell != null) && (item >= 0) && (item < SettingsShell.ItemCount) && !this.PageBuilt(item))
			{
				this.BuildPage(item);
			}
		}

		// Every page built so far, built again (a language change: their texts are the language's)
		private void BuildPagesAgain()
		{
			this.BuildPages(this.PageBuilt);
		}

		// Every page not built yet (the seams that read a page)
		private void BuildMissingPages()
		{
			this.BuildPages(item => !this.PageBuilt(item));
		}

		// The pages pick names, in their build order, and the item shown shown once after the last
		private void BuildPages(System.Func<int, bool> pick)
		{
			bool outer = this._buildingPages;
			bool built = false;
			this._buildingPages = true;
			try
			{
				foreach (int item in MainForm.PageBuildOrder)
				{
					if (pick(item))
					{
						this.BuildPage(item);
						built = true;
					}
				}
			}
			finally
			{
				this._buildingPages = outer;
			}

			if (built && !outer)
			{
				this.ShowItemCanvas();
			}
		}

		// Whether an item's page is built (its shell is made with it); no item: the shell's
		private bool PageBuilt(int item)
		{
			return (item == SettingsShell.GeneralItem) ? (this._generalShell != null)
				: (item == SettingsShell.PreviewsItem) ? (this._previewsTabs != null)
				: (item == SettingsShell.CharactersItem) ? (this._charactersShell != null)
				: (item == SettingsShell.CycleGroupsItem) ? (this._cycleGroupsShell != null)
				: (item == SettingsShell.ProfilesItem) ? (this._profilesShell != null)
				: (item == SettingsShell.IntelItem) ? (this._intelShell != null)
				: (item == SettingsShell.SetupItem) ? (this._setupShell != null)
				: (item == SettingsShell.AboutItem) ? (this._aboutShell != null)
				: (this._shell != null);
		}

		private void BuildPage(int item)
		{
			switch (item)
			{
				case SettingsShell.GeneralItem:
					this.BuildGeneralCanvas();
					break;
				case SettingsShell.PreviewsItem:
					this.BuildPreviewsCanvas();
					break;
				case SettingsShell.CharactersItem:
					this.BuildCharactersCanvas();
					break;
				case SettingsShell.CycleGroupsItem:
					this.BuildCycleGroupsCanvas();
					break;
				case SettingsShell.ProfilesItem:
					this.BuildProfilesCanvas();
					break;
				case SettingsShell.IntelItem:
					this.BuildIntelCanvas();
					break;
				case SettingsShell.SetupItem:
					this.BuildSetupCanvas();
					break;
				case SettingsShell.AboutItem:
					this.BuildAboutCanvas();
					break;
			}
		}

		// The pages were taken down by a plain minimize, so the restore builds the shown one again (a hidden window's show does by itself)
		private bool _takenDownMinimized;

		// The one collection after a release: it waits until the window in front is the same at two ticks, one interval apart, so it never
		// runs while clients are being switched. The window in front is read at a tick only, never at the hide or the minimize itself
		private const int ReleaseCollectMs = 5000;
		private System.Windows.Forms.Timer _releaseTimer;
		private System.IntPtr? _releaseFront;

		// Test seams: the window in front, and the collection
		internal System.Func<System.IntPtr> ReleaseFrontWindow { get; set; } = User32NativeMethods.GetForegroundWindow;
		internal System.Action ReleaseCollect { get; set; } = () => System.GC.Collect(System.GC.MaxGeneration, System.GCCollectionMode.Forced, false);
		internal bool ReleaseCollectPending => this._releaseTimer?.Enabled == true;

		// Hidden to the tray or minimized: the pages built are taken down (TakePagesDown) and the layout records nothing holds any more
		// (LayoutData.ReleaseShared) go with the collection that follows. Shown again, the window builds the page it shows (SetVisibleCore:
		// EnsureShownPage; restored: MinimizedOrRestored), every other page on its visit. The Dummy preview closes on the hide anyway
		// (DialogWindow.ShowBeside), but its own handler runs after this one, subscribed in the constructor: it is closed first, so it holds
		// no page here. A minimize leaves it open, and the pages with it (PagesInUse)
		private void HookRecordRelease()
		{
			this.VisibleChanged += (sender, e) =>
			{
				if (this.Visible)
				{
					this._releaseTimer?.Stop();
				}
				else
				{
					this.CloseDummyPreviewWindow();
					this.TakePagesDown();
					LayoutData.ReleaseShared();
					this.ScheduleReleaseCollect();
				}
			};
			this.Resize += (sender, e) => this.MinimizedOrRestored();
			this.Disposed += (sender, e) => this._releaseTimer?.Dispose();
		}

		// A plain minimize (to the tray it has hidden the window by now) releases as the hide does; the canvases hidden free their render
		// targets (Canvas.OnVisibleChanged)
		private void MinimizedOrRestored()
		{
			if (!this.Visible)
			{
				return;
			}

			if (this.WindowState == FormWindowState.Minimized)
			{
				// the search closes while its page still stands, as at a hide
				this.CloseSearch();
				if (!this._takenDownMinimized && this.TakePagesDown())
				{
					this._takenDownMinimized = true;
					foreach (Canvas canvas in this.WindowCanvases.Where(canvas => canvas != null))
					{
						canvas.Visible = false;
					}

					LayoutData.ReleaseShared();
					this.ScheduleReleaseCollect();
				}
			}
			else if (this._takenDownMinimized)
			{
				this._takenDownMinimized = false;
				this._releaseTimer?.Stop();
				this.RestIntelHeight();
				this.EnsureShownPage();
				this.ShowItemCanvas();
			}
		}

		private void ScheduleReleaseCollect()
		{
			if (this.IsDisposed || this.Disposing)
			{
				return;
			}

			if (this._releaseTimer == null)
			{
				this._releaseTimer = new System.Windows.Forms.Timer { Interval = MainForm.ReleaseCollectMs };
				this._releaseTimer.Tick += (sender, e) => this.ReleaseCollectTick();
			}

			this._releaseFront = null;
			this._releaseTimer.Stop();
			this._releaseTimer.Start();
		}

		internal void ReleaseCollectTick()
		{
			System.IntPtr front = this.ReleaseFrontWindow();
			if (front != this._releaseFront)
			{
				this._releaseFront = front;
				return;
			}

			this._releaseTimer.Stop();
			this.ReleaseCollect();
		}

		// A window of EVE-O's over or beside the pages (a dialog, prompt or common dialog, the setup wizard, the Dummy preview, the files and
		// logs window, the login screens window, the hotkey list) may still read a page or act on it: the pages stay while one is open
		private bool PagesInUse => this.ModalWindowOpen || (this._previewsTabs?.Dummy != null) || (this._filesAndLogsWindow != null)
			|| (this._loginScreensWindow != null) || (this._hotkeyListDialog != null);

		// Every page built taken off its canvas: its handlers and its tables' off the canvas, its elements gone, the canvas's view let go of
		// (Canvas.ForgetLayout), and the window's references to it dropped, so the page is not built (PageBuilt) and is built anew at its next
		// show or visit with the values the window keeps (M2). The item shown and the shell's own canvas stay
		private bool TakePagesDown()
		{
			if (this.IsDisposed || this.Disposing || (this._shell == null) || this.PagesInUse)
			{
				return false;
			}

			// The Characters row selected is kept for the page built anew (BuildCharactersCanvas), as the Previews item's tab is
			this._charactersSelectedTitle = this._charactersView?.SelectedTitle ?? this._charactersSelectedTitle;
			this._charactersView?.Detach();
			this._cycleGroupsView?.Detach();
			this._previewsTabs?.Markers.Detach();
			SettingsShell[] shells = { this._generalShell, this._previewsTabs?.SettingsShell, this._previewsTabs?.MarkersShell, this._charactersShell,
				this._cycleGroupsShell, this._profilesShell, this._intelShell, this._setupShell, this._aboutShell };
			foreach (SettingsShell shell in shells.Where(shell => shell != null))
			{
				shell.Detach();
			}

			foreach (Canvas canvas in this.WindowCanvases.Where(canvas => (canvas != null) && (canvas != this._shellCanvas)))
			{
				ViewStates.Of(canvas)?.Detach();
				ViewStates.Release(canvas);
				foreach (Element child in canvas.Root.Children.ToList())
				{
					canvas.Root.Remove(child);
				}

				canvas.ForgetLayout();
			}

			this._generalShell = null;
			this._generalView = null;
			this._previewsTabs = null;
			this._charactersShell = null;
			this._charactersView = null;
			this._cycleGroupsShell = null;
			this._cycleGroupsView = null;
			this._profilesShell = null;
			this._profilesView = null;
			this._intelShell = null;
			this._intelView = null;
			this._setupShell = null;
			this._setupView = null;
			this._aboutShell = null;
			this._aboutView = null;
			// The Intel item's slots are shown no more, and the window has its size back (as the item left: LeaveIntelPage)
			// A visible minimized window keeps its size until restored; a hidden (minimize-to-tray) window resets Intel height now
			if (!this.Visible || this.WindowState != FormWindowState.Minimized)
			{
				this.RestIntelHeight();
			}

			this.TellIntelSlots();
			return true;
		}

		// A test seam: whether an item's page is built now (MainForm.PageBuilt)
		internal bool PageIsBuilt(int item) => this.PageBuilt(item);
	}
}
