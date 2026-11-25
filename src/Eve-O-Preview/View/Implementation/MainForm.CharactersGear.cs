using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 8 (B3 of the design note 446): the gear at the end of every row and its menu. "Settings of <name>…"
	// opens the character's own window (MainForm.CharacterOther.cs), "Cycle groups" ticks the groups the character is in, "Remove from
	// <group>" (the Groups view only) takes it out of the group its row is listed under, and "Forget…" is greyed while the client is
	// open. They were the "Other…" button and the Forget button above the grid. The menu is made when the gear is clicked and disposed
	// when it has been used, as the menus of the group headers are (MainForm.CycleGroupsWindow.cs). a member's row of the Cycle groups
	// tab has a bin before its gear, which takes the character out of that group only, with no question (it is one drag away from being
	// put back), and its gear menu has no Forget: forgetting is done from the Available characters tab, whose rows keep the item
	public partial class MainForm
	{
		private const string CharacterRemoveColumn = "RemoveColumn";
		private const string RemoveGlyph = "🗑";

		// The bin of a member's row: a button column before the gear, shown in the Groups layout only (ApplyCharactersViewColumns); its glyph
		// is drawn by CharactersGrid_RemoveCellPainting, its click handled by CharactersGrid_CellContentClick
		private DataGridViewButtonColumn BuildCharacterRemoveColumn()
		{
			return new DataGridViewButtonColumn
			{
				Name = MainForm.CharacterRemoveColumn,
				HeaderText = string.Empty,
				Width = this.LogicalToDeviceUnits(32),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				Text = MainForm.RemoveGlyph,
				UseColumnTextForButtonValue = true,
				FlatStyle = FlatStyle.Standard,
				Visible = false
			};
		}

		// The bin was clicked (or Enter, F2 or Space on its cell): the character leaves the group its row is listed under and keeps its
		// others, as "Remove from <group>" does. Nothing is asked. Internal so the tests can click without a mouse
		internal void RemoveFromSection(CharacterGridItem item)
		{
			if ((item == null) || item.IsHeader || (item.GroupIndex < 0))
			{
				return;
			}

			this.ApplyCharacterGroups(item.Row, this.GroupIndexesOf(item.Row).Where(group => group != item.GroupIndex).ToList());
		}

		// The look of the bin cell, as the gear's (CharactersGrid_CellPainting): the glyph in the symbol font and the palette's text colour
		// in place of the grid's own button, which is light in the dark look
		private void CharactersGrid_RemoveCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
		{
			if ((e.RowIndex < 0) || (e.ColumnIndex < 0) || e.Handled || (this._charactersGrid.Columns[e.ColumnIndex].Name != MainForm.CharacterRemoveColumn))
			{
				return;
			}

			e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
			using (Font symbols = new Font("Segoe UI Symbol", MainForm.BodyFont.Size + 2f))
			{
				TextRenderer.DrawText(e.Graphics, MainForm.RemoveGlyph, symbols, e.CellBounds, Ui.CurrentPalette.BodyText,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
			}

			if (this._charactersGrid.Focused && ReferenceEquals(this._charactersGrid.CurrentCell, this._charactersGrid[e.ColumnIndex, e.RowIndex]))
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.CellBounds, -2, -2));
			}

			e.Handled = true;
		}

		// The row's gear menu. A section header has none
		internal ContextMenuStrip BuildCharacterGearMenu(CharacterGridItem item)
		{
			CharacterRow row = item.Row;
			ContextMenuStrip menu = new ContextMenuStrip { Name = "CharactersGearMenu", ShowItemToolTips = true };

			ToolStripMenuItem settings = new ToolStripMenuItem
			{
				Name = "CharacterSettingsMenuItem",
				Text = MainForm.MenuText(LocalizationExtensions.Format(this.CharactersText("GearSettingsMenuItem", "Settings of {0}…"), "Settings of {0}…", row.Label))
			};
			settings.Click += (s, e) => this.RunAfterClick(() => this.ShowCharacterOther(row));
			menu.Items.Add(settings);

			// A check item per cycle group: ticked where the character is a member; a click puts it in, or takes it out
			List<int> current = this.GroupIndexesOf(row).ToList();
			ToolStripMenuItem groups = new ToolStripMenuItem
			{
				Name = "CharacterCycleGroupsMenuItem",
				Text = this.CharactersText("GearCycleGroupsMenuItem", "Cycle groups"),
				Enabled = this._cycleGroupNames.Count > 0
			};
			for (int group = 0; group < this._cycleGroupNames.Count; group++)
			{
				int groupIndex = group;
				bool member = current.Contains(groupIndex);
				ToolStripMenuItem entry = new ToolStripMenuItem
				{
					Name = "CharacterCycleGroupMenuItem" + groupIndex,
					Text = MainForm.MenuText(this._cycleGroupNames[groupIndex]),
					Checked = member
				};
				List<int> after = (member ? current.Where(other => other != groupIndex) : current.Concat(new[] { groupIndex })).OrderBy(other => other).ToList();
				entry.Click += (s, e) => this.ApplyCharacterGroups(row, after);
				groups.DropDownItems.Add(entry);
			}

			menu.Items.Add(groups);

			if (item.GroupIndex >= 0)
			{
				// A member's row: remove from this group is enough; Forget is the Available characters tab's
				menu.Items.Add(this.NewCharacterGroupMenuItem("RemoveFromGroupMenuItem", "RowMenuRemove", "Remove from {0}", item.GroupIndex, row, current.Where(other => other != item.GroupIndex)));
				return menu;
			}

			menu.Items.Add(new ToolStripSeparator());

			// Forget is greyed while the client is open (a disabled item shows its tooltip, which says why in full)
			ToolStripMenuItem forget = new ToolStripMenuItem
			{
				Name = "CharacterForgetMenuItem",
				Text = row.IsOpen
					? this.CharactersText("GearForgetOpenMenuItem", "Forget… (close the client first)")
					: this.CharactersText("CharacterForgetButton", "Forget…"),
				Enabled = row.Details.CanForget,
				ToolTipText = row.IsOpen
					? this.CharactersText("CharacterForgetHintLabel", "Close the client first to forget it.")
					: this.CharactersText("CharacterForgetButton.ToolTip", "Takes this character's settings out of this profile, after asking. Not available while its client is open. Default: none")
			};
			forget.Click += (s, e) => this.RunAfterClick(() => this.CharacterForgetRequested?.Invoke(row.Title));
			menu.Items.Add(forget);
			return menu;
		}

		// A name in a menu item is shown as it is: an ampersand would otherwise make the next letter a mnemonic
		private static string MenuText(string text)
		{
			return (text ?? string.Empty).Replace("&", "&&");
		}

		// The gear of a row was clicked (or Enter, F2 or Space on its cell): its menu opens under the gear
		private void ShowCharacterGearMenu(CharacterGridItem item)
		{
			if ((item == null) || item.IsHeader)
			{
				return;
			}

			this.ShowGearMenu(this.BuildCharacterGearMenu(item), this._characterGridItems.IndexOf(item));
		}

		// The menu is disposed once it has been used: when it closed without a click, or when a clicked item's handlers have run. A group
		// of the "Cycle groups" submenu is such an item; the submenu's own parent is not (its click only opens it)
		private void ShowGearMenu(ContextMenuStrip menu, int rowIndex)
		{
			menu.Closed += (s, e) =>
			{
				if (e.CloseReason != ToolStripDropDownCloseReason.ItemClicked)
				{
					this.DisposeMenuLater(menu);
				}
			};
			foreach (ToolStripMenuItem entry in menu.Items.OfType<ToolStripMenuItem>())
			{
				if (entry.HasDropDownItems)
				{
					foreach (ToolStripItem sub in entry.DropDownItems)
					{
						sub.Click += (s, e) => this.DisposeMenuLater(menu);
					}
				}
				else
				{
					entry.Click += (s, e) => this.DisposeMenuLater(menu);
				}
			}

			Rectangle cell = (rowIndex >= 0) ? this.CharacterCellBounds(MainForm.CharacterGearColumn, rowIndex) : Rectangle.Empty;
			Point at = cell.IsEmpty ? this._charactersGrid.PointToClient(Cursor.Position) : new Point(cell.Left, cell.Bottom);
			if (this.HeaderMenuShowSeam != null)
			{
				this.HeaderMenuShowSeam(menu, this._charactersGrid, at);
			}
			else
			{
				menu.Show(this._charactersGrid, at);
			}
		}
	}
}
