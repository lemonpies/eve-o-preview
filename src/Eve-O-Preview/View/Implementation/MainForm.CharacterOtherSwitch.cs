using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Other…" window beside the settings window: it is shown modeless, so the "Other…" button of another character stays
	// usable while it is open (a modal window disables the settings window and every click on it only beeps). Pressing the button
	// of another character closes the open window and opens that character's; pressing it for the same character brings the open
	// window to the front.
	public partial class MainForm
	{
		// Closes an open "Other…" window the way a normal close does: the typed size numbers are taken in first. Every other edit was
		// reported and saved when it was made
		private void CloseCharacterOther(CharacterOtherForm window)
		{
			if ((window == null) || window.IsDisposed)
			{
				return;
			}

			window.TakeTypedSizes();
			if (window.IsHandleCreated)
			{
				window.Close();
			}

			// Not shown yet (or shown by a test seam, which disposes it when it returns): Close has nothing to close
			if (!window.IsDisposed)
			{
				window.Dispose();
			}
		}

		// The presenter closes the open window of a title: its entry or program was removed, or its windows go by another name now
		// (GUI G7 step 3). As a normal close: typed numbers are taken in, every edit was saved when it was made
		public void CloseCharacterOther(string title)
		{
			CharacterOtherForm open = this._characterOther;
			if ((open != null) && !string.IsNullOrEmpty(title) && string.Equals(open.CharacterTitle, title, StringComparison.Ordinal))
			{
				this.CloseCharacterOther(open);
			}
		}

		// Test seam (a field: LightInject fills settable properties): shows the modeless window in place of the deferred Show, so a unit
		// test runs the modeless branch without a shown window. It gets the registered window and shows nothing itself by default
		internal Action<CharacterOtherForm> CharacterOtherShow = null;

		// Makes the row's window and shows it on the next message-loop turn (like the other popups), over the settings window but not
		// modal. It is disposed when it closes (plan 9.2 rule 1)
		private void ShowCharacterOtherModeless(CharacterRow row, string focusControl)
		{
			CharacterOtherForm dialog = this.BuildCharacterOtherDialog(row);
			this.NoteSearchFocus(dialog, focusControl);
			this._openPopups.Add(dialog);
			dialog.Disposed += (sender, e) => this._openPopups.Remove(dialog);

			if (this.CharacterOtherShow != null)
			{
				this.CharacterOtherShow(dialog);
				return;
			}

			this.BeginInvoke((Action)(() =>
			{
				// The window may have been replaced or the settings window closed or hidden in between
				if (dialog.IsDisposed || this.IsDisposed || !this.IsHandleCreated || !this.Visible || dialog.CloseRequestedBeforeShown)
				{
					dialog.Dispose();
					return;
				}

				dialog.Show(this);
			}));
		}
	}
}
