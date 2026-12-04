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
	// the Dotlan button, beside the intel button and from the same window code. Its card's box, page, actions, keys and position reset save
	// the profile; its window is shown only once EVE-O's message loop runs (OnRunStarting), so no test shows it and none reaches the
	// network. The button has two actions: a click runs the main one, and each has a hotkey of its own, an activation exactly as a click is.
	// The front system's action asks which system the client last in front is in (DotlanFrontSystem: the name its preview's label shows);
	// the clipboard's reads the clipboard once, through the view's one read (ReadIntelClipboard), and keeps nothing. Either opens Dotlan on
	// the page the profile names (DotlanPress), or shows one line by the button saying why nothing opened. A build for the test suite shows
	// the button when it is on but opens and sends nothing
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
			this.View.DotlanMainActionChanged = this.UserEdit<DotlanAction>(this.SaveDotlanMainAction);
			this.View.DotlanSideActionChanged = this.UserEdit<DotlanAction>(this.SaveDotlanSideAction);
			this.View.DotlanSystemHotkeyChanged = this.UserEdit<Keys>(hotkey => this.SaveDotlanHotkey(DotlanAction.FrontSystem, hotkey));
			this.View.DotlanClipboardHotkeyChanged = this.UserEdit<Keys>(hotkey => this.SaveDotlanHotkey(DotlanAction.Clipboard, hotkey));
			using (this.PushingToView())
			{
				this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
				this.View.DotlanButtonHidden = this._configuration.DotlanButtonHidden;
				this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
				this.PushDotlanActionsToView();
			}
		}

		// Each load of a profile: its boxes, page, actions and keys, and its window shown or hidden
		private void PushDotlanButtonToView()
		{
			this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
			this.View.DotlanButtonHidden = this._configuration.DotlanButtonHidden;
			this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
			this.PushDotlanActionsToView();
			this.ShowDotlanButton();
		}

		// The two action boxes and the two key boxes as the profile has them
		private void PushDotlanActionsToView()
		{
			this.View.DotlanMainAction = this._configuration.DotlanMainAction;
			this.View.DotlanSideAction = this._configuration.DotlanSideAction;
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
					() => this._configuration.DotlanButtonPage, page => this.OpenLink(page.AbsoluteUri, "Dotlan page"), MainFormPresenter.WriteDotlanLog,
					() => DateTime.UtcNow);
			}

			this._dotlanButtonLive = true;
			this.ShowDotlanButton();
		}

		// The view is told the feature's state and the hide box's apart: off, or on and not drawn
		private void ShowDotlanButton()
		{
			if (this._dotlanButtonLive)
			{
				this.PushIntelButtonScaleToView();
				this.View.SetDotlanButton(this._configuration.DotlanButtonEnabled, this._configuration.DotlanButtonHidden, this._configuration.DotlanButtonLocation);
			}
		}

		// The card's box, ticked by the player. While the game log features are refused a tick asks first; No unticks the box again and
		// saves nothing. The wizard's Dotlan box saves through SaveDotlanButtonEnabled and asks nothing
		private void EditDotlanButtonEnabled(bool on)
		{
			if (on && !this._configuration.DotlanButtonEnabled && !this.ConfirmGameLogFeaturesBack(GameLogFeatureDoor.Dotlan))
			{
				using (this.PushingToView())
				{
					this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
				}

				return;
			}

			this.SaveDotlanButtonEnabled(on);
		}

		// The box switches the whole feature: the button, and its two hotkeys with it (WantedDotlanHotkeys has none while it is off)
		private async void SaveDotlanButtonEnabled(bool on)
		{
			this._configuration.DotlanButtonEnabled = on;
			this.ShowDotlanButton();
			this.SyncDotlanHotkeys();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The hide box: the window only. The feature, its hotkeys and its box stay as they are
		private async void SaveDotlanButtonHidden(bool hidden)
		{
			this._configuration.DotlanButtonHidden = hidden;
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

		// The card's "Reset its position": the place of a button never placed, by the top of the main monitor
		private async void ResetDotlanButtonLocation()
		{
			this._configuration.DotlanButtonLocation = IntelButtonPlacement.Unplaced;
			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The main action, or the side one: the other is made the opposite, so the two boxes always name both actions once (the
		// Decision 19: which action is the main one is a setting the player swaps). The button's hint names the main action
		private async void SaveDotlanMainAction(DotlanAction action)
		{
			this._configuration.DotlanMainAction = action;
			this._configuration.DotlanSideAction = MainFormPresenter.OtherDotlanAction(action);
			await this.SaveDotlanActions();
		}

		private async void SaveDotlanSideAction(DotlanAction action)
		{
			this._configuration.DotlanSideAction = action;
			this._configuration.DotlanMainAction = MainFormPresenter.OtherDotlanAction(action);
			await this.SaveDotlanActions();
		}

		private async Task SaveDotlanActions()
		{
			using (this.PushingToView())
			{
				this.PushDotlanActionsToView();
			}

			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		internal static DotlanAction OtherDotlanAction(DotlanAction action)
		{
			return (action == DotlanAction.Clipboard) ? DotlanAction.FrontSystem : DotlanAction.Clipboard;
		}

		// An action's key from its box: refused, with the old key pushed back, when another hotkey of the profile or a profile's switch key
		// has it (RefusalOfKey, as every key box is refused); otherwise saved and registered with the profile's other keys (RefreshAllHotkeys)
		private async void SaveDotlanHotkey(DotlanAction action, Keys hotkey)
		{
			string holder = this.RefusalOfKey(null, null, hotkey);
			if (holder != null)
			{
				this.View.ShowMessage(holder);
				using (this.PushingToView())
				{
					this.PushDotlanActionsToView();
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
				this.PushDotlanActionsToView();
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

		// A click on the button runs the main action only
		private async void OnDotlanButtonPressed()
		{
			await this.RunDotlanAction(this._configuration.DotlanMainAction);
		}

		// An action's hotkey runs that action, main or side
		private async void OnDotlanHotkeyPressed(DotlanAction action)
		{
			await this.RunDotlanAction(action);
		}

		// One activation of an action, by a click or a hotkey: the press, its line by the button and its glow. Nothing before the message
		// loop runs. Internal for the tests, which cannot press a registered hotkey
		internal async Task RunDotlanAction(DotlanAction action)
		{
			if (this.DotlanPress == null)
			{
				return;
			}

			DotlanOutcome outcome = await this.DotlanPress.Press(action);
			this.View.ShowDotlanMessage(outcome);
			this.View.GlowDotlanButton(MainFormPresenter.GlowOf(outcome));
		}

		// What a press shows on the button: green when the page opened; nothing for a press that did nothing (within the floor of the last,
		// or a build for the test suite, which opens nothing); red for every other, where the player asked and nothing opened (no system
		// known, one not in the table, an address off Dotlan), and the line by the button says why
		internal static ButtonGlow GlowOf(DotlanOutcome outcome)
		{
			switch (outcome.Kind)
			{
				case DotlanOutcomeKind.Opened:
					return ButtonGlow.Success;
				case DotlanOutcomeKind.Ignored:
				case DotlanOutcomeKind.Unavailable:
					return ButtonGlow.None;
				default:
					return ButtonGlow.Refusal;
			}
		}

		// The page and the outcome of a press, into the cycle log (written only in debug mode)
		private static void WriteDotlanLog(string line)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",dotlan," + CycleLog.Quote(line));
		}
	}
}
