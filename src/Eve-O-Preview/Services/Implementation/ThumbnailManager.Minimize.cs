using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Client minimizing, lazy minimize retry, minimize waiting, restore behind pending minimize and transitions flag
	sealed partial class ThumbnailManager
	{
		// retry: the round the lazy minimize's retry runs (see LazyMinimizeRetry), not a thumbnail refresh's
		private void MinimizeRequiredClients(bool retry = false)
		{
			IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();
			// Unminimize next in cycle: not while the last switch's foreground handover is going on (see PrewarmHandover).
			// Nor while no window is in front: the last switch's foreground is still on its way (a busy client takes its
			// activation late), and a client minimized now can be activated by Windows for a moment as it goes (r028: the
			// client just left, 0.3 ms before its own minimize). The clients stay marked and are minimized on a later round:
			// with Use Lazy Minimize on, or off with the prewarm on, a retry shortly after (see LazyMinimizeRetry), else the
			// next refresh
			bool handover = this.PrewarmEnabled && this._prewarmHandover.InProgress(foregroundWindowHandle, this._activeClient.Handle, this._clock.UtcNow);
			this._prewarmLazyMinimizeDeferred = handover || (foregroundWindowHandle == IntPtr.Zero);
			if (this._prewarmLazyMinimizeDeferred)
			{
				this.RetryLazyMinimize(retry, handover ? "handover" : "no_foreground");
				return;
			}
			this.CancelLazyMinimizeRetry();
			this._lazyMinimizeWaitLogged = (false, false);
			var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) && !this._otherProgramWindows.Contains(o.Key));
			foreach (var entry in views)
			{
				IThumbnailView view = entry.Value;
				if (view == null) continue;
				if (!view.IsMinimizeIfRequired()) continue;
				if (!this._configuration.MinimizeInactiveClients)
				{
					// Marked before the setting went off (a profile switch while its minimize waited): left up, as a client kept
					// by the prewarm then is (see DropPrewarm)
					view.SetToMinimize(false);
					continue;
				}
				if (this.IsKeptByPrewarm(view.Id))
				{
					// Prewarmed, or in its grace period: minimized again by the prewarm itself, if at all
					view.SetToMinimize(false);
					continue;
				}
				bool wasMinimized = this._windowManager.IsWindowMinimized(view.Id);
				this._windowManager.MinimizeWindowNoActivate(view.Id, this._configuration.EffectiveWindowsAnimationStyle);
				this._postedMinimizes.Sent(view.Id, this._clock.UtcNow, wasMinimized, buttonsUpAtAsk: ThumbnailManager.ClickButtonsUp());
				// Queued after Minimize all's (MinimizeSupersededUp's lazy and handover minimizes among them): a follow of the client
				// queues its restore behind this one (see _minimizeAllPosted)
				this._minimizeAllPosted.Remove(view.Id);
				this._mouseReleaseGate.WatchActivationInput = true;
				view.SetToMinimize(false);
				if (this.MinimizesAfterHandover)
				{
					this.WritePrewarmLog(view.Title, "minimize", "after handover", "since_switch_ms=" + (int)(this._clock.UtcNow - this._prewarmSwitchAt).TotalMilliseconds);
				}
				else if (retry)
				{
					DateTime now = this._clock.UtcNow;
					this.WritePrewarmLog(view.Title, "minimize", "lazy retry",
						"since_wait_ms=" + this._lazyMinimizeRetry.SinceFirstWaitMs(now) + " tries=" + this._lazyMinimizeRetry.Tries);
				}
				else
				{
					this.WritePrewarmLog(view.Title, "minimize", "refresh", "was_minimized=" + (wasMinimized ? "1" : "0"));
				}
			}
		}

		// Use Lazy Minimize off with the prewarm on: the client a switch leaves, and a client whose minimize waited until it was
		// up (see MinimizeSupersededUp), are minimized by these rounds, not at once. Posted during the foreground handover, the
		// minimize often left such a client its thread's active window, which the prewarm skips (see PrewarmStealGuard): the
		// lab's prewarm-press-nolazy-on, hits per switch 0.889 down to about 0.57
		private bool MinimizesAfterHandover => !this._configuration.UseLazyMinimize && this.PrewarmEnabled;

		// The client left, or a superseded client seen up, with MinimizesAfterHandover: marked as for the lazy minimize, so a
		// switch back to it or the prewarm keeping it clears the mark. The first round runs at most RETRY_MS after this call (at
		// the switch for the client left, at the look that saw it up for a superseded client), without waiting for a refresh,
		// and nothing here waits for the client
		private void MinimizeAfterHandover(IThumbnailView view)
		{
			view.SetToMinimize(true);
			this.RetryLazyMinimize(false, null);
		}

		// A lazy minimize round waited (retry: the retry's own round): run again RETRY_MS later while a client is marked,
		// with Use Lazy Minimize on, or off with the prewarm on (see LazyMinimizeRetry). With it off and the prewarm off, the
		// next refresh as before. MinimizesAfterHandover: past RETRY_FOR_MS the retries start over until the handover is over
		// for certain (PrewarmHandover.MAX_MS), so a client left for one in its first frame waits for no refresh after it.
		// why: what the round waited for (no_foreground, handover; null: no round waited, a client was just marked): logged
		// once when a round first waits, and once when the retries give up and the next refresh is left to do it; each once until
		// a round runs (_lazyMinimizeWaitLogged)
		private void RetryLazyMinimize(bool retry, string why)
		{
			bool afterHandover = this.MinimizesAfterHandover;
			if ((!this._configuration.UseLazyMinimize && !afterHandover) || !this._thumbnailViews.Values.Any(view => (view != null) && view.IsMinimizeIfRequired()))
			{
				this.CancelLazyMinimizeRetry();
				return;
			}

			DateTime now = this._clock.UtcNow;
			bool wasArmed = this._lazyMinimizeRetry.Armed;
			if (this._lazyMinimizeRetry.Waited(now, retry).HasValue
				|| (afterHandover && ((now - this._prewarmSwitchAt).TotalMilliseconds < PrewarmHandover.MAX_MS) && this._lazyMinimizeRetry.Waited(now, false).HasValue))
			{
				if (!retry && !wasArmed && (why != null) && !this._lazyMinimizeWaitLogged.Deferred)
				{
					this.WriteLazyMinimizeLog("deferred", "why=" + why + " marked=" + this._thumbnailViews.Values.Count(view => (view != null) && view.IsMinimizeIfRequired()));
					this._lazyMinimizeWaitLogged.Deferred = true;
				}
				this.StartLazyMinimizeRetryTimer();
			}
			else if (retry && !this._lazyMinimizeWaitLogged.GaveUp)
			{
				this.WriteLazyMinimizeLog("retry gave up", "since_wait_ms=" + this._lazyMinimizeRetry.SinceFirstWaitMs(now) + " tries=" + this._lazyMinimizeRetry.Tries);
				this._lazyMinimizeWaitLogged.GaveUp = true;
			}
		}

		// The rows of the lazy minimize's wait (RetryLazyMinimize) written since a round last ran (MinimizeRequiredClients):
		// each is written once until then. Every refresh's round starts a wait of its own while no window is in front, so with
		// the foreground NULL for long (a switch then Win+L: the locked desktop has none) the two rows came at every refresh,
		// about 4 a second, and could push the rows of the problem out of the capped log (the review)
		private (bool Deferred, bool GaveUp) _lazyMinimizeWaitLogged;

		// A row of the lazy minimize's wait, on the first client marked
		private void WriteLazyMinimizeLog(string reason, string detail)
		{
			IThumbnailView marked = this._thumbnailViews.Values.FirstOrDefault(view => (view != null) && view.IsMinimizeIfRequired());
			this.WritePrewarmLog((marked != null) ? marked.Title : "", "minimize", reason, detail);
		}

		private void StartLazyMinimizeRetryTimer()
		{
			this._lazyMinimizeRetryTimer.Stop();
			int waitMs = this._lazyMinimizeRetry.WaitMs(this._clock.UtcNow);
			if (waitMs > 0)
			{
				this._lazyMinimizeRetryTimer.Interval = TimeSpan.FromMilliseconds(waitMs);
				this._lazyMinimizeRetryTimer.Start();
			}
		}

		// No retry: a round ran, a profile switch, EVE-O stopping
		private void CancelLazyMinimizeRetry()
		{
			if (this._lazyMinimizeRetry.Armed || this._lazyMinimizeRetryTimer.IsEnabled)
			{
				this._lazyMinimizeRetry.Cancel();
				this._lazyMinimizeRetryTimer.Stop();
			}
		}

		// The retry's one-shot timer: the lazy minimize's round, run now (on the UI thread, as the refresh's), and the end
		// of a refresh-minimized round once its clients are minimized again (see EndPrewarmRefresh)
		private void LazyMinimizeRetryTick()
		{
			this._lazyMinimizeRetryTimer.Stop();
			switch (this._lazyMinimizeRetry.Fire(this._clock.UtcNow))
			{
				case LazyMinimizeRetry.Tick.Early:
					// The system timer fired before the due time: never earlier than that
					this.StartLazyMinimizeRetryTimer();
					break;
				case LazyMinimizeRetry.Tick.Due:
					this.MinimizeRequiredClients(true);
					this.EndPrewarmRefresh();
					break;
			}
		}

		// The minimize EVE-O waits for (Ctrl+click, Minimize all, the refusal's): the minimize message, waited for
		// WindowManager.MINIMIZE_TIMEOUT_MS at most, so a busy or hung client no longer blocks EVE-O (and, with NoAnimationGlobal,
		// Windows' animation setting) for as long as it doesn't respond. false: not carried out by then; Windows drops a
		// SendMessageTimeout that timed out, so MinimizeWindowAsync (ShowWindowAsync SW_MINIMIZE) is posted instead for the client to
		// carry out once it reads its queue: logged (via: ctrl_click, refused, minimize_all), and a switch back to it queues a restore
		// behind that posted minimize (see LateMinimizes). The clients of one Minimize all share a budget (MinimizeBudget): each wait
		// is bounded by what is left of it, and once it is spent the rest get the posted minimize (MinimizeWindowAsync, no wait) and
		// are recorded as late the same way (budget=1), so four hung clients hold EVE-O up for about 1 s, not 4. SW_MINIMIZE, as for a
		// wait that timed out: a client handed the foreground before it reads its queue (the hand-on of the client in front's own late
		// minimize) hands it on again. SW_SHOWMINNOACTIVE left it minimized in front (rule W5b, r101), the keys going to a client no
		// one sees and EVE-O not following it (review matrix bin 2, p02) A minimize of the client asked before, with the window up,
		// not carried out yet (a live late record: LateMinimizes.IsPending, with no press, so the user's own repeated click doesn't
		// end it) while the window is still up: the client hasn't read its queue since, so the minimize is posted again
		// (MinimizeWindowAsync) without waiting and recorded as late again (repeat=1, waited_ms about 0). Before, every repeated
		// Ctrl+click or Minimize all on a hung client waited the full bound again, and EVE-O stalled for as long as the user kept
		// asking (review matrix bin 2, p02). A record of a minimize posted to a window that was minimized then counts only for
		// LateMinimizes.KEY_HOLD_MINIMIZED_MS, as IsPending says. Only with nothing of EVE-O's queued (ownSwitch No) ownBound: the
		// client in front of a Minimize all, sent the message with the normal bound (MINIMIZE_TIMEOUT_MS), not what is left of the
		// budget, and not posted for a spent budget: its wait still counts against the budget, so the rest of the clients are posted
		// sooner after it. Posted without waiting only as a repeat (above): it is hung, and was waited for at the ask before
		// ownSwitch: EVE-O's own switch to the client may still be queued behind a busy spell (OwnSwitchMayBeQueued). Pending: the
		// minimize is posted (MinimizeWindowAsync) without waiting, so the client carries it out after that switch, not ahead of it as
		// it would the message, and is recorded as late the same way (behind_switch=1). BehindMinimize: sent and waited for as before,
		// then posted once more behind that switch, carried out or not (see below)
		private bool MinimizeWaiting(IntPtr handle, bool enableAnimation, string via, MinimizeBudget budget = null, bool ownBound = false, OwnSwitchQueued ownSwitch = OwnSwitchQueued.No)
		{
			DateTime start = this._clock.UtcNow;
			// Looked at when the minimize is asked: the wait below can outlast a click (see LateMinimizes.HoldsAtKey)
			bool buttonsUp = ThumbnailManager.ClickButtonsUp();
			this._mouseReleaseGate.WatchActivationInput = true;
			bool spent = (budget != null) && !ownBound && budget.IsSpent;
			// Asked before and not carried out yet (see above), read before this ask records it again
			bool repeat = (ownSwitch == OwnSwitchQueued.No) && (this._lateMinimizes.Count > 0) && this._lateMinimizes.IsPending(handle, start)
				&& !this._windowManager.IsWindowMinimized(handle);
			// BehindMinimize: a restore of EVE-O's may still be queued ahead of the minimize: recorded as for a minimized window
			// (see LateMinimizes)
			bool wasMinimized = ownSwitch == OwnSwitchQueued.BehindMinimize;
			// Noted again below if this minimize is Minimize all's and may still be queued (see _minimizeAllPosted)
			this._minimizeAllPosted.Remove(handle);
			if (ownSwitch != OwnSwitchQueued.No)
			{
				// The minimize below goes behind that switch (posted, or posted once more after the message)
				this._activationPending.ForgetQueuedBehindMinimize(handle);
			}
			if (ownSwitch == OwnSwitchQueued.Pending)
			{
				// Windows carries out a sent message at the client's next read, ahead of the activation and the ShowWindowAsync
				// events queued for it earlier (the lab, r132 ctrl-click-busy), so they would land after the minimize: the
				// client up again, or minimized and in front. A posted ShowWindowAsync is carried out in order behind them (r136),
				// and SW_MINIMIZE, as the message, hands the foreground on when the client has it by then. The activation it goes
				// behind is EVE-O's own and is undone by this minimize: no longer held as pending (ActivationHoldsForeground),
				// so the window Windows hands the foreground to is followed
				wasMinimized = this._windowManager.IsWindowMinimized(handle);
				this._windowManager.MinimizeWindowAsync(handle);
				if (this._activationPending.Handle == handle)
				{
					this._activationPending.Clear(ActivationPending.END_MINIMIZE_POSTED, this._clock.UtcNow);
					this.WriteActivationPendingEnd();
				}
			}
			else if (spent || repeat)
			{
				this._windowManager.MinimizeWindowAsync(handle);
			}
			else
			{
				bool carriedOut = ((budget == null) || ownBound)
					? this._windowManager.MinimizeWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, enableAnimation)
					: this._windowManager.MinimizeWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, enableAnimation, (uint)budget.RemainingMs);
				if (budget != null)
				{
					budget.Spend((int)(this._clock.UtcNow - start).TotalMilliseconds);
				}
				// BehindMinimize: the client still up doesn't show whether it has read its queue since (it carries out the minimize
				// ahead, the restore and the activation in one read, and ends up and in front either way). Not yet: the message,
				// carried out at that read ahead of them, is undone by the restore, and the minimize posted now comes after it, in
				// order. Read already (the client caught up): the message minimizes it at once, and the one posted now finds it
				// minimized and changes nothing
				if (ownSwitch == OwnSwitchQueued.BehindMinimize)
				{
					this._windowManager.MinimizeWindowAsync(handle);
				}
				if (carriedOut)
				{
					if ((via == "ctrl_click") && (ownSwitch == OwnSwitchQueued.No))
					{
						this._minimizedByCtrlClick = handle;
					}
					if (ownSwitch == OwnSwitchQueued.BehindMinimize)
					{
						DateTime postedAt = this._clock.UtcNow;
						this._postedMinimizes.Sent(handle, postedAt, wasMinimized, buttonsUpAtAsk: buttonsUp);
						if (via == "minimize_all")
						{
							this.NoteMinimizeAllPosted(handle, start);
						}
						this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView postedView) ? postedView.Title : "", "minimize", "behind switch",
							"via=" + via + " waited_ms=" + (int)(postedAt - start).TotalMilliseconds + " behind_switch=1");
					}
					return true;
				}
				if (ownSwitch != OwnSwitchQueued.BehindMinimize)
				{
					this._windowManager.MinimizeWindowAsync(handle);
				}
			}

			DateTime now = this._clock.UtcNow;
			this._lateMinimizes.Sent(handle, now, wasMinimized, askedAt: start, buttonsUpAtAsk: buttonsUp);
			if (via == "minimize_all")
			{
				this.NoteMinimizeAllPosted(handle, start);
			}
			this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "", "minimize", "late",
				"via=" + via + " waited_ms=" + (int)(now - start).TotalMilliseconds + (spent ? " budget=1" : "") + (repeat ? " repeat=1" : "") + ((ownSwitch != OwnSwitchQueued.No) ? " behind_switch=1" : ""));
			return false;
		}

		// The client a Ctrl+click on its preview minimized, carried out, with nothing of EVE-O's queued for it (IntPtr.Zero: none;
		// until the next switch)
		private IntPtr _minimizedByCtrlClick;

		// The client a switch leaves is the one a Ctrl+click has just minimized: there is nothing left to minimize. Before, the
		// follow of the client Windows handed the foreground to marked it all the same, and the lazy round posted a minimize to a
		// window minimized already. That minimize leaves a note until the client is seen up and minimized again (LateMinimizes: a
		// restore may be queued ahead of it), which held the follow of that client for POSTED_PENDING_MS: brought back by another
		// program 2.8 s later, it was not followed, and the client left stayed up beside it (seed 0x37210cffa)
		private bool LeftByItsCtrlClick(IntPtr handle)
		{
			return (handle != IntPtr.Zero) && (handle == this._minimizedByCtrlClick) && this._windowManager.IsWindowMinimized(handle);
		}

		// The clients a Minimize all minimized, carried out, with nothing of EVE-O's queued for them (until the next switch)
		private readonly HashSet<IntPtr> _minimizedByMinimizeAll = new HashSet<IntPtr>();

		// Minimize all carried out this client's minimize, with nothing of EVE-O's queued for it: as after its Ctrl+click nothing
		// is left to minimize. Before, a lazy minimize marked earlier was posted to the client minimized already, and its note held
		// the follow of that client: brought back by another program, it was not followed, and the client left stayed up (seed
		// 0x37210d26f, the class of 0x37210cffa)
		private void MinimizedByMinimizeAll(IThumbnailView view)
		{
			view.SetToMinimize(false);
			this._minimizedByMinimizeAll.Add(view.Id);
		}

		// The client a switch leaves is one Minimize all has minimized: as LeftByItsCtrlClick
		private bool LeftByMinimizeAll(IntPtr handle)
		{
			return this._minimizedByMinimizeAll.Contains(handle) && this._windowManager.IsWindowMinimized(handle);
		}

		// What OwnSwitchMayBeQueued found for a client (see MinimizeWaiting)
		private enum OwnSwitchQueued
		{
			No,
			Pending,
			BehindMinimize
		}

		// May EVE-O's own switch to this client still be queued behind a busy spell ? Pending: its activation is not carried out yet:
		// the client is the one of ActivationPending (pendingActivation, taken before Minimize all clears the note) and the foreground
		// is not on it. A restore EVE-O posted for that switch (an activation's own, or RestoreBehindPendingMinimize's, posted before
		// the activation: see NotePrewarmActivation) is queued ahead of the activation, so it is covered too, and carried out once the
		// activation is. Pending too: the switch's restore went behind an earlier restore of the client
		// (PrewarmStealGuard.IsRestoreBehindRestore), so with that one carried out the client up, and in front once it took its
		// activation, says nothing of the switch's: sent, the minimize comes ahead of it and that restore brings the client up again, in
		// front (seed 0x3720eeba6). A minimize EVE-O waits for is then posted instead of sent. BehindMinimize: the switch's restore was
		// queued behind EVE-O's own minimize the client, still up, hadn't carried out, while Windows named the client in front at once
		// (ActivationPending.QueuedBehindMinimize: the lab, r187, where the foreground alone showed nothing queued), or a refused
		// switch's was, which has no pending note (GoOnAfterRefusal); the client may have caught up since, which EVE-O can't see, so the
		// minimize is sent as before and posted once more behind the switch. With nothing of EVE-O's queued, it is sent as before, so a
		// hung client can't block EVE-O. Pending too: a client minimized with the restore of its switch to come, whatever the foreground
		// says: left minimized in front (Alt+Tab's activation behind a Ctrl+click's minimize), it has the foreground and no activation
		// to wait for, and sent, the minimize came ahead of the restore, which brought the client up in front after the player's click
		// (seed 0x372127239). Pending too: a client whose switch's restore went behind a minimize it hadn't carried out
		// (RestoreBehindPendingMinimize, or a refused switch's restore behind its minimize not carried out in time: GoOnAfterRefusal),
		// still to come, and that a later switch overtook, so the steal guard holds it armed as superseded: ActivationPending holds only
		// the later client, and the guard marks a client up at its switch as restored at its first look. Sent, the minimize came ahead
		// of that restore, which brought the client up after Minimize all (seeds 0x37244e0f4 and 0x3723a1613: the restore of W3 behind
		// its lazy minimize, W3 hung 3.3 s). A client armed as superseded with no such restore is sent the minimize as before: carried
		// out, Minimize all knows it is down (MinimizedByMinimizeAll)
		private OwnSwitchQueued OwnSwitchMayBeQueued(IntPtr handle, IntPtr pendingActivation)
		{
			if (handle == IntPtr.Zero)
			{
				return OwnSwitchQueued.No;
			}

			if (((handle == pendingActivation) && (this._windowManager.GetForegroundWindowHandle() != handle))
				|| this._prewarmSteal.IsRestoreBehindRestore(handle, this._clock.UtcNow)
				|| (this._prewarmSteal.IsRestoring(handle) && this._windowManager.IsWindowMinimized(handle))
				|| this._prewarmSteal.AwaitsSupersededRestoreBehindMinimize(handle))
			{
				return OwnSwitchQueued.Pending;
			}

			return this._activationPending.IsQueuedBehindMinimize(handle, !this._windowManager.IsWindowMinimized(handle), this._clock.UtcNow)
				? OwnSwitchQueued.BehindMinimize : OwnSwitchQueued.No;
		}

		private OwnSwitchQueued OwnSwitchMayBeQueued(IntPtr handle)
		{
			return this.OwnSwitchMayBeQueued(handle, this._activationPending.IsPending ? this._activationPending.Handle : IntPtr.Zero);
		}

		// Before EVE-O activates a client (or follows a switch to it): a minimize of it EVE-O stopped waiting for and posted
		// instead (see MinimizeWaiting, LateMinimizes), or posted without waiting (the lazy minimize's, see _postedMinimizes),
		// may still be queued: a busy client carries it out when it next reads its queue. While the client is up, the
		// activation would post no restore, and that minimize, carried out later, would leave it minimized in front: a restore
		// is queued behind it (the one a switch posts, as for a minimize of the prewarm not seen carried out). Minimized
		// already, the activation's own restore covers it
		private void RestoreBehindPendingMinimize(IntPtr handle, string via)
		{
			DateTime now = this._clock.UtcNow;
			bool late = (this._lateMinimizes.Count > 0) && this._lateMinimizes.TakePending(handle, now);
			if (late)
			{
				// A client that doesn't read its queue: a refused mouse hotkey's switch doesn't wait on a minimize for it
				if (this._seenHung.Count > 64)
				{
					this._seenHung.Clear();
				}
				this._seenHung[handle] = now;
			}
			bool posted = (this._postedMinimizes.Count > 0) && this._postedMinimizes.TakePending(handle, now);
			bool minimizeAllStands = this.MinimizeAllStands(handle, via, now);
			if (!(late || posted) || this._windowManager.IsWindowMinimized(handle))
			{
				return;
			}
			if (minimizeAllStands)
			{
				this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView allView) ? allView.Title : "", "skip", "restore behind minimize all", "via=" + via);
				return;
			}

			this._windowManager.RestoreWindowAsync(handle);
