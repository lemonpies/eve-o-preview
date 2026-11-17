using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// A label has no text colour of its own for "disabled": WinForms draws a disabled label in a colour it works out from the label's back
	// colour and ignores ForeColor, which on a card (a transparent label) came out as plain black in the light theme. So a styled label
	// keeps the colour it has while enabled, takes the palette's DisabledText as ForeColor while it is not (and gets its own colour back
	// when it is enabled again), and paints that colour over WinForms' own from the label's Paint event (as DisabledBoxText does for boxes)
	internal static class DisabledLabelText
	{
		private sealed class State
		{
			internal Color EnabledColor;
		}

		private static readonly ConditionalWeakTable<Label, State> Followed = new ConditionalWeakTable<Label, State>();

		internal static void Follow(Label label, Color enabledColor)
		{
			if (!DisabledLabelText.Followed.TryGetValue(label, out State state))
			{
				state = new State();
				DisabledLabelText.Followed.Add(label, state);
				label.EnabledChanged += DisabledLabelText.OnEnabledChanged;
				label.Paint += DisabledLabelText.OnPaint;
			}

			state.EnabledColor = enabledColor;
			DisabledLabelText.Apply(label, state);
		}

		internal static bool IsFollowed(Label label)
		{
			return DisabledLabelText.Followed.TryGetValue(label, out _);
		}

		private static void Apply(Label label, State state)
		{
			label.ForeColor = label.Enabled ? state.EnabledColor : Ui.CurrentPalette.DisabledText;
		}

		private static void OnEnabledChanged(object sender, EventArgs e)
		{
			Label label = (Label)sender;
			if (DisabledLabelText.Followed.TryGetValue(label, out State state))
			{
				DisabledLabelText.Apply(label, state);
			}
		}

		private static void OnPaint(object sender, PaintEventArgs e)
		{
			Label label = (Label)sender;
			if (label.Enabled || string.IsNullOrEmpty(label.Text))
			{
				return;
			}

			Rectangle area = Rectangle.Inflate(label.ClientRectangle, -label.Padding.Left, -label.Padding.Top);
			area.Width = Math.Max(0, label.ClientRectangle.Width - label.Padding.Horizontal);
			area.Height = Math.Max(0, label.ClientRectangle.Height - label.Padding.Vertical);
			if (area.Width <= 0 || area.Height <= 0)
			{
				return;
			}

			using (SolidBrush back = new SolidBrush(DisabledLabelText.BackOf(label)))
			{
				e.Graphics.FillRectangle(back, label.ClientRectangle);
			}

			TextFormatFlags flags = TextFormatFlags.NoClipping
				| (label.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix)
				| DisabledLabelText.AlignmentOf(label.TextAlign);
			if (!label.AutoSize || label.MaximumSize.Width > 0)
			{
				flags |= TextFormatFlags.WordBreak;
			}

			TextRenderer.DrawText(e.Graphics, label.Text, label.Font, area, Ui.CurrentPalette.DisabledText, flags);
		}

		private static TextFormatFlags AlignmentOf(ContentAlignment align)
		{
			TextFormatFlags flags = TextFormatFlags.Default;
			switch (align)
			{
				case ContentAlignment.TopCenter:
				case ContentAlignment.MiddleCenter:
				case ContentAlignment.BottomCenter:
					flags |= TextFormatFlags.HorizontalCenter;
					break;
				case ContentAlignment.TopRight:
				case ContentAlignment.MiddleRight:
				case ContentAlignment.BottomRight:
					flags |= TextFormatFlags.Right;
					break;
			}

			switch (align)
			{
				case ContentAlignment.MiddleLeft:
				case ContentAlignment.MiddleCenter:
				case ContentAlignment.MiddleRight:
					flags |= TextFormatFlags.VerticalCenter;
					break;
				case ContentAlignment.BottomLeft:
				case ContentAlignment.BottomCenter:
				case ContentAlignment.BottomRight:
					flags |= TextFormatFlags.Bottom;
					break;
			}

			return flags;
		}

		// The first opaque back colour up the parents: a label on a card is transparent
		private static Color BackOf(Control control)
		{
			for (Control walk = control; walk != null; walk = walk.Parent)
			{
				if (walk.BackColor.A == 255)
				{
					return walk.BackColor;
				}
			}

			return Ui.CurrentPalette.PageBack;
		}
	}
}
