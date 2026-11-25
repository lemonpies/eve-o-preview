using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, the three-column frame (the design of 2026-11-24): the cycle groups on the left
	// (MainForm.CharactersGroupsColumn.cs), the grid in the middle under its two tabs (MainForm.CharactersTabs.cs) and the settings of the
	// picked character or group on the right (MainForm.CharactersSettingsPanel.cs). Each column is a flow in a cell of one table, as the
	// two-column pages are laid out (the alignment rule reads the columns from that), and holds one card that takes the column's whole height.
	// The outer columns are as wide as their widest texts need in the window's language; the middle takes the rest, and the window widens
	// itself once for the grid's columns (MainForm.CharactersGridFit.cs)
	public partial class MainForm
	{
		// The least width of the outer columns in logical pixels: room for the group rows on the left and a key box with its button on the right
		private const int MinGroupsColumnWidth = 180;
		private const int MinSettingsColumnWidth = 200;

		private TableLayoutPanel _charactersColumns;
		// The middle column: the grid's fit measures the grid against it (MainForm.CharactersGridFit.cs)
		private FlowLayoutPanel _charactersMiddleColumn;

		public TableLayoutPanel CharactersColumnsTable
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersColumns;
			}
		}

		// The table of the three columns, each a flow with its card; the middle card is the page's "Known characters" group box
		private TableLayoutPanel BuildCharactersColumns(GroupBox middleCard)
		{
			this._charactersColumns = new TableLayoutPanel
			{
				Name = "CharactersColumnsTable",
				Dock = DockStyle.Fill,
				ColumnCount = 3,
				RowCount = 1,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			this._charactersColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, this.LogicalToDeviceUnits(MainForm.MinGroupsColumnWidth)));
			this._charactersColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			this._charactersColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, this.LogicalToDeviceUnits(MainForm.MinSettingsColumnWidth)));
			this._charactersColumns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

			int gap = this.LogicalToDeviceUnits(Ui.GroupGap / 2);
			FlowLayoutPanel groups = MainForm.NewCharactersColumn("CharactersGroupsColumn", this.BuildCharactersGroupsColumn(), new Padding(0, 0, gap, 0));
			this._charactersMiddleColumn = MainForm.NewCharactersColumn("CharactersMiddleColumn", middleCard, new Padding(gap, 0, gap, 0));
			FlowLayoutPanel settings = MainForm.NewCharactersColumn("CharactersSettingsColumn", this.BuildCharactersSettingsPanel(), new Padding(gap, 0, 0, 0));
			this._charactersColumns.Controls.Add(groups, 0, 0);
			this._charactersColumns.Controls.Add(this._charactersMiddleColumn, 1, 0);
			this._charactersColumns.Controls.Add(settings, 2, 0);
			return this._charactersColumns;
		}

		// A column: a flow that fills its cell, with the card sized to the flow (a flow gives a child no size of its own). The card's margin is
		// the column's, put back at every layout of the column: the theme's card style gives every group box the margin of the two-column
		// pages' cards (StyleV6GroupBox), after the page is built and again on a theme or language change, which stood the left card half a
		// group gap in from the page's edge (the alignment rule,: the intro line and the left column's card share it) and every card past its
		// column's right and bottom edges, sized as it was for the margin it had
		private static FlowLayoutPanel NewCharactersColumn(string name, GroupBox card, Padding cardMargin)
		{
			FlowLayoutPanel column = new FlowLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			column.Controls.Add(card);
			// Raised before the flow places the card: by the column's own resize, and by a change of the card's margin or size (the one made
			// here is deferred while the column lays out and finds nothing more to change)
			column.Layout += (sender, e) => MainForm.FitCharactersColumnCard(column, card, cardMargin);
			MainForm.FitCharactersColumnCard(column, card, cardMargin);
			return column;
		}

		private static void FitCharactersColumnCard(FlowLayoutPanel column, GroupBox card, Padding cardMargin)
		{
			if (card.Margin != cardMargin)
			{
				card.Margin = cardMargin;
			}

			Size size = new Size(Math.Max(0, column.ClientSize.Width - cardMargin.Horizontal), Math.Max(0, column.ClientSize.Height - cardMargin.Vertical));
			if (card.Size != size)
			{
				card.Size = size;
			}
		}

		// A card of the page: the same padding as the "Known characters" group box, so the rows of the three cards start the same distance
		// in from their cards' edges (the alignment rule)
		private GroupBox NewCharactersCard(string name, string defaultText)
		{
			return new GroupBox
			{
				Name = name,
				Text = this.CharactersText(name, defaultText),
				Padding = new Padding(this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(6)),
				Margin = new Padding(2, 0, 2, 2)
			};
		}

		// The outer columns take the width their widest control needs in the window's language (the buttons on the left, the key box with
		// its Keys… button and the labels on the right), never less than their floors. Called with the page's texts
		private void RefreshCharactersColumnWidths()
		{
			if (this._charactersColumns == null)
			{
				return;
			}

			int room = this.LogicalToDeviceUnits(6) * 2 + this.LogicalToDeviceUnits(Ui.GroupGap);
			int groups = Math.Max(this.LogicalToDeviceUnits(MainForm.MinGroupsColumnWidth), this.GroupsColumnButtons().Max(button => button.GetPreferredSize(Size.Empty).Width) + room);
			int settings = Math.Max(this.LogicalToDeviceUnits(MainForm.MinSettingsColumnWidth), this.SettingsPanelWantedWidth() + room);
			this._charactersColumns.ColumnStyles[0].Width = groups;
			this._charactersColumns.ColumnStyles[2].Width = settings;
			this._charactersColumns.PerformLayout();
		}
	}
}