#if !LINUX
			this._restoreBehindMinimizeFor = handle;
#endif
			// Queued behind that minimize, and the activation after it (see OwnSwitchMayBeQueued)
			this._activationPending.QueuedBehindMinimize(handle, now);
			this._prewarmSteal.RestoreQueuedBehindMinimize(handle, now);
			this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "", "restore", late ? "minimize late" : "minimize pending", "via=" + via);
		}

		// The clients Minimize all posted a minimize to that may still be queued (behind a restore of EVE-O's still to come, see
		// MinimizeAllClients, or not carried out in time, see MinimizeWaiting), with when Minimize all asked it. A follow of such a
		// client (via=switch) with no press of the user's since then posts no restore behind that minimize: Minimize all wins. Before,
		// the late restore of a key to a hung client, carried out after Minimize all, was taken by the steal guard as a switch
		// ("overtaken no input"), EVE-O followed it, and the restore it queued behind Minimize all's minimize left the client up in
		// front (seeds 0x372115562 and 0x372117f13). A key to the client (via=activation), or a press since, still gets its restore:
		// the user asked for the client after Minimize all. Taken at the next switch to the client, dropped at a minimize EVE-O waits
		// for (MinimizeWaiting) or posts later without waiting (MinimizeRequiredClients, MinimizeSupersededUp), and stale after
		// LateMinimizes.PENDING_MS
		private readonly Dictionary<IntPtr, DateTime> _minimizeAllPosted = new Dictionary<IntPtr, DateTime>();

		private void NoteMinimizeAllPosted(IntPtr handle, DateTime askedAt)
		{
			DateTime now = this._clock.UtcNow;
			foreach (IntPtr stale in this._minimizeAllPosted.Where(e => (now - e.Value).TotalMilliseconds >= LateMinimizes.PENDING_MS).Select(e => e.Key).ToList())
			{
				this._minimizeAllPosted.Remove(stale);
			}
			this._minimizeAllPosted[handle] = askedAt;
		}

		// A switch to the client: whether Minimize all's minimize stands, with no restore of EVE-O's behind it (taken either way)
		private bool MinimizeAllStands(IntPtr handle, string via, DateTime now)
		{
			if ((this._minimizeAllPosted.Count == 0) || !this._minimizeAllPosted.TryGetValue(handle, out DateTime askedAt))
			{
				return false;
			}
			this._minimizeAllPosted.Remove(handle);
			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			return (via == "switch") && ((now - askedAt).TotalMilliseconds < LateMinimizes.PENDING_MS)
				&& !(lastPress.HasValue && (lastPress.Value > askedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)));
		}

		// The client RestoreBehindPendingMinimize posted a restore for at the switch going on now (IntPtr.Zero: none): the refusal of that
		// switch reads it (GoOnAfterRefusal), and the switch's activation ends it
