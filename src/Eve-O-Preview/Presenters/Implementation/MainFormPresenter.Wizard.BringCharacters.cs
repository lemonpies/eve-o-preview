using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The standalone "Bring characters in" screen of the Setup page (Setup design note step 3): the wizard's first screen (its three ways)
	// and the character screen of the way ticked, on their own, in the wizard's own form (WizardState.BringCharactersInOnly). Everything
	// the screens do is the wizard's (the same events and the same writes: the import panel's Bring in, the profile import's preview, the
	// names typed by hand); what differs is when it ends. It ends as finished when the characters came in (the panel's Bring), a profile
	// was brought in and made active (the preview's Import), or Finish added the names typed by hand (which the form held back until then):
	// the window lands on the Characters page. Any other end (Cancel, Esc, the close box) leaves the profile and the app settings as they
	// were. It does not set SetupWizardShown or touch the login screens, switching, cycle keys or previews: those are the wizard's
	public partial class MainFormPresenter
	{
		// The standalone screen is the open wizard form (_wizardOpen is set as well: a second wizard form is refused, and the live list of
		// open clients and the import panel reach it as they reach the wizard)
		private bool _bringCharactersIn;
		// The titles the Characters page listed when the screen opened, and the ones the screen added to them
		private HashSet<string> _bringCharactersKnown = new HashSet<string>(StringComparer.Ordinal);
		private List<string> _bringCharactersAdded = new List<string>();
		// The ESI lookup setting when the screen opened: the panel's box saves it at once, Cancel puts it back
		private bool _bringCharactersLookupBefore;

		// The Setup page's "Bring characters in…". A second call is refused until the screen (or the wizard) has closed
		public void OpenBringCharactersIn()
		{
			if (this._wizardOpen)
			{
				return;
			}

			this.BeginWizardSession(null);
			this._bringCharactersIn = true;
			this._bringCharactersKnown = new HashSet<string>(this.KnownCharacterTitles(), StringComparer.Ordinal);
			this._bringCharactersAdded = new List<string>();
			this._bringCharactersLookupBefore = this._configurationStorage.AppSettings.LookUpCharacterNames;
			WizardState state = this.WizardStateOf();
			state.BringCharactersInOnly = true;
			try
			{
				this.ShowWizardSession(state, this.OnBringCharactersInClosed);
			}
			catch
			{
				// The view failed before it could open the screen (nothing will call the continuation): it may be opened again
				this._bringCharactersIn = false;
				throw;
			}
		}

		// Runs once when the screen has closed, any way
		private void OnBringCharactersInClosed(WizardState state)
		{
			this._wizardOpen = false;
			this._bringCharactersIn = false;
			if (!WizardForm.ConsumeFinished(state))
			{
				// Cancel, Esc and the close box change no setting. The one thing the screen saves before it is confirmed is the ESI box of the
				// character panel (the Import characters window's box saves at once too), so that goes back to what it was. The names a lookup
				// at ESI already brought in stay known (LauncherIdentityStore.LearnLookedUpName), as the welcome text says. A Yes to the game
				// log question before the character screen opened (WizardForm.ConfirmGameLogImport) is the player's own answer and stays: the
				// game log features stay allowed
				if (this._configurationStorage.AppSettings.LookUpCharacterNames != this._bringCharactersLookupBefore)
				{
					this.SaveCharacterImportLookup(this._bringCharactersLookupBefore);
				}

				return;
			}

			List<string> added = this._bringCharactersAdded;
			if (added.Count == 0)
			{
				this.View.ShowCharactersPage();
				return;
			}

			// As after the Import characters window's Bring in: the Characters page, the first new row selected, and the line saying how many
			this.View.ShowCharactersImported(added.Count, added.OrderBy(title => title, StringComparer.CurrentCultureIgnoreCase).First());
			this.CheckFirstOpenCycleGroupSetup();
		}

		// A character the screen added (typed by hand): counted when the Characters page did not list it already (a client that opened
		// since the screen did is on the page as well)
		private void NoteBringCharactersInAdded(string title)
		{
			if (this._bringCharactersIn && !this._bringCharactersKnown.Contains(title) && !this._bringCharactersAdded.Contains(title, StringComparer.Ordinal)
				&& !this.OpenClientTitles().Contains(title, StringComparer.Ordinal))
			{
				this._bringCharactersAdded.Add(title);
			}
		}

		// The character panel's Bring in (the titles it brought in) or the profile import's Import (no titles): nothing follows on the
		// standalone screen, so it ends as finished here. Does nothing for the wizard
		private void CompleteBringCharactersIn(IEnumerable<string> titles = null)
		{
			if (!this._bringCharactersIn)
			{
				return;
			}

			foreach (string title in titles ?? Enumerable.Empty<string>())
			{
				this.NoteBringCharactersInAdded(title);
			}

			this.View.CompleteBringCharactersIn();
		}
	}
}
