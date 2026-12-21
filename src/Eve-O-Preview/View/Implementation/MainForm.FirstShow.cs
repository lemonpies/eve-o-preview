using System.Windows.Forms;

namespace EveOPreview.View
{
	// The settings window first appears drawn (FirstShowGate): invisible until its controls are laid out and painted
	public partial class MainForm
	{
		private FirstShowGate _firstShow;

		// The gate of the window's first show; a test reads and sets its fields
		internal FirstShowGate FirstShow => this._firstShow ??= new FirstShowGate(this);

		protected override void SetVisibleCore(bool value)
		{
			// The shell is built, and its data read, on the window's first show (M2), with the page the window opens on; every other page on
			// its first visit (MainForm.LazyPages.cs)
			if (value)
			{
				this.EnsureShownPage();
			}

			this.FirstShow.OnSetVisible(value, base.SetVisibleCore);
		}
	}
}