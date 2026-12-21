using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// the Dotlan button, beside the intel button and from the same window code. Its card's box, page, keys and position reset save the
	// profile; its window is shown only once EVE-O's message loop runs (OnRunStarting), so no test shows it and none reaches the network.
	// The button has two actions: a click runs the front system's and a Ctrl+click the clipboard's, and each has a hotkey of its own, an
	// activation exactly as a click is. The front system's action asks which system the client last in front is in (DotlanFrontSystem: the
	// name its preview's label shows); the clipboard's reads the clipboard once, through the view's one read (ReadIntelClipboard), and
	// keeps nothing. Either opens Dotlan on the page the profile names (DotlanPress); a press that opens nothing shows nothing. A build for
	// the test suite shows the button when it is on but opens and sends nothing. its own size, and Reset position and the first switch-on
	// put it on its card's spawn slot (05 D26), as the intel button's do
	public partial class MainFormPresenter
	{
		// The press's logic, made at the start of the message loop (test seam: a test hands one of its own)
		internal DotlanPress DotlanPress { get; set; }

		// The two actions' registered hotkeys, one per action with a key (SyncDotlanHotkeys). Test seam: a test reads which key each has
		internal IReadOnlyDictionary<DotlanAction, HotkeyHandler> DotlanHotkeyHandlers => this._dotlanHotkeyHandlers;

		private readonly Dictionary<DotlanAction, HotkeyHandler> _dotlanHotkeyHandlers = new Dictionary<DotlanAction, HotkeyHandler>();

		// The message loop runs: the window may be shown
		private bool _dotlanButtonLive;

		private void InitDotlanButton()
		{
			this.View.DotlanButtonEnabledChanged = this.UserEdit<bool>(this.EditDotlanButtonEnabled);
			this.View.DotlanButtonHiddenChanged = this.UserEdit<bool>(this.SaveDotlanButtonHidden);
			this.View.DotlanButtonPageChanged = this.UserEdit<DotlanPage>(this.SaveDotlanButtonPage);
			this.View.DotlanButtonPositionResetRequested = this.UserEdit(this.ResetDotlanButtonLocation);
			this.View.DotlanButtonMoved = this.UserEdit<Point>(this.SaveDotlanButtonLocation);
			this.View.DotlanButtonPressed = this.OnDotlanButtonPressed;
			this.View.DotlanSystemHotkeyChanged = this.UserEdit<Keys>(hotkey => this.SaveDotlanHotkey(DotlanAction.FrontSystem, hotkey));
			this.View.DotlanClipboardHotkeyChanged = this.UserEdit<Keys>(hotkey => this.SaveDotlanHotkey(DotlanAction.Clipboard, hotkey));
			this.View.DotlanButtonScalePercentChanged = this.UserEdit<int>(this.SaveDotlanButtonScale);
			using (this.PushingToView())
			{
				this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
				this.View.DotlanButtonHidden = this._configuration.DotlanButtonHidden;
				this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
				this.PushDotlanKeysToView();
				this.View.DotlanButtonScalePercent = this._configuration.DotlanButtonScalePercent;
			}
		}

		// Each load of a profile: its boxes, page, keys and size, and its window shown or hidden
		private void PushDotlanButtonToView()
		{
			this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
			this.View.DotlanButtonHidden = this._configuration.DotlanButtonHidden;
			this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
			this.PushDotlanKeysToView();
			this.View.DotlanButtonScalePercent = this._configuration.DotlanButtonScalePercent;
			this.ShowDotlanButton();
		}

		// The Dotlan card's Button size slider (05 D28): the Dotlan button's size, as the Intel card's slider sizes the intel button
		private async void SaveDotlanButtonScale(int percent)
		{
			if (this._configuration.DotlanButtonScalePercent == percent)
			{
				return;
			}

			this.ScaleDotlanButton(percent);
			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The Dotlan button's size, and its place where it stood where Reset position puts it at its old size
		private void ScaleDotlanButton(int percent)
		{
			Point? reset = this.View.DotlanButtonResetPlace(this._configuration.DotlanButtonScalePercent);
			this._configuration.DotlanButtonScalePercent = percent;
			if (this._configuration.DotlanButtonLocation == reset)
			{
				this._configuration.DotlanButtonLocation = this.View.DotlanButtonResetPlace(percent) ?? this._configuration.DotlanButtonLocation;
			}
		}

		// The two key boxes as the profile has them
		private void PushDotlanKeysToView()
		{
			this.View.DotlanSystemHotkey = this._configuration.StringToKey(this._configuration.DotlanSystemHotkey);
			this.View.DotlanClipboardHotkey = this._configuration.StringToKey(this._configuration.DotlanClipboardHotkey);
		}

		// MainForm.Show started the message loop (OnRunStarting): the press's logic, which opens nothing in a suite build. Internal for the
		// tests, which hand their own press first and answer the view's SetDotlanButton
		internal void StartDotlanButton(bool suiteBuild)
		{
			if (this.DotlanPress == null)
			{
				this.DotlanPress = new DotlanPress(suiteBuild, () => this._mediator.Send(new DotlanFrontSystem()), () => this.View.ReadIntelClipboard(),
					() => this._configuration.DotlanButtonPage, page => this.OpenLink(page.AbsoluteUri, "Dotlan page", drawn: true),MainFormPresenter.WriteDotlanLog,
					() => DateTime.UtcNow);
			}

			this._dotlanButtonLive = true;
			this.ShowDotlanButton();
		}

		// The view is told the feature's state and the hide box's apart: off, or on and not drawn (hidden, or kept off the screen for the
		// focus, as the intel button's)
		private void ShowDotlanButton()
		{
			if (this._dotlanButtonLive)
			{
				this.View.SetDotlanButton(this._configuration.DotlanButtonEnabled, this._configuration.DotlanButtonHidden || this.IntelButtonsHiddenForFocus,
					this._configuration.DotlanButtonLocation, this._configuration.DotlanButtonScalePercent);
			}
		}

		// The card's box, ticked by the player. While the game log features are refused a tick asks first; No unticks the box again and
		// saves nothing. The wizard's Dotlan box saves through SaveDotlanButtonEnabled and asks nothing
		private void EditDotlanButtonEnabled(bool on)
		{
			if (on && !this._configuration.DotlanButtonEnabled && !this.ConfirmGameLogFeaturesBack())
			{
				using (this.PushingToView())
				{
					this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
				}

				return;
			}

			this.SaveDotlanButtonEnabled(on);
		}

		// The box switches the whole feature: the button, and its two hotkeys with it (WantedDotlanHotkeys has none while it is off). Switched
		// on while it was never placed, and the page with its card is open, it goes onto the card's spawn slot (the B9; 05 D26)
		private async void SaveDotlanButtonEnabled(bool on)
		{
			this._configuration.DotlanButtonEnabled = on;
			if (on && (this._configuration.DotlanButtonLocation == IntelButtonPlacement.Unplaced))
			{
				this._configuration.DotlanButtonLocation = this.View.DotlanButtonResetPlace(this._configuration.DotlanButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			}

			this.ShowDotlanButton();
			this.SyncDotlanHotkeys();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The hide box: the window only. The feature, its hotkeys and its box stay as they are. Shown while the feature is on and the button was
		// never placed (switched on from Off to Hotkey only, where the card shows no slot, then to On), it goes onto the card's spawn slot, as
		// a switch from Off to On puts it there (SaveDotlanButtonEnabled)
		private async void SaveDotlanButtonHidden(bool hidden)
		{
			this._configuration.DotlanButtonHidden = hidden;
			if (!hidden && this._configuration.DotlanButtonEnabled && (this._configuration.DotlanButtonLocation == IntelButtonPlacement.Unplaced))
			{
				this._configuration.DotlanButtonLocation = this.View.DotlanButtonResetPlace(this._configuration.DotlanButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			}

			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveDotlanButtonPage(DotlanPage page)
		{
			this._configuration.DotlanButtonPage = page;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveDotlanButtonLocation(Point location)
		{
			this._configuration.DotlanButtonLocation = location;
			await this._mediator.Send(new SaveConfiguration());
		}

		// The shared bar's Reset positions while the card is On (the B9; 1263e): onto the card's spawn slot (05 D26), saved as a drag saves
		// where it ended; would the view have no place, the place of a button never placed
		private async void ResetDotlanButtonLocation()
		{
			this._configuration.DotlanButtonLocation = this.View.DotlanButtonResetPlace(this._configuration.DotlanButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// An action's key from its box: refused, with the old key pushed back, when another hotkey of the profile or a profile's switch key
		// has it, the reason shown as the line under the box (05 D44, DrawnRefusalOfKey); otherwise saved and registered with the profile's
		// other keys (RefreshAllHotkeys)
		private async void SaveDotlanHotkey(DotlanAction action, Keys hotkey)
		{
			HotkeyRefusal refusal = this.DrawnRefusalOfKey(hotkey);
			if (refusal != null)
			{
				this.View.ShowIntelHotkeyRefusal((action == DotlanAction.Clipboard) ? IntelHotkeyBox.CopiedName : IntelHotkeyBox.CurrentSystem, refusal);
				using (this.PushingToView())
				{
					this.PushDotlanKeysToView();
				}

				return;
			}

			string text = (hotkey == Keys.None) ? string.Empty : this._configuration.KeyToString(hotkey);
			if (action == DotlanAction.Clipboard)
			{
				this._configuration.DotlanClipboardHotkey = text;
			}
			else
			{
				this._configuration.DotlanSystemHotkey = text;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			using (this.PushingToView())
			{
				this.PushDotlanKeysToView();
			}
		}

		// The keys the profile gives the two actions, by action; an action with no key has none, and neither has one while the Dotlan button
		// is off, whatever its hide box says
		private Dictionary<DotlanAction, Keys> WantedDotlanHotkeys()
		{
			Dictionary<DotlanAction, Keys> wanted = new Dictionary<DotlanAction, Keys>();
			if (!this._configuration.DotlanButtonEnabled)
			{
				return wanted;
			}

			foreach ((DotlanAction action, string text) in MainFormPresenter.DotlanHotkeyTexts(this._configuration))
			{
				Keys hotkey = this._configuration.StringToKey(text);
				if (hotkey != Keys.None)
				{
					wanted[action] = hotkey;
				}
			}

			return wanted;
		}

		// Each action's key as the profile writes it, empty for none
		private static IEnumerable<(DotlanAction Action, string Text)> DotlanHotkeyTexts(IThumbnailConfiguration configuration)
		{
			yield return (DotlanAction.FrontSystem, configuration.DotlanSystemHotkey);
			yield return (DotlanAction.Clipboard, configuration.DotlanClipboardHotkey);
		}

		// Lets go the handlers of keys the profile no longer gives their action, before the manager registers the profile's other keys anew
		// (RefreshAllHotkeys), so a key an action gave up can be taken; the handlers of unchanged keys stay registered throughout
		private void ReleaseChangedDotlanHotkeys()
		{
			Dictionary<DotlanAction, Keys> wanted = this.WantedDotlanHotkeys();
			foreach (DotlanAction action in this._dotlanHotkeyHandlers.Keys.ToList())
			{
				if (!wanted.TryGetValue(action, out Keys hotkey) || (this._dotlanHotkeyHandlers[action].KeyCode != hotkey))
				{
					this._dotlanHotkeyHandlers[action].Dispose();
					this._dotlanHotkeyHandlers.Remove(action);
				}
			}
		}

		// Registers the two actions' keys from the profile, as the profile hotkeys are registered (SyncProfileHotkeys calls it: at the start
		// and whenever the profile's keys may have changed), as handlers of the presenter's own. A key that cannot be registered (another
		// hotkey of EVE-O has it, from a hand edit) is logged as a profile key is and left out until the next registration
		private void SyncDotlanHotkeys()
		{
			this.RegisterWantedDotlanHotkeys();
			this.PushIntelHotkeysHeld();
		}

		// The keys the profile wants for the actions registered, where they have none registered yet (SyncDotlanHotkeys)
		private void RegisterWantedDotlanHotkeys()
		{
			this.ReleaseChangedDotlanHotkeys();
			foreach (KeyValuePair<DotlanAction, Keys> entry in this.WantedDotlanHotkeys())
			{
				if (this._dotlanHotkeyHandlers.ContainsKey(entry.Key))
				{
					continue;
				}

				DotlanAction action = entry.Key;
				string name = "dotlan " + action;
				HotkeyHandler handler = new HotkeyHandler(entry.Value) { Name = name };
				handler.Pressed += (sender, e) =>
				{
					this.OnDotlanHotkeyPressed(action);
					e.Handled = true;
				};

				if (!handler.Register())
				{
					HotkeyHold.LogNotRegistered(this._configuration.KeyToString(entry.Value), name, MainFormPresenter.ProfileHotkeyRefusal(entry.Value, HotkeyHandler.HolderOf(entry.Value)?.Name));
					handler.Dispose();
					continue;
				}

				this._dotlanHotkeyHandlers[action] = handler;
			}
		}

		private void UnregisterDotlanHotkeys()
		{
			foreach (HotkeyHandler handler in this._dotlanHotkeyHandlers.Values)
			{
				handler.Dispose();
			}

			this._dotlanHotkeyHandlers.Clear();
		}

		// A click on the button runs the front system's action, a click with Ctrl held the clipboard's (the 05 mock-up's fixed press,
		// Click = Current system, Ctrl+Click = Copied system)
		private async void OnDotlanButtonPressed(bool ctrl)
		{
			await this.RunDotlanAction(ctrl ? DotlanAction.Clipboard : DotlanAction.FrontSystem);
		}

		// An action's hotkey runs that action
		private async void OnDotlanHotkeyPressed(DotlanAction action)
		{
			await this.RunDotlanAction(action);
		}

		// One activation of an action, by a click or a hotkey: the press, which writes its outcome to the cycle log (nothing shows on the
		// button). Nothing before the message loop runs. Internal for the tests, which cannot press a registered hotkey
		internal async Task RunDotlanAction(DotlanAction action)
		{
			if (this.DotlanPress == null)
			{
				return;
			}

			await this.DotlanPress.Press(action);
		}

		// The page and the outcome of a press, into the cycle log (written only in debug mode)
		private static void WriteDotlanLog(string line)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",dotlan," + CycleLog.Quote(line));
		}
	}
}
