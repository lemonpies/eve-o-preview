using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The order of the status effects' bleeds on the Overlay page: the rows of "Status effects (bleed effects)" stand in the player's
	// order, the highest first, and each row's move-up and move-down buttons, in the Priority column, swap it with its neighbour at
	// once. The window keeps the order (BleedOrder's kinds) and the presenter saves it as GameLogStatusEffectOrder; the previews show
	// the bleed of the effect highest in it (ThumbnailOverlay.TopBleedSlot)
	public partial class MainForm
	{
		// The list's columns: the effect's box, its Intensity X, Intensity Y and Color, then its two buttons
		internal const int StatusEffectPriorityColumn = 4;
		internal const int StatusEffectColumns = 5;

		// The column's heading, the registry's control of the order (its text is the search's, a right click on it resets the order)
		internal const string StatusEffectPriorityHeaderName = "StatusEffectsPriorityHeaderLabel";

		// One row's two buttons and the cell that holds them
		internal sealed class StatusEffectMoveButtons
		{
			public StatusEffectMoveButtons(FlowLayoutPanel cell, Button up, Button down)
			{
				this.Cell = cell;
				this.Up = up;
				this.Down = down;
			}

			public FlowLayoutPanel Cell { get; }
			public Button Up { get; }
			public Button Down { get; }
		}

		private IReadOnlyList<GameLogMarkerKind> _statusEffectOrder = BleedOrder.DefaultKinds;
		private readonly Dictionary<GameLogMarkerKind, StatusEffectMoveButtons> _statusEffectMoves = new Dictionary<GameLogMarkerKind, StatusEffectMoveButtons>();
		// The grid row of the list's first effect, under the title and the headings; -1 before the page is built
		private int _firstStatusEffectRow = -1;

		public Action<IReadOnlyList<GameLogMarkerKind>> StatusEffectOrderChanged { get; set; }

		// The profile's order, pushed at every load whether or not the page is built; always the seven kinds once
		public IReadOnlyList<GameLogMarkerKind> StatusEffectOrder
		{
			get => this._statusEffectOrder;
			set
			{
				this._statusEffectOrder = BleedOrder.KindsOf(value?.Select(kind => kind.ToString()));
				this.ShowStatusEffectOrder();
			}
		}

		// The button the last move gave the keyboard focus: the moved row's, which a window that is not shown cannot take (the tests read it)
		internal Button StatusEffectMoveFocus { get; private set; }

		internal StatusEffectMoveButtons StatusEffectMovesOf(GameLogMarkerKind kind)
		{
			return this._statusEffectMoves.TryGetValue(kind, out StatusEffectMoveButtons moves) ? moves : null;
		}

		// The effects' rows in the order, under the headings: the box, the two sliders, the colour and the two buttons
		private void AddStatusEffectRows()
		{
			this._firstStatusEffectRow = this.StatusEffectsList.RowCount;
			foreach (GameLogMarkerKind kind in this._statusEffectOrder)
			{
				StatusEffectRow row = MainForm.StatusEffectRows.Single(effect => effect.Kind == kind);
				BleedRowControls bleed = this.BuildBleedControls(kind);
				MainForm.AddGridRow(this.StatusEffectsList, this.BuildGameLogBox(row), bleed.Reach, bleed.Strength, bleed.Colour, this.BuildStatusEffectMoves(kind).Cell);
			}

			this.UpdateStatusEffectMoveButtons();
		}

		// A row's buttons, as high as the row's sliders, an arrow each: the tooltip says what they do and the order's default
		private StatusEffectMoveButtons BuildStatusEffectMoves(GameLogMarkerKind kind)
		{
			FlowLayoutPanel cell = new FlowLayoutPanel
			{
				Name = $"StatusEffect{kind}MovesPanel",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(2, 0, 2, 0)
			};
			Button up = this.NewMoveButton($"StatusEffectMoveUp{kind}Button", "▲", "StatusEffectMoveUpButton", "Move up");
			Button down = this.NewMoveButton($"StatusEffectMoveDown{kind}Button", "▼", "StatusEffectMoveDownButton", "Move down");
			up.Click += (s, e) => this.MoveStatusEffect(kind, -1);
			down.Click += (s, e) => this.MoveStatusEffect(kind, +1);
			cell.Controls.Add(up);
			cell.Controls.Add(down);
			up.TabIndex = 0;
			down.TabIndex = 1;
			StatusEffectMoveButtons moves = new StatusEffectMoveButtons(cell, up, down);
			this._statusEffectMoves[kind] = moves;
			return moves;
		}

		private Button NewMoveButton(string name, string arrow, string textKey, string english)
		{
			return new Button
			{
				Name = name,
				Text = arrow,
				AccessibleName = MainForm.GameLogText(textKey, english),
				UseMnemonic = false,
				Size = new Size(this.LogicalToDeviceUnits(22), this.LogicalToDeviceUnits(22)),
				Margin = new Padding(1, 2, 1, 2),
				Padding = Padding.Empty,
				TabStop = true
			};
		}

		// A press of a row's button: the row swaps with its neighbour at once, the order is reported (the presenter saves it), and the focus
		// goes with the moved row, to the pressed button, or to its other one when the row reached the end of the list
		internal void MoveStatusEffect(GameLogMarkerKind kind, int step)
		{
			if (this._suppressEvents)
			{
				return;
			}

			IReadOnlyList<GameLogMarkerKind> moved = BleedOrder.Moved(this._statusEffectOrder, kind, step);
			if (moved.SequenceEqual(this._statusEffectOrder))
			{
				return;
			}

			this.StatusEffectOrderEdited(moved);
			if (this._statusEffectMoves.TryGetValue(kind, out StatusEffectMoveButtons moves))
			{
				Button pressed = (step < 0) ? moves.Up : moves.Down;
				Button other = (step < 0) ? moves.Down : moves.Up;
				this.StatusEffectMoveFocus = pressed.Enabled ? pressed : other;
				this.StatusEffectMoveFocus.Focus();
			}
		}

		// An edit of the order by the player or by a reset: shown on the page and in the Dummy preview window, and reported
		internal void StatusEffectOrderEdited(IReadOnlyList<GameLogMarkerKind> order)
		{
			this._statusEffectOrder = BleedOrder.KindsOf(order?.Select(kind => kind.ToString()));
			this.ShowStatusEffectOrder();
			this.StatusEffectOrderChanged?.Invoke(this._statusEffectOrder);
		}

		// The rows into the order's places (each row's five cells move together), Tab walks them in that order, and the end rows' buttons
		// that would move them off the list are greyed
		private void ShowStatusEffectOrder()
		{
			if ((this.StatusEffectsList != null) && (this._firstStatusEffectRow >= 0))
			{
				this.StatusEffectsList.SuspendLayout();
				for (int place = 0; place < this._statusEffectOrder.Count; place++)
				{
					foreach (Control cell in this.StatusEffectCells(this._statusEffectOrder[place]))
					{
						this.StatusEffectsList.SetRow(cell, this._firstStatusEffectRow + place);
					}
				}

				MainForm.TabByCells(this.StatusEffectsList);
				this.StatusEffectsList.ResumeLayout(true);
				this.UpdateStatusEffectMoveButtons();
			}

			this.RefreshDummyPreview();
		}

		// The five cells of an effect's row
		private IEnumerable<Control> StatusEffectCells(GameLogMarkerKind kind)
		{
			StatusEffectRow row = MainForm.StatusEffectRows.Single(effect => effect.Kind == kind);
			CheckBox box = this.GameLogBox(row.Name);
			if (box != null)
			{
				yield return box;
			}

			if (this._bleedControls.TryGetValue(kind, out BleedRowControls bleed))
			{
				yield return bleed.Reach;
				yield return bleed.Strength;
				yield return bleed.Colour;
			}

			if (this._statusEffectMoves.TryGetValue(kind, out StatusEffectMoveButtons moves))
			{
				yield return moves.Cell;
			}
		}

		// The first row's up and the last row's down are greyed, and all of them with the Status effects box off, as the rest of the list
		private void UpdateStatusEffectMoveButtons()
		{
			bool effects = this._gameLogChoices.StatusBleed;
			for (int place = 0; place < this._statusEffectOrder.Count; place++)
			{
				if (this._statusEffectMoves.TryGetValue(this._statusEffectOrder[place], out StatusEffectMoveButtons moves))
				{
					moves.Up.Enabled = effects && (place > 0);
					moves.Down.Enabled = effects && (place < this._statusEffectOrder.Count - 1);
				}
			}
		}

		// The tooltips of the heading and the buttons, in the window's language (InitOverlayToolTips)
		private void InitStatusEffectOrderToolTips()
		{
			const string defaultOrder = "Default: Warp scrambled, Warp disrupted, Failed warp, Under fire, Neuts, Nosferatu, Decloak";
			this.SetOverlayTip(this.StatusEffectsList?.Controls[MainForm.StatusEffectPriorityHeaderName], MainForm.StatusEffectPriorityHeaderName + ".ToolTip",
				"The order of the status effects: when several are on a client at once, the bleed of the one highest in the list shows. " + defaultOrder);
			foreach (StatusEffectMoveButtons moves in this._statusEffectMoves.Values)
			{
				this.SetOverlayTip(moves.Up, "StatusEffectMoveUpButton.ToolTip", "Moves this effect up one place: a higher effect's bleed shows over a lower one's. " + defaultOrder);
				this.SetOverlayTip(moves.Down, "StatusEffectMoveDownButton.ToolTip", "Moves this effect down one place: a higher effect's bleed shows over a lower one's. " + defaultOrder);
			}
		}

		// The order's default as the tooltip and the Reset menu name it: the effects' names as their boxes read, in the window's language
		internal static string StatusEffectOrderDefaultText()
		{
			return string.Join(", ", BleedOrder.DefaultKinds.Select(kind =>
			{
				StatusEffectRow row = MainForm.StatusEffectRows.Single(effect => effect.Kind == kind);
				return MainForm.GameLogText(row.Name, row.English);
			}));
		}
	}
}
