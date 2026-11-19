using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// A disabled standard check box or radio button draws its text in the system's disabled colour and ignores ForeColor, which on the
	// dark window's grey is near-black (about 1.2:1; UX, SG-1). The route here is to paint the text again, in the palette's disabled
	// text colour, from the control's own Paint event: the control stays a standard CheckBox/RadioButton (its glyph, keyboard,
	// accessibility and the many places that create one are untouched), and the light theme is not touched at all
	internal static class DisabledBoxText
	{
		private static readonly ConditionalWeakTable<ButtonBase, object> Attached = new ConditionalWeakTable<ButtonBase, object>();

		internal static void Attach(ButtonBase box)
		{
			if (!DisabledBoxText.Attached.TryGetValue(box, out _))
			{
				DisabledBoxText.Attached.Add(box, new object());
				box.Paint += DisabledBoxText.OnPaint;
			}
		}

		// A disabled flat button is drawn by WinForms in a colour it works out from the button's back colour, not from ForeColor (the lab
		// still saw the light theme's disabled Characters buttons as live after ForeColor alone was changed). So a styled text button
		// paints its text again, in the palette's disabled text colour, inside its border, in either theme
		internal static void AttachButton(Button button)
		{
			if (!DisabledBoxText.Attached.TryGetValue(button, out _))
			{
				DisabledBoxText.Attached.Add(button, new object());
				button.Paint += DisabledBoxText.OnButtonPaint;
			}
		}

		internal static bool IsAttached(ButtonBase control)
		{
			return DisabledBoxText.Attached.TryGetValue(control, out _);
		}

		private static void OnButtonPaint(object sender, PaintEventArgs e)
		{
			DisabledBoxText.PaintButton((Button)sender, e.Graphics, SystemInformation.HighContrast);
		}

		// In Windows' high contrast the system's own colours are the ones the user chose, and these painters erase and redraw, so they
		// paint nothing at all there: the system's draw is the result wanted. EVE-O paints no disabled text in high contrast.
		// The flag is an argument so a test can try both values
		internal static void PaintButton(Button button, Graphics graphics, bool highContrast)
		{
			if (highContrast || button.Enabled || button.FlatStyle != FlatStyle.Flat || button.Image != null || string.IsNullOrEmpty(button.Text))
			{
				return;
			}

			int border = Math.Max(1, button.FlatAppearance.BorderSize);
			Rectangle inner = Rectangle.Inflate(button.ClientRectangle, -border, -border);
			if (inner.Width <= 0 || inner.Height <= 0)
			{
				return;
			}

			using (SolidBrush back = new SolidBrush(button.BackColor))
			{
				graphics.FillRectangle(back, inner);
			}

			Rectangle text = Rectangle.Inflate(inner, -button.Padding.Left, -button.Padding.Top);
			TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
				| (button.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix);
			TextRenderer.DrawText(graphics, button.Text, button.Font, text, Ui.CurrentPalette.DisabledText, flags);
		}

		private static void OnPaint(object sender, PaintEventArgs e)
		{
			DisabledBoxText.PaintBox((ButtonBase)sender, e.Graphics, SystemInformation.HighContrast);
		}

		// Same contract as PaintButton: nothing is painted in high contrast
		internal static void PaintBox(ButtonBase box, Graphics graphics, bool highContrast)
		{
			if (highContrast || box.Enabled || !ReferenceEquals(Ui.CurrentPalette, Ui.DarkPalette) || string.IsNullOrEmpty(box.Text))
			{
				return;
			}

			bool normalAppearance = (box is CheckBox check) ? (check.Appearance == Appearance.Normal) : ((box is RadioButton radio) && (radio.Appearance == Appearance.Normal));
			ContentAlignment glyphSide = (box is CheckBox c) ? c.CheckAlign : ((RadioButton)box).CheckAlign;
			if (!normalAppearance || ((glyphSide != ContentAlignment.MiddleLeft) && (glyphSide != ContentAlignment.TopLeft) && (glyphSide != ContentAlignment.BottomLeft)))
			{
				return;
			}

			Rectangle erase = DisabledBoxText.TextArea(box, 2);
			Rectangle text = DisabledBoxText.TextArea(box, 6);
			if (text.Width <= 0 || text.Height <= 0)
			{
				return;
			}

			using (SolidBrush back = new SolidBrush(DisabledBoxText.BackOf(box)))
			{
				graphics.FillRectangle(back, erase);
			}

			TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.NoPadding
				| (box.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix)
				| (((int)box.TextAlign & 0x0F0) != 0 ? TextFormatFlags.Top : (((int)box.TextAlign & 0xF00) != 0 ? TextFormatFlags.Bottom : TextFormatFlags.VerticalCenter));
			TextRenderer.DrawText(graphics, box.Text, box.Font, text, Ui.CurrentPalette.DisabledText, flags);
		}

		// The part of the control right of the glyph, where the text is
		private static Rectangle TextArea(ButtonBase box, int gap)
		{
			int glyph = box.LogicalToDeviceUnits(13);
			int left = glyph + box.LogicalToDeviceUnits(gap);
			Rectangle client = box.ClientRectangle;
			return new Rectangle(left, client.Top, Math.Max(0, client.Right - left), client.Height);
		}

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
