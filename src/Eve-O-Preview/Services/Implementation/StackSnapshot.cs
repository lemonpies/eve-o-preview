using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services
{
	// One look at the z-order for KeepStackOrder: the top-level windows from the top down to the lowest of the clients it
	// asks about, each with what the stack rules need (shown, "always on top", where it is), read once, so every client
	// reads the same picture instead of walking the z-order again. WindowManager takes the look from Windows; nothing here
	// calls Windows, so the rules can be checked on their own. A window's visible frame (what the overlap rule goes by) is
	// read only when a client asks which windows lie over it, and only once per look: frameOf.
	public sealed class StackSnapshot
	{
		// shown: visible, not minimized, not cloaked and not EVE-O's own (WindowManager.IsShownForStack). bounds: the window
		// rect, which tells two looks apart without the DWM call the visible frame takes (the visible frame follows the rect)
		public readonly struct Window : IEquatable<Window>
		{
			public Window(IntPtr handle, bool shown, bool topMost, Rectangle bounds)
			{
				this.Handle = handle;
				this.Shown = shown;
				this.TopMost = topMost;
				this.Bounds = bounds;
			}

			public IntPtr Handle { get; }
			public bool Shown { get; }
			public bool TopMost { get; }
			public Rectangle Bounds { get; }

			public bool Equals(Window other)
			{
				return (this.Handle == other.Handle) && (this.Shown == other.Shown) && (this.TopMost == other.TopMost) && (this.Bounds == other.Bounds);
			}

			public override bool Equals(object obj)
			{
				return (obj is Window other) && this.Equals(other);
			}

			public override int GetHashCode()
			{
				return this.Handle.GetHashCode();
			}
		}

		private readonly IReadOnlyList<IntPtr> _clients;
		private readonly IReadOnlyList<Window> _zOrder;
		private readonly Func<IntPtr, Rectangle> _frameOf;
		private readonly Dictionary<IntPtr, Rectangle> _frames = new Dictionary<IntPtr, Rectangle>();

		// clients: the windows the look was taken for. zOrder: the windows top first, down to the lowest client
		public StackSnapshot(IReadOnlyList<IntPtr> clients, IReadOnlyList<Window> zOrder, Func<IntPtr, Rectangle> frameOf)
		{
			this._clients = clients;
			this._zOrder = zOrder;
			this._frameOf = frameOf;
		}

		// The windows over handle that a click on it could land on instead, topmost first: shown, overlapping handle, and
		// not "always on top" (taskbar, overlays). The first one is the window on top of handle's stack. None for a window
		// the look doesn't hold (gone, or not asked about)
		public IntPtr[] GetWindowsAbove(IntPtr handle)
		{
			int index = -1;
			for (int i = 0; i < this._zOrder.Count; i++)
			{
				if (this._zOrder[i].Handle == handle)
				{
					index = i;
					break;
				}
			}

			var above = new List<IntPtr>();
			if (index < 0)
			{
				return above.ToArray();
			}

			Rectangle reference = this.FrameOf(handle);
			for (int i = 0; i < index; i++)
			{
				Window w = this._zOrder[i];
				if (w.Shown && !w.TopMost && ClientStacks.Overlaps(reference, this.FrameOf(w.Handle)))
				{
					above.Add(w.Handle);
				}
			}

			return above.ToArray();
		}

		// Nothing the stack rules look at has changed since the other look: the same clients, and the same windows in the
		// same order, shown or not, "always on top" or not, in the same place
		public bool IsSameAs(StackSnapshot other)
		{
			if ((other == null) || (this._clients.Count != other._clients.Count) || (this._zOrder.Count != other._zOrder.Count))
			{
				return false;
			}

			for (int i = 0; i < this._clients.Count; i++)
			{
				if (this._clients[i] != other._clients[i])
				{
					return false;
				}
			}

			for (int i = 0; i < this._zOrder.Count; i++)
			{
				if (!this._zOrder[i].Equals(other._zOrder[i]))
				{
					return false;
				}
			}

			return true;
		}

		private Rectangle FrameOf(IntPtr handle)
		{
			if (!this._frames.TryGetValue(handle, out Rectangle frame))
			{
				frame = this._frameOf(handle);
				this._frames[handle] = frame;
			}

			return frame;
		}
	}
}
