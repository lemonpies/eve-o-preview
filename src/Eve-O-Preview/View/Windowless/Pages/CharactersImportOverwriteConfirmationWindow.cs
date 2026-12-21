using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 03 overwrite question's own rules (O1; the hand half of page_code_gen.py's CharactersImportOverwriteConfirmationWindow, README 9.15):
	/// before characters already on the Characters page are brought in again from a file. One character: its name in the message and Overwrite;
	/// two or more: the count in the message, the table of their names (five at most, then "+ {0} more") and "Overwrite all {0}". Cancel is
	/// focused; the title bar's × cancels
	/// </summary>
	internal sealed partial class CharactersImportOverwriteConfirmationWindow
	{
		internal const string OneView = "dialog-overwrite-character-settings";
		internal const string FewView = "dialog-overwrite-character-settings-dark-368-px-confirmation-three-character";
		internal const string ManyView = "dialog-overwrite-character-settings-dark-368-px-confirmation-seven-character";

		/// <summary>The names the table shows before its "+ {0} more" row.</summary>
		internal const int NamesShown = 5;

		private const string OneMessageRow = "8a2d601204";
		private const string ManyMessageRow = "f30954fe25";
		private const string OverwriteAllRow = "22400069ef";
		private const string MoreRow = "9b448c2524";

		private ButtonElement _overwriteAllButton;

		/// <summary>The names asked about, in the table's order.</summary>
		internal IReadOnlyList<string> Characters { get; private set; } = Array.Empty<string>();

		/// <summary>The view shown now.</summary>
		internal string ShownView { get; private set; }

		/// <summary>The name a row of the table shows, by its key.</summary>
		internal string NameOf(string key) => this.Names.RowOf(key)?.Descendants().OfType<LabelElement>().Select(l => l.Text).FirstOrDefault();

		/// <summary>An approved row in the canvas's language, its slots filled.</summary>
		internal string Row(string key, params string[] args) => ProfilesPage.Row(key, this.Canvas.Language, args);

		/// <summary>
		/// Shows the question for names (one or more): one name, the one-character view; two to five, the few view with a row each; more, the many
		/// view with five rows and "+ {0} more"
		/// </summary>
		internal void ShowCharacters(IReadOnlyList<string> names)
		{
			if (names == null || names.Count == 0)
			{
				throw new ArgumentException("the question names at least one character", nameof(names));
			}

			this.Characters = names.ToList();
			string view = names.Count == 1 ? OneView : names.Count <= NamesShown ? FewView : ManyView;
			this.ShownView = view;
			this.States.ShowView(view);
			if (names.Count == 1)
			{
				this.SetWords(OneMessageRow, this.Row(OneMessageRow, names[0]), names[0]);
				return;
			}

			List<TableRow> rows = names.Take(NamesShown).Select((name, i) => new TableRow("name" + i.ToString(CultureInfo.InvariantCulture), name)).ToList();
			if (names.Count > NamesShown)
			{
				string more = this.Row(MoreRow, (names.Count - NamesShown).ToString(CultureInfo.CurrentCulture));
				rows.Add(new TableRow("more", more) { Offline = true, Statuses = new[] { MoreRow } });
			}

			this.Quietly(() => this.Names.SetRows(rows));
			string count = names.Count.ToString(CultureInfo.CurrentCulture);
			this.SetWords(ManyMessageRow, this.Row(ManyMessageRow, count), null);
			this.SetWords(OverwriteAllRow, this.Row(OverwriteAllRow, count), null);
		}

		private partial void Bound()
		{
			// The title bar's "×" is icon-only: named for a screen reader in the dialog's language (sweep 2, R5)
			this._closeXButton.ScreenReaderName = DialogWindow.CloseNameIn(this.Canvas.Language);
			this._overwriteAllButton = (ButtonElement)this.States.Find("btn.danger:" + OverwriteAllRow);
			this._overwriteAllButton.Clicked += (sender, e) => this.Raise(() => this.OverwriteClicked?.Invoke());
		}

		// The node of the view shown now whose words are a row's
		private void SetWords(string row, string text, string names)
		{
			Layout.ElementData node = this.Canvas.LayoutView.Elements.FirstOrDefault(e => e.Text?.Key == row);
			if (node != null)
			{
				this.Canvas.SetNodeText(node.Name, text, names);
			}
		}
	}
}
