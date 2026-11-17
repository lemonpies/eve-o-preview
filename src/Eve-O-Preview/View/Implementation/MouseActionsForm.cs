using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "All mouse actions…" window of the Previews page: every gesture a preview takes and what it does, one row each, and a Close button.
	// It changes nothing. The gestures are those of ThumbnailView.MouseDownEventHandler (the clicks and the start of a drag),
	// ThumbnailView.ProcessCustomMouseMode (what a drag does; Lock preview positions stops all three) and ThumbnailManager.ThumbnailViewFocused
	// (the pointer resting on a preview). Made when the button is clicked and disposed when it closes (plan 9.2 rules 1 and 8). The texts are
	// the Previews page's keys (MainForm.ContentTabControl.ThumbnailTabPage.Mouse...), so the page and the window share one place. what was
	// added, briefly: a note under the list on the three drags (ThumbnailView.ProcessCustomMouseMode: nothing moves until the pointer is past
	// DRAG_THRESHOLD, and ShowDragCursor shows the move cursor, or the resize cursor with both buttons), and in the hover row the zoomed click
	// rule (MouseDownEventHandler, IsClickOffZoomFootprint: also with Ctrl, Shift or both)
	internal sealed class MouseActionsForm : SettingsPopup
	{
		// The rows, in the window's order: the part of the two labels' names (Mouse<Id>GestureLabel, Mouse<Id>ActionLabel), the gesture
		// and what it does, in English (the locale's en-US texts; the fallback where a language has none)
		internal static readonly (string Id, string Gesture, string Action)[] Rows =
		{
			("Click", "Click", "Brings that client to the front."),
			("CtrlClick", "Ctrl + click", "Minimizes that client."),
			("ShiftClick", "Shift + click", "Leaves that client out of cycling, or takes it back in. On a login screen: only that one for this session, or every login screen with Exclude login screens together on."),
			("CtrlShiftClick", "Ctrl + Shift + click", "Switches to the last window of another program listed under Other programs; does nothing if there is none."),
			("RightDrag", "Right-button drag", "Moves the preview."),
			("CtrlRightDrag", "Ctrl + right-button drag", "Moves all previews together."),
			("BothDrag", "Left + right buttons drag", "Resizes the preview. Press the right button first, then the left; letting go in either order ends the resize."),
			("Hover", "Pointer over it", "Shows the preview on top and fully opaque; with Zoom on hover on, bigger. A click on the part only the zoom covers (also with Ctrl, Shift or both) just ends the zoom.")
		};

		private readonly List<Label> _gestureLabels = new List<Label>();
		private readonly List<Label> _actionLabels = new List<Label>();

		public MouseActionsForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this.Name = "MouseActionsForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "MouseActionsRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this.BuildTable());
			// What the three drag rows share, said once: when a drag starts and the pointer's shape while it runs
			this.DragHintLabel = new Label
			{
				Name = "MouseActionsDragHintLabel",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				MaximumSize = new Size(this.U(440), 0),
				Margin = new Padding(0, this.U(2), 0, this.U(2))
			};
			root.Controls.Add(this.DragHintLabel);
			this.LockHintLabel = new Label
			{
				Name = "MouseActionsLockHintLabel",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				MaximumSize = new Size(this.U(440), 0),
				Margin = new Padding(0, this.U(2), 0, this.U(12))
			};
			root.Controls.Add(this.LockHintLabel);
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages; the gestures stay bold (a label's own font is kept)
			owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.PerformLayout();
		}

		public TableLayoutPanel GesturesTable { get; private set; }
		public IReadOnlyList<Label> GestureLabels => this._gestureLabels;
		public IReadOnlyList<Label> ActionLabels => this._actionLabels;
		public Label DragHintLabel { get; }
		public Label LockHintLabel { get; }
		public Button CloseButton { get; private set; }

		// The gesture in bold on the left, what it does on the right, wrapped to a column of its own
		private Control BuildTable()
		{
			this.GesturesTable = new TableLayoutPanel
			{
				Name = "MouseActionsTable",
				ColumnCount = 2,
				RowCount = MouseActionsForm.Rows.Length,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.GesturesTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			this.GesturesTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			for (int row = 0; row < MouseActionsForm.Rows.Length; row++)
			{
				this.GesturesTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
				Label gesture = new Label
				{
					Name = "Mouse" + MouseActionsForm.Rows[row].Id + "GestureLabel",
					AutoSize = true,
					Font = MainForm.BodyBoldFont,
					MaximumSize = new Size(this.U(170), 0),
					Margin = new Padding(0, 0, this.U(12), this.U(8))
				};
				Label action = new Label
				{
					Name = "Mouse" + MouseActionsForm.Rows[row].Id + "ActionLabel",
					AutoSize = true,
					MaximumSize = new Size(this.U(300), 0),
					Margin = new Padding(0, 0, 0, this.U(8))
				};
				this._gestureLabels.Add(gesture);
				this._actionLabels.Add(action);
				this.GesturesTable.Controls.Add(gesture, 0, row);
				this.GesturesTable.Controls.Add(action, 1, row);
			}

			return this.GesturesTable;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "MouseActionsButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "MouseActionsCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.AcceptButton = this.CloseButton;
			this.CancelButton = this.CloseButton;
			return row;
		}

		private static string T(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.ThumbnailTabPage.{key}", fallback);
		}

		// The texts of the window in the language of the settings window
		private void ApplyTexts()
		{
			// The title is the page card's
			this.Text = MouseActionsForm.T("MouseGroupBox", "Mouse on previews");
			for (int row = 0; row < MouseActionsForm.Rows.Length; row++)
			{
				this._gestureLabels[row].Text = MouseActionsForm.T(this._gestureLabels[row].Name, MouseActionsForm.Rows[row].Gesture);
				this._actionLabels[row].Text = MouseActionsForm.T(this._actionLabels[row].Name, MouseActionsForm.Rows[row].Action);
			}

			this.DragHintLabel.Text = MouseActionsForm.T(this.DragHintLabel.Name,
				"The drags start once the pointer has gone a few pixels, so a slipped right click moves and saves nothing. While one runs, the pointer shows the move cursor, or the resize cursor with both buttons.");
			this.LockHintLabel.Text = MouseActionsForm.T(this.LockHintLabel.Name, "Lock preview positions on the General page stops the three drags.");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
		}
	}
}
