using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The reset of one of a status effect's bleed settings (the Reset menu on its slider or dropdown): the part goes back to unset, the
		// default look, and is reported as an edit of the effect, which saves the profile with the key left out. The effect's row then shows
		// the default look (its sliders at the default's values, the dropdown at "Its own")
		private void ResetBleedSetting(string propertyName)
		{
			if (!SettingControls.TryGetBleedPart(propertyName, out GameLogMarkerKind kind, out BleedPart part))
			{
				return;
			}

			this.BleedEdited(kind, bleed =>
			{
				switch (part)
				{
					case BleedPart.Reach:
						bleed.Reach = null;
						break;
					case BleedPart.Strength:
						bleed.Strength = null;
						break;
					default:
						bleed.Colour = null;
						break;
				}
			});

			if (this._bleedControls.TryGetValue(kind, out BleedRowControls controls))
			{
				this.FillBleedColours(controls);
			}
		}
	}
}
