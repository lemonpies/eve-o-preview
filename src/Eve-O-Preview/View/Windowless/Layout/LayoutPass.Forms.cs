using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>The form each text takes at a window's width, at run time (E8; README section 10).</summary>
	public sealed partial class LayoutPass
	{
		/// <summary>
		/// The forms the view's texts take at a width, as the size solver chooses them (README section 10): where the view is wider than the
		/// width, a second line for the texts that allow one, the widest growth first, until it fits; then each text takes the form that gives
		/// the lower height, one line on a tie. Sets Forms and returns the texts on two lines. Where the view doesn't fit even so (no size in
		/// the table should ask for that), the second lines tried stay, so as little as possible is cut
		/// </summary>
		public Dictionary<string, TextForm> ChooseForms(float width)
		{
			this.Forms.Clear();
			float need = this.MeasureWidth();
			if (need > width + 0.01f)
			{
				foreach (TextNode text in this.TextNodes.Where(t => t.NeedW > t.Floor.Width + 0.01f && t.MayTakeSecondLine(this)).OrderByDescending(t => t.NeedW - t.Floor.Width).ToList())
				{
					this.Forms[text.Name] = TextForm.TwoLines;
					need = this.MeasureWidth();
					if (need <= width + 0.01f)
					{
						break;
					}
				}
			}

			if (need <= width + 0.01f)
			{
				float height = this.MeasureHeight(width);
				foreach (TextNode text in this.TextNodes.Where(t => t.MayTakeSecondLine(this)).ToList())
				{
					TextForm was = this.FormOf(text);
					TextForm other = was == TextForm.TwoLines ? TextForm.OneLine : TextForm.TwoLines;
					if (other == TextForm.TwoLines && text.NeedW <= text.Floor.Width + 0.01f)
					{
						continue;
					}

					this.Forms[text.Name] = other;
					bool widthOk = this.MeasureWidth() <= width + 0.01f;
					float tried = widthOk ? this.MeasureHeight(width) : float.MaxValue;
					bool better = other == TextForm.OneLine ? tried <= height + 0.01f : tried < height - 0.01f;
					if (widthOk && better)
					{
						height = tried;
					}
					else
					{
						this.Forms[text.Name] = was;
					}
				}
			}

			return this.Forms.Where(f => f.Value == TextForm.TwoLines).ToDictionary(f => f.Key, f => f.Value);
		}
	}
}
