using System.Drawing;

namespace EveOPreview.View.Windowless
{
	public partial class IconElement
	{
		/// <summary>The colour the user picked for the symbol the icon shows (a status's symbol colour), over its token's colour; null: none.</summary>
		public Color? OwnColor { get; set; }

		/// <summary>
		/// A dark halo under the icon, or null: a drawing's drop-shadow on the icon's svg (the cycle group mark's, 02 .dprev-cyc svg 173),
		/// drawn as a marker slot draws its own: the icon's shapes grown by the blur, in three rings fading outwards (MarkerSlotElement.HaloRings)
		/// </summary>
		public Token? Halo { get; set; }

		/// <summary>The halo's blur, in logical px.</summary>
		public float HaloBlur { get; set; }

		// Draws the icon in the picked colour, an icon of several colours too (SvgIcon.Draw, tinted); false where none is picked
		private bool PaintedInOwnColor(PaintContext context)
		{
			if (this.OwnColor is not Color own)
			{
				return false;
			}

			IconRegistry.Draw(context.Graphics, this.Icon, context.Device(this.Bounds), own, tinted: true);
			return true;
		}
	}
}
