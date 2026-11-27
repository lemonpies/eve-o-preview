using System.Threading.Tasks;

namespace EveOPreview.Presenters
{
	// The check box "Keys act only while EVE or EVE-O is in front" (the Switching screen's first choice by design, the Cycle keys screen it
	// was on before having gone): the profile's ContextualDisable, off by default and written to the profile only when it differs from that
	public partial class MainFormPresenter
	{
		// The player ticked or unticked the box. The Hotkeys page's own box, when that page is built, shows it too
		internal async void WizardChooseOutsideCheck(bool on)
		{
			this._configuration.ContextualDisable = on;
			this.View.SetHotkeysOffSettings(this._configuration.CaretDisable, on);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
	}
}
