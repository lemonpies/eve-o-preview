using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The hotkey of one client, as the Characters page and the setup wizard's Step 2 set it. The characters of one account may share a
	// hotkey, as only one of them is logged in at a time: known to be on one account (the launcher identity store), they share it without a
	// word; otherwise the player says whether they are, or takes the hotkey from the others
	public partial class MainFormPresenter
	{
		// Apply a per-client hotkey change from the GUI live, without a restart (issue #13). The Characters page's Hotkey
		// column reports here, as the Hotkeys tab's per-client rows did
		private void SaveClientHotkey(string title, Keys hotkey)
		{
			// A key something else holds is refused as 01, 04 and 05 refuse it: the reason in the approved rows, the line under the table, and
			// the cell keeps its old key (the row's own key does not refuse itself)
			HotkeyRefusal refusal = this.DrawnRefusalOfKey(hotkey, null, title, KnownCharacters.NameOfTitle(title) != null);
			this.View.ShowClientHotkeyRefusal(refusal);
			if (refusal != null)
			{
				this.View.SetClientHotkey(title, this._configuration.GetClientHotkey(title));
				return;
			}

			if ((this._configuration.GetClientHotkey(title) == hotkey) || (this.CharactersToAskAbout(title, hotkey).Count == 0))
			{
				this.StoreClientHotkey(title, hotkey);
				return;
			}

			// Asked once the key box's own event is over; until the answer the cell shows its old key
			this.View.SetClientHotkey(title, this._configuration.GetClientHotkey(title));
			int loads = this._profileLoads;
			this._uiThread.Post(() => this.AskSharedHotkey(title, hotkey, loads));
		}

		// loads: the profile loads counted when the key was set (_profileLoads)
		private void AskSharedHotkey(string title, Keys hotkey, int loads)
		{
			if (loads != this._profileLoads)
			{
				// Another profile was loaded before the question came up: the key was set in the one that was left
				return;
			}

			List<string> others = this.CharactersToAskAbout(title, hotkey);
			if (others.Count == 0)
			{
				// Nobody to ask about any more (a holder's account was learned, or its key went, before the question came up)
				this.StoreClientHotkey(title, hotkey);
				return;
			}

			SharedHotkeyAnswer answer = this.View.PromptSharedHotkey(others.Select(KnownCharacters.NameOfTitle).ToList());
			// Cancelled, or a profile was loaded while the question was open (a profile hotkey, the file read again): the answer was for
			// the characters of the profile that was left, so nothing is written in this one. The load pushed its rows
			if ((answer == SharedHotkeyAnswer.Cancel) || (loads != this._profileLoads))
			{
				return;
			}

			if (answer == SharedHotkeyAnswer.Steal)
			{
				foreach (string other in others)
				{
					this._configuration.SetClientHotkey(other, Keys.None);
				}
			}

			this.StoreClientHotkey(title, hotkey);
		}

		private async void StoreClientHotkey(string title, Keys hotkey)
		{
			this._configuration.SetClientHotkey(title, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCharactersToView();
			this.PushClientHotkeysHeld();
		}

		// The titles of the characters with this hotkey the player is asked about; none: it is set without a word. Never one known to be on
		// the character's account. Once one of the account has the key, a holder on no known account shares it with that one already, so it
		// is of the account too as far as the player said (Same account), and the account's next character is not asked about it again. A
		// holder known to be on another account only is always asked about
		private List<string> CharactersToAskAbout(string title, Keys hotkey)
		{
			List<string> others = this.OtherCharactersWithHotkey(title, hotkey);
			LauncherIdentityStore store = this._configurationStorage.AppSettings?.LauncherIdentity;
			if (store == null)
			{
				return others;
			}

			string name = KnownCharacters.NameOfTitle(title);
			List<string> toAsk = others.Where(other => !store.AreOnOneAccount(name, KnownCharacters.NameOfTitle(other))).ToList();
			return (toAsk.Count == others.Count) ? toAsk : toAsk.Where(other => store.IsOnAKnownAccount(KnownCharacters.NameOfTitle(other))).ToList();
		}

		// The titles of the other characters with this hotkey; none for no hotkey. A title that names the same character (another case, a
		// space at its end) is no other
		private List<string> OtherCharactersWithHotkey(string title, Keys hotkey)
		{
			return this._configuration.GetClientHotkeys()
				.Where(client => (hotkey != Keys.None) && (client.Value == hotkey) && (KnownCharacters.NameOfTitle(client.Key) != null)
					&& !string.Equals(KnownCharacters.NameOfTitle(client.Key), KnownCharacters.NameOfTitle(title), StringComparison.OrdinalIgnoreCase))
				.Select(client => client.Key).ToList();
		}
	}
}
