using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.View.Controls
{
	// Editor for a list of hotkeys: shows the keys in a list, allows entering one via HotkeyInputControl,
	// and Add/Replace/Remove buttons writing through HotkeyListEdit. The refusal reason is shown inline
	// (SHOULD-8) with an optional hint text displayed beneath it (SHOULD-1).
	public class HotkeyListEditor : UserControl
	{
		private readonly ListBox _listBox;
		private readonly HotkeyInputControl _hotkeyInput;
		private readonly Button _addButton;
		private readonly Button _replaceButton;
		private readonly Button _removeButton;
		private readonly Label _errorLabel;
		private readonly Label _hintLabel;
		private readonly Label _pendingLabel;
		private readonly Panel _actionPanel;

		private List<string> _hotkeys = new List<string>();
		private Func<string, string> _refusalCallback;
		private bool _suppressSelectionChange;
		private bool _pendingKey;
		private string _emptyReason = "Hotkey cannot be empty.";
		private string _duplicateReason = "This hotkey is already in the list.";
		private string _pendingText = "Click Add to keep this key.";

		public event EventHandler HotkeysChanged;

		// Raised when HasPendingKey changes: the dialog makes Add the button Enter presses while a key waits in the box
		public event EventHandler PendingKeyChanged;

		public HotkeyListEditor()
		{
			this.SuspendLayout();

			this.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyListEditor", "Hotkeys list editor");
			this.AccessibleRole = AccessibleRole.Grouping;
			this.AutoSize = false;
			this.Size = new Size(this.LogicalToDeviceUnits(360), this.LogicalToDeviceUnits(180));

			this._listBox = new ListBox
			{
				TabIndex = 0,
				TabStop = true,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyList", "Hotkeys list"),
				AccessibleRole = AccessibleRole.List,
				IntegralHeight = false,
				Dock = DockStyle.Fill
			};
			this._listBox.SelectedIndexChanged += this.OnListBoxSelectedIndexChanged;

			this._actionPanel = new Panel
			{
				Dock = DockStyle.Bottom,
				AutoSize = false,
				TabIndex = 1
			};

			this._hotkeyInput = new HotkeyInputControl
			{
				TabIndex = 0,
				TabStop = true,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyInput", "Hotkey input"),
				AccessibleRole = AccessibleRole.Text,
				Width = this.LogicalToDeviceUnits(130),
				Location = new Point(0, this.LogicalToDeviceUnits(4))
			};
			this._hotkeyInput.HotkeyChanged += this.OnHotkeyInputChanged;

			this._addButton = new Button
			{
				Text = "Add",
				TabIndex = 1,
				TabStop = true,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyAdd", "Add hotkey"),
				AccessibleRole = AccessibleRole.PushButton,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Location = new Point(this._hotkeyInput.Right + this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(2))
			};
			this._addButton.Click += this.OnAddButtonClicked;

			this._replaceButton = new Button
			{
				Text = "Replace",
				TabIndex = 2,
				TabStop = true,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyReplace", "Replace hotkey"),
				AccessibleRole = AccessibleRole.PushButton,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Enabled = false,
				Location = new Point(this._addButton.Right + this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(2))
			};
			this._replaceButton.Click += this.OnReplaceButtonClicked;

			this._removeButton = new Button
			{
				Text = "Remove",
				TabIndex = 3,
				TabStop = true,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyRemove", "Remove hotkey"),
				AccessibleRole = AccessibleRole.PushButton,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Enabled = false,
				Location = new Point(this._replaceButton.Right + this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(2))
			};
			this._removeButton.Click += this.OnRemoveButtonClicked;

			this._errorLabel = new Label
			{
				TabIndex = 4,
				TabStop = false,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyRefusal", "Hotkey refusal reason"),
				AccessibleRole = AccessibleRole.StaticText,
				AutoSize = false,
				Text = string.Empty,
				Location = new Point(0, this._hotkeyInput.Bottom + this.LogicalToDeviceUnits(4))
			};

			this._hintLabel = new Label
			{
				TabIndex = 5,
				TabStop = false,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyHint", "Hotkey hint"),
				AccessibleRole = AccessibleRole.StaticText,
				AutoSize = false,
				Text = string.Empty,
				Location = new Point(0, this._errorLabel.Bottom + this.LogicalToDeviceUnits(2))
			};

			this._actionPanel.Controls.Add(this._hotkeyInput);
			this._actionPanel.Controls.Add(this._addButton);
			this._actionPanel.Controls.Add(this._replaceButton);
			this._actionPanel.Controls.Add(this._removeButton);
			this._pendingLabel = new Label
			{
				TabIndex = 6,
				TabStop = false,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HotkeyHint", "Hotkey hint"),
				AccessibleRole = AccessibleRole.StaticText,
				AutoSize = false,
				Text = string.Empty
			};

			this._actionPanel.Controls.Add(this._errorLabel);
			this._actionPanel.Controls.Add(this._pendingLabel);
			this._actionPanel.Controls.Add(this._hintLabel);

			this.Controls.Add(this._listBox);
			this.Controls.Add(this._actionPanel);

			this.RelayoutControls();
			this.ResumeLayout(false);
		}

		public List<string> Hotkeys
		{
			get => new List<string>(this._hotkeys);
			set
			{
				this._hotkeys = (value != null) ? new List<string>(value) : new List<string>();
				this.RefreshListBox();
				this.ClearError();
				this.UpdateButtonsState();
			}
		}

		public Func<string, string> RefusalCallback
		{
			get => this._refusalCallback;
			set => this._refusalCallback = value;
		}

		public string HintText
		{
			get => this._hintLabel.Text;
			set
			{
				this._hintLabel.Text = value ?? string.Empty;
				this.RelayoutControls();
			}
		}

		public string InlineError
		{
			get => this._errorLabel.Text;
			private set
			{
				this._errorLabel.Text = value ?? string.Empty;
				this.RelayoutControls();
				this.UpdatePendingKey();
			}
		}

		// The text shown while a key waits in the box to be added
		public string PendingText
		{
			get => this._pendingText;
			set
			{
				this._pendingText = value ?? string.Empty;
				this.UpdatePendingKey();
			}
		}

		// The line under the box that says a key waits to be added: empty when none waits, or when a refusal is shown instead
		public string PendingMessage => this._pendingLabel.Text;

		// The box holds a key that is not in the list: it is kept only by Add (or Replace); OK and Esc drop it
		public bool HasPendingKey
		{
			get
			{
				Keys key = this._hotkeyInput.Hotkey;
				return (key != Keys.None) && !this._hotkeys.Any(item => HotkeyText.Parse(item) == key);
			}
		}

		// The line that says what to do with a waiting key, shown while no refusal is (the refusal says what is wrong with the key)
		private void UpdatePendingKey()
		{
			bool pending = this.HasPendingKey;
			string text = (pending && string.IsNullOrEmpty(this._errorLabel.Text)) ? this._pendingText : string.Empty;
			if (this._pendingLabel.Text != text)
			{
				this._pendingLabel.Text = text;
				this.RelayoutControls();
			}

			if (pending != this._pendingKey)
			{
				this._pendingKey = pending;
				this.PendingKeyChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public string EmptyReason
		{
			get => this._emptyReason;
			set => this._emptyReason = value ?? string.Empty;
		}

		public string DuplicateReason
		{
			get => this._duplicateReason;
			set => this._duplicateReason = value ?? string.Empty;
		}


		public HotkeyInputControl InputControl => this._hotkeyInput;
		public ListBox ListBox => this._listBox;
		public Button AddButton => this._addButton;
		public Button ReplaceButton => this._replaceButton;
		public Button RemoveButton => this._removeButton;

		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);
			this.RelayoutControls();
		}

		private void RelayoutControls()
		{
			if ((this._hotkeyInput == null) || (this._actionPanel == null))
			{
				return;
			}

			int pad = this.LogicalToDeviceUnits(4);
			this._hotkeyInput.Location = new Point(0, pad);
			this._addButton.Location = new Point(this._hotkeyInput.Right + pad, pad);
			this._replaceButton.Location = new Point(this._addButton.Right + pad, pad);
			this._removeButton.Location = new Point(this._replaceButton.Right + pad, pad);

			// The texts wrap to the editor's width, so a long hint or refusal stays inside the dialog (review finding 1)
			int width = this.ClientSize.Width;
			this._errorLabel.Size = HotkeyListEditor.WrappedSize(this._errorLabel, width);
			this._pendingLabel.Size = HotkeyListEditor.WrappedSize(this._pendingLabel, width);
			this._hintLabel.Size = HotkeyListEditor.WrappedSize(this._hintLabel, width);

			int y = this._hotkeyInput.Bottom + pad;
			this._errorLabel.Location = new Point(0, y);
			if (!string.IsNullOrEmpty(this._errorLabel.Text))
			{
				y = this._errorLabel.Bottom + this.LogicalToDeviceUnits(2);
			}

			this._pendingLabel.Location = new Point(0, y);
			if (!string.IsNullOrEmpty(this._pendingLabel.Text))
			{
				y = this._pendingLabel.Bottom + this.LogicalToDeviceUnits(2);
			}

			this._hintLabel.Location = new Point(0, y);
			int totalBottom = !string.IsNullOrEmpty(this._hintLabel.Text)
				? this._hintLabel.Bottom + pad
				: (!string.IsNullOrEmpty(this._pendingLabel.Text)
					? this._pendingLabel.Bottom + pad
					: (!string.IsNullOrEmpty(this._errorLabel.Text) ? this._errorLabel.Bottom + pad : this._hotkeyInput.Bottom + pad));

			this._actionPanel.Height = totalBottom;
		}

		// A label's size for its text wrapped to the width given: a label that sizes itself (AutoSize) would be one line as wide as its
		// text, and the dialog would cut it at its edge. No width (the editor not sized yet) means no wrap, and a later layout fixes it
		private static Size WrappedSize(Label label, int width)
		{
			return label.GetPreferredSize((width > 0) ? new Size(width, 0) : Size.Empty);
		}

		private void OnListBoxSelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressSelectionChange)
			{
				return;
			}

			int index = this._listBox.SelectedIndex;
			if ((index >= 0) && (index < this._hotkeys.Count))
			{
				Keys key = HotkeyText.Parse(this._hotkeys[index]);
				this._hotkeyInput.SetHotkeySilently(key);
				this.InlineError = string.Empty;
			}

			this.UpdateButtonsState();
		}

		private void OnHotkeyInputChanged(object sender, EventArgs e)
		{
			this.ValidateCurrentInput();
			this.UpdateButtonsState();
		}

		private bool ValidateCurrentInput()
		{
			if (this._hotkeyInput.Hotkey == Keys.None)
			{
				this.InlineError = string.Empty;
				return true;
			}

			string mouseRefusal = HotkeyText.RefusalReason(this._hotkeyInput.Hotkey);
			if (mouseRefusal != null)
			{
				this.InlineError = mouseRefusal;
				return false;
			}

			if (this._refusalCallback != null)
			{
				string keyText = HotkeyText.Format(this._hotkeyInput.Hotkey);
				string pageRefusal = this._refusalCallback(keyText);
				if (pageRefusal != null)
				{
					this.InlineError = pageRefusal;
					return false;
				}
			}

			this.InlineError = string.Empty;
			return true;
		}

		private void OnAddButtonClicked(object sender, EventArgs e)
		{
			if (this._hotkeyInput.Hotkey == Keys.None)
			{
				this.InlineError = this._emptyReason;
				return;
			}

			if (!this.ValidateCurrentInput())
			{
				return;
			}

			string keyText = HotkeyText.Format(this._hotkeyInput.Hotkey);
			Keys inputKey = this._hotkeyInput.Hotkey;

			bool added = HotkeyListEdit.Add(
				this._hotkeys,
				keyText,
				other => HotkeyText.Parse(other) == inputKey,
				out List<string> updated,
				out HotkeyListEditReason reason);

			if (!added)
			{
				this.InlineError = this.FormatReason(reason);
				return;
			}

			this._hotkeys = updated;
			this.RefreshListBox();
			this._listBox.SelectedIndex = this._hotkeys.Count - 1;
			this.InlineError = string.Empty;
			this.UpdateButtonsState();
			this.HotkeysChanged?.Invoke(this, EventArgs.Empty);
		}

		private void OnReplaceButtonClicked(object sender, EventArgs e)
		{
			int index = this._listBox.SelectedIndex;
			if (index < 0)
			{
				return;
			}

			if (this._hotkeyInput.Hotkey == Keys.None)
			{
				this.InlineError = this._emptyReason;
				return;
			}

			if (!this.ValidateCurrentInput())
			{
				return;
			}

			string keyText = HotkeyText.Format(this._hotkeyInput.Hotkey);
			Keys inputKey = this._hotkeyInput.Hotkey;

			bool replaced = HotkeyListEdit.Replace(
				this._hotkeys,
				index,
				keyText,
				other => HotkeyText.Parse(other) == inputKey,
				out List<string> updated,
				out HotkeyListEditReason reason);

			if (!replaced)
			{
				this.InlineError = this.FormatReason(reason);
				return;
			}

			this._hotkeys = updated;
			this.RefreshListBox();
			this._listBox.SelectedIndex = index;
			this.InlineError = string.Empty;
			this.UpdateButtonsState();
			this.HotkeysChanged?.Invoke(this, EventArgs.Empty);
		}

		private string FormatReason(HotkeyListEditReason reason)
		{
			switch (reason)
			{
				case HotkeyListEditReason.Empty:
					return this._emptyReason;
				case HotkeyListEditReason.Duplicate:
					return this._duplicateReason;
				default:
					return string.Empty;
			}
		}

		private void OnRemoveButtonClicked(object sender, EventArgs e)
		{
			int index = this._listBox.SelectedIndex;
			if (index < 0)
			{
				return;
			}

			this._hotkeys = HotkeyListEdit.Remove(this._hotkeys, index);
			this.RefreshListBox();
			if (this._listBox.Items.Count > 0)
			{
				this._listBox.SelectedIndex = Math.Min(index, this._listBox.Items.Count - 1);
			}
			else
			{
				this._hotkeyInput.SetHotkeySilently(Keys.None);
			}

			this.InlineError = string.Empty;
			this.UpdateButtonsState();
			this.HotkeysChanged?.Invoke(this, EventArgs.Empty);
		}

		private void RefreshListBox()
		{
			this._suppressSelectionChange = true;
			try
			{
				int selected = this._listBox.SelectedIndex;
				this._listBox.BeginUpdate();
				this._listBox.Items.Clear();
				foreach (string key in this._hotkeys)
				{
					this._listBox.Items.Add(key);
				}
				this._listBox.EndUpdate();

				if ((selected >= 0) && (selected < this._listBox.Items.Count))
				{
					this._listBox.SelectedIndex = selected;
				}
			}
			finally
			{
				this._suppressSelectionChange = false;
			}
		}

		private void UpdateButtonsState()
		{
			bool hasSelection = this._listBox.SelectedIndex >= 0;
			this._replaceButton.Enabled = hasSelection && (this._hotkeyInput.Hotkey != Keys.None);
			this._removeButton.Enabled = hasSelection;
			this.UpdatePendingKey();
		}

		private void ClearError()
		{
			this.InlineError = string.Empty;
		}
	}
}
