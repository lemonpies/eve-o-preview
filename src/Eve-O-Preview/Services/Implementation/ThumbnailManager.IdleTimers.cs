using System;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The two 25 ms timers, the stack timer here and HotkeyHold's check, are stopped while no window is previewed:
	// 80 wake-ups a second with no client open did nothing. Each starts again the moment a preview appears (AddClientView, ResumeVanished);
	// the refresh stops them once the last preview went and nothing they look after waits any more.
	// The mouse-release poller pauses too, with no EVE client open and the settings window off screen (SyncMouseReleaseGate)
	sealed partial class ThumbnailManager
	{
		// Between Start and Stop; and whether the stack timer runs now
		private bool _idleTimersRunning;
		private bool _stackTimerTicking;

		// The stack timer runs while a window is previewed, or while what its tick looks after still waits: a key or a pick waiting for the
		// mouse's release, a switch whose activation the client hasn't carried out, a minimize EVE-O posted or stopped waiting for, a
		// prewarmed client's restore being judged, a refused switch still in flight. HotkeyHold is told whether a window is previewed
		// (its own rules: PreviewsShown)
		private void SyncIdleTimers()
		{
			bool previews = this._thumbnailViews.Count > 0;
			bool waiting = this._isWaitingForMouseRelease || this._activationPending.IsPending
				|| (this._lateMinimizes.Count > 0) || (this._postedMinimizes.Count > 0) || this._prewarmSteal.IsJudging || this.RefusalFollowed;
			this.SyncMouseReleaseGate(waiting);
			bool needed = this._idleTimersRunning && (previews || waiting);
			if (needed != this._stackTimerTicking)
			{
				this._stackTimerTicking = needed;
				if (needed)
				{
					this._stackTimer.Start();
				}
				else
				{
					this._stackTimer.Stop();
				}
			}

			this._hotkeyHold.PreviewsShown(previews);
		}

		// The mouse-release poller and its 1 ms timer period are for switching clients; the settings window's timers use the
		// period too. A client that appears resumes them at once, the settings window at the next refresh
		private void SyncMouseReleaseGate(bool waiting)
		{
			if (!this._idleTimersRunning)
			{
				return;
			}

			bool clients = (this._vanishedViews.Count > 0) || this._thumbnailViews.Keys.Any(handle => !this._otherProgramWindows.Contains(handle));
			if (clients || waiting || this.IsSettingsWindowShown())
			{
				this._mouseReleaseGate.Resume();
			}
			else
			{
				this._mouseReleaseGate.Pause();
			}
		}

		// Test seam: whether the settings window is on screen (shown and not minimized)
		internal Func<bool> IsSettingsWindowShown { get; set; } = ThumbnailManager.IsMainFormOnScreen;

		private static bool IsMainFormOnScreen()
		{
			foreach (Form form in Application.OpenForms)
			{
				if ((form is MainForm) && form.Visible && (form.WindowState != FormWindowState.Minimized))
				{
					return true;
				}
			}

			return false;
		}

		// A refused switch still in flight (_refusedTarget: ThumbnailManager.Refusal.cs); none in the Linux build
#if !LINUX
		private bool RefusalFollowed => this._refusedTarget != System.IntPtr.Zero;
#else
		private bool RefusalFollowed => false;
#endif

		// Start: keep the stack timer ticking until the first refresh sees whether any client is open, so startup timing is unchanged
		// while an idle session with 0 clients stops both 25 ms timers on the very first refresh tick
		private void StartIdleTimers()
		{
			this._idleTimersRunning = true;
			if (!this._stackTimerTicking)
			{
				this._stackTimerTicking = true;
				this._stackTimer.Start();
			}
		}

		// Stop: both timers stop, whatever is previewed
		private void StopIdleTimers()
		{
			this._idleTimersRunning = false;
			this.SyncIdleTimers();
		}
	}
}
