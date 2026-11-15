using System;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Presenters
{
	// the Dotlan button, beside the intel button and from the same window code. Its card's box, page and position reset save the profile;
	// its window is shown only once EVE-O's message loop runs (OnRunStarting), so no test shows it and none reaches the network. A press
	// asks which system the client last in front is in (DotlanFrontSystem: the name its preview's label shows), opens Dotlan for it on the
	// page the profile names (DotlanPress), or shows one line by the button saying why nothing opened. It never reads the clipboard. A
	// build for the test suite shows the button when it is on but opens and sends nothing
	public partial class MainFormPresenter
	{
		// The press's logic, made at the start of the message loop (test seam: a test hands one on a stub handler)
		internal DotlanPress DotlanPress { get; set; }

		// The message loop runs: the window may be shown
		private bool _dotlanButtonLive;

		private void InitDotlanButton()
		{
			this.View.DotlanButtonEnabledChanged = this.UserEdit<bool>(this.SaveDotlanButtonEnabled);
			this.View.DotlanButtonPageChanged = this.UserEdit<DotlanPage>(this.SaveDotlanButtonPage);
			this.View.DotlanButtonPositionResetRequested = this.UserEdit(this.ResetDotlanButtonLocation);
			this.View.DotlanButtonMoved = this.UserEdit<Point>(this.SaveDotlanButtonLocation);
			this.View.DotlanButtonPressed = this.OnDotlanButtonPressed;
			using (this.PushingToView())
			{
				this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
				this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
			}
		}

		// Each load of a profile: its box and page, and its window shown or hidden
		private void PushDotlanButtonToView()
		{
			this.View.DotlanButtonEnabled = this._configuration.DotlanButtonEnabled;
			this.View.DotlanButtonPage = this._configuration.DotlanButtonPage;
			this.ShowDotlanButton();
		}

		// MainForm.Show started the message loop (OnRunStarting): the press's logic, without a client to send with in a suite build
		private void StartDotlanButton(bool suiteBuild)
		{
			if (this.DotlanPress == null)
			{
				this.DotlanPress = new DotlanPress(suiteBuild ? null : new IntelHttpClient(), () => this._mediator.Send(new DotlanFrontSystem()),
					() => this._configuration.DotlanButtonPage, page => this.OpenLink(page.AbsoluteUri, "Dotlan page"), MainFormPresenter.WriteDotlanLog,
					() => DateTime.UtcNow);
			}

			this._dotlanButtonLive = true;
			this.ShowDotlanButton();
		}

		private void ShowDotlanButton()
		{
			if (this._dotlanButtonLive)
			{
				this.View.SetDotlanButton(this._configuration.DotlanButtonEnabled, this._configuration.DotlanButtonLocation);
			}
		}

		private async void SaveDotlanButtonEnabled(bool on)
		{
			this._configuration.DotlanButtonEnabled = on;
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

		private async void OnDotlanButtonPressed()
		{
			if (this.DotlanPress == null)
			{
				return;
			}

			DotlanOutcome outcome = await this.DotlanPress.Press();
			this.View.ShowDotlanMessage(outcome);
		}

		// The page and the outcome of a press, into the cycle log (written only in debug mode)
		private static void WriteDotlanLog(string line)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",dotlan," + CycleLog.Quote(line));
		}
	}
}
