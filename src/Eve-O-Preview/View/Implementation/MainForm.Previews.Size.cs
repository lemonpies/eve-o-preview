using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The Previews page's size: the same PreviewSizeEditor as the setup wizard's Previews screen, in its compact form. The page keeps the
	// view's size surface (ThumbnailSize, LockThumbnailSizeRatio, SetThumbnailSizeLimitations, ThumbnailsSizeChanged), so the presenter
	// writes the size as before
	public partial class MainForm
	{
		// The size and the lock the presenter last pushed or the editor last reported: what a choice is compared with
		private Size _seenThumbnailSize = new Size(384, 216);
		private bool _seenThumbnailLock;

		public PreviewSizeEditor ThumbnailSizeEditor { get; private set; }

		// The device name of the monitor the size was chosen for: what the presenter pushed, or what the editor reported last
		private string _seenThumbnailMonitor = "";

		public string ThumbnailSizeMonitor
		{
			get => (this.ThumbnailSizeEditor != null) ? (this.ThumbnailSizeEditor.Shape.MonitorName ?? "") : this._seenThumbnailMonitor;
			set
			{
				this._seenThumbnailMonitor = value ?? "";
				this.PushSizeEditor(this.ThumbnailSize, this._seenThumbnailLock);
			}
		}

		public bool LockThumbnailSizeRatio
		{
			get => this.ThumbnailSizeEditor != null && this.ThumbnailSizeEditor.RatioLocked;
			set => this.PushSizeEditor(this.ThumbnailSize, value);
		}

		private void InitSizeControls(FlowLayoutPanel displayFlow)
		{
			this.ThumbnailSizeEditor = new PreviewSizeEditor
			{
				Name = "ThumbnailSizeEditor",
				Compact = true,
				LiveDrag = true,
				Margin = new Padding(2, 1, 2, 1)
			};

			// The names the search, the reset menu and the texts of the settings know (SettingControls)
			this.ThumbnailSizeEditor.WidthBox.Name = "ThumbnailsWidthNumericEdit";
			this.ThumbnailSizeEditor.HeightBox.Name = "ThumbnailsHeightNumericEdit";
			this.ThumbnailSizeEditor.LockToggle.Name = "ThumbnailSizeRatioLockToggle";
			this.ThumbnailSizeEditor.Chosen += this.ThumbnailSizeEditor_Chosen;
			displayFlow.Controls.Add(this.ThumbnailSizeEditor);
			this.PushSizeEditor(this._seenThumbnailSize, this._seenThumbnailLock);
		}

		// The editor takes the size, the lock and the limits as they are now. Raises nothing
		private void PushSizeEditor(Size size, bool locked)
		{
			this._seenThumbnailSize = size;
			this._seenThumbnailLock = locked;
			if (this.ThumbnailSizeEditor == null)
			{
				return;
			}

			this.ThumbnailSizeEditor.SetState(size, locked, this._minimumSize, this._maximumSize, null, Screen.PrimaryScreen?.Bounds.Size, 1, this._seenThumbnailMonitor);
		}

		// The player chose a shape, moved the slider, typed a size or turned the lock: the lock is saved with the page's settings and the size
		// goes to the presenter, which writes it and tells the previews
		private void ThumbnailSizeEditor_Chosen(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			bool lockChanged = this._seenThumbnailLock != this.ThumbnailSizeEditor.RatioLocked;
			bool sizeChanged = this._seenThumbnailSize != this.ThumbnailSizeEditor.PreviewSize;
			bool monitorChanged = !string.Equals(this._seenThumbnailMonitor, this.ThumbnailSizeEditor.Shape.MonitorName ?? "", StringComparison.Ordinal);
			this._seenThumbnailMonitor = this.ThumbnailSizeEditor.Shape.MonitorName ?? "";
			this._seenThumbnailLock = this.ThumbnailSizeEditor.RatioLocked;
			this._seenThumbnailSize = this.ThumbnailSizeEditor.PreviewSize;
			if (lockChanged)
			{
				this.OptionChanged_Handler(this.ThumbnailSizeEditor.LockToggle, EventArgs.Empty);
			}

			if (sizeChanged || monitorChanged)
			{
				this.ThumbnailsSizeChanged?.Invoke();
			}
		}
	}
}
