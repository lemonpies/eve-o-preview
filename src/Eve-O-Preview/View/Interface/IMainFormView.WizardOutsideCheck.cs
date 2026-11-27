using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Switching screen's "Keys act only while EVE or EVE-O is in front": ticked or not
		Action<bool> WizardOutsideCheckChosen { get; set; }
	}
}
