using System.Windows.Forms;

namespace EveOPreview.View
{
	// The wizard first appears drawn (FirstShowGate), over the settings window which is drawn too
	public sealed partial class WizardForm
	{
		private FirstShowGate _firstShow;

		// The gate of the wizard's first show; a test reads and sets its fields
		internal FirstShowGate FirstShow => this._firstShow ??= new FirstShowGate(this);

		protected override void SetVisibleCore(bool value)
		{
			if (value)
			{
				this.FirstShow.Begin();
			}

			base.SetVisibleCore(value);
		}
	}
}