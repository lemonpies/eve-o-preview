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
		/// <summary>
		/// How long a tooltip stays up (ms): the settings tooltips are long and end in the setting's default, which the 5 s WinForms
		/// default hid. The most a ToolTip takes is 32767.
		/// </summary>
		internal const int PopDelay = 30000;

		private static readonly ConditionalWeakTable<Form, ToolTip> Tips = new ConditionalWeakTable<Form, ToolTip>();

		public static ToolTip For(Form form)
		{
			return FormToolTips.Tips.GetValue(form, FormToolTips.NewTip);
		}

		private static ToolTip NewTip(Form form)
		{
			ToolTip tip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
			form.Disposed += (sender, e) => tip.Dispose();
			return tip;
		}
	}
}
