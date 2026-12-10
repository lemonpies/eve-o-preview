using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// Putting a page in front: building it on its first visit, theming it, swapping it into the page host and laying it out. Moved out of
	// MainForm.Shell.cs so the page timing (MainForm.PageTiming.cs) fits beside it; keeps built pages hidden in the host and pauses host
	// drawing with WM_SETREDRAW so each switch paints once, with the old page on screen until the new one is ready
	public partial class MainForm
	{
		private sealed class PageHostPanel : Panel
		{
			private const int WM_SETREDRAW = 0x000B;

			internal int RedrawResumeCount { get; private set; }
			internal bool IsRedrawPaused { get; private set; }

			// Stops or resumes painting of the page host and its children on its own handle only (never on another window)
			internal void SetRedraw(bool enabled)
			{
				if (!this.IsHandleCreated)
				{
					this.IsRedrawPaused = !enabled;
					return;
				}

				Message msg = Message.Create(this.Handle, WM_SETREDRAW, enabled ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
				this.DefWndProc(ref msg);
				this.IsRedrawPaused = !enabled;
				if (enabled)
				{
					this.RedrawResumeCount++;
					this.Invalidate(true);
				}
			}
		}

		internal int PageHostRedrawResumeCount => (this._pageHost as PageHostPanel)?.RedrawResumeCount ?? 0;
		internal bool IsPageHostRedrawPaused => (this._pageHost as PageHostPanel)?.IsRedrawPaused ?? false;

		private void EnsurePageStyled(UserControl page)
		{
			if (page == null)
			{
				return;
			}

			// A page lent out without being put in front (the Characters page to the setup wizard) has its handles from before a theme change
			// made again here; ActivatePage has done it already for a page put in front
			this.RemakeHandlesAfterTheme(page);
			if (this._styledPages.Contains(page))
			{
				return;
			}

			this.WithoutPageLayout(() =>
			{
				this.ApplyV6PageStyle(page);

				if (MainForm.NeedsDarkThemeFallback())
				{
					if (this.IsEffectiveDarkTheme())
					{
						this.ApplyDarkFallbackTheme(page);
					}
					else
					{
						this.ApplyLightFallbackTheme(page);
					}
				}
				else
				{
					MainForm.ApplyGridsSystemColorsIn(page);
				}

				// Its buttons draw in the colour mode now, with the colours just set (MainForm.ThemingButtons.cs)
				MainForm.RenewButtonLooks(page);
			});

			this._styledPages.Add(page);
		}

		// Puts a page in front: in the page host, as the first page its side-menu item hosts, with the page the item has under it (the Overlay
		// page under the Previews page), the host scrolled to the page asked for
		private void ActivatePage(int index)
		{
			if (index < 0 || index >= this._pages.Count)
			{
				return;
			}

			int hosted = this.HostIndexFor(index);
			this._selectedPage = index;
			// The page under the one shown before leaves first, so the new page is laid out alone (with its own page under it), not one under the
			// other with it: the Intel page was laid out under the Previews item's Overlay page, at the width the stack's scroll bar left and
			// with the stack's scroll height, which stayed on the host once the Overlay page was hidden (review R8-1: 897 of 888)
			UserControl companion = this.CompanionOf(this._pages[hosted]);
			if (companion != this._companionPage)
			{
				this.HideCompanionPage();
			}

			this.ActivateHostedPage(hosted);
			this.ShowCompanionPage(companion, this._pages[index]);
		}

		// The page under the hosted one shown (built on its first visit, styled), laid out under it; the one shown before hidden
		private void ShowCompanionPage(UserControl companion, UserControl asked)
		{
			if (companion != this._companionPage)
			{
				this.HideCompanionPage();
			}

			if (companion == null)
			{
				return;
			}

			int index = this._pages.IndexOf(companion);
			this.EnsurePageBuilt(index);
			companion = this._pages[index];
			if (companion.Parent != this._pageHost)
			{
				companion.Visible = false;
				this.WithoutPageLayout(() => this._pageHost.Controls.Add(companion));
			}

			this.EnsurePageStyled(companion);
			this._companionPage = companion;
			companion.Visible = true;
			this.LayoutPageInHost(this._activePage);
			if (asked == companion)
			{
				this._pageHost.ScrollControlIntoView(companion);
			}
		}

		private void ActivateHostedPage(int index)
		{
			// Null unless debug mode is on: then nothing is timed
			PageSwitchTiming timing = this.BeginPageSwitchTiming(index);
			bool needBuild = !this.IsPageBuilt(this._pageLocaleKeys[index]);
			bool building = (timing != null) && needBuild;
			if (needBuild)
			{
				// Show wait feedback only on a first visit that builds the page; already-built pages switch without flashing the cursor
				bool wasWaiting = this.UseWaitCursor;
				this.UseWaitCursor = true;
				try
				{
					this.EnsurePageBuilt(index);
				}
				finally
				{
					this.UseWaitCursor = wasWaiting;
				}
			}
			else
			{
				this.EnsurePageBuilt(index);
			}
			timing?.Lap(PageStep.Build, building);

			UserControl page = this._pages[index];
			UserControl oldPage = this.HostedPage();
			if (oldPage == page)
			{
				return;
			}

			PageHostPanel host = this._pageHost as PageHostPanel;
			bool pausedRedraw = (host != null) && host.IsHandleCreated;
			if (pausedRedraw)
			{
				host.SetRedraw(false);
			}

			bool isCharacters = (page == this._charactersPage);
			if (isCharacters)
			{
				// Creating or showing the Characters DataGridView during a page switch can set its current cell and raise
				// CurrentCellChanged; that is not a player pick
				this._charactersGridRefreshDepth++;
			}

			try
			{
				this.WithoutPageLayout(() =>
				{
					// The first visit after a theme change that left the page for later (RecreateWindow): its handles are made again before it is
					// put in, styled and laid out, so it is never seen in the old theme
					int? remade = this.RemakeHandlesAfterTheme(page);
					timing?.Lap(PageStep.Recreate, remade.HasValue);
					if (timing != null && remade.HasValue)
					{
						timing.Row.Handles = remade;
					}

					this._pageHost.SuspendLayout();
					if (this._pageHost.AutoScrollPosition != Point.Empty)
					{
						this._pageHost.AutoScrollPosition = Point.Empty;
					}
					page.Dock = DockStyle.None;
					page.Location = Point.Empty;
					if (page.Parent != this._pageHost)
					{
						page.Visible = false;
						this._pageHost.Controls.Add(page);
					}
					if (this._pageHost.Width > 0 && this._pageHost.Height > 0 && page.Size != this.HostedPageSize(page))
					{
						page.Size = this.HostedPageSize(page);
					}
					timing?.Lap(PageStep.Swap);
					bool styling = (timing != null) && !this._styledPages.Contains(page);
					this.EnsurePageStyled(page);
					timing?.Lap(PageStep.Style, styling);
					this._pageHost.ResumeLayout(false);
					timing?.Lap(PageStep.Swap);
				});

				// Lay out the new page while the old page is still visible, then flip visibility and clear any stale scroll bars. The new page is the
				// host's page first: a host resize in its layout lays out the new page, never the old one, which kept a size the new page's scroll
				// bars gave it
				this._activePage = page;
				this.LayoutPageInHost(page);
				// Only one page of the host is visible, so none needs to be put in front: the pages keep their places in the host
				page.Visible = true;
				if (oldPage != null && oldPage != page)
				{
					oldPage.Visible = false;
					// The Overlay page closes its Dummy preview; the Characters page's notice stays on the page now (it is no longer taken out of the
					// host), and a label on a hidden page reads Visible false whatever its own state is: the two labels are set by their own state,
					// the intro and the notice never showing together
					this.LeftPage(oldPage);
				}
				this.ClearUnusedHostScrollBars(page);
				timing?.Lap(PageStep.Layout);

				if (isCharacters)
				{
					this._charactersGridRefreshDepth--;
					isCharacters = false;
				}

				if (page.Name == ProfileGeneralTab)
				{
					this.PushSelectedCycleGroupDetailRequested?.Invoke();
				}

				// Rows pushed while the page was hidden are shown now (plan 9.2 rule 3), after the presenter has pushed them again
				if (page == this._charactersPage)
				{
					this.OnCharactersPageShown();
				}

				timing?.Lap(PageStep.After);
			}
			finally
			{
				if (isCharacters)
				{
					this._charactersGridRefreshDepth--;
				}
				if (pausedRedraw && host.IsHandleCreated)
				{
					host.SetRedraw(true);
				}
			}

			this.EndPageSwitchTiming(timing, page);
		}

		private void HideCharactersImportedNoticeOnLeaving()
		{
			if (this._charactersImportedLabel != null)
			{
				this._charactersImportedLabel.Visible = false;
				this.CharactersIntroLabel.Visible = true;
			}
		}

		public void EnsurePageBuilt(int index)
		{
			if (index < 0 || index >= this._pages.Count)
			{
				return;
			}

			string pageName = this._pageLocaleKeys[index];
			if (this.IsPageBuilt(pageName) || this._buildingPages.Contains(pageName))
			{
				return;
			}

			this._buildingPages.Add(pageName);
			try
			{
				this.BuildPage(pageName);
			}
			finally
			{
				this._buildingPages.Remove(pageName);
			}

			this._builtPages.Add(pageName);
			this.PageShown?.Invoke(pageName);
		}
	}
}
