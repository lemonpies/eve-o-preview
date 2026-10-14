using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
        // After a switch's activation (SwitchActiveClient): the client has not taken the foreground yet (it is busy or hung, so
        // the foreground is none or another window until it reads its queue): noted, so the foreground that Windows hands to
        // another client meanwhile, as the client left is minimized, is not followed as a switch the user made (see
        // ActivationPending). Not for a switch Windows refused: GoOnAfterRefusal has its own note. The user's input is
        // watched from now, as it ends the hold
        private void NoteActivationPending(IntPtr handle)
        {
            if ((handle == IntPtr.Zero) || (this._foregroundRefusal.Length > 0) || (this._windowManager.GetForegroundWindowHandle() == handle))
            {
                this._activationPending.Clear();
                return;
            }

            this._activationPending.Started(handle, this._clock.UtcNow);
            this._mouseReleaseGate.WatchActivationInput = true;
        }

        // Every stack timer tick: the client of a pending activation has the foreground, or is gone, or too long has passed
        private void ObserveActivationPending()
        {
#if !LINUX
            this.ObserveRefusedTarget();
#endif
            if (this._activationPending.IsPending)
            {
                IntPtr handle = this._activationPending.Handle;
                this._activationPending.Observe(this._windowManager.GetForegroundWindowHandle(), this._thumbnailViews.ContainsKey(handle), this._clock.UtcNow);
            }
        }

        // Is this foreground (not NULL) the fallout of an activation EVE-O started and the client hasn't carried out, rather
        // than a switch to follow? Then true, and logged once. The client in front instead is left up for now, and minimized
        // like the client a later switch superseded (MinimizeWhenUp) once the client of the activation is in front: it was in
        // front and is no longer
        private bool ActivationHoldsForeground(IntPtr foreground, string via)
        {
            if (!this._activationPending.IsPending)
            {
                return false;
            }

            IntPtr pending = this._activationPending.Handle;
            if (!this._activationPending.Holds(foreground, this._thumbnailViews.ContainsKey(pending), this._clock.UtcNow, this._mouseReleaseGate.ActivationInput.LastPress))
            {
                return false;
            }

            bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView held);
            if (isClient)
            {
                this._prewarmSteal.MinimizeWhenUp(foreground, this._clock.UtcNow);
            }
            if (this._activationPending.TakeFirstHold())
            {
                this.WritePrewarmLog(isClient ? held.Title : "", "skip", "activation pending", "via=" + via + " front=" + this._activeClient.Title);
            }
            return true;
        }



	}
}
