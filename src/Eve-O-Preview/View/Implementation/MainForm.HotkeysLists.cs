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
	// The "Keys…" editors of the Hotkeys page (settings GUI step 10). A list's button opens its editor, the drawn Keys… window
	// (KeysWindow), which shows every key of the list; the box beside the button keeps showing the first key. The presenter saves each
	// change at once (MainFormPresenter.HotkeysLists.cs), and refuses a key another list holds with what holds it
	public partial class MainForm
	{
		private readonly Dictionary<ViewHotkeyList, Button> _hotkeyListButtons = new Dictionary<ViewHotkeyList, Button>();
		private DialogWindow _hotkeyListDialog;
		private KeysWindow _keysWindow;

		public Action<ViewHotkeyList, int> HotkeyListEditRequested { get; set; }
		public Action<ViewHotkeyList, int, List<string>> HotkeyListChanged { get; set; }
		public Func<ViewHotkeyList, int, string, HotkeyRefusal> HotkeyListRefusalRequested { get; set; }

		// The "Keys…" button beside a list's first-key box; a cycle list's button edits the list of the selected group. Each button
		// has a name of its own, since a locale text is looked up by name and the six share one text (RefreshHotkeyListButtons)
		private Button CreateHotkeyListButton(ViewHotkeyList list, HotkeyInputControl box)
		{
			bool cycleList = (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
			Button button = new Button
			{
				Name = MainForm.HotkeyListButtonName(list),
				Text = this.TabText("ProfileGeneralTabPage", "KeysButton", "Keys…"),
				Location = new Point(box.Right + 4, box.Top),
				// As wide as the text of the window's language needs (at least 64), as high as the box beside it
				AutoSize = true,
				// Shrinks with the text too: a width it had in a longer language would stay after the change back
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(64, box.Height),
				MaximumSize = new Size(0, box.Height)
			};
			button.Click += (sender, e) => this.HotkeyListEditRequested?.Invoke(list, cycleList ? this._selectedCycleGroupIndex : -1);
			this._hotkeyListButtons[list] = button;
			return button;
		}

		private static string HotkeyListButtonName(ViewHotkeyList list)
		{
			switch (list)
			{
				case ViewHotkeyList.MinimizeAll:
					return "MinimizeAllKeysButton";
				case ViewHotkeyList.RefreshAll:
					return "RefreshAllKeysButton";
				case ViewHotkeyList.HideAllPreviews:
					return "HideAllPreviewsKeysButton";
				case ViewHotkeyList.ToggleHotkeys:
					return "ToggleHotkeysKeysButton";
				case ViewHotkeyList.CycleForward:
					return "CycleForwardKeysButton";
				default:
					return "CycleBackwardKeysButton";
			}
		}

		// The buttons' text and accessible names, in the window's language. Called when the language changes and when the page's
		// group detail is pushed: a cycle list's accessible name names its group
		internal void RefreshHotkeyListButtons()
		{
			if (this._hotkeyListButtons.Count == 0)
			{
				return;
			}

			string text = this.ProfileGeneralText("KeysButton", this.TabText("ProfileGeneralTabPage", "KeysButton", "…"));
			foreach (KeyValuePair<ViewHotkeyList, Button> entry in this._hotkeyListButtons)
			{
				bool cycleList = (entry.Key == ViewHotkeyList.CycleForward) || (entry.Key == ViewHotkeyList.CycleBackward);
				entry.Value.Text = text;
				int cycleIndex = this._selectedCycleGroupIndex;
				entry.Value.AccessibleName = this.HotkeyListTitle(entry.Key, cycleList ? cycleIndex : -1);
			}
		}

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

		// "Keys of <the list's label>", and for a cycle group "Keys of Cycle group “<name>” (forward or backward)", in the window's language
		private string HotkeyListTitle(ViewHotkeyList list, int groupIndex)
		{
			return KeysWindow.TitleOf(list, this.CycleGroupNameAt(list, groupIndex), LocalizationExtensions.CurrentLanguage);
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
