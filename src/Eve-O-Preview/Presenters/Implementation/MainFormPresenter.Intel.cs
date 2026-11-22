using System;
using System.Drawing;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// the intel button. Its card's box and position reset save the profile; its window is shown only once EVE-O's message loop runs
	// (OnRunStarting, which no test reaches), so no test shows it and none reaches the network. A press reads the clipboard once
	// (IntelPress), sends it to the one site of its route and opens the page that comes back, or shows one line by the button saying why
	// nothing opened. A build for the test suite shows the button when it is on but never sends anything
	public partial class MainFormPresenter
	{
		// The press's logic, made at the start of the message loop (test seam: a test hands one on a stub handler)
		internal IntelPress IntelPress { get; set; }

		// The message loop runs: the window may be shown
		private bool _intelButtonLive;

		private void InitIntelButton()
		{
			this.View.IntelButtonEnabledChanged = this.UserEdit<bool>(this.SaveIntelButtonEnabled);
			this.View.IntelButtonPositionResetRequested = this.UserEdit(this.ResetIntelButtonLocation);
			this.View.IntelButtonMoved = this.UserEdit<Point>(this.SaveIntelButtonLocation);
			this.View.IntelButtonPressed = this.OnIntelButtonPressed;
			using (this.PushingToView())
			{
				this.View.IntelButtonEnabled = this._configuration.IntelButtonEnabled;
			}
		}

		// Each load of a profile: its box, and its window shown or hidden
		private void PushIntelButtonToView()
		{
			this.View.IntelButtonEnabled = this._configuration.IntelButtonEnabled;
			this.ShowIntelButton();
		}

		// MainForm.Show started the message loop (OnRunStarting): the press's logic, without a client to send with in a suite build
		private void StartIntelButton(bool suiteBuild)
		{
			if (this.IntelPress == null)
			{
				this.IntelPress = new IntelPress(suiteBuild ? null : new IntelHttpClient(), () => this.View.ReadIntelClipboard(),
					page => this.OpenLink(page.AbsoluteUri, "intel page"), MainFormPresenter.WriteIntelLog, () => DateTime.UtcNow);
			}

			this._intelButtonLive = true;
			this.ShowIntelButton();
		}

		private void ShowIntelButton()
		{
			if (this._intelButtonLive)
			{
				this.View.SetIntelButton(this._configuration.IntelButtonEnabled, this._configuration.IntelButtonLocation);
			}
		}

		private async void SaveIntelButtonEnabled(bool on)
		{
			this._configuration.IntelButtonEnabled = on;
			this.ShowIntelButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveIntelButtonLocation(Point location)
		{
			this._configuration.IntelButtonLocation = location;
			await this._mediator.Send(new SaveConfiguration());
		}

		// The card's "Reset its position": the place of a button never placed, the top of the main monitor
		private async void ResetIntelButtonLocation()
		{
			this._configuration.IntelButtonLocation = IntelButtonPlacement.Unplaced;
			this.ShowIntelButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void OnIntelButtonPressed()
		{
			if (this.IntelPress == null)
			{
				return;
			}

			IntelOutcome outcome = await this.IntelPress.Press();
			this.View.ShowIntelMessage(outcome);
			this.View.GlowIntelButton(MainFormPresenter.GlowOf(outcome));
		}

		// What a press shows on the button: green when the page opened; nothing for a press that did nothing (within the floor of the last,
		// or a build for the test suite, which never sends); red for every other, where the player asked and nothing opened, and the line by
		// the button says why
		internal static ButtonGlow GlowOf(IntelOutcome outcome)
		{
			switch (outcome.Kind)
			{
				case IntelOutcomeKind.Opened:
					return ButtonGlow.Success;
				case IntelOutcomeKind.Ignored:
				case IntelOutcomeKind.Unavailable:
					return ButtonGlow.None;
				default:
					return ButtonGlow.Refusal;
			}
		}

		// The route, the line count and the outcome of a press, into the cycle log (written only in debug mode): never the paste
		private static void WriteIntelLog(string line)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",intel," + CycleLog.Quote(line));
		}
	}
}
