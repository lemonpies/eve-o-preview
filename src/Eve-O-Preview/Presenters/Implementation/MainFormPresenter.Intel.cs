using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// the intel button. Its card's box and position reset save the profile; its window is shown only once EVE-O's message loop runs
	// (OnRunStarting, which no test reaches), so no test shows it and none reaches the network. A press reads the clipboard once
	// (IntelPress) and opens zkillboard's search page for a single line, or sends a local list or a d-scan to the one site of its route
	// and opens the page that comes back; a press that opens nothing shows nothing
	// (the button has no text and no glow). A build for the test suite shows the button when it is on but never sends anything. its hide
	// box takes the window away and leaves the feature on; its paste hotkey is a press exactly as a click is (RunIntelPress). Reset
	// position, and switching the button on while it was never placed, put it on its card's spawn slot (05 D13, D26) and save that place
	// as a drag does
	public partial class MainFormPresenter
	{
		// The press's logic, made at the start of the message loop (test seam: a test hands one on a stub handler)
		internal IntelPress IntelPress { get; set; }

		// The message loop runs: the window may be shown
		private bool _intelButtonLive;

		// The paste hotkey's registered handler, or null while the feature is off or has no key (SyncIntelHotkey)
		private HotkeyHandler _intelHotkeyHandler;

		// Test seam: the paste hotkey's handler as registered, or null
		internal HotkeyHandler IntelHotkeyHandler => this._intelHotkeyHandler;

		private void InitIntelButton()
		{
			this.View.IntelButtonEnabledChanged = this.UserEdit<bool>(this.SaveIntelButtonEnabled);
			this.View.IntelButtonHiddenChanged = this.UserEdit<bool>(this.SaveIntelButtonHidden);
			this.View.IntelClipboardHotkeyChanged = this.UserEdit<Keys>(this.SaveIntelHotkey);
			this.View.IntelButtonScalePercentChanged = this.UserEdit<int>(this.SaveIntelButtonScale);
			this.View.IntelButtonPositionResetRequested = this.UserEdit(this.ResetIntelButtonLocation);
			this.View.IntelButtonMoved = this.UserEdit<Point>(this.SaveIntelButtonLocation);
			this.View.IntelButtonPressed = this.OnIntelButtonPressed;
			using (this.PushingToView())
			{
				this.PushIntelBoxesToView();
			}
		}

		// Each load of a profile: its boxes and its key, and its window shown or hidden
		private void PushIntelButtonToView()
		{
			this.PushIntelBoxesToView();
			this.ShowIntelButton();
		}

		private void PushIntelBoxesToView()
		{
			this.View.IntelButtonEnabled = this._configuration.IntelButtonEnabled;
			this.View.IntelButtonHidden = this._configuration.IntelButtonHidden;
			this.View.IntelClipboardHotkey = this._configuration.StringToKey(this._configuration.IntelClipboardHotkey);
			this.PushIntelButtonScaleToView();
		}

		// The Intel card's Button size slider, which shows the intel button's size
		private void PushIntelButtonScaleToView()
		{
			this.View.IntelButtonScalePercent = this._configuration.IntelButtonScalePercent;
		}

		// MainForm.Show started the message loop (OnRunStarting): the press's logic, without a client to send with in a suite build.
		// Internal for the tests, which hand their own press first and answer the view's SetIntelButton
		internal void StartIntelButton(bool suiteBuild)
		{
			if (this.IntelPress == null)
			{
				this.IntelPress = new IntelPress(suiteBuild ? null : new IntelHttpClient(), () => this.View.ReadIntelClipboard(),
					page => this.OpenLink(page.AbsoluteUri, "intel page", drawn: true), MainFormPresenter.WriteIntelLog, () => DateTime.UtcNow);
			}

			this._intelButtonLive = true;
			this.ShowIntelButton();
		}

		// The view is told the feature's state and the hide box's apart: off, or on and not drawn (hidden, or kept off the screen while
		// neither an EVE client nor EVE-O has the focus: MainFormPresenter.IntelFocus.cs)
		private void ShowIntelButton()
		{
			if (this._intelButtonLive)
			{
				this.PushIntelButtonScaleToView();
				this.View.SetIntelButton(this._configuration.IntelButtonEnabled, this._configuration.IntelButtonHidden || this.IntelButtonsHiddenForFocus,
					this._configuration.IntelButtonLocation, this._configuration.IntelButtonScalePercent);
			}
		}

		// The box switches the whole feature: the button, and its hotkey with it (SyncIntelHotkey registers it only while the feature is on).
		// Switched on while it was never placed, and the page with its card is open, it goes onto the card's spawn slot (the B9; 05 D13)
		private async void SaveIntelButtonEnabled(bool on)
		{
			this._configuration.IntelButtonEnabled = on;
			if (on && (this._configuration.IntelButtonLocation == IntelButtonPlacement.Unplaced))
			{
				this._configuration.IntelButtonLocation = this.View.IntelButtonResetPlace(this._configuration.IntelButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			}

			this.ShowIntelButton();
			this.SyncIntelHotkey();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The hide box: the window only. The feature, its hotkey and its box stay as they are. Shown while the feature is on and the button was
		// never placed (switched on from Off to Hotkey only, where the card shows no slot, then to On), it goes onto the card's spawn slot, as
		// a switch from Off to On puts it there (SaveIntelButtonEnabled)
		private async void SaveIntelButtonHidden(bool hidden)
		{
			this._configuration.IntelButtonHidden = hidden;
			if (!hidden && this._configuration.IntelButtonEnabled && (this._configuration.IntelButtonLocation == IntelButtonPlacement.Unplaced))
			{
				this._configuration.IntelButtonLocation = this.View.IntelButtonResetPlace(this._configuration.IntelButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			}

			this.ShowIntelButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The Intel card's Button size slider (05 D17): the intel button's size, its window sized and placed again at once, keeping its saved
		// top-left. A button standing where Reset position puts it stays there, at its new size (on the spawn slot, the drawn 26 px whatever
		// the size)
		private void SaveIntelButtonScale(int percent)
		{
			if (this._configuration.IntelButtonScalePercent == percent)
			{
				return;
			}

			// The Dotlan button keeps its own size (05 D17, D28): a profile that never sized it follows the intel button's
			// (ThumbnailConfiguration.DotlanButtonScalePercent), so its size is fixed first
			this._configuration.DotlanButtonScalePercent = this._configuration.DotlanButtonScalePercent;
			this.ScaleIntelButton(percent);
			this.ShowIntelButton();
			this.ScheduleCoalescedConfigurationSave();
		}

		// The intel button's size, and its place where it stood where Reset position puts it at its old size
		private void ScaleIntelButton(int percent)
		{
			Point? reset = this.View.IntelButtonResetPlace(this._configuration.IntelButtonScalePercent);
			this._configuration.IntelButtonScalePercent = percent;
			if (this._configuration.IntelButtonLocation == reset)
			{
				this._configuration.IntelButtonLocation = this.View.IntelButtonResetPlace(percent) ?? this._configuration.IntelButtonLocation;
			}
		}

		private async void SaveIntelButtonLocation(Point location)
		{
			this._configuration.IntelButtonLocation = location;
			await this._mediator.Send(new SaveConfiguration());
		}

		// The shared bar's Reset positions while the card is On (the B9; 1263e): onto the card's spawn slot (05 D13), saved as a drag saves
		// where it ended. The button is on the open page, so the view has the place; would it not, the place of a button never placed
		private async void ResetIntelButtonLocation()
		{
			this._configuration.IntelButtonLocation = this.View.IntelButtonResetPlace(this._configuration.IntelButtonScalePercent) ?? IntelButtonPlacement.Unplaced;
			this.ShowIntelButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// A click on the button, and its paste hotkey: the same press
		private async void OnIntelButtonPressed()
		{
			await this.RunIntelPress();
		}

		// One activation, by a click or the hotkey: the press, which writes its outcome to the cycle log (nothing shows on the button).
		// Nothing before the message loop runs
		private async Task RunIntelPress()
		{
			if (this.IntelPress == null)
			{
				return;
			}

			await this.IntelPress.Press();
		}

		// The hotkey's box, as the Dotlan keys' boxes are: refused, with the old key pushed back, when another hotkey of the profile or a
		// profile's switch key has it, the reason shown as the line under the box (05 D44, DrawnRefusalOfKey); otherwise saved and
		// registered with the profile's other keys (RefreshAllHotkeys). The key the box has already changes nothing
		private async void SaveIntelHotkey(Keys hotkey)
		{
			if (hotkey == this._configuration.StringToKey(this._configuration.IntelClipboardHotkey))
			{
				return;
			}

			HotkeyRefusal refusal = this.DrawnRefusalOfKey(hotkey);
			if (refusal != null)
			{
				this.View.ShowIntelHotkeyRefusal(IntelHotkeyBox.Paste, refusal);
				using (this.PushingToView())
				{
					this.View.IntelClipboardHotkey = this._configuration.StringToKey(this._configuration.IntelClipboardHotkey);
				}

				return;
			}

			this._configuration.IntelClipboardHotkey = (hotkey == Keys.None) ? string.Empty : this._configuration.KeyToString(hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			using (this.PushingToView())
			{
				this.View.IntelClipboardHotkey = this._configuration.StringToKey(this._configuration.IntelClipboardHotkey);
			}
		}

		// The key the profile gives the paste, or None: none while the intel button is off, whatever its hide box says
		private Keys WantedIntelHotkey()
		{
			return this._configuration.IntelButtonEnabled ? this._configuration.StringToKey(this._configuration.IntelClipboardHotkey) : Keys.None;
		}

		// Lets the handler go when the profile no longer wants its key, before the manager registers the profile's other keys anew
		// (RefreshAllHotkeys), so a key the paste gave up can be taken; an unchanged key stays registered throughout
		private void ReleaseChangedIntelHotkey()
		{
			if ((this._intelHotkeyHandler != null) && (this._intelHotkeyHandler.KeyCode != this.WantedIntelHotkey()))
			{
				this._intelHotkeyHandler.Dispose();
				this._intelHotkeyHandler = null;
			}
		}

		// Registers the paste's key as the Dotlan keys are (SyncProfileHotkeys calls it, and the enable box): a handler of the presenter's
		// own, whose press is a click's (OnIntelButtonPressed). A key that cannot be registered is logged as a profile key is and left out
		// until the next registration
		private void SyncIntelHotkey()
		{
			this.RegisterWantedIntelHotkey();
			this.PushIntelHotkeysHeld();
		}

		// The key the profile wants for the paste registered, where it has none registered yet (SyncIntelHotkey)
		private void RegisterWantedIntelHotkey()
		{
			this.ReleaseChangedIntelHotkey();
			Keys hotkey = this.WantedIntelHotkey();
			if ((hotkey == Keys.None) || (this._intelHotkeyHandler != null))
			{
				return;
			}

			const string name = "intel paste";
			HotkeyHandler handler = new HotkeyHandler(hotkey) { Name = name };
			handler.Pressed += (sender, e) =>
			{
				this.OnIntelButtonPressed();
				e.Handled = true;
			};

			if (!handler.Register())
			{
				HotkeyHold.LogNotRegistered(this._configuration.KeyToString(hotkey), name, MainFormPresenter.ProfileHotkeyRefusal(hotkey, HotkeyHandler.HolderOf(hotkey)?.Name));
				handler.Dispose();
				return;
			}

			this._intelHotkeyHandler = handler;
		}

		private void UnregisterIntelHotkey()
		{
			this._intelHotkeyHandler?.Dispose();
			this._intelHotkeyHandler = null;
		}

		// The route, the line count and the outcome of a press, into the cycle log (written only in debug mode): never the paste
		private static void WriteIntelLog(string line)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",intel," + CycleLog.Quote(line));
		}
	}
}
