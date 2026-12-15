using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// An inline link run (D3; 08's support line, "... open an issue on {1}GitHub{/1}" with &lt;a class="lnk"&gt): an element over its run's
	/// one laid-out box, a child of the label whose text holds the run. The label paints the run's text and underline (LayoutText) in the
	/// link's ink for its state (InkFor); the link takes the hand cursor, is a Tab stop in document order with the shared outer focus ring, and
	/// a click, Enter or Space raises Activated once (the page binds it to the presenter's OpenLink). A screen reader hears a link named by its
	/// text. The run never wraps: an inline run with words is one atom of its line (TextRuns), so it has one box
	/// </summary>
	public sealed class LinkElement : Element
	{
		public LinkElement(string name)
			: base(name)
		{
		}

		/// <summary>The link was activated: a click, Enter or Space on it, or a screen reader's default action.</summary>
		public event EventHandler Activated;

		public override ElementKind Kind => ElementKind.Link;

		public override AccessibleRole Role => AccessibleRole.Link;

		public override bool Focusable => true;

		internal override bool TakesEnter => true;

		internal override Cursor PointerCursor => Cursors.Hand;

		// The shared outer ring round the run's box (Palette's StateLooks: ElementKind.Link, FocusRing.Outer, as a button's)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, 0f);

		/// <summary>
		/// Whether an element of a record is an inline link run: a run with words of its parent label's text ({n}...{/n}) whose record underlines
		/// it (runUnderline, the &lt;a&gt;'s own text-decoration: 08's .lnk, the only one recorded)
		/// </summary>
		public static bool IsLinkRun(ElementData data)
		{
			ElementData parent = data.Parent;
			if (!data.RunUnderline || parent?.Text?.Runs == null || parent.Kind != nameof(ElementKind.Label))
			{
				return false;
			}

			int at = parent.Text.Runs.IndexOf(data.Name);
			return at >= 0 && (parent.Text.Source ?? string.Empty).Contains("{/" + (at + 1) + "}", StringComparison.Ordinal);
		}

		/// <summary>The run's ink in the link's state: pressed and hovered take their own, else its rest ink.</summary>
		public Token? InkFor(Token? rest)
		{
			ElementStates states = this.State;
			if ((states & ElementStates.Disabled) != 0)
			{
				return rest;
			}

			return (states & ElementStates.Pressed) != 0 ? Token.LinkPressedText : (states & ElementStates.Hovered) != 0 ? Token.LinkHoverText : rest;
		}

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Activated?.Invoke(this, EventArgs.Empty);
			}
		}

		// Its text is its run's, as the layout put it in the canvas's language: the name a screen reader says
		internal override void LaidOut()
		{
			LayoutRun run = (this.Parent as LabelElement)?.LayoutLines?.SelectMany(l => l.Runs).FirstOrDefault(r => r.Element == this.Name && r.Text != null);
			this.Text = run?.Text ?? string.Empty;
		}

		// The label paints the run (LabelElement.RunInk); a link draws nothing of its own
		public override void Paint(PaintContext context)
		{
		}
	}
}
