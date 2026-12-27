using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Add application dialog (D1): 480 px, the open windows of other programs in a table (Add / Window / Program), searched by the box
	/// above it and read again by Refresh; a tick makes a window an entry of the Characters page, unticking takes its entry away; the footer
	/// counts the entries ("{0} applications added", "{0} application added" for one); Close. The dialog keeps no setting: the host gives it
	/// the open windows and hands each tick on. Each Window cell starts with the window's own icon, the App glyph while it has none: the dialog
	/// makes one bitmap per icon and owns it, as the cells' icons only draw it. By process each row is a program, shown by its top window
	/// </summary>
	internal sealed class CharactersAddApplicationDialog : IDisposable
	{
		internal const string View = "dialog-add-application";

		private const string TitleRow = "d50f2e4103";
		private const string CloseRow = "bbfa773e5a";
		private const string RefreshRow = "56e3badc4e";
		private const string AddedRow = "d7351101b8";
		private const string AddedOneRow = "370b728b6f";
		private const string TableKey = "tbox@c205f0afc0";

		private readonly string _language;
		private readonly HashSet<Element> _wired = new HashSet<Element>();
		private readonly TextFieldElement _search;
		private IReadOnlyList<OpenWindowRow> _windows = Array.Empty<OpenWindowRow>();
		// Each row's picture, by key, with the icon it was made from: made again only when the row's icon changes, disposed when it is
		// replaced, when its row goes, and when the dialog closes
		private readonly Dictionary<string, (ProgramIcon Icon, Bitmap Picture)> _pictures = new Dictionary<string, (ProgramIcon Icon, Bitmap Picture)>(StringComparer.Ordinal);
		// the window the user selected, kept by window across a re-read and a search that hides it for a while; none as the dialog opens
		private string _selected;
		private bool _quiet;

		internal CharactersAddApplicationDialog(string language, LayoutTexts texts)
		{
			this._language = language;
			this.Dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.App);
			bool handedOver = false;
			try
			{
				this.Dialog.DialogCanvas.Language = language;
				ViewData view = CharactersPage.Data.View(View);
				this.States = this.Dialog.HostStates(new[] { view }, view.Name, texts, CharactersPage.DataName);
				this.Dialog.Text = this.Row(TitleRow);
				ButtonElement close = (ButtonElement)this.States.Find("btn.pri:" + CloseRow);
				ButtonElement closeX = (ButtonElement)this.States.Built.Elements.Values.First(e => e is ButtonElement && e.Name.StartsWith("ms-x", StringComparison.Ordinal));
				closeX.ScreenReaderName = this.Row(CloseRow);
				this.Dialog.BindHostedButtons(close, close, closeX);
				this._search = (TextFieldElement)this.States.Find("searchbox");
				this._search.ValueChanged += (sender, e) => this.ShowRows();
				((ButtonElement)this.States.Find("btn:" + RefreshRow)).Clicked += (sender, e) => this.RefreshClicked?.Invoke();
				this.Canvas.LayoutDone += (sender, e) => this.FillRows();
				this.Table.SelectionChanged += (sender, e) =>
				{
					if (!this._quiet)
					{
						this._selected = this.Table.SelectedKey;
					}
				};
				handedOver = true;
			}
			finally
			{
				// A dialog the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					this.Dialog.Dispose();
				}
			}
		}

		internal DialogWindow Dialog { get; }

		internal ViewStates States { get; }

		internal Canvas Canvas => this.Dialog.DialogCanvas;

		internal TableRows Table => this.States.Table(TableKey);

		/// <summary>Refresh: the host reads the open windows again.</summary>
		internal Action RefreshClicked { get; set; }

		/// <summary>(program, window title, ticked): a window ticked (it becomes an entry) or unticked (its entry goes).</summary>
		internal Action<string, string, bool> WindowTicked { get; set; }

		/// <summary>The rows shown now, by key (KeyOf).</summary>
		internal IReadOnlyList<string> Shown => this.Table.Keys;

		internal string Row(string key, params string[] args) => ProfilesPage.Row(key, this._language, args);

		/// <summary>The open windows, read afresh, in the order they come; the search, the ticks and the selected window as they stand.</summary>
		internal void SetWindows(IReadOnlyList<OpenWindowRow> windows)
		{
			// One row per key: two windows alike are one row, the first kept, so the table never holds a key twice
			this._windows = (windows ?? Array.Empty<OpenWindowRow>()).GroupBy(KeyOf, StringComparer.Ordinal).Select(same => same.First()).ToList();
			List<Bitmap> replaced = this.TakePictures();
			this.ShowRows();
			// only now that every cell holds its new picture or the glyph
			foreach (Bitmap picture in replaced)
			{
				picture.Dispose();
			}
		}

		/// <summary>The picture a row's Window cell draws now, by the row's key; null where it draws the App glyph.</summary>
		internal Bitmap PictureOf(string key) => this._pictures.TryGetValue(key, out (ProgramIcon Icon, Bitmap Picture) held) ? held.Picture : null;

		// One picture per row whose window has an icon, made when the icon is new to the row. The pictures of rows gone, or whose icon went or
		// changed, are taken out and handed back for the caller to dispose once the cells hold their new picture or the glyph (FillRows)
		private List<Bitmap> TakePictures()
		{
			List<Bitmap> replaced = new List<Bitmap>();
			Dictionary<string, ProgramIcon> icons = this._windows.ToDictionary(KeyOf, w => w.Icon, StringComparer.Ordinal);
			foreach (string key in this._pictures.Keys.ToList())
			{
				if (!icons.TryGetValue(key, out ProgramIcon icon) || !ReferenceEquals(icon, this._pictures[key].Icon))
				{
					replaced.Add(this._pictures[key].Picture);
					this._pictures.Remove(key);
				}
			}

			foreach (KeyValuePair<string, ProgramIcon> row in icons.Where(r => r.Value != null && !this._pictures.ContainsKey(r.Key)))
			{
				this._pictures[row.Key] = (row.Value, row.Value.ToBitmap());
			}

			return replaced;
		}

		/// <summary>A row's key: its program and title; listed by process the program alone, whose window's title may change while the dialog is open.</summary>
		internal static string KeyOf(OpenWindowRow window) => window.Match == EntryMatch.Process ? window.Program : window.Program + "\n" + window.Title;

		private void ShowRows()
		{
			string query = (this._search.TextValue ?? string.Empty).Trim();
			List<OpenWindowRow> shown = this._windows.Where(w => query.Length == 0 || w.Title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
				|| w.Program.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
			this.Quietly(() =>
			{
				this.Table.SetRows(shown.Select(w => new TableRow(KeyOf(w), null, null, w.Program) { NameText = w.Title }));
				this.Table.SelectedKey = this._selected != null && shown.Any(w => KeyOf(w) == this._selected) ? this._selected : null;
			});
			this.Canvas.FlushLayout();
			this.FillRows();
			int added = this._windows.Count(w => w.Ticked);
			Layout.ElementData footer = this.Canvas.LayoutView.Elements.FirstOrDefault(e => e.Text?.Key == AddedRow || e.Text?.Key == AddedOneRow);
			if (footer != null)
			{
				this.Canvas.SetNodeText(footer.Name, this.Row(added == 1 ? AddedOneRow : AddedRow, added.ToString(CultureInfo.CurrentCulture)));
			}
		}

		// Each row's tick as its window has an entry, wired once, and its icon: the row's picture, or the glyph while it has none (a row made
		// again on a search or a selection takes its picture here too)
		private void FillRows()
		{
			foreach (OpenWindowRow window in this._windows)
			{
				IconElement icon = this.Table.Cell<IconElement>(KeyOf(window), 1);
				if (icon != null)
				{
					icon.Picture = this.PictureOf(KeyOf(window));
				}

				CheckBoxElement tick = this.Table.Cell<CheckBoxElement>(KeyOf(window), 0);
				if (tick == null)
				{
					continue;
				}

				if (tick.Checked != window.Ticked)
				{
					this.Quietly(() => tick.Checked = window.Ticked);
				}

				if (this._wired.Add(tick))
				{
					OpenWindowRow row = window;
					tick.CheckedChanged += (sender, e) =>
					{
						if (!this._quiet)
						{
							this.WindowTicked?.Invoke(row.Program, row.Title, tick.Checked);
						}
					};
				}
			}
		}

		private void Quietly(Action change)
		{
			bool was = this._quiet;
			this._quiet = true;
			try
			{
				change();
			}
			finally
			{
				this._quiet = was;
			}
		}

		public void Dispose()
		{
			this.Dialog.Dispose();
			foreach ((ProgramIcon _, Bitmap picture) in this._pictures.Values)
			{
				picture.Dispose();
			}

			this._pictures.Clear();
		}
	}
}
