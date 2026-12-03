using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private CheckBox _showAdvancedCheckBox;
		private Label _advancedSettingsDiffLabel;
		private int _advancedDiffCount;
		private bool _showAdvancedOptionsFallback = true;
		private bool _userResizedWindow;
		private bool _updatingAutomaticWindowSize;
		private bool _initialized;
		// True once the switch has sized the window: its first push gives the built window its automatic size whatever the switch's value
		private bool _automaticWindowSizeSet;

		public bool UserResizedWindow => this._userResizedWindow;

		public bool ShowAdvancedOptions
		{
			// The boxes say "Hide advanced options": ticked = hidden
			get => this._showAdvancedCheckBox != null ? !this._showAdvancedCheckBox.Checked : this._showAdvancedOptionsFallback;
			set
			{
				// The window is sized at the first push and when the switch's value changes, never for a push that leaves it as it is: a profile
				// switch pushes the app-wide switch again, unchanged, and the window snapped back to the automatic size, which undid the
				// widening the Characters page gave it (its grid scrolled sideways) and, as a resize of a shown window counts as its showing
				// (OnResize), showed the start page over the page the player had open
				bool sizes = !this._automaticWindowSizeSet || (value != this.ShowAdvancedOptions);
				this._showAdvancedOptionsFallback = value;
				this.SyncShowAdvancedCheckBoxes(value);
				if (sizes)
				{
					this._automaticWindowSizeSet = true;
					this.ApplyAutomaticWindowSize(value);
				}

				this.UpdateAdvancedOptionsUi();
			}
		}

		// The one setting has two check boxes (Setup, and General once that page is built); both always show the same state. Neither
		// raises its changed event here, so the setting is saved once, by whichever box the user ticked
		private void SyncShowAdvancedCheckBoxes(bool value)
		{
			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				if (this._showAdvancedCheckBox != null && this._showAdvancedCheckBox.Checked == value)
				{
					this._showAdvancedCheckBox.Checked = !value;
				}

				if (this.ProfileGeneralShowAdvancedCheckBox != null && this.ProfileGeneralShowAdvancedCheckBox.Checked == value)
				{
					this.ProfileGeneralShowAdvancedCheckBox.Checked = !value;
				}

				this._wizard?.SetShowAdvancedOptions(value);
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		private void ApplyAutomaticWindowSize(bool advanced)
		{
			if (this._userResizedWindow)
			{
				return;
			}

			System.Drawing.Size target = this.AutomaticWindowSize(advanced);

			this._updatingAutomaticWindowSize = true;
			try
			{
				this.ClientSize = target;
			}
			finally
			{
				this._updatingAutomaticWindowSize = false;
			}
		}

		private System.Drawing.Size AutomaticWindowSize(bool advanced)
		{
			return advanced
				? new System.Drawing.Size(Ui.Px(this, Ui.AdvancedWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.AdvancedWindowHeight))
				: new System.Drawing.Size(Ui.Px(this, Ui.CompactWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.CompactWindowHeight));
		}

		// A player who never resized the window has the old automatic size in the profile, as the window saves its size on close. Kept as it
		// is, that size would match neither automatic size and count as the player's own, and automatic sizing would stop at every start, so
		// it opens at today's automatic size. A size set by hand in this session stays: a theme change restores it through here too
		private System.Drawing.Size WithoutOldAutomaticSize(System.Drawing.Size size)
		{
			System.Drawing.Size oldAdvanced = new System.Drawing.Size(Ui.Px(this, Ui.AdvancedWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.OldAdvancedWindowHeight));
			return (size == oldAdvanced && !this._userResizedWindow) ? this.AutomaticWindowSize(this.ShowAdvancedOptions) : size;
		}

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}
			System.Drawing.Size compact = new System.Drawing.Size(Ui.Px(this, Ui.CompactWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.CompactWindowHeight));
			System.Drawing.Size advanced = new System.Drawing.Size(Ui.Px(this, Ui.AdvancedWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.AdvancedWindowHeight));
			if (this.ClientSize != compact && this.ClientSize != advanced)
			{
				this._userResizedWindow = true;
			}
		}

		protected override void OnResizeEnd(EventArgs e)
		{
			base.OnResizeEnd(e);
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}
			System.Drawing.Size compact = new System.Drawing.Size(Ui.Px(this, Ui.CompactWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.CompactWindowHeight));
			System.Drawing.Size advanced = new System.Drawing.Size(Ui.Px(this, Ui.AdvancedWindowWidth) + this.NavPinExtra, Ui.Px(this, Ui.AdvancedWindowHeight));
			if (this.ClientSize != compact && this.ClientSize != advanced)
			{
				this._userResizedWindow = true;
			}
		}

		public Action<bool> ShowAdvancedOptionsChanged { get; set; }

		public void SetAdvancedOptionsDifferenceCount(int count)
		{
			this._advancedDiffCount = count;

			// Only the hint line can change with a count (every edit of an Advanced value comes here, see the presenter's
			// UpdateAdvancedOptionsDifferenceCount), so the pages are not laid out again: the switch itself does that (UpdateAdvancedOptionsUi)
			string textBefore = this._advancedSettingsDiffLabel?.Text;
			bool visibleBefore = this._advancedSettingsDiffLabel != null && this._advancedSettingsDiffLabel.Visible;
			this.UpdateAdvancedDiffHint();
			if (this._advancedSettingsDiffLabel != null
				&& (this._advancedSettingsDiffLabel.Visible != visibleBefore || this._advancedSettingsDiffLabel.Text != textBefore))
			{
				this.UpdatePageHostLayout();
			}
		}

		private bool _batchingPageLayout;

		// True while the switch sets the visibility of the Advanced cards, or while a page is built: the Layout and Resize handlers of
		// the pages then do not lay a page out for each card or control (the caller lays the page out once, after)
		private bool BatchingPageLayout => this._batchingPageLayout;

		// Runs a page's construction with the layout handlers off; the caller lays the page out afterwards
		private void WithoutPageLayout(Action build)
		{
			bool before = this._batchingPageLayout;
			this._batchingPageLayout = true;
			try
			{
				build();
			}
			finally
			{
				this._batchingPageLayout = before;
			}
		}

		private static void SetControlVisibleDeferred(Control control, bool visible)
		{
			if (control == null)
			{
				return;
			}

			Control parent = control.Parent;
			Control grandParent = parent?.Parent;
			grandParent?.SuspendLayout();
			parent?.SuspendLayout();
			control.SuspendLayout();
			try
			{
				control.Visible = visible;
			}
			finally
			{
				control.ResumeLayout(false);
				parent?.ResumeLayout(false);
				grandParent?.ResumeLayout(false);
			}
		}

		private static void SetControlVisibleInFront(Control front, Control control, bool visible)
		{
			if (control == null)
			{
				return;
			}

			if (front != null && front.Contains(control))
			{
				SetControlVisibleDeferred(control, visible);
				return;
			}

			// On a page behind only the flag is set, with the layout of the card and everything in it suspended, so nothing there is laid
			// out (the page's own layout, when it is shown, places the card)
			SuspendEveryLayout(control);
			try
			{
				control.Visible = visible;
			}
			finally
			{
				ResumeEveryLayoutWithoutLayingOut(control);
			}
		}

		// Unlike SuspendRecursiveLayout this takes every control that has children, not only the layout containers: a flow panel that
		// does not wrap and the number boxes also lay out when a control in them changes its flag
		private static void SuspendEveryLayout(Control parent)
		{
			parent.SuspendLayout();
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren)
				{
					SuspendEveryLayout(child);
				}
			}
		}

		// Only lifts the suspension (ResumeRecursiveLayout also performs each container's layout)
		private static void ResumeEveryLayoutWithoutLayingOut(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren)
				{
					ResumeEveryLayoutWithoutLayingOut(child);
				}
			}

			parent.ResumeLayout(false);
		}

		// Suspends layout on parent and every descendant with children, recording each control suspended so a second pass after new
		// children are added suspends only the new containers and never double-suspends an existing one
		private static void SuspendEveryLayout(Control parent, HashSet<Control> suspended)
		{
			if (suspended.Add(parent))
			{
				parent.SuspendLayout();
			}

			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren)
				{
					SuspendEveryLayout(child, suspended);
				}
			}
		}

		// Lifts the suspension on every control recorded by SuspendEveryLayout without triggering layout
		private static void ResumeEveryLayoutWithoutLayingOut(HashSet<Control> suspended)
		{
			foreach (Control control in suspended)
			{
				if (!control.IsDisposed)
				{
					control.ResumeLayout(false);
				}
			}
		}

		private void UpdateAdvancedOptionsUi()
		{
			// Only the page in front is laid out, once: a page that is not shown gets its layout when it is shown (ActivatePage ->
			// UpdatePageHostLayout), so the switch costs one page's layout, not four times the page's several passes (lab r145: 1.7 to
			// 1.9 s on the switch)
			bool advanced = this.ShowAdvancedOptions;
			Control front = this.HostedPage();
			this.WithoutPageLayout(() =>
			{
				// A card on a page behind gets its flag with its layout suspended; the page's layout when shown (UpdatePreviewsLayout,
				// UpdateOverlayLayout, UpdateProfileGeneralLayout) places it. Laid out here, it was work for a page nobody sees
				SetControlVisibleInFront(front, this.AdvancedGroupBox, advanced);
				SetControlVisibleInFront(front, this.HighlightThicknessRow, advanced);
				SetControlVisibleInFront(front, this.CompatibilityGroupBox, advanced);
				SetControlVisibleInFront(front, this.PriorityBoostNextInCycleCheckBox, advanced);
				SetControlVisibleInFront(front, this.EveOPriorityHighCheckBox, advanced);
			});

			this.UpdatePageHostLayout();
			this.UpdateAdvancedDiffHint();
		}

		private void UpdateAdvancedDiffHint()
		{
			if (this._advancedSettingsDiffLabel == null)
			{
				return;
			}

			// A hint, not a trap. With the switch off, Setup shows one line "N advanced settings differ from their defaults"
			// when the profile holds non-default Advanced values, shown only when N > 0 and the switch is off.
			if (this._advancedDiffCount > 0 && !this.ShowAdvancedOptions)
			{
				string text;
				if (this._advancedDiffCount == 1)
				{
					text = LocalizationExtensions.GetString(
						"MainForm.AdvancedSettingsDifferenceCountSingle",
						"1 advanced setting differs from its default");
				}
				else
				{
					string pattern = LocalizationExtensions.GetString(
						"MainForm.AdvancedSettingsDifferenceCount",
						"{0} advanced settings differ from their defaults");
					text = LocalizationExtensions.Format(pattern, "{0} advanced settings differ from their defaults", this._advancedDiffCount);
				}

				this._advancedSettingsDiffLabel.Text = text;
				this._advancedSettingsDiffLabel.Visible = true;
			}
			else
			{
				this._advancedSettingsDiffLabel.Visible = false;
			}
		}

		public CheckBox ShowAdvancedCheckBox => this._showAdvancedCheckBox;
		public Label AdvancedSettingsDiffLabel => this._advancedSettingsDiffLabel;

		public bool IsAdvancedDiffLabelVisible =>
			this._advancedSettingsDiffLabel != null &&
			(bool)typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
				.Invoke(this._advancedSettingsDiffLabel, new object[] { 2 });
	}
}
