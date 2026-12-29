using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Previews page's Display card: the preview's shape, size and opacity, the monitor box and its coverage caption. The window keeps the
	// view's size surface (ThumbnailSize, ThumbnailSizeMonitor, LockThumbnailSizeRatio, SetThumbnailSizeLimitations, ThumbnailsSizeChanged), so
	// the presenter writes the size as before. The Shape list is the monitors and Custom (B2): a monitor keeps the size at its ratio, Custom at
	// the size's own; Size moves the width at the shape's ratio (PreviewShapes' rules, the wizard's too)
	public partial class MainForm
	{
		private Size _thumbnailSize = PreviewShapes.DefaultSize;
		private bool _lockThumbnailSizeRatio;
		private string _thumbnailSizeMonitor = string.Empty;
		// Custom was picked in the Shape list: it stays shown while the size still has a monitor's ratio, until a monitor is picked or the
		// presenter pushes a profile's monitor
		private bool _customShapeChosen;

		/// <summary>Test seam: the monitors the Shape list offers, in place of Windows' (each its device name, size and whether it is the main one).</summary>
		internal Func<IReadOnlyList<PreviewMonitor>> PreviewMonitorsSeam { get; set; }

		// While Step 5's suggested size shows and is not taken yet (MainForm.Wizard.cs), the size and lock the presenter reads and writes are
		// the ones kept under it: a save meanwhile writes the saved size, never the suggestion
		public Size ThumbnailSize
		{
			get => this._wizardSizeBefore?.Size ?? this._thumbnailSize;
			set
			{
				if (this._wizardSizeBefore.HasValue)
				{
					this._wizardSizeBefore = (value, this._wizardSizeBefore.Value.Locked);
					return;
				}

				if (value != this._thumbnailSize)
				{
					this._keptRatio = default;
				}

				this._thumbnailSize = value;
				this.ShowPreviewsValues();
			}
		}

		public string ThumbnailSizeMonitor
		{
			get => this._thumbnailSizeMonitor;
			set
			{
				this._customShapeChosen = false;
				this._thumbnailSizeMonitor = value ?? string.Empty;
				this.ShowPreviewsValues();
			}
		}

		public bool LockThumbnailSizeRatio
		{
			get => this._wizardSizeBefore?.Locked ?? this._lockThumbnailSizeRatio;
			set
			{
				if (this._wizardSizeBefore.HasValue)
				{
					this._wizardSizeBefore = (this._wizardSizeBefore.Value.Size, value);
					return;
				}

				this._lockThumbnailSizeRatio = value;
				this.ShowPreviewsValues();
			}
		}

		public Action ThumbnailsSizeChanged { get; set; }

		public void SetThumbnailSizeLimitations(Size minimumSize, Size maximumSize)
		{
			this._minimumSize = minimumSize;
			this._maximumSize = maximumSize;
			this.ShowPreviewsValues();
		}

		// The monitors the Shape list offers, the main one first
		private IReadOnlyList<PreviewShape> PreviewMonitorShapes()
		{
			IReadOnlyList<PreviewMonitor> monitors = this.PreviewMonitorsSeam?.Invoke()
				?? Screen.AllScreens.Select(screen => new PreviewMonitor(screen.DeviceName, screen.Bounds.Size, screen.Primary)).ToList();
			return PreviewShapes.MonitorShapes(monitors, Screen.PrimaryScreen?.Bounds.Size);
		}

		// The shape the size has now: Custom (the list's last row) once picked, else the monitor the size was chosen for while it keeps that
		// monitor's ratio, else Custom
		private int ChosenShape(IReadOnlyList<PreviewShape> monitors)
		{
			if (this._customShapeChosen)
			{
				return monitors.Count;
			}

			int monitor = PreviewShapes.ChosenMonitor(this._thumbnailSize, monitors, this._thumbnailSizeMonitor);
			return monitor >= 0 ? monitor : monitors.Count;
		}

		// The ratio Size and a locked box keep: the chosen monitor's, or the size's own for Custom
		private double SizeRatio(IReadOnlyList<PreviewShape> monitors)
		{
			int shape = this.ChosenShape(monitors);
			return shape < monitors.Count ? monitors[shape].Ratio : (this._thumbnailSize.Height > 0 ? (double)this._thumbnailSize.Width / this._thumbnailSize.Height : 16d / 9d);
		}

		// The ratio a run of Size and locked-box edits started from, and the size its last edit made. Each edit rounds to whole pixels, so
		// taking the ratio from the size again would add the errors up
		private (double Ratio, Size Size) _keptRatio;

		private double EditRatio(IReadOnlyList<PreviewShape> monitors)
		{
			return this._keptRatio.Ratio > 0 && this._keptRatio.Size == this._thumbnailSize ? this._keptRatio.Ratio : this.SizeRatio(monitors);
		}

		private void SizeEditedAtRatio(Size size, double ratio)
		{
			this._keptRatio = (ratio, size);
			this.SizeEdited(size);
		}

		private void ShowPreviewsSize(PreviewsPage page)
		{
			IReadOnlyList<PreviewShape> monitors = this.PreviewMonitorShapes();
			page.SetShapes(monitors.Select(shape => new Size(shape.Width, shape.Height)).ToList(), this.ChosenShape(monitors));
			(int low, int high) = PreviewShapes.WidthRange(this.EditRatio(monitors), this._minimumSize, this._maximumSize);
			page.SetSlider("sl@b7152342a2", low, Math.Max(low, high), Math.Max(low, Math.Min(Math.Max(low, high), this._thumbnailSize.Width)));
			page.SetNumber("num#0", Math.Max(1, this._minimumSize.Width), Math.Max(Math.Max(1, this._minimumSize.Width), this._maximumSize.Width), this._thumbnailSize.Width);
			page.SetNumber("num#1", Math.Max(1, this._minimumSize.Height), Math.Max(Math.Max(1, this._minimumSize.Height), this._maximumSize.Height), this._thumbnailSize.Height);
			page.SetRatioLink(this._lockThumbnailSizeRatio);
			int opacity = Math.Max(ThumbnailLimits.OpacityMin, Math.Min(ThumbnailLimits.OpacityMax, ThumbnailLimits.OpacityPercentOf(this._thumbnailOpacity)));
			page.SetSlider("sl@f0fa69f38b", ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax, opacity);
			page.Canvas.SetNodeText("sl-val", page.Row(PreviewsPage.OpacityValueRow, opacity.ToString(CultureInfo.CurrentCulture)));
			this.ShowMonitorPreviews(page, monitors);
		}

		/// <summary>The previews the monitor box shows when no cycle group has members (the 7 to 13 range: 9).</summary>
		internal const int MonitorPreviewsWithoutGroups = 9;

		// The monitor box of each Preview settings page shown again: the cycle groups' members changed
		private void ShowMonitorPreviews()
		{
			if (!this.PreviewsSettingsPages.Any())
			{
				return;
			}

			IReadOnlyList<PreviewShape> monitors = this.PreviewMonitorShapes();
			foreach (PreviewsPage page in this.PreviewsSettingsPages)
			{
				this.ShowMonitorPreviews(page, monitors);
			}
		}

		// The monitor box: the previews at the size chosen (Shape and Size) on the main monitor, as many as the largest cycle group has
		// members (9 with none), where the coverage caption stood
		private void ShowMonitorPreviews(PreviewsPage page, IReadOnlyList<PreviewShape> monitors)
		{
			Size monitor = monitors.Count > 0 ? new Size(monitors[0].Width, monitors[0].Height) : (Screen.PrimaryScreen?.Bounds.Size ?? new Size(1920, 1080));
			page.ShowMonitorPreviews(monitor, this._thumbnailSize, this.MonitorPreviewCount());
		}

		// The previews the monitor box shows: the members of the cycle group that has the most (the login screens' shared "EVE" is no
		// member), else MonitorPreviewsWithoutGroups
		internal int MonitorPreviewCount()
		{
			IReadOnlyList<string> names = this._cycleGroupNames ?? Array.Empty<string>();
			List<CharacterRow> rows = (this._characterRows ?? Array.Empty<CharacterRow>()).Where(r => r.Kind != KnownCharacterKind.LoginScreens).ToList();
			int largest = Enumerable.Range(0, names.Count)
				.Select(group => rows.Count(r => group < r.CycleGroupPositions.Count && r.CycleGroupPositions[group] > 0))
				.DefaultIfEmpty(0)
				.Max();
			return largest > 0 ? largest : MainForm.MonitorPreviewsWithoutGroups;
		}

		private void BindPreviewsSize(PreviewsPage page)
		{
			page.ShapeChanged = index =>
			{
				this._keptRatio = default;
				IReadOnlyList<PreviewShape> monitors = this.PreviewMonitorShapes();
				if (index < monitors.Count)
				{
					// a monitor: its ratio at the width the size has, held to the limits, and the ratio lock on, so a typed side keeps the shape
					this._customShapeChosen = false;
					this._lockThumbnailSizeRatio = true;
					this._thumbnailSizeMonitor = monitors[index].MonitorName ?? string.Empty;
					this.SizeEdited(PreviewShapes.ClampKeepingRatio(new Size(this._thumbnailSize.Width, PreviewShapes.HeightFor(monitors[index].Ratio, this._thumbnailSize.Width)), monitors[index].Ratio, this._minimumSize, this._maximumSize));
				}
				else
				{
					// Custom: the size as it is, and the ratio lock off, so a typed side changes alone
					this._customShapeChosen = true;
					this._lockThumbnailSizeRatio = false;
					this._thumbnailSizeMonitor = string.Empty;
					this.SizeEdited(this._thumbnailSize);
				}
			};
			page.SizeChanged = width =>
			{
				double ratio = this.EditRatio(this.PreviewMonitorShapes());
				this.SizeEditedAtRatio(PreviewShapes.ClampKeepingRatio(new Size(width, PreviewShapes.HeightFor(ratio, width)), ratio, this._minimumSize, this._maximumSize), ratio);
			};
			page.PreviewWidthChanged = width => this.BoxEdited(new Size((int)width, this._thumbnailSize.Height), true);
			page.PreviewHeightChanged = height => this.BoxEdited(new Size(this._thumbnailSize.Width, (int)height), false);
			page.RatioLockClicked = () =>
			{
				if (this.TakeSuggestedSize())
				{
					// a choice of the size, though it may be the one the profile has and the lock may end as it was
					this.ThumbnailsSizeChanged?.Invoke();
				}

				this._keptRatio = default;
				this.PreviewsEdited(() => this._lockThumbnailSizeRatio = !this._lockThumbnailSizeRatio);
			};
			page.OpacityChanged = percent => this.PreviewsEdited(() => this._thumbnailOpacity = Math.Min(percent / (double)ThumbnailLimits.OpacityMax, 1.00), true);
		}

		// A typed width or height: with the lock on, the other side follows at the size's ratio; off, the side alone, held to the limits
		private void BoxEdited(Size typed, bool width)
		{
			if (this._lockThumbnailSizeRatio && this._thumbnailSize.Width > 0 && this._thumbnailSize.Height > 0)
			{
				double ratio = this.EditRatio(this.PreviewMonitorShapes());
				Size kept = width ? new Size(typed.Width, PreviewShapes.HeightFor(ratio, typed.Width)) : new Size((int)Math.Round(typed.Height * ratio), typed.Height);
				this.SizeEditedAtRatio(PreviewShapes.ClampKeepingRatio(kept, ratio, this._minimumSize, this._maximumSize), ratio);
				return;
			}

			this._keptRatio = default;
			this.SizeEdited(PreviewShapes.ClampEach(typed, this._minimumSize, this._maximumSize));
		}

		// The size chosen: shown, and handed to the presenter, which writes it and tells the previews
		private void SizeEdited(Size size)
		{
			bool taken = this.TakeSuggestedSize();
			this._thumbnailSize = size;
			this.ShowPreviewsValues();
			this.ThumbnailsSizeChanged?.Invoke();
			if (taken)
			{
				// the suggestion's lock is written with the size the player made of it
				this.ApplicationSettingsChanged?.Invoke();
			}
			else
			{
				this.ApplicationSettingsCoalescedChanged?.Invoke();
			}
		}

		// The player edits the size or the lock while Step 5's suggestion shows: the suggestion is taken, as Next takes it (W24), and the
		// edit goes on from it. True when one was pending
		private bool TakeSuggestedSize()
		{
			if (!this._wizardSizeBefore.HasValue)
			{
				return false;
			}

			this._wizardSizeBefore = null;
			return true;
		}
	}
}
