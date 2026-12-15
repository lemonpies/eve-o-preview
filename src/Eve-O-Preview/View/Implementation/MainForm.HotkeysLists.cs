using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The "Keys…" editors of the General page (settings GUI step 10). A list's button opens its editor, the drawn Keys… window
	// (KeysWindow), which shows every key of the list; the box beside the button keeps showing the first key. The presenter saves each
	// change at once (MainFormPresenter.HotkeysLists.cs), and refuses a key another list holds with what holds it
	public partial class MainForm
	{
		private DialogWindow _hotkeyListDialog;
		private KeysWindow _keysWindow;

		public Action<ViewHotkeyList, int> HotkeyListEditRequested { get; set; }
		public Action<ViewHotkeyList, int, List<string>> HotkeyListChanged { get; set; }
		public Func<ViewHotkeyList, int, string, HotkeyRefusal> HotkeyListRefusalRequested { get; set; }

		// The Keys… window now open, or null (a test reads it from inside the modal run)
		internal KeysWindow OpenKeysWindow => this._keysWindow;

		// The Keys… window of a list, filled and wired to the presenter's requests, not yet shown (ShowHotkeyListEditor shows it; the tests
		// build it). A capture in its box that ends at the time limit shows its message over it
		internal KeysWindow BuildKeysWindow(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys, IReadOnlyCollection<string> held)
		{
			KeysWindow window = KeysWindow.Open(LocalizationExtensions.CurrentLanguage);
			HotkeyInputControl.SetNoKeyMessageHost(window.Dialog, this.ShowHotkeyNoKeyDetected);
			window.SetList(list, this.CycleGroupNameAt(list, groupIndex));
			window.RefusalOf = key => this.HotkeyListRefusalRequested?.Invoke(list, groupIndex, key);
			window.Fill(keys ?? new List<string>(), held);
			window.Changed = changed => this.HotkeyListChanged?.Invoke(list, groupIndex, changed.ToList());
			return window;
		}

		// The Keys… window, shown by the presenter's request over the window that opens it (the wizard while it is up); the keys the
		// presenter found held by another program are drawn as such (D13). It is disposed when it closes. On a shown window with no test
		// hook, ShowDialog runs on the next message-loop turn so a UI Automation InvokePattern.Invoke() on the button that opened the
		// window returns before the modal loop starts (lab r145, r153; the old dialog's RunPopup did the same)
		public void ShowHotkeyListEditor(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys, IReadOnlyCollection<string> held)
		{
			KeysWindow window = this.BuildKeysWindow(list, groupIndex, keys, held);
			DialogWindow dialog = window.Dialog;
			this._keysWindow = window;
			this._hotkeyListDialog = dialog;
			bool deferred = (DialogWindow.ShowHook == null) && this.IsHandleCreated && this.Visible;
			if (deferred)
			{
				this._openPopups.Add(dialog);
			}

			void ShowAndDispose()
			{
				try
				{
					if (!this.IsDisposed && (!deferred || (this.IsHandleCreated && this.Visible)) && !dialog.IsDisposed)
					{
						dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this);
					}
				}
				finally
				{
					this._openPopups.Remove(dialog);
					if (ReferenceEquals(this._keysWindow, window))
					{
						this._keysWindow = null;
						this._hotkeyListDialog = null;
					}

					dialog.Dispose();
				}
			}

			if (deferred)
			{
				this.BeginInvoke((Action)ShowAndDispose);
			}
			else
			{
				ShowAndDispose();
			}
		}

		// The keys Windows refused changed while the window is open (a key another program let go, or took)
		public void SetHotkeyListHeld(IReadOnlyCollection<string> held)
		{
			this._keysWindow?.SetHeld(held);
		}

		// Closes the open Keys… window (its answer is Cancel); nothing is saved by that. The presenter closes it when a change
		// is refused because the profile or the configuration changed while it was open
		public void CloseHotkeyListEditor()
		{
			this._hotkeyListDialog?.Close();
		}

		// The name of the cycle group a cycle list belongs to, or null for a global list or a group that is gone
		private string CycleGroupNameAt(ViewHotkeyList list, int groupIndex)
		{
			bool cycleList = (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
			bool groupExists = cycleList && (this._cycleGroupNames != null) && (groupIndex >= 0) && (groupIndex < this._cycleGroupNames.Count);
			return groupExists ? this._cycleGroupNames[groupIndex] : null;
		}
	}
}
