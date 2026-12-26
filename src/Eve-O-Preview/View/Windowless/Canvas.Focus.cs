using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>The keyboard focus's mark (StateSlot.KeyboardFocus; 00-shared-states-and-pickers.html section 2).</summary>
	public partial class Canvas
	{
		/// <summary>
		/// How far past its bounds an element may draw, in logical px: a slider's thumb at its ends (5) and the focus's mark round it (4 more).
		/// A repaint of an element covers this much round it
		/// </summary>
		public const float Overhang = 10f;

		private int PaintMargin => PaintContext.ToDevice(Canvas.Overhang, this.EngineScale);

		/// <summary>
		/// Test seam (/R-66, the coordinator's of 2026-12-07): the canvas paints as if its window had the system focus, through the normal
		/// paint: the focused text field's caret shows with its blink held on and its selection takes the focused colours. An unshown window's
		/// hidden controls never get the system focus
		/// </summary>
		internal bool TestWindowFocused { get; set; }

		/// <summary>
		/// The capture of the key box that has the focus is over (KeyBoxElement.EndCapture): called after a dialog over the page closed. The
		/// window gives the focus back to the box's hidden control, which starts a capture nobody asked for, with no time limit, or does so
		/// yet (HotkeyInputControl.OnGotFocus)
		/// </summary>
		internal void EndKeyCapture()
		{
			(this._focused as KeyBoxElement)?.EndCapture();
		}

		// A held Enter repeats its key-down (bit 30 of lParam: it was down before): it acts once, as a held Space does, so it never presses
		// button after button
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if ((keyData & Keys.KeyCode) == Keys.Enter && (msg.LParam.ToInt64() & (1L << 30)) != 0)
			{
				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		/// <summary>
		/// The keyboard comes here from a canvas left: a focused tab strip stays on the strip (this canvas draws the other tab), anything else
		/// goes to fallback (the side menu); the focus's mark shows as it did there, and after an arrow key on a strip
		/// </summary>
		internal void TakeKeyboardFrom(Canvas left, Element fallback)
		{
			Element strip = left.FocusedElement is TabStripElement was ? this.Find(was.Name) as TabStripElement : null;
			if (left.FocusVisible || (strip != null && left.PressingKey != Keys.None))
			{
				this.KeyboardUsed();
			}
			else
			{
				this.PointerUsed();
			}

			this.FocusElement(strip ?? fallback);
		}

		// The focused element's mark, after every element so nothing covers it (the browser draws an outline over its neighbours), kept inside
		// every list it stands in (a list draws its focus on a row of its own). Only while the keyboard is in use (FocusVisible, the
		// browser's:focus-visible), but on a text box whenever it has the focus, as the browser's:focus-visible does for a text input: at a
		// dialog's opening and through a press, a drag or a double-click in it (all-pages-text-box-selected-text.html 165-182, 217-234; 1173
		// round 9's R9-8)
		private void PaintFocus(PaintContext context)
		{
			Element focused = this._focused;
			if (focused == null || !focused.IsShown || !(this.FocusVisible || focused.RingWhenFocused))
			{
				return;
			}

			FocusRing? ring = Palette.Look(focused.Kind, StateSlot.KeyboardFocus)?.Ring;
			(RectangleF Bounds, float Radius)? target = focused.FocusTarget;
			if (ring == null || target == null)
			{
				return;
			}

			PaintState state = context.Save();
			List<RoundedClip> rounded = new List<RoundedClip>();
			for (Element walk = focused; walk != null; walk = walk.Parent)
			{
				if (walk.ClipsChildren && (!ReferenceEquals(walk, focused) || target.Value.Bounds != walk.Bounds))
				{
					// Where its children are painted: inside its border, at its edge where it has none (BoxElement.ClipsInsideHairline)
					int edge = walk.ClipsInsideHairline ? context.Hairline : 0;
					Rectangle inside = Rectangle.Inflate(this.ToDevice(walk.Bounds), -edge, -edge);
					context.Clip(inside);
					// Inside a rounded box's corners too, anti-aliased, as its children are painted (Canvas.PaintElement; drift A4)
					float clipRadius = walk.ClipRadiusIn(context);
					if (clipRadius > 0f)
					{
						rounded.Insert(0, new RoundedClip(inside, Math.Max(0, context.Px(clipRadius) - edge), CombineMode.Intersect));
					}
				}
			}

			context.Clipped(rounded, new Rectangle(Point.Empty, this.ClientSize), (c, _) => c.FocusRing(ring.Value, target.Value.Bounds, target.Value.Radius));
			context.Restore(state);
		}
	}
}
