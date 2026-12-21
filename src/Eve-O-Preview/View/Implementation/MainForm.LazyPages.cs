using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The pages are built when they are first needed, not all at the window's first show: the first show builds the shell and the page the
	// window opens on (a window started in the tray none, until it is shown), every other page is built on its first visit (ShowMenuItem),
	// and a test of a window never shown has them all built by the seams that read a page (EnsureShell). The window keeps every value a
	// page shows (M2), so a page built later shows what the presenter pushed before. Hidden to the tray, the window lets go of the shared
	// layout records nothing holds any more (LayoutData.ReleaseShared)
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
		// on screen); a window started minimized (to the tray) builds its start page when it is shown (MainFormPresenter.ShowStartPage)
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

		// Hidden to the tray: the layout records only the shared cache holds go with the next collection; a page built keeps its own, which
		// is shared again when the window comes back (LayoutData.ReleaseShared)
		private void ReleaseRecordsWhenHidden()
		{
			this.VisibleChanged += (sender, e) =>
			{
				if (!this.Visible)
				{
					LayoutData.ReleaseShared();
				}
			};
		}
	}
}
