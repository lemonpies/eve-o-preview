using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The wizard's Previews screen: its size editor. The presenter tells the editor what to open with (the settings as they are, or on a
	// fresh profile the suggested shape) and writes what the player chooses, through the same steps as a size typed on the Previews page.
	// The shape comes from the running clients' client-area sizes, else the main monitor, else 16:9: window metadata only, never EVE's
	// settings or files
	public partial class MainFormPresenter
	{
		// Test seams: the client-area sizes of the running clients, and the main monitor's size. null: the thumbnail manager's list and
		// the primary screen. A test never reads the real PC's monitor or windows
		internal Func<IReadOnlyList<Size>> WizardClientAreaSizes { get; set; }
		internal Func<Size?> WizardMonitorSize { get; set; }

		private IReadOnlyList<Size> WizardClientAreaSizesNow()
		{
			if (this.WizardClientAreaSizes != null)
			{
				return this.WizardClientAreaSizes();
			}

			// The manager exists once the service has started (Activate); the Previews screen is far past that. A test has no controller
			return (this.Controller != null) ? this.Controller.Create<IThumbnailManager>().GetClientAreaSizes() : Array.Empty<Size>();
		}

		private Size? WizardMonitorSizeNow()
		{
			if (this.WizardMonitorSize != null)
			{
				return this.WizardMonitorSize();
			}

			return Screen.PrimaryScreen?.Bounds.Size;
		}

		// What the size editor opens with: the settings as they are. On a fresh profile whose size nobody has chosen yet
		// (IConfigurationStorage.PreviewSizeUnchosen) the suggested shape at the width 384 with the lock on, which Next writes (WriteOnNext),
		// as the screen shows it. A used or imported profile is shown as it is and written only when the player changes it
		private WizardPreviewSizeSource WizardPreviewSizeNow()
		{
			Size minimum = this._configuration.ThumbnailMinimumSize;
			Size maximum = this._configuration.ThumbnailMaximumSize;
			IReadOnlyList<Size> clients = this.WizardClientAreaSizesNow();
			Size? clientArea = PreviewShapes.MostCommon(clients);
			Size? monitor = this.WizardMonitorSizeNow();
			WizardPreviewSizeSource source = new WizardPreviewSizeSource
			{
				Size = this._configuration.ThumbnailSize,
				Locked = this._configuration.LockThumbnailSizeRatio,
				Minimum = minimum,
				Maximum = maximum,
				ClientArea = clientArea,
				Monitor = monitor,
				// The example draws a preview for each character EVE-O knows: no client need be running in the wizard, and which characters
				// share an account is not known and not guessed. The Previews page draws the clients running now instead
				Characters = Math.Max(1, this.CurrentCharacterTitlesOrder().Count),
				SavedMonitor = this._configuration.ThumbnailSizeMonitor
			};

			if (this._configurationStorage.PreviewSizeUnchosen)
			{
				PreviewShape suggestion = PreviewShapes.Suggest(clients, monitor).Shape;
				source.Size = PreviewShapes.SuggestedSize(suggestion, minimum, maximum);
				source.Locked = true;
				source.WriteOnNext = true;
			}

			return source;
		}

		// The editor's size and lock, written as the Previews page writes them (the configuration, the page's push when it exists, the
		// page's save, and the previews told of the new size). Clamping keeps the ratio while the lock is on
		private async void WizardChoosePreviewSize(WizardPreviewSize choice)
		{
			Size minimum = this._configuration.ThumbnailMinimumSize;
			Size maximum = this._configuration.ThumbnailMaximumSize;
			Size size = choice.Locked
				? PreviewShapes.ClampKeepingRatio(choice.Size, (double)choice.Size.Width / Math.Max(1, choice.Size.Height), minimum, maximum)
				: PreviewShapes.ClampEach(choice.Size, minimum, maximum);
			bool sizeChanged = this._configuration.ThumbnailSize != size;
			bool lockChanged = this._configuration.LockThumbnailSizeRatio != choice.Locked;
			string monitor = choice.MonitorName ?? "";
			bool monitorChanged = !string.Equals(this._configuration.ThumbnailSizeMonitor ?? "", monitor, StringComparison.OrdinalIgnoreCase);
			// The first choice ends the clients' own shapes: the previews are told of it even when the size is the one they started from
			bool firstChoice = this._configurationStorage.PreviewSizeUnchosen;
			this._configurationStorage.PreviewSizeChosen();
			if (!sizeChanged && !lockChanged && !monitorChanged && !firstChoice)
			{
				return;
			}

			this._configuration.ThumbnailSize = size;
			this._configuration.LockThumbnailSizeRatio = choice.Locked;
			this._configuration.ThumbnailSizeMonitor = monitor;
			this._lastConfiguredThumbnailSize = size;
			this.WizardSavePreviews();
			if (sizeChanged || firstChoice)
			{
				await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
			}
		}

		// A save of the settings window: a size, a lock or a monitor other than the profile had is the player's choice, and the previews
		// leave their clients' own shapes (PreviewSizeUnchosen) for everyone's size at once
		private async Task NotePreviewSizeChosen(bool changed)
		{
			if (changed && this._configurationStorage.PreviewSizeUnchosen)
			{
				this._configurationStorage.PreviewSizeChosen();
				await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
			}
		}

		private bool PreviewSizeDiffersFromView()
		{
			return (this._configuration.ThumbnailSize != this.View.ThumbnailSize) || this.PreviewShapeDiffersFromView();
		}

		private bool PreviewShapeDiffersFromView()
		{
			return (this._configuration.LockThumbnailSizeRatio != this.View.LockThumbnailSizeRatio)
				|| !string.Equals(this._configuration.ThumbnailSizeMonitor ?? "", this.View.ThumbnailSizeMonitor ?? "", StringComparison.OrdinalIgnoreCase);
		}

		// The Previews page's own save reads the window's values, so they are made to show the configuration first (under a push)
		private void WizardSavePreviews()
		{
			using (this.PushingToView())
			{
				this.PushPreviewsToView();
			}

			this.SaveApplicationSettings();
		}
	}
}
