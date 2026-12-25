using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The messages and questions no mock-up draws (README section 6): the drawn dialog in the mock-ups' style. A message has one OK, the primary
	/// button; a question Yes and No in the style of 06's dialogs 2a-2c (a primary Yes), or, when it is critical (delete, forget, reset), exactly the
	/// shape of 06's "Reset to Defaults" dialog (2d: the warning square and the red Yes). Esc and the close "x" answer OK in a message and No in a
	/// question (Cancel in a choice, a question of three answers). Every page shows them through here in place of the old ShowMessage and ShowConfirmDialog. Their texts are the caller's, and only
	/// approved texts of the translation tables may be given (README section 6: EVE-O's current texts are never used); the icon of the title bar's
	/// square is the caller's
	/// </summary>
	public static class EngineMessages
	{
		/// <summary>A message with one OK.</summary>
		public static DialogWindow BuildMessage(string title, string text, string ok, IconName icon)
		{
			DialogWindow dialog = new DialogWindow(title, DialogKind.Message, icon);
			dialog.AddMessage(text);
			dialog.AddButton("Ok", ok, DialogResult.OK, true);
			dialog.LayoutDialog();
			return dialog;
		}

		/// <summary>A question with Yes (the accept: primary, or red when critical) and No (Esc's and the "x"'s answer).</summary>
		public static DialogWindow BuildQuestion(string title, string text, string yes, string no, bool critical, IconName icon)
		{
			DialogWindow dialog = new DialogWindow(title, critical ? DialogKind.Critical : DialogKind.Message, icon);
			dialog.AddMessage(text);
			dialog.AddButton("Yes", yes, DialogResult.Yes);
			dialog.AddButton("No", no, DialogResult.No, true);
			dialog.LayoutDialog();
			return dialog;
		}

		/// <summary>A question of two ways to go on, Yes (the accept: primary) and No, and Cancel (Esc's and the "x"'s answer).</summary>
		public static DialogWindow BuildChoice(string title, string text, string yes, string no, string cancel, IconName icon)
		{
			DialogWindow dialog = new DialogWindow(title, DialogKind.Message, icon);
			dialog.AddMessage(text);
			dialog.AddButton("Yes", yes, DialogResult.Yes);
			dialog.AddButton("No", no, DialogResult.No);
			dialog.AddButton("Cancel", cancel, DialogResult.Cancel, true);
			dialog.LayoutDialog();
			return dialog;
		}

		/// <summary>Shows a built message or question over its owner window and gives its answer (OK, Yes, No or Cancel).</summary>
		public static DialogResult Show(DialogWindow dialog, IWin32Window owner)
		{
			using (dialog)
			{
				return dialog.ShowOver(owner);
			}
		}
	}
}
