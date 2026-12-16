using System.Globalization;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The Import cycle groups window now open, or null (a test seam: a test reads it from inside the modal run)
		internal CycleGroupsImportWindow OpenCycleGroupsImportWindow { get; private set; }

		// The Import cycle groups window (04-cycle-groups-import): the drawn dialog over the window it opens over, on a tab, asking the
		// presenter through source while it is open; a file that can't be read is the drawn File Not Read over the window (B26). Browse… is
		// Windows' open dialog over the window. It returns when the player closes the window (Close, the "×" or Esc)
		public void ShowCycleGroupsImport(CycleGroupsImportTab tab, CycleGroupsImportSource source)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			CycleGroupsImportWindow window = CycleGroupsImportWindow.Open(language);
			using (window.Dialog)
			{
				// The window it opens over: the Cycle groups window while its "Add from launcher…" opened it (as the question before it did),
				// else the modal window open over the settings window, else the settings window. Once it is the open one, the dialogs it asks
				// open over it (ModalWindowToOpenOver)
				System.Windows.Forms.IWin32Window over = ((this._cycleGroupsDialog != null) && !this._cycleGroupsDialog.IsDisposed)
					? this._cycleGroupsDialog
					: (System.Windows.Forms.IWin32Window)this.ModalWindowToOpenOver(null) ?? this;
				window.ScanRequested = source.Scan;
				window.NameInUse = source.NameInUse;
				window.ProfileChanged = source.ProfileChanged;
				window.BringInRequested = source.BringIn;
				window.BrowseRequested = () => this.PromptImportPathOver(window.Dialog);
				window.ReadRequested = path =>
				{
					CycleGroupsFileRead read = source.Read?.Invoke(path);
					if (read != null && read.Rows == null)
					{
						// Over the window once it shows; the path it opens with is read before, so its message is over the window behind
						this.ShowFileNotRead(read.RefusalLine, ReferenceEquals(this.OpenCycleGroupsImportWindow, window) ? window.Dialog : over, language);
					}

					return read?.Rows;
				};
				window.Start(tab, source.NewestPath);
				this.OpenCycleGroupsImportWindow = window;
				try
				{
					window.Dialog.ShowOver(over);
				}
				finally
				{
					this.OpenCycleGroupsImportWindow = null;
				}
			}
		}

		// B26: the drawn File Not Read (rows a912a36971, b953793a6f with the error's line, dab95d005a without), over the import window
		private void ShowFileNotRead(int line, System.Windows.Forms.IWin32Window over, string language)
		{
			(string title, string text) = MainForm.ProfilesMessageRows[line > 0 ? ProfilesMessage.FileNotReadAtLine : ProfilesMessage.FileNotRead];
			string[] args = line > 0 ? new[] { line.ToString(CultureInfo.CurrentCulture) } : new string[0];
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row(title, language), ProfilesPage.Row(text, language, args),
				ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.Cycle), over);
		}
	}
}
