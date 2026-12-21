namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// Page 04's controls with no words of their own, named for a screen reader by the page's own rows (README 6; sweep 2, R4): the Name box and
	/// the Forward and Backward key boxes by their labels, the move pair by the group it moves, a Members row's x by the member it takes out and
	/// an Add to group row's + by the client it adds, so a screen reader tells the rows' buttons apart
	/// </summary>
	internal sealed partial class CycleGroupsPage
	{
		private const string NameLabelRow = "709a23220f";
		private const string ForwardLabelRow = "ba4e722612";
		private const string BackwardLabelRow = "1f5bafe101";
		private const string MoveUpNameRow = "74beb0de8d";
		private const string MoveDownNameRow = "fac319ea55";
		private const string RemoveNameRow = "c9318bc7a3";
		private const string AddToGroupRow = "4f5edc11fc";

		// The Name box and the two key boxes, by the labels beside them
		private void NameFixedControls()
		{
			this._nameField.ScreenReaderName = this.Row(CycleGroupsPage.NameLabelRow);
			this._forwardKeyKeyBox.ScreenReaderName = this.Row(CycleGroupsPage.ForwardLabelRow);
			this._backwardKeyKeyBox.ScreenReaderName = this.Row(CycleGroupsPage.BackwardLabelRow);
		}

		// The move pair by the selected group's name ("Move {0} up"); with none selected both are greyed and keep the names they had. The setup
		// wizard's Step 3 draws no pair
		private void NameMoveButtons(CycleGroupEntry selected)
		{
			if (selected == null || this._moveGroupUpButton == null || this._moveGroupDownButton == null)
			{
				return;
			}

			this._moveGroupUpButton.ScreenReaderName = this.Row(CycleGroupsPage.MoveUpNameRow, selected.Name);
			this._moveGroupDownButton.ScreenReaderName = this.Row(CycleGroupsPage.MoveDownNameRow, selected.Name);
		}

		// A Members row's x, by the member it takes out ("Remove {0}")
		private string RemoveNameOf(string member) => this.Row(CycleGroupsPage.RemoveNameRow, member);

		// An Add to group row's +, by the client and its card's title, as 02 names a row's controls (the row's name, then the column's)
		private string AddNameOf(string client) => client + " " + this.Row(CycleGroupsPage.AddToGroupRow);
	}
}
