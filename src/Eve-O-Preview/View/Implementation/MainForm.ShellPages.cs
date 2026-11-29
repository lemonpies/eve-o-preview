using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// Putting a page in front: building it on its first visit, theming it, swapping it into the page host and laying it out. Moved out of
	// MainForm.Shell.cs so the page timing (MainForm.PageTiming.cs) fits beside it; the work itself is as it was
	public partial class MainForm
	{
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

		private void ActivatePage(int index)
		{
			if (index < 0 || index >= this._pages.Count)
			{
				return;
			}

			// Null unless debug mode is on: then nothing is timed
			PageSwitchTiming timing = this.BeginPageSwitchTiming(index);
			bool building = (timing != null) && !this.IsPageBuilt(this._pageLocaleKeys[index]);
			this.EnsurePageBuilt(index);
			timing?.Lap(PageStep.Build, building);

			UserControl page = this._pages[index];
			if (this._pageHost.Controls.Count == 1 && this._pageHost.Controls[0] == page)
			{
				return;
			}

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
				this._pageHost.Controls.Clear();
				page.Dock = DockStyle.None;
				page.Location = Point.Empty;
				if (this._pageHost.ClientSize.Width > 0 && this._pageHost.ClientSize.Height > 0)
				{
					page.Size = this._pageHost.ClientSize;
				}
				this._pageHost.Controls.Add(page);
				timing?.Lap(PageStep.Swap);
				bool styling = (timing != null) && !this._styledPages.Contains(page);
				this.EnsurePageStyled(page);
				timing?.Lap(PageStep.Style, styling);
				this._pageHost.ResumeLayout(false);
				timing?.Lap(PageStep.Swap);
			});

			this.UpdatePageHostLayout();
			timing?.Lap(PageStep.Layout);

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
			this.EndPageSwitchTiming(timing, page);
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
