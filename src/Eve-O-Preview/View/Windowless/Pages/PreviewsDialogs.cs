using System;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// One of the 02 Previews page's drawn dialogs (E2-E4): Other settings, Mouse on previews and Custom log folder, each its record's dialog
	/// view hosted in an engine dialog (DialogWindow.HostView, sized by its window-sizes.tsv row in the dialog's language), its "×" and Close
	/// closing it; modal over the settings window (02:1652). Its controls hand their edits on through its Actions; it keeps no setting
	/// </summary>
	internal sealed class PreviewsDialog : IDisposable
	{
		internal const string OtherSettingsView = "dialog-other-settings";
		internal const string MouseView = "dialog-mouse-on-previews";
		internal const string LogFolderView = "dialog-custom-log-folder";

		// The row that names the "×" for a screen reader (Close), and the Close button's id in every dialog of the record
		private const string CloseRow = "bbfa773e5a";
		private const string CloseKey = "btn:bbfa773e5a";

		// Other settings' controls (E2): the refresh period and the resize timeout (ms), and Wine compatibility mode, greyed in the Windows build
		internal const string RefreshPeriodKey = "num@c69e1cca49";
		internal const string ResizeTimeoutKey = "num@ba23834b57";
		internal const string WineKey = "ck";

		// Custom log folder's controls (E4): Use alternative logs location, the folder's box and Browse…, greyed while it is unticked
		internal const string AlternativeKey = "ck@da99391574";
		internal const string FolderKey = "tb:8488e310e1";
		internal const string BrowseKey = "btn.sm:c1b20f5242";

		private PreviewsDialog(string view, string language, LayoutTexts texts)
		{
			this.ViewName = view;
			this.Dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Cycle);
			bool handedOver = false;
			try
			{
				this.Dialog.DialogCanvas.Language = language;
				this.Built = this.Dialog.HostView(PreviewsPage.Data.View(view), texts, PreviewsPage.DataName + "/" + view);
				ButtonElement close = this.Find<ButtonElement>(PreviewsDialog.CloseKey);
				ButtonElement closeX = this.Built.Elements.Values.OfType<ButtonElement>().First(b => b.Name.StartsWith("dlg-x", StringComparison.Ordinal));
				closeX.ScreenReaderName = ProfilesPage.Row(PreviewsDialog.CloseRow, language);
				this.Dialog.BindHostedButtons(close, null, closeX);
				this.Dialog.Text = this.Built.Elements.Values.FirstOrDefault(e => e.Name.StartsWith("dlg-title", StringComparison.Ordinal))?.Text ?? string.Empty;
				this.Bind();
				handedOver = true;
			}
			finally
			{
				if (!handedOver)
				{
					this.Dialog.Dispose();
				}
			}
		}

		internal DialogWindow Dialog { get; }

		internal PageFromData.Built Built { get; }

		/// <summary>The dialog view it was built from.</summary>
		internal string ViewName { get; }

		/// <summary>Other settings: the refresh period (ms) changed.</summary>
		internal Action<decimal> RefreshPeriodChanged { get; set; }

		/// <summary>Other settings: the resize timeout (ms) changed.</summary>
		internal Action<decimal> ResizeTimeoutChanged { get; set; }

		/// <summary>Other settings: Wine compatibility mode changed (the Linux build only).</summary>
		internal Action<bool> WineChanged { get; set; }

		/// <summary>Custom log folder: Use alternative logs location changed.</summary>
		internal Action<bool> AlternativeChanged { get; set; }

		/// <summary>Custom log folder: the folder taken changed (a folder picked, a typed one done, or the box ticked again on its folder).</summary>
		internal Action<string> FolderChanged { get; set; }

		/// <summary>Custom log folder: Browse… clicked (Windows' folder picker, README 6).</summary>
		internal Action BrowseClicked { get; set; }

		/// <summary>The Other settings dialog in a language.</summary>
		internal static PreviewsDialog OtherSettings(string language, LayoutTexts texts = null)
		{
			return new PreviewsDialog(PreviewsDialog.OtherSettingsView, language, texts);
		}

		/// <summary>The Mouse on previews dialog in a language: its eight rows and its hint (E3).</summary>
		internal static PreviewsDialog MouseOnPreviews(string language, LayoutTexts texts = null)
		{
			return new PreviewsDialog(PreviewsDialog.MouseView, language, texts);
		}

		/// <summary>The Custom log folder dialog in a language.</summary>
		internal static PreviewsDialog CustomLogFolder(string language, LayoutTexts texts = null)
		{
			return new PreviewsDialog(PreviewsDialog.LogFolderView, language, texts);
		}

		/// <summary>An element of the dialog by its id, as its kind.</summary>
		internal T Find<T>(string key)
			where T : Element
		{
			return this.Built.Elements.TryGetValue(key, out Element element) && element is T found
				? found
				: throw new InvalidOperationException(PreviewsPage.DataName + "/" + this.ViewName + " draws no " + typeof(T).Name + " " + key);
		}

		/// <summary>
		/// Custom log folder: shows the saved folder (an empty one unticks the box), raising nothing; the folder shown is the one taken, so
		/// leaving the box unchanged saves nothing
		/// </summary>
		internal void ShowFolder(string folder)
		{
			folder ??= string.Empty;
			this._folderTaken = folder;
			this._showingFolder = true;
			try
			{
				this.Find<TextFieldElement>(PreviewsDialog.FolderKey).TextValue = folder;
				this.Find<CheckBoxElement>(PreviewsDialog.AlternativeKey).Checked = folder.Length > 0;
			}
			finally
			{
				this._showingFolder = false;
			}
		}

		// True while ShowFolder shows the saved folder: the box's tick greys or ungreys the folder's box and hands nothing on
		private bool _showingFolder;

		/// <summary>Custom log folder: a folder Browse… picked goes in the box and is taken at once, as one edit.</summary>
		internal void PickFolder(string folder)
		{
			this.Find<TextFieldElement>(PreviewsDialog.FolderKey).TextValue = folder ?? string.Empty;
			this.TakeFolder();
		}

		public void Dispose()
		{
			this.Dialog.Dispose();
		}

		// The folder the box last handed on (or showed when the dialog opened, ShowFolder): the box's text is handed on (FolderChanged) only
		// when it differs, and only while Use alternative logs location is ticked (unticked, the box greys and its old text is no setting)
		private string _folderTaken = string.Empty;

		private void TakeFolder()
		{
			if (this.ViewName != PreviewsDialog.LogFolderView || !this.Find<CheckBoxElement>(PreviewsDialog.AlternativeKey).Checked)
			{
				return;
			}

			string text = this.Find<TextFieldElement>(PreviewsDialog.FolderKey).TextValue ?? string.Empty;
			if (string.Equals(text, this._folderTaken, StringComparison.Ordinal))
			{
				return;
			}

			this._folderTaken = text;
			this.FolderChanged?.Invoke(text);
		}

		// Each dialog's controls: their edits handed on; Custom log folder's box and Browse… greyed while its box is unticked
		private void Bind()
		{
			switch (this.ViewName)
			{
				case PreviewsDialog.OtherSettingsView:
					NumberBoxElement refresh = this.Find<NumberBoxElement>(PreviewsDialog.RefreshPeriodKey);
					NumberBoxElement resize = this.Find<NumberBoxElement>(PreviewsDialog.ResizeTimeoutKey);
					CheckBoxElement wine = this.Find<CheckBoxElement>(PreviewsDialog.WineKey);
					// named for a screen reader by the label beside each (README 6)
					string language = this.Dialog.DialogCanvas.Language;
					refresh.ScreenReaderName = ProfilesPage.Row("c69e1cca49", language);
					resize.ScreenReaderName = ProfilesPage.Row("ba23834b57", language);
					// The value taken (a step or a typed value committed), not each key typed: the text alone changes no Number
					refresh.NumberChanged += (sender, e) => this.RefreshPeriodChanged?.Invoke(refresh.Number);
					resize.NumberChanged += (sender, e) => this.ResizeTimeoutChanged?.Invoke(resize.Number);
					wine.CheckedChanged += (sender, e) => this.WineChanged?.Invoke(wine.Checked);
#if LINUX
					wine.Enabled = true;
#else
					// greyed in the Windows build, as its hint says (02:1165)
					wine.Enabled = false;
#endif
					break;
				case PreviewsDialog.LogFolderView:
					CheckBoxElement alternative = this.Find<CheckBoxElement>(PreviewsDialog.AlternativeKey);
					TextFieldElement folder = this.Find<TextFieldElement>(PreviewsDialog.FolderKey);
					ButtonElement browse = this.Find<ButtonElement>(PreviewsDialog.BrowseKey);
					void Grey()
					{
						folder.Enabled = alternative.Checked;
						browse.Enabled = alternative.Checked;
					}

					// Unticked, the saved folder goes (the window's AlternativeChanged); ticked again, the folder the box still shows is the
					// setting again, so what the box shows is what is saved
					alternative.CheckedChanged += (sender, e) =>
					{
						Grey();
						if (this._showingFolder)
						{
							return;
						}

						this.AlternativeChanged?.Invoke(alternative.Checked);
						if (alternative.Checked)
						{
							this.TakeFolder();
						}
						else
						{
							this._folderTaken = string.Empty;
						}
					};
					// A typed folder is taken when the typing is done (Enter, which then closes as before, or the box losing the focus: a
					// click elsewhere, the window closing), never at each key, so a half-typed path is neither saved nor handed to the reader
					folder.EnterPressed = () =>
					{
						this.TakeFolder();
						return false;
					};
					folder.Box.LostFocus += (sender, e) => this.TakeFolder();
					this.Dialog.Finished += (sender, answer) => this.TakeFolder();
					browse.Clicked += (sender, e) => this.BrowseClicked?.Invoke();
					Grey();
					break;
			}
		}
	}
}
