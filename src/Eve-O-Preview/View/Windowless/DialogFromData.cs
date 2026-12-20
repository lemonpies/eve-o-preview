using System;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A page's dialog built from its record's dialog view (the tooling review's P2-2): the view hosted in a DialogWindow in a language, its
	/// buttons bound by what the record draws: the accept is the Primary or Danger button (Enter), the cancel the other button and the title
	/// bar's "×" (ms-x; Esc). Question for a dialog of buttons only, Text for one with a text box. CriticalQuestion is the undrawn critical
	/// question (delete, forget, reset) in the drawn Reset dialog's shape (README section 6), with the caller's texts, which come from the
	/// approved translation rows, never EVE-O's current texts
	/// </summary>
	public sealed class DialogFromData
	{
		private DialogFromData(DialogWindow dialog, PageFromData.Built built)
		{
			this.Dialog = dialog;
			this.Built = built;
			ButtonElement[] buttons = built.Elements.Values.OfType<ButtonElement>().ToArray();
			// Question checked that the record draws one
			this.Accept = buttons.First(b => b.Style == ButtonStyle.Primary || b.Style == ButtonStyle.Danger);
			this.Cancel = buttons.FirstOrDefault(b => b != this.Accept && b.Style == ButtonStyle.Normal);
			this.Close = buttons.FirstOrDefault(b => DialogFromData.IsClose(b.Name));
			this.Field = built.Elements.Values.OfType<TextFieldElement>().FirstOrDefault();
			dialog.BindHostedButtons(this.Accept, this.Cancel, this.Close);
			// The drawn "×" is icon-only: named for a screen reader in the dialog's language (row bbfa773e5a) unless the record names it
			if (this.Close != null && string.IsNullOrEmpty(this.Close.ScreenReaderName))
			{
				this.Close.ScreenReaderName = DialogWindow.CloseNameIn(dialog.DialogCanvas.Language);
			}
		}

		public DialogWindow Dialog { get; }

		public PageFromData.Built Built { get; }

		/// <summary>The Primary or Danger button: OK, as Enter.</summary>
		public ButtonElement Accept { get; }

		/// <summary>The other button (none in a dialog of one button): Cancel, as Esc and the "×".</summary>
		public ButtonElement Cancel { get; }

		/// <summary>The title bar's "×" the record draws (ms-x).</summary>
		public ButtonElement Close { get; }

		/// <summary>The dialog's text box (Text), or none.</summary>
		public TextFieldElement Field { get; }

		/// <summary>A dialog view of buttons only, hosted in a language (window: its row in window-sizes.tsv, "06-profiles/dialog-reset-to-defaults").</summary>
		public static DialogFromData Question(ViewData view, string language, LayoutTexts texts = null, string window = null)
		{
			// The record is checked before a window exists, so a view that can't be a dialog leaves no window behind (step 7, the 04:01Z note)
			if (!view.Root.Descendants().Any(d => d.Kind == nameof(ElementKind.Button) && (d.Style == nameof(ButtonStyle.Primary) || d.Style == nameof(ButtonStyle.Danger))))
			{
				throw new InvalidOperationException(view.Name + " draws no Primary or Danger button");
			}

			// The kind and icon only name the window: the hosted view draws its own title bar (HostView clears the code-made one)
			DialogWindow dialog = new DialogWindow(string.Empty, DialogFromData.IsCritical(view) ? DialogKind.Critical : DialogKind.Message, IconName.Warn);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				PageFromData.Built built = dialog.HostView(view, texts, window);
				DialogFromData made = new DialogFromData(dialog, built);
				dialog.Text = made.Title;
				handedOver = true;
				return made;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever HostView threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>A dialog view with a text box, hosted in a language with the box's text set (06's Rename: the name, its caret after it).</summary>
		public static DialogFromData Text(ViewData view, string language, string text, LayoutTexts texts = null, string window = null)
		{
			if (!view.Root.Descendants().Any(d => d.Kind == nameof(ElementKind.TextField)))
			{
				throw new InvalidOperationException(view.Name + " draws no text box");
			}

			DialogFromData made = DialogFromData.Question(view, language, texts, window);
			made.Field.TextValue = text ?? string.Empty;
			return made;
		}

		/// <summary>
		/// An undrawn critical question in the drawn Reset dialog's shape (README section 6: its warning square and red confirm): resetView is
		/// that drawn view, its title, message and two buttons take the caller's texts (approved rows in the canvas's language)
		/// </summary>
		public static DialogFromData CriticalQuestion(ViewData resetView, string language, string title, string message, string yes, string no, string window = null)
		{
			if (!DialogFromData.IsCritical(resetView))
			{
				throw new InvalidOperationException(resetView.Name + " is not a critical dialog: it draws no Danger button");
			}

			LayoutTexts texts = (element, lang) =>
			{
				if (element.Name.StartsWith("ms-title", StringComparison.Ordinal))
				{
					return title;
				}

				if (element.Name.StartsWith("dlg-msg", StringComparison.Ordinal))
				{
					return message;
				}

				if (element.Kind == nameof(ElementKind.Button) && element.Text != null)
				{
					return element.Style == nameof(ButtonStyle.Danger) ? yes : no;
				}

				return LayoutPass.LocaleText(element, lang);
			};
			return DialogFromData.Question(resetView, language, texts, window);
		}

		/// <summary>The dialog's title as shown (its ms-title text): the window's own title for a screen reader.</summary>
		public string Title => this.Built.Elements.Values.FirstOrDefault(e => e.Name.StartsWith("ms-title", StringComparison.Ordinal))?.Text ?? string.Empty;

		private static bool IsClose(string name)
		{
			return name == "ms-x" || name.StartsWith("ms-x:", StringComparison.Ordinal) || name.StartsWith("ms-x#", StringComparison.Ordinal);
		}

		private static bool IsCritical(ViewData view)
		{
			return view.Root.Descendants().Any(d => d.Kind == nameof(ElementKind.Button) && d.Style == nameof(ButtonStyle.Danger));
		}
	}
}