#if !LINUX
		private IntPtr _restoreBehindMinimizeFor;
#endif

		// NoAnimationEve and NoAnimationGlobal switch the minimize / restore animation off on every client window itself;
		// Original animation leaves the windows alone. NoAnimationGlobal also turns off the system-wide switch around the
		// minimizes EVE-O waits for (WindowManager.MinimizeWindow), but a posted minimize or restore is carried out after
		// any such toggle (review P2-08), so without the windows' own flag the switch's minimize and restore animated
		private void UpdateClientTransitions()
		{
			AnimationStyle style = this._configuration.EffectiveWindowsAnimationStyle;
			bool disable = (style == AnimationStyle.NoAnimationEve) || (style == AnimationStyle.NoAnimationGlobal);
			this._clientTransitions.Update(this._thumbnailViews.Values.Where(v => !this.IsOtherProgramWindow(v)).Select(v => (v.Id, v.Title)), disable);
		}

		// The refresh-minimized / minimize-all hotkeys minimize and restore clients in the background too; the first use
		// may switch the default style to NoAnimationEve (see EffectiveWindowsAnimationStyle), before any window moves
		private void MarkBackgroundMinimizeUsed()
		{
			if (!this._configuration.BackgroundMinimizeUsed)
			{
				this._configuration.BackgroundMinimizeUsed = true;
				this.UpdateClientTransitions();
				// The main window shows the style in effect
				this._mediator.Publish(new WindowsAnimationStyleUpdated());
			}
		}

	}
}
