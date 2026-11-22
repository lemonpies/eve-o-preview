using System.Windows.Forms;

namespace EveOPreview.View
{
	// The settings window's small windows first appear drawn (FirstShowGate), over the settings window which is drawn too
	internal abstract partial class SettingsPopup
	{
		private FirstShowGate _firstShow;

		// The gate of the popup's first show; a test reads and sets its fields
		internal FirstShowGate FirstShow => this._firstShow ??= new FirstShowGate(this);

		protected override void SetVisibleCore(bool value)
		{
			this.FirstShow.OnSetVisible(value, base.SetVisibleCore);
		}
	}
}
