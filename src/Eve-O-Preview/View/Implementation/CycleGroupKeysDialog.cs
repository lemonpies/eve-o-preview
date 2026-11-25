using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// What the New group question asks beyond the keys (the design of 2026-11-24): the name, with the generic name an empty box gives
	// ("Cycle group N" by the next free number), how many dropped characters the group starts with, and the presenter's check of a typed
	// name (null: the name is free; else why it can't be the group's, and the window keeps asking)
	internal sealed class NewCycleGroupQuestion
	{
		public NewCycleGroupQuestion(string genericName, int memberCount, Func<string, string> nameProblem)
		{
			this.GenericName = genericName ?? string.Empty;
			this.MemberCount = memberCount;
			this.NameProblem = nameProblem;
		}

		public string GenericName { get; }
		public int MemberCount { get; }
		public Func<string, string> NameProblem { get; }
	}

	// The window that asks a new cycle group's keys right after its name (the design rule of 2026-10-27): the forward and the back key
	// in the capture boxes of the Cycle groups window, with OK and Skip. Skip (also Esc and the close box), or OK with both boxes empty,
	// leaves the keys to the presenter's default pair; a line says what that gives. Every key pressed is checked by the presenter as a
	// hotkey box's key is (refuse): a refused key is named in a message and the box keeps the key it had. Made when it is asked and
	// disposed when it closes; nothing is saved here. With a NewCycleGroupQuestion it is the one question of New group and of a drop of
	// characters on it: a name box above the keys (empty: the generic name), the keys read by these same boxes, and the resume choice;
	// its second button is Cancel, which makes no group (Esc and the close box too), and OK with both key boxes empty still gives the
	// default pair
	internal sealed class CycleGroupKeysDialog : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly Func<bool, Keys, Keys, bool> _refuse;
		private readonly NewCycleGroupQuestion _newGroup;
		// Above zero while a box is put back after a refusal: its event then reports nothing
		private int _filling;
		// The key each box held last, which a refused key gives back
		private Keys _forward;
		private Keys _backward;

		private Label _nameLabel;
		private Label _forwardLabel;
		private Label _backLabel;

		public CycleGroupKeysDialog(MainForm owner, string groupName, string skipHint, Func<bool, Keys, Keys, bool> refuse, NewCycleGroupQuestion newGroup = null)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._refuse = refuse;
			this._newGroup = newGroup;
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
			if (this._newGroup != null)
			{
				// The dropped characters the group starts with, and the resume choice the Cycle groups window and the settings column offer
				this.MembersLabel = this.NewWrappingLabel("CycleGroupKeysMembersLabel");
				root.Controls.Add(this.MembersLabel);
				this.KeepPlaceCheckBox = new CheckBox
				{
					Name = "CycleGroupKeysKeepPlaceBox",
					AutoSize = true,
					MaximumSize = new Size(this.U(380), 0),
					Margin = new Padding(0, 0, 0, this.U(8))
				};
				root.Controls.Add(this.KeepPlaceCheckBox);
			}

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
			// The OK button has the focus, not a box: a box captures what is pressed while it has the focus. The New group question
			// starts in its name box: what is typed first is the name
			this.ActiveControl = (this.NameBox != null) ? (Control)this.NameBox : this.OkButton;
		}

		public Label IntroLabel { get; }
		// The New group question's name box and resume choice; null in the keys-only window
		public TextBox NameBox { get; private set; }
		public Label MembersLabel { get; }
		public CheckBox KeepPlaceCheckBox { get; }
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

		// The New group question's answer, by how the window closed: OK gives the name typed (empty: the generic name, left to the presenter),
		// the boxes' keys and the resume choice; anything else (Cancel, Esc, the close box) is null, and no group is made
		public NewCycleGroupChoice NewGroupChoiceFor(DialogResult result)
		{
			if ((result != DialogResult.OK) || (this.NameBox == null))
			{
				return null;
			}

			return new NewCycleGroupChoice(this.NameBox.Text, this.ChoiceFor(result), this.KeepPlaceCheckBox.Checked);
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

		// The name row (the New group question only), then the two key rows
		private Control BuildKeysTable()
		{
			bool withName = this._newGroup != null;
			TableLayoutPanel table = new TableLayoutPanel
			{
				Name = "CycleGroupKeysTable",
				ColumnCount = 2,
				RowCount = withName ? 3 : 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

			int row = 0;
			if (withName)
			{
				this._nameLabel = new Label { Name = "CycleGroupKeysNameLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(8), this.U(6)) };
				this.NameBox = new TextBox
				{
					Name = "CycleGroupKeysNameBox",
					MaxLength = 64,
					Width = this.U(HotkeyInputControl.DialogBoxWidth),
					Margin = new Padding(0, 0, 0, this.U(6))
				};
				table.Controls.Add(this._nameLabel, 0, row);
				table.Controls.Add(this.NameBox, 1, row);
				row++;
			}

			this._forwardLabel = new Label { Name = "CycleGroupKeysForwardLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(8), this.U(6)) };
			this.ForwardKeyBox = this.NewKeyBox("CycleGroupKeysForwardBox", true);
			this._backLabel = new Label { Name = "CycleGroupKeysBackLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(8), 0) };
			this.BackKeyBox = this.NewKeyBox("CycleGroupKeysBackBox", false);
			this.BackKeyBox.Margin = Padding.Empty;

			table.Controls.Add(this._forwardLabel, 0, row);
			table.Controls.Add(this.ForwardKeyBox, 1, row);
			table.Controls.Add(this._backLabel, 0, row + 1);
			table.Controls.Add(this.BackKeyBox, 1, row + 1);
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

			// From the right: Skip (the window's cancel button: Esc and the close box are Skip too), then OK. In the New group question
			// the same button is Cancel
			this.SkipButton = this.NewButton("CycleGroupKeysSkipButton", DialogResult.Cancel);
			this.SkipButton.Margin = Padding.Empty;
			this.OkButton = this.NewButton("CycleGroupKeysOkButton", DialogResult.OK);
			if (this._newGroup != null)
			{
				// A typed name another group has keeps the window open: the presenter's message says so (the same check Rename… makes)
				this.OkButton.Click += (sender, e) => this.CheckName();
			}

			row.Controls.Add(this.SkipButton);
			row.Controls.Add(this.OkButton);
			this.AcceptButton = this.OkButton;
			this.CancelButton = this.SkipButton;
			return row;
		}

		// OK of the New group question: a name the presenter refuses is shown in a message and the window stays open (the button set the
		// window's result before this runs). An empty name is the generic one, which is free
		private void CheckName()
		{
			string problem = this._newGroup.NameProblem?.Invoke(this.NameBox.Text.Trim());
			if (problem == null)
			{
				return;
			}

			this.DialogResult = DialogResult.None;
			DialogBase notice = this._owner.BuildMessageDialog(problem, this.Text);
			this._owner.RunPopup(notice, null, null);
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
			this._forwardLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupForwardLabel", "Forward:");
			this._backLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupBackLabel", "Back:");
			this.SkipHintLabel.Text = skipHint ?? string.Empty;
			this.SkipHintLabel.Visible = !string.IsNullOrEmpty(skipHint);
			this.OkButton.Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK");
			if (this._newGroup != null)
			{
				this.ApplyNewGroupTexts();
			}
			else
			{
				const string intro = "Which keys take you through cycle group \"{0}\"? Click a box and press a key: forward goes to the next client, back to the one before. With a key in one box only, the other direction gets none.";
				this.Text = this._owner.CharactersText("NewGroupKeysTitle", "Keys of the new cycle group");
				this.IntroLabel.Text = LocalizationExtensions.Format(this._owner.CharactersText("NewGroupKeysIntro", intro), intro, groupName ?? string.Empty);
				this.EscHintLabel.Text = this._owner.CharactersText("NewGroupKeysEscHint", "Esc, or closing this window, also means Skip.");
				this.SkipButton.Text = this._owner.CharactersText("NewGroupKeysSkipButton", "Skip");
			}

			this.ForwardKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));
			this.BackKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));
		}

		// The New group question's words: the name (and what an empty one gives), the keys, the dropped characters and the resume choice;
		// the Esc line goes (Cancel is a plain cancel here) and the second button is Cancel
		private void ApplyNewGroupTexts()
		{
			const string intro = "Name the new cycle group, or leave the name empty to call it \"{0}\". Click a key box and press a key: forward goes to the next client, back to the one before. With a key in one box only, the other direction gets none.";
			const string many = "The {0} characters you dropped join it, in the order they were listed.";
			this.Text = this._owner.CharactersText("NewGroupTitle", "New cycle group");
			this.IntroLabel.Text = LocalizationExtensions.Format(this._owner.CharactersText("NewGroupIntro", intro), intro, this._newGroup.GenericName);
			this._nameLabel.Text = this._owner.CharactersText("GroupNameLabel", "Name:");
			this.MembersLabel.Visible = this._newGroup.MemberCount > 0;
			if (this._newGroup.MemberCount == 1)
			{
				this.MembersLabel.Text = this._owner.CharactersText("NewGroupMembersOne", "The character you dropped joins it.");
			}
			else if (this._newGroup.MemberCount > 1)
			{
				this.MembersLabel.Text = LocalizationExtensions.Format(this._owner.CharactersText("NewGroupMembersMany", many), many, this._newGroup.MemberCount);
			}
			this.KeepPlaceCheckBox.Text = this._owner.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox", "Resume where this group left off");
			this.EscHintLabel.Visible = false;
			this.SkipButton.Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel");
		}
	}
}
