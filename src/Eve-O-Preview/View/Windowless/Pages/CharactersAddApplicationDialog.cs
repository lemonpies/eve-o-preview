using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Add application dialog (D1): 480 px, the open windows of other programs in a table (Add / Window / Program), searched by the box
	/// above it and read again by Refresh; a tick makes a window an entry of the Characters page, unticking takes its entry away; the footer
	/// counts the entries ("{0} applications added", "{0} application added" for one); Close. The dialog keeps no setting: the host gives it
	/// the open windows and hands each tick on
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

		/// <summary>The rows shown now, by key (program and title).</summary>
		internal IReadOnlyList<string> Shown => this.Table.Keys;

		internal string Row(string key, params string[] args) => ProfilesPage.Row(key, this._language, args);

		/// <summary>The open windows, read afresh, in the order they come; the search, the ticks and the selected window as they stand.</summary>
		internal void SetWindows(IReadOnlyList<OpenWindowRow> windows)
		{
			// One row per key (program and title): two windows alike are one row, the first kept, so the table never holds a key twice
			this._windows = (windows ?? Array.Empty<OpenWindowRow>()).GroupBy(KeyOf, StringComparer.Ordinal).Select(same => same.First()).ToList();
			this.ShowRows();
		}

		internal static string KeyOf(OpenWindowRow window) => window.Program + "\n" + window.Title;

		private void ShowRows()
		{
			string query = (this._search.TextValue ?? string.Empty).Trim();
			List<OpenWindowRow> shown = this._windows.Where(w => query.Length == 0 || w.Title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
				|| w.Program.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
			this.Quietly(() =>
			{
				this.Table.SetRows(shown.Select(w => new TableRow(KeyOf(w), null, w.Title, w.Program)));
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

		// Each row's tick as its window has an entry, wired once
		private void FillRows()
		{
			foreach (OpenWindowRow window in this._windows)
			{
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
		}
	}
}
