using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The text a list row carries itself, where its record draws it (00's font picker rows, 06's drop-down rows, 08's list): its font role,
	/// its colour where the record names one, its place in the row as drawn, and whether it is a font's name drawn in that font or user data
	/// cut where it passes the row's padding
	/// </summary>
	public sealed class RowTextLook
	{
		public FontRole Role { get; set; } = FontRole.Body;

		/// <summary>Its colour where the record names one; null: the row's look's (the ListRow states).</summary>
		public Token? Ink { get; set; }

		/// <summary>The text is a font's name, drawn in that font (00's .fp-item: the record's style SampleFont).</summary>
		public bool OwnFamily { get; set; }

		/// <summary>The text's left and its line box's top, from the row's top left, as drawn.</summary>
		public PointF At { get; set; }

		/// <summary>Its line box's height (the record's text.lineHeight).</summary>
		public float LineHeight { get; set; }

		/// <summary>The room right of the text inside the row: its padding and border on the right.</summary>
		public float RightInset { get; set; }

		/// <summary>Cut with an ellipsis where it passes RightInset (the record's text.ellipsis; user data only, README section 2).</summary>
		public bool Cut { get; set; }
	}

	public partial class ListRowElement
	{
		/// <summary>The row's height in its list, as its drawn row is high (06's alternate row, 04's and 07's header rows); null: the list's.</summary>
		public float? DrawnHeight { get; set; }

		/// <summary>
		/// Whether the row draws its 1 px line at the bottom: a sample row as its record draws it (06's specimen's last row, border-bottom:0,
		/// 05-profiles.html 819), every other row does
		/// </summary>
		public bool BottomLine { get; set; } = true;

		/// <summary>How the row draws the text it carries itself (Text); null: the row draws no text of its own (its parts do).</summary>
		public RowTextLook OwnText { get; set; }

		// The row's own text where its drawn row puts it, in the row's look's colour where the record names none
		private void PaintOwnText(PaintContext context, Ink rowText)
		{
			RowTextLook look = this.OwnText;
			if (look == null || string.IsNullOrEmpty(this.Text))
			{
				return;
			}

			// A font's name in its own font, made once per family and size and kept (FontPickerBody.OwnFont), not at each paint
			Font plain = context.Font(look.Role);
			Font font = look.OwnFamily ? FontPickerBody.OwnFont(this.Text, plain.Size, plain.Style) : plain;
			float x = context.Px(this.Bounds.Left + look.At.X);
			float cutAt = look.Cut ? context.Px(this.Bounds.Right - look.RightInset) - x : 0f;
			Color ink = context.Palette[look.Ink.HasValue ? look.Ink.Value : rowText];
			MockupText.DrawLine(context.Graphics, this.Text, font, ink, x, (this.Bounds.Top + look.At.Y) * context.Scale, look.LineHeight * context.Scale, cutAt);
		}
	}
}
