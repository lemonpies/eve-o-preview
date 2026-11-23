using System;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The Previews screen's size editor: the one place the preview size is chosen, with its shapes. The screen hosts it, asks the presenter
	// what it opens with whenever the screen is shown, and passes on what the player changes. On a fresh profile the editor shows the
	// suggested shape and Next writes it
	public sealed partial class WizardForm
	{
		// Whether Next writes what the editor shows (a fresh profile: the suggestion was only shown until now)
		private bool _previewWriteOnNext;

		public PreviewSizeEditor SizeEditor { get; private set; }

		private PreviewSizeEditor BuildPreviewSizeEditor()
		{
			this.SizeEditor = new PreviewSizeEditor();
			this.SizeEditor.Chosen += (sender, e) => this.ReportPreviewSize();
			return this.SizeEditor;
		}

		// The editor's size and lock, to the presenter, which writes them as the Previews page does
		private void ReportPreviewSize()
		{
			if (!this._suppress)
			{
				this.PreviewSizeChosen?.Invoke(new WizardPreviewSize(this.SizeEditor.PreviewSize, this.SizeEditor.RatioLocked, this.SizeEditor.Shape.MonitorName));
			}
		}

		// The Previews screen is shown: the editor takes what the settings are now, the running clients' and the monitor's shape and the
		// number of characters (read again each time: clients may have started, characters been brought in). Writes nothing
		private void PrimePreviewSize()
		{
			WizardPreviewSizeSource source = this._state.PreviewSizeRequested?.Invoke() ?? new WizardPreviewSizeSource();
			this._previewWriteOnNext = source.WriteOnNext;
			this.SizeEditor.SetState(source.Size, source.Locked, source.Minimum, source.Maximum, source.ClientArea, source.Monitor, source.Characters, source.SavedMonitor);
		}

		// Next on the Previews screen: a fresh profile gets the shape the screen showed (the suggestion); any other profile is written only
		// when the player changed something, which the editor reported when it happened
		private void PreviewSizeNext()
		{
			if (this._previewWriteOnNext)
			{
				this.ReportPreviewSize();
			}
		}
	}
}
