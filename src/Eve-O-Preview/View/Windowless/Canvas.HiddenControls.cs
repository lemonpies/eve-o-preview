using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	public partial class Canvas
	{
		// The hidden boxes that are in the canvas's controls now, each with its element (AttachHiddenControl): the only ones a layout or a
		// scroll places. A table's rows hold two boxes each, which wait outside the canvas until their cell has the focus
		private readonly Dictionary<Control, Element> _attachedHidden = new Dictionary<Control, Element>();

		// However a box leaves (its element lost the focus or left the canvas, the box was disposed), it is placed no more
		protected override void OnControlRemoved(ControlEventArgs e)
		{
			this._attachedHidden.Remove(e.Control);
			base.OnControlRemoved(e);
		}
	}
}
