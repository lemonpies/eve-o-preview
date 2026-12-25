using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The two notices of the start (C1; no mock-up draws them): the update notice and the debug mode reminder, each 06's 368 px message dialog
	/// with the Setup icon and three right-aligned buttons, the primary first, on DialogWindow: the message, then a line in the hint look (the
	/// release's why, hidden when empty) and the closing line, in the approved rows of the language. Esc and the "×" answer Later, as the old
	/// windows did; the choice is given once, however the notice closes (DialogWindow.Finished)
	/// </summary>
	internal static class SetupNotices
	{
		// start-1: the update notice
		private const string UpdateTitleRow = "46cc0f841e";
		private const string UpdateTextRow = "be9c7516fd";
		private const string UpdateHintRow = "b855c6625b";
		private const string OpenRow = "fd02659d03";
		private const string LaterRow = "56e2f5d363";
		private const string SkipRow = "31996a8bf8";

		// start-2: the debug mode reminder
		private const string DebugTitleRow = "523b3a133f";
		private const string DebugTextRow = "697d1fab1f";
		private const string DebugHintRow = "baa212f7f5";
		private const string TurnOffRow = "6ede292ade";
		private const string NeverRow = "f66139f01e";

		/// <summary>The update notice for a newer version (its name) and its release's why line (empty: none); chosen once, however it closes.</summary>
		internal static DialogWindow UpdateNotice(string language, string name, string why, Action<UpdateNoticeChoice> chosen)
		{
			DialogWindow dialog = SetupNotices.Build(language, UpdateTitleRow, SetupNotices.Text(UpdateTextRow, language, name), why, SetupNotices.Text(UpdateHintRow, language),
				OpenRow, LaterRow, SkipRow);
			dialog.Finished += (sender, answer) => chosen?.Invoke(answer == DialogResult.OK ? UpdateNoticeChoice.Open : answer == DialogResult.No ? UpdateNoticeChoice.Skip : UpdateNoticeChoice.Later);
			return dialog;
		}

		/// <summary>The debug mode reminder after its days and starts, with the logs' size; chosen once, however it closes.</summary>
		internal static DialogWindow DebugModeReminder(string language, int days, int sessions, long folderBytes, Action<DebugModeReminderChoice> chosen)
		{
			CultureInfo culture = CultureInfo.GetCultureInfo(language);
			string text = SetupNotices.Text(DebugTextRow, language, days.ToString(culture), sessions.ToString(culture), SetupPage.SizeText(folderBytes, language));
			DialogWindow dialog = SetupNotices.Build(language, DebugTitleRow, text, null, SetupNotices.Text(DebugHintRow, language), TurnOffRow, LaterRow, NeverRow);
			dialog.Finished += (sender, answer) => chosen?.Invoke(answer == DialogResult.OK ? DebugModeReminderChoice.TurnOff : answer == DialogResult.No ? DebugModeReminderChoice.NeverRemind : DebugModeReminderChoice.Postpone);
			return dialog;
		}

		/// <summary>
		/// The notice as the test seam reads it: its message, its why line (null while hidden) and closing line, and its three buttons' texts in
		/// their order, the primary first
		/// </summary>
		internal static (string Message, string Why, string Closing, IReadOnlyList<string> Buttons) Shown(DialogWindow dialog)
		{
			Canvas canvas = dialog.DialogCanvas;
			NoticeBody body = canvas.Root.Children.OfType<NoticeBody>().Single();
			IReadOnlyList<string> buttons = canvas.Root.Children.OfType<ButtonElement>().Select(b => b.Text).ToList();
			return (((LabelElement)canvas.Find("Message")).Text, body.Why?.Text, body.Closing.Text, buttons);
		}

		private static string Text(string key, string language, params string[] args) => TextRuns.Unescape(SetupPage.Filled(key, language, args));

		private static DialogWindow Build(string language, string titleRow, string message, string why, string closing, string primaryRow, string laterRow, string thirdRow)
		{
			DialogWindow dialog = new DialogWindow(SetupNotices.Text(titleRow, language), DialogKind.Message, IconName.MenuSetup);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				dialog.CloseScreenReaderName = SetupNotices.Text("bbfa773e5a", language);
				dialog.AddMessage(message);
				NoticeBody body = new NoticeBody(string.IsNullOrEmpty(why) ? null : why, closing);
				dialog.SetCustomBody(body, body.Measure(language), DialogWindow.DialogWidth, 0f);
				dialog.AddButton("Primary", SetupNotices.Text(primaryRow, language), DialogResult.OK);
				dialog.AddButton("Later", SetupNotices.Text(laterRow, language), DialogResult.Cancel, cancel: true);
				dialog.AddButton("Third", SetupNotices.Text(thirdRow, language), DialogResult.No);
				dialog.LayoutDialog();
				handedOver = true;
				return dialog;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>
		/// The lines under a notice's message: the why line in the hint look (06's .hint: the small font in the hint ink) where there is one, then
		/// the closing line in the message's look, each wrapped at the body's width, 6 px apart as the dialog's body parts are
		/// </summary>
		internal sealed class NoticeBody : CustomBodyElement
		{
			private const float Gap = 6f;

			internal NoticeBody(string why, string closing)
				: base("NoticeBody")
			{
				if (why != null)
				{
					this.Why = this.Add(new LabelElement("Why", why, FontRole.Small, Token.Hint) { Wrap = true });
				}

				this.Closing = this.Add(new LabelElement("Closing", closing, FontRole.Body, Token.DialogMessage) { Wrap = true, LineFactor = DialogWindow.MessageLine });
			}

			internal LabelElement Why { get; }

			internal LabelElement Closing { get; }

			private float Width => DialogWindow.DialogWidth - (2 * DialogWindow.Border) - (2 * DialogWindow.BodyPadding);

			/// <summary>The body's size in a language: each line wrapped at its width, measured as it is drawn (MockupText, at 100 %).</summary>
			internal SizeF Measure(string language)
			{
				float height = SetupNotices.NoticeBody.Tall(this.Closing, language, this.Width) + Gap;
				if (this.Why != null)
				{
					height += SetupNotices.NoticeBody.Tall(this.Why, language, this.Width) + Gap;
				}

				return new SizeF(this.Width, height);
			}

			public override void LayoutParts()
			{
				float top = this.Bounds.Top + Gap;
				string language = this.Canvas?.Language ?? LayoutPass.English;
				if (this.Why != null)
				{
					float tall = SetupNotices.NoticeBody.Tall(this.Why, language, this.Bounds.Width);
					this.Why.Bounds = new RectangleF(this.Bounds.Left, top, this.Bounds.Width, tall);
					top += tall + Gap;
				}

				this.Closing.Bounds = new RectangleF(this.Bounds.Left, top, this.Bounds.Width, SetupNotices.NoticeBody.Tall(this.Closing, language, this.Bounds.Width));
			}

			private static float Tall(LabelElement label, string language, float width)
			{
				Font font = EngineFonts.Get(label.Font, 1f, language);
				int lines = Math.Max(1, MockupText.Wrap(label.Text, font, width).Count);
				return lines * EngineFonts.SizePx(label.Font) * label.LineFactor;
			}
		}
	}
}
