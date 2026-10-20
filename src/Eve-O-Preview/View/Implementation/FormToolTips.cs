using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	/// <summary>
	/// One ToolTip per form for all the tooltips of its controls (for the hotkey boxes, for the pages): every ToolTip is a window and a
	/// GDI font of its own, so a ToolTip per page or per control adds USER and GDI objects for nothing. It is disposed with its form.
	/// </summary>
	internal static class FormToolTips
	{
		private static readonly ConditionalWeakTable<Form, ToolTip> Tips = new ConditionalWeakTable<Form, ToolTip>();

		public static ToolTip For(Form form)
		{
			return FormToolTips.Tips.GetValue(form, FormToolTips.NewTip);
		}

		private static ToolTip NewTip(Form form)
		{
			ToolTip tip = new ToolTip();
			form.Disposed += (sender, e) => tip.Dispose();
			return tip;
		}
	}
}
