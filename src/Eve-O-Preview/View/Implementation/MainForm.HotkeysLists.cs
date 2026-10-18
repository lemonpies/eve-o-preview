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
		private Button _cycleForwardKeysButton;
		private Button _cycleBackwardKeysButton;

		public Action<ViewHotkeyList, int> HotkeyListEditRequested { get; set; }
		public Action<ViewHotkeyList, int, List<string>> HotkeyListChanged { get; set; }
		public Func<ViewHotkeyList, int, string, string> HotkeyListRefusalRequested { get; set; }

		// The "Keys…" button beside a list's first-key box; a cycle list's button edits the list of the selected group
		private Button CreateHotkeyListButton(ViewHotkeyList list, HotkeyInputControl box)
		{
			bool cycleList = (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
			Button button = new Button
			{
				Name = "KeysButton",
				Text = "Keys…",
				Location = new Point(box.Right + 4, box.Top),
				Size = new Size(64, box.Height)
			};
			button.Click += (sender, e) => this.HotkeyListEditRequested?.Invoke(list, cycleList ? this._cycleGroupsList.SelectedIndex : -1);
			return button;
		}

		// The editor's dialog, shown by the presenter's request (not shown here: a test builds it this way, and the dialog is
		// disposed when closed)
		public void ShowHotkeyListEditor(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys)
		{
			using DialogBase dialog = this.BuildHotkeyListDialog(list, groupIndex, keys, out _);
			dialog.ShowDialog(this);
		}

		// The dialog with the list's editor, its OK button closes it; nothing is saved by OK, every change was saved as it was made
		internal DialogBase BuildHotkeyListDialog(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys, out HotkeyListEditor editor)
		{
			DialogBase dialog = this.CreateDialog(this.HotkeyListTitle(list, groupIndex), new Size(420, 262));

			HotkeyListEditor created = new HotkeyListEditor
			{
				Location = new Point(12, 12),
				Size = new Size(396, 200),
				HintText = this.TabText("HotkeysTabPage", "KeyListHint", "Mouse buttons and the mouse wheel work as keys too. The box on the page shows the first key."),
				EmptyReason = this.TabText("HotkeysTabPage", "KeyListEmpty", "Hotkey cannot be empty."),
				DuplicateReason = this.TabText("HotkeysTabPage", "KeyListDuplicate", "This key is already in this list."),
				RefusalCallback = key => this.HotkeyListRefusalRequested?.Invoke(list, groupIndex, key)
			};
			created.AddButton.Text = this.TabText("HotkeysTabPage", "CycleGroupAddButton", "Add");
			created.ReplaceButton.Text = this.TabText("HotkeysTabPage", "KeyListReplaceButton", "Replace");
			created.RemoveButton.Text = this.TabText("HotkeysTabPage", "CycleGroupRemoveButton", "Remove");
			created.Hotkeys = new List<string>(keys ?? new List<string>());
			created.HotkeysChanged += (sender, e) => this.HotkeyListChanged?.Invoke(list, groupIndex, created.Hotkeys);

			Button okButton = new Button
			{
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK,
				Location = new Point(333, 224),
				Size = new Size(75, 26)
			};

			dialog.Controls.Add(created);
			dialog.Controls.Add(okButton);
			dialog.AcceptButton = okButton;
			dialog.CancelButton = okButton;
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

			string label = this._hotkeysPage.Controls.Find(labelName, true).OfType<Label>().Single().Text.Trim(' ', ':');
			if ((list != ViewHotkeyList.CycleForward) && (list != ViewHotkeyList.CycleBackward))
			{
				return string.Format(this.TabText("HotkeysTabPage", "KeyListTitle", "Keys of {0}"), label);
			}

			bool groupExists = (groupIndex >= 0) && (groupIndex < this._cycleGroupsList.Items.Count);
			string group = groupExists ? this._cycleGroupsList.Items[groupIndex].ToString() : string.Empty;
			return string.Format(this.TabText("HotkeysTabPage", "KeyListGroupTitle", "Keys of cycle group {0}: {1}"), group, label);
		}
	}
}
