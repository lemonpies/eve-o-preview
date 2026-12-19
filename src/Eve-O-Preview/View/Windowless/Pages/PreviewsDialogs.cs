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

		/// <summary>Custom log folder: the folder's box changed (a folder picked or typed).</summary>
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

		public void Dispose()
		{
			this.Dialog.Dispose();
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

					alternative.CheckedChanged += (sender, e) =>
					{
						Grey();
						this.AlternativeChanged?.Invoke(alternative.Checked);
					};
					folder.ValueChanged += (sender, e) => this.FolderChanged?.Invoke(folder.TextValue);
					browse.Clicked += (sender, e) => this.BrowseClicked?.Invoke();
					Grey();
					break;
			}
		}
	}
}
