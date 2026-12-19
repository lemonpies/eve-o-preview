using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Collect diagnostics question's own rules (C3; the hand half of page_code_gen.py's SetupCollectDiagnosticsWindow, README 9.15): asked
	/// before the folder for the zip, it lists the zip's files, each "name (size)", under the count and the total, and says what they hold; with
	/// the profile's character names left out it shows the view that says so. Collect diagnostics answers OK, as Enter; Cancel, Esc and the ×
	/// answer Cancel
	/// </summary>
	internal sealed partial class SetupCollectDiagnosticsWindow
	{
		internal const string NamesKeptView = "dialog-collect-diagnostics";
		internal const string NamesLeftOutView = "dialog-collect-diagnostics-dark-368-307-px";

		private const string CountRow = "04411f9e91";

		/// <summary>The view shown now.</summary>
		internal string ShownView { get; private set; } = NamesKeptView;

		/// <summary>The question as a modal dialog in a language, its buttons answering the dialog (the caller fills it, shows it and disposes it).</summary>
		internal static SetupCollectDiagnosticsWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.MenuSetup);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				SetupCollectDiagnosticsWindow question = SetupCollectDiagnosticsWindow.Host(dialog);
				question.Dialog = dialog;
				dialog.Text = question.Find<LabelElement>("ms-title:7b1365404b").Text;
				dialog.BindHostedButtons(question._collectButton, question._cancelButton, question._closeXButton);
				handedOver = true;
				return question;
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

		/// <summary>The dialog the question is hosted in (Open).</summary>
		internal DialogWindow Dialog { get; private set; }

		/// <summary>Whether the question was answered with Collect diagnostics.</summary>
		internal bool Collect => this.Dialog?.Answer == DialogResult.OK;

		/// <summary>
		/// Shows the zip's files (name and size each, as the zip will hold them), their count and total, and whether the profile's names are left
		/// out (the view that says so)
		/// </summary>
		internal void ShowFiles(IReadOnlyList<(string Name, long Length)> files, long total, bool leaveNamesOut)
		{
			string language = this.Canvas.Language;
			this.ShownView = leaveNamesOut ? NamesLeftOutView : NamesKeptView;
			this.States.ShowView(this.ShownView);
			List<TableRow> rows = files.Select((file, i) => new TableRow("file" + i.ToString(CultureInfo.InvariantCulture), file.Name + " (" + SetupPage.SizeText(file.Length, language) + ")")).ToList();
			this.Quietly(() => this.Files.SetRows(rows));
			ElementData node = this.Canvas.LayoutView.Elements.FirstOrDefault(e => e.Text?.Key == CountRow);
			if (node != null)
			{
				string text = TextRuns.Unescape(SetupPage.Filled(CountRow, language, files.Count.ToString(CultureInfo.GetCultureInfo(language)), SetupPage.SizeText(total, language)));
				this.Canvas.SetNodeText(node.Name, text);
			}
		}

		/// <summary>The file a row of the table shows, by its key.</summary>
		internal string FileOf(string key) => this.Files.RowOf(key)?.Descendants().OfType<LabelElement>().Select(l => l.Text).FirstOrDefault();

		private partial void Bound()
		{
			// The buttons answer the dialog (Open binds them); nothing else to set
		}
	}
}
