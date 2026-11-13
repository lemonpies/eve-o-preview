using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Keys…" editors of the Hotkeys page (settings GUI step 10). A list's button opens its editor in a dialog, which shows
	// every key of the list; the box beside the button keeps showing the first key. The presenter saves each change at once
	// (MainFormPresenter.HotkeysLists.cs), and refuses a key another list holds with what holds it
	public partial class MainForm
	{
		private readonly Dictionary<ViewHotkeyList, Button> _hotkeyListButtons = new Dictionary<ViewHotkeyList, Button>();
		private DialogBase _hotkeyListDialog;

		public Action<ViewHotkeyList, int> HotkeyListEditRequested { get; set; }
		public Action<ViewHotkeyList, int, List<string>> HotkeyListChanged { get; set; }
		public Func<ViewHotkeyList, int, string, string> HotkeyListRefusalRequested { get; set; }

		// Test seam: runs a list's dialog in place of ShowDialog (null: shown modally). A test acts on the dialog while it is
		// open, and no window is shown
		internal Action<DialogBase> HotkeyListDialogRun { get; set; }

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

		// The editor's dialog, shown by the presenter's request. The dialog is disposed when it closes
		public void ShowHotkeyListEditor(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys)
		{
			DialogBase dialog = this.BuildHotkeyListDialog(list, groupIndex, keys, out _);
			this._hotkeyListDialog = dialog;
			dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._hotkeyListDialog, dialog))
				{
					this._hotkeyListDialog = null;
				}
			};
			this.RunPopup(dialog, this.HotkeyListDialogRun, null);
		}

		// Closes the open editor (its dialog's result is Cancel); nothing is saved by that. The presenter closes it when a change
		// is refused because the profile or the configuration changed while the editor was open
		public void CloseHotkeyListEditor()
		{
			if (this._hotkeyListDialog != null)
			{
				this._hotkeyListDialog.DialogResult = DialogResult.Cancel;
			}
		}

		// The dialog with the list's editor, its OK button closes it; nothing is saved by OK, every change was saved as it was made
		internal DialogBase BuildHotkeyListDialog(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys, out HotkeyListEditor editor)
		{
			bool cycleList = (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
			if (cycleList)
			{
				this.EnsurePageBuilt("CharactersTabPage");
			}
			else
			{
				this.EnsurePageBuilt(MainForm.ProfileGeneralTab);
			}

			DialogBase dialog = this.CreateDialog(this.HotkeyListTitle(list, groupIndex), new Size(420, 302));
			string tab = cycleList ? "CharactersTabPage" : "ProfileGeneralTabPage";

			HotkeyListEditor created = new HotkeyListEditor
			{
				Location = new Point(12, 12),
				// Tall enough for the list to keep some rows when the hint and a refusal wrap to a few lines each
				Size = new Size(396, 240),
				HintText = this.TabText(tab, "KeyListHint", "Mouse buttons and the mouse wheel work as keys too. The box on the page shows the first key."),
				EmptyReason = this.TabText(tab, "KeyListEmpty", "Hotkey cannot be empty."),
				DuplicateReason = this.TabText(tab, "KeyListDuplicate", "This key is already in this list."),
				PendingText = this.TabText(tab, "KeyListPending", "Click “Add” to keep this key."),
				RefusalCallback = key => this.HotkeyListRefusalRequested?.Invoke(list, groupIndex, key)
			};
			created.AddButton.Text = this.TabText(tab, "KeyListAddButton", "Add");
			created.ReplaceButton.Text = this.TabText(tab, "KeyListReplaceButton", "Replace");
			created.RemoveButton.Text = this.TabText(tab, "KeyListRemoveButton", "Remove");
			created.Hotkeys = new List<string>(keys ?? new List<string>());
			created.HotkeysChanged += (sender, e) => this.HotkeyListChanged?.Invoke(list, groupIndex, created.Hotkeys);

			Button okButton = new Button
			{
				Name = "OkButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK,
				Location = new Point(333, 264),
				Size = new Size(75, 26)
			};

			dialog.Controls.Add(created);
			dialog.Controls.Add(okButton);
			dialog.AcceptButton = okButton;
			dialog.CancelButton = okButton;
			// Enter adds a key that waits in the box (it is not in the list yet, and OK would drop it); with none waiting it presses OK, as
			// HP-01 has it. Esc and OK drop a waiting key, the line under the box says it is not kept yet
			created.PendingKeyChanged += (sender, e) => dialog.AcceptButton = created.HasPendingKey ? created.AddButton : okButton;

			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			editor = created;
			return dialog;
		}

		// "Keys of <the list's label>", and for a cycle group "Keys of cycle group <name>: <Forward or Back>"; the labels are the
		// page's own, in the window's language
		private string HotkeyListTitle(ViewHotkeyList list, int groupIndex)
		{
			string labelName;
			switch (list)
			{
				case ViewHotkeyList.MinimizeAll:
					labelName = "MinimizeAllLabel";
					break;
				case ViewHotkeyList.RefreshAll:
					labelName = "RefreshAllLabel";
					break;
				case ViewHotkeyList.HideAllPreviews:
					labelName = "HideAllPreviewsLabel";
					break;
				case ViewHotkeyList.ToggleHotkeys:
					labelName = "ToggleHotkeysLabel";
					break;
				case ViewHotkeyList.CycleForward:
					labelName = "CycleGroupForwardLabel";
					break;
				default:
					labelName = "CycleGroupBackLabel";
					break;
			}

			bool cycleList = (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
			string label;
			if (cycleList)
			{
				Control[] found = this._cycleGroupsDialog?.Controls.Find(labelName, true);
				label = (found != null && found.Length > 0 && found[0] is Label l) ? l.Text.Trim(' ', ':') : this.TabText("CharactersTabPage", labelName, (list == ViewHotkeyList.CycleForward) ? "Forward" : "Back").Trim(' ', ':');
				bool groupExists = (this._cycleGroupNames != null) && (groupIndex >= 0) && (groupIndex < this._cycleGroupNames.Count);
				string group = groupExists ? this._cycleGroupNames[groupIndex] : string.Empty;
				return LocalizationExtensions.Format(this.TabText("CharactersTabPage", "KeyListGroupTitle", "Keys of cycle group {0}: {1}"), "Keys of cycle group {0}: {1}", group, label);
			}

			Control[] foundGen = this._profileGeneralPage?.Controls.Find(labelName, true);
			label = (foundGen != null && foundGen.Length > 0 && foundGen[0] is Label gl) ? gl.Text.Trim(' ', ':') : this.TabText("ProfileGeneralTabPage", labelName, labelName).Trim(' ', ':');
			return LocalizationExtensions.Format(this.TabText("ProfileGeneralTabPage", "KeyListTitle", "Keys of {0}"), "Keys of {0}", label);
		}
	}
}
