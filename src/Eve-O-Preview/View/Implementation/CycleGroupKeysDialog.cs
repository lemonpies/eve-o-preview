using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The window that asks a new cycle group's keys right after its name (the design rule of 2026-10-27): the forward and the back key
	// in the capture boxes of the Cycle groups window, with OK and Skip. Skip (also Esc and the close box), or OK with both boxes empty,
	// leaves the keys to the presenter's default pair; a line says what that gives. Every key pressed is checked by the presenter as a
	// hotkey box's key is (refuse): a refused key is named in a message and the box keeps the key it had. Made when it is asked and
	// disposed when it closes; nothing is saved here
	internal sealed class CycleGroupKeysDialog : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly Func<bool, Keys, Keys, bool> _refuse;
		// Above zero while a box is put back after a refusal: its event then reports nothing
		private int _filling;
		// The key each box held last, which a refused key gives back
		private Keys _forward;
		private Keys _backward;

		private Label _forwardLabel;
		private Label _backLabel;

		public CycleGroupKeysDialog(MainForm owner, string groupName, string skipHint, Func<bool, Keys, Keys, bool> refuse)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._refuse = refuse;
			this.Name = "CycleGroupKeysDialog";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "CycleGroupKeysRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this.IntroLabel = this.NewWrappingLabel("CycleGroupKeysIntroLabel");
			root.Controls.Add(this.IntroLabel);
			root.Controls.Add(this.BuildKeysTable());
			this.SkipHintLabel = this.NewWrappingLabel("CycleGroupKeysSkipHintLabel");
			this.SkipHintLabel.ForeColor = SystemColors.GrayText;
			root.Controls.Add(this.SkipHintLabel);
			// Esc and the close box are Skip, which still makes the group: said here so nobody takes Esc for "cancel the add"
			this.EscHintLabel = this.NewWrappingLabel("CycleGroupKeysEscHintLabel");
			this.EscHintLabel.ForeColor = SystemColors.GrayText;
			root.Controls.Add(this.EscHintLabel);
			root.Controls.Add(this.BuildButtonsRow());
			this.Controls.Add(root);

			this.ApplyTexts(groupName, skipHint);
			this._owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.PerformLayout();
			// The OK button has the focus, not a box: a box captures what is pressed while it has the focus
			this.ActiveControl = this.OkButton;
		}

		public Label IntroLabel { get; }
		public HotkeyInputControl ForwardKeyBox { get; private set; }
		public HotkeyInputControl BackKeyBox { get; private set; }
		public Label SkipHintLabel { get; }
		public Label EscHintLabel { get; }
		public Button OkButton { get; private set; }
		public Button SkipButton { get; private set; }

		// What the player chose, by how the window closed: OK gives the boxes' keys, anything else (Skip, Esc, the close box) is Skip
		public CycleGroupKeysChoice ChoiceFor(DialogResult result)
		{
			return (result == DialogResult.OK)
				? new CycleGroupKeysChoice(false, this.ForwardKeyBox.Hotkey, this.BackKeyBox.Hotkey)
				: CycleGroupKeysChoice.Skip;
		}

		private Label NewWrappingLabel(string name)
		{
			return new Label
			{
				Name = name,
				AutoSize = true,
				MaximumSize = new Size(this.U(380), 0),
				Margin = new Padding(0, 0, 0, this.U(8))
			};
		}

		private Control BuildKeysTable()
		{
			TableLayoutPanel table = new TableLayoutPanel
			{
				Name = "CycleGroupKeysTable",
				ColumnCount = 2,
				RowCount = 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

			this._forwardLabel = new Label { Name = "CycleGroupKeysForwardLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(8), this.U(6)) };
			this.ForwardKeyBox = this.NewKeyBox("CycleGroupKeysForwardBox", true);
			this._backLabel = new Label { Name = "CycleGroupKeysBackLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(8), 0) };
			this.BackKeyBox = this.NewKeyBox("CycleGroupKeysBackBox", false);
			this.BackKeyBox.Margin = Padding.Empty;

			table.Controls.Add(this._forwardLabel, 0, 0);
			table.Controls.Add(this.ForwardKeyBox, 1, 0);
			table.Controls.Add(this._backLabel, 0, 1);
			table.Controls.Add(this.BackKeyBox, 1, 1);
			return table;
		}

		private HotkeyInputControl NewKeyBox(string name, bool isForward)
		{
			HotkeyInputControl box = new HotkeyInputControl
			{
				Name = name,
				Width = this.U(HotkeyInputControl.DialogBoxWidth),
				Height = this.U(23),
				Margin = new Padding(0, 0, 0, this.U(6))
			};
			box.HotkeyChanged += (sender, e) => this.KeyPressed(box, isForward);
			return box;
		}

		// A key pressed into a box (or the box emptied): the presenter checks it against what holds keys and against the other box. A
		// refused key goes, and the box shows the key it had
		private void KeyPressed(HotkeyInputControl box, bool isForward)
		{
			if (this._filling > 0)
			{
				return;
			}

			Keys key = box.Hotkey;
			Keys other = isForward ? this.BackKeyBox.Hotkey : this.ForwardKeyBox.Hotkey;
			if ((key != Keys.None) && (this._refuse != null) && this._refuse(isForward, key, other))
			{
				this._filling++;
				try
				{
					box.SetHotkeySilently(isForward ? this._forward : this._backward);
				}
				finally
				{
					this._filling--;
				}

				return;
			}

			if (isForward)
			{
				this._forward = key;
			}
			else
			{
				this._backward = key;
			}
		}

		private Control BuildButtonsRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "CycleGroupKeysButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			// From the right: Skip (the window's cancel button: Esc and the close box are Skip too), then OK
			this.SkipButton = this.NewButton("CycleGroupKeysSkipButton", DialogResult.Cancel);
			this.SkipButton.Margin = Padding.Empty;
			this.OkButton = this.NewButton("CycleGroupKeysOkButton", DialogResult.OK);
			row.Controls.Add(this.SkipButton);
			row.Controls.Add(this.OkButton);
			this.AcceptButton = this.OkButton;
			this.CancelButton = this.SkipButton;
			return row;
		}

		private Button NewButton(string name, DialogResult result)
		{
			return new Button
			{
				Name = name,
				DialogResult = result,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = new Padding(0, 0, this.U(6), 0)
			};
		}

		private void ApplyTexts(string groupName, string skipHint)
		{
			const string intro = "Which keys take you through cycle group \"{0}\"? Click a box and press a key: forward goes to the next client, back to the one before. With a key in one box only, the other direction gets none.";
			this.Text = this._owner.CharactersText("NewGroupKeysTitle", "Keys of the new cycle group");
			this.IntroLabel.Text = LocalizationExtensions.Format(this._owner.CharactersText("NewGroupKeysIntro", intro), intro, groupName ?? string.Empty);
			this._forwardLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupForwardLabel", "Forward:");
			this._backLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupBackLabel", "Back:");
			this.SkipHintLabel.Text = skipHint ?? string.Empty;
			this.SkipHintLabel.Visible = !string.IsNullOrEmpty(skipHint);
			this.EscHintLabel.Text = this._owner.CharactersText("NewGroupKeysEscHint", "Esc, or closing this window, also means Skip.");
			this.OkButton.Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK");
			this.SkipButton.Text = this._owner.CharactersText("NewGroupKeysSkipButton", "Skip");
			this.ForwardKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));
			this.BackKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));
		}
	}
}
