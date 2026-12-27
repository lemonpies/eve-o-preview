using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The red italic line at the bottom of the Status markers tab that says where Status markers is switched on: there only while it is off, on
	/// the Previews page and on the setup wizard's Step 5. The table gives it its room and takes the room back once Status markers is on
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		/// <summary>The line's key in the drawings of the tab while Status markers is off.</summary>
		internal const string OffHintKey = "markers-off";

		/// <summary>The line's row in the texts.</summary>
		internal const string OffHintRow = "ff4e8b2e33";

		/// <summary>The drawings of the tab while Status markers is off: the Previews page's, and the wizard's Step 5's in its own record.</summary>
		internal const string OffRecord = "02-previews-greyed-states-and-picked-file";
		internal const string OffView = "page";
		internal const string WizardOffView = "wizard-9";

		// The table's card, which stands above the line
		private const string TableCard = "card.grow";

		private Element _offHint;

		// The line from the drawing of the tab while Status markers is off, put under the table's card and hidden while Status markers is on; a
		// page built from that drawing itself has it already
		private void AttachOffHint()
		{
			if (!this.Built.Elements.TryGetValue(PreviewsMarkersPage.OffHintKey, out this._offHint))
			{
				ViewData off = this.View.Page == PreviewsMarkersPage.AlsoRecord
					? LayoutData.Load(PreviewsMarkersPage.AlsoRecord).View(PreviewsMarkersPage.WizardOffView)
					: LayoutData.Load(PreviewsMarkersPage.OffRecord).View(PreviewsMarkersPage.OffView);
				ElementData table = this.View.Elements.First(e => e.Key == PreviewsMarkersPage.TableCard);
				this._offHint = PageFromData.Attach(this.Canvas, this.Built, off.Elements.First(e => e.Key == PreviewsMarkersPage.OffHintKey), table.Parent.Key, table.Key);
			}

			this.ShowOffHint();
		}

		private void ShowOffHint()
		{
			this._offHint.Visible = !this._markersOn;
		}
	}
}
