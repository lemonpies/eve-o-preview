using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Presenters.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// Context menu "Reset to default (<default>)" for settings controls (10.10 G8/SHOULD-9). Right-clicking a registered
	// setting's control shows this menu item, which restores the default value through the presenter's normal edit path.
	// JSON-only keys and the Characters grid get no menu.
	public partial class MainForm
	{
		// CA2213 cannot follow the form's Disposed handler (EnsureResetMenuInitialized), which disposes the menu and its item
		[SuppressMessage("Microsoft.Design", "CA2213:Disposable fields should be disposed", Justification = "Task 566: disposed in the form's Disposed handler")]
		private ContextMenuStrip _resetContextMenuStrip;
		[SuppressMessage("Microsoft.Design", "CA2213:Disposable fields should be disposed", Justification = "Task 566: disposed with its menu in the form's Disposed handler")]
		private ToolStripMenuItem _resetToDefaultMenuItem;
		private SettingControlEntry _currentResetEntry;
		private readonly Dictionary<Control, SettingControlEntry> _controlToSettingEntry = new Dictionary<Control, SettingControlEntry>();
		private readonly HashSet<Control> _attachedResetControls = new HashSet<Control>();

		protected override void OnCreateControl()
		{
			base.OnCreateControl();
			this.EnsureResetMenuInitialized();
		}

		public ContextMenuStrip ResetContextMenuStrip
		{
			get
			{
				this.EnsureResetMenuInitialized();
				return this._resetContextMenuStrip;
			}
		}

		public ToolStripMenuItem ResetToDefaultMenuItem
		{
			get
			{
				this.EnsureResetMenuInitialized();
				return this._resetToDefaultMenuItem;
			}
		}

		private bool _pageHostResetMenusHooked;

		private void HookResetMenusToPageHost()
		{
			if (this._pageHostResetMenusHooked || this._pageHost == null)
			{
				return;
			}

			this._pageHost.ControlAdded += (sender, e) =>
			{
				if (e.Control is UserControl page)
				{
					this.AttachResetMenusToPage(page);
				}
			};
			this._pageHostResetMenusHooked = true;
		}

		private void AttachResetMenusToAllPages()
		{
			if (this.GeneralTabPage != null)
			{
				this.AttachResetMenusToPage(this.GeneralTabPage);
			}

			if (this._pages != null)
			{
				foreach (UserControl page in this._pages)
				{
					if (page != null)
					{
						this.AttachResetMenusToPage(page);
					}
				}
			}
		}

		internal void EnsureResetMenuInitialized()
		{
			if (this._resetContextMenuStrip != null)
			{
				return;
			}

			this._resetContextMenuStrip = new ContextMenuStrip();
			this._resetToDefaultMenuItem = new ToolStripMenuItem
			{
				Name = "ResetToDefaultMenuItem"
			};
			this._resetToDefaultMenuItem.Click += this.ResetToDefaultMenuItem_Click;
			this._resetContextMenuStrip.Items.Add(this._resetToDefaultMenuItem);
			this._resetContextMenuStrip.Opening += this.ResetContextMenuStrip_Opening;
			// A control does not dispose its menu: the form does, with the item in it, like the add menu of the Characters page
			ContextMenuStrip resetMenu = this._resetContextMenuStrip;
			this.Disposed += (sender, e) => resetMenu.Dispose();

			this.HookResetMenusToPageHost();
			this.AttachResetMenusToAllPages();

			// The "Keep menu open" toggle is a control of the window itself, not of a page
			SettingControlEntry pinEntry = SettingControls.Entries.FirstOrDefault(e => e.ControlName == "NavKeepOpenToggle");
			this.AttachResetMenu(this._navPinToggle, pinEntry);
		}

		private void ResetContextMenuStrip_Opening(object sender, System.ComponentModel.CancelEventArgs e)
		{
			Control source = this._resetContextMenuStrip.SourceControl;
			if (source != null && !this._controlToSettingEntry.ContainsKey(source))
			{
				Form parentForm = source.FindForm();
				if (parentForm != null && parentForm != this)
				{
					if (string.Equals(parentForm.Name, "CoresForm", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.CoresWindow);
					}
					else if (string.Equals(parentForm.Name, "LoginScreensForm", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.LoginScreensWindow);
					}
					else if (string.Equals(parentForm.Name, "CycleGroupsDialog", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.CycleGroupsWindow);
					}
					else if (string.Equals(parentForm.Name, "PreferencesForm", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.PreferencesWindow);
					}
					else if (string.Equals(parentForm.Name, "PreviewLayoutForm", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.PreviewLayoutWindow);
					}
				}
			}

			SettingControlEntry entry = this.FindSettingEntry(source);
			if (!MainForm.CanReset(entry))
			{
				e.Cancel = true;
				return;
			}

			this.PrepareResetMenuItem(entry);
		}

		private void ResetToDefaultMenuItem_Click(object sender, EventArgs e)
		{
			if (MainForm.CanReset(this._currentResetEntry))
			{
				this.ResetEntryToDefault(this._currentResetEntry);
			}
		}

		// A setting the menu resets: one with a registry setter, or debug mode, which has none (the registry's path would skip the
		// reminder's counts) and is reset through the card's own path, the presenter's (880's review)
		private static bool CanReset(SettingControlEntry entry)
		{
			return (entry != null) && (entry.HasSetter || (entry.PropertyName == "DebugMode"));
		}

		// The debug mode box of the "EVE-O files and logs" window gets the reset menu when the window is made: no registry walk attaches
		// one, as the setting has no setter
		internal void AttachDebugModeResetMenu(CheckBox debugModeBox)
		{
			this.AttachResetMenu(debugModeBox, SettingControls.Entries.FirstOrDefault(e => e.PropertyName == "DebugMode"));
		}

		internal void PrepareResetMenuItem(SettingControlEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			this._currentResetEntry = entry;
			string defaultText = entry.GetDefaultValueDisplayText();
			const string english = "Reset to default ({0})";
			string template = LocalizationExtensions.GetString("MainForm.ResetToDefaultMenuItem", english);
			this._resetToDefaultMenuItem.Text = LocalizationExtensions.Format(template, english, defaultText);
		}

		public void PrepareResetMenu(Control control)
		{
			this.EnsureAllResetMenusAttached();
			SettingControlEntry entry = this.FindSettingEntry(control);
			if (entry != null && entry.HasSetter)
			{
				this.PrepareResetMenuItem(entry);
			}
		}

		public void ResetControlToDefault(Control control)
		{
			this.EnsureAllResetMenusAttached();
			SettingControlEntry entry = this.FindSettingEntry(control);
			if (entry != null && entry.HasSetter)
			{
				this.ResetEntryToDefault(entry);
			}
		}

		public void ResetSettingToDefault(string propertyName)
		{
			this.EnsureAllResetMenusAttached();
			SettingControlEntry entry = SettingControls.Entries.FirstOrDefault(e =>
				string.Equals(e.PropertyName, propertyName, StringComparison.OrdinalIgnoreCase) && e.HasSetter);
			if (entry != null)
			{
				this.ResetEntryToDefault(entry);
			}
		}

		internal SettingControlEntry FindSettingEntry(Control control)
		{
			if (control == null)
			{
				return null;
			}

			for (Control current = control; current != null; current = current.Parent)
			{
				if (this._controlToSettingEntry.TryGetValue(current, out SettingControlEntry entry))
				{
					return entry;
				}
			}

			return SettingControls.Entries.FirstOrDefault(e =>
				string.Equals(e.ControlName, control.Name, StringComparison.OrdinalIgnoreCase) && e.HasSetter);
		}

		internal void AttachResetMenu(Control control, SettingControlEntry entry)
		{
			if (control == null || !MainForm.CanReset(entry) || this._attachedResetControls.Contains(control))
			{
				return;
			}

			this.EnsureResetMenuInitialized();

			this._attachedResetControls.Add(control);
			control.ContextMenuStrip = this._resetContextMenuStrip;
			this._controlToSettingEntry[control] = entry;

			if (control is NumericUpDown numeric)
			{
				foreach (Control child in numeric.Controls)
				{
					this._attachedResetControls.Add(child);
					child.ContextMenuStrip = this._resetContextMenuStrip;
					this._controlToSettingEntry[child] = entry;
				}
			}
			else if (control is Panel panel)
			{
				foreach (Control child in panel.Controls)
				{
					this._attachedResetControls.Add(child);
					child.ContextMenuStrip = this._resetContextMenuStrip;
					this._controlToSettingEntry[child] = entry;
				}
			}

			if (!string.IsNullOrEmpty(entry.LabelControlName) && !MainForm.SharedOverlayHeaders.Contains(entry.LabelControlName))
			{
				Control[] labels = control.Parent != null ? control.Parent.Controls.Find(entry.LabelControlName, true) : Array.Empty<Control>();
				if (labels.Length == 0)
				{
					labels = control.FindForm()?.Controls.Find(entry.LabelControlName, true) ?? Array.Empty<Control>();
				}
				if (labels.Length > 0 && !this._attachedResetControls.Contains(labels[0]))
				{
					this._attachedResetControls.Add(labels[0]);
					labels[0].ContextMenuStrip = this._resetContextMenuStrip;
					this._controlToSettingEntry[labels[0]] = entry;
				}
			}
		}

		internal void AttachResetMenusToPage(UserControl page)
		{
			if (page == null)
			{
				return;
			}

			this.EnsureResetMenuInitialized();

			foreach (SettingControlEntry entry in SettingControls.Entries)
			{
				if (!entry.HasSetter || (!string.Equals(entry.PageName, page.Name, StringComparison.OrdinalIgnoreCase) && entry.PageName != null))
				{
					continue;
				}

				Control[] found = page.Controls.Find(entry.ControlName, true);
				if (found.Length > 0)
				{
					this.AttachResetMenu(found[0], entry);
				}
			}

			// The second "Show advanced options" box (General) resets the same setting as the one on Setup
			if (this.ProfileGeneralShowAdvancedCheckBox != null && ReferenceEquals(page, this._profileGeneralPage))
			{
				this.AttachResetMenu(this.ProfileGeneralShowAdvancedCheckBox, SettingControls.Entries.First(e => e.PropertyName == "ShowAdvancedOptions" && e.HasSetter));
			}
		}

		internal void AttachResetMenusToWindow(Form window, string windowName)
		{
			if (window == null)
			{
				return;
			}

			this.EnsureResetMenuInitialized();

			var windowEntries = SettingControls.Entries.Where(e =>
				string.Equals(e.WindowName, windowName, StringComparison.OrdinalIgnoreCase) && e.HasSetter);
			foreach (var entry in windowEntries)
			{
				Control[] found = window.Controls.Find(entry.ControlName, true);
				if (found.Length > 0)
				{
					this.AttachResetMenu(found[0], entry);
				}
			}
		}

		public void EnsureAllResetMenusAttached()
		{
			this.EnsureResetMenuInitialized();

			this.AttachResetMenusToAllPages();

			foreach (KeptOpenWindow kept in this.KeptOpenWindows)
			{
				if (kept.ResetMenuName != null)
				{
					this.AttachResetMenusToWindow(kept.Window(), kept.ResetMenuName);
				}
			}

			foreach (Form owned in this.OwnedForms)
			{
				if (owned is CoresForm cores)
				{
					this.AttachResetMenusToWindow(cores, SettingControlEntry.CoresWindow);
				}
				else if (owned is LoginScreensForm login)
				{
					this.AttachResetMenusToWindow(login, SettingControlEntry.LoginScreensWindow);
				}
				else if (owned is CycleGroupsDialog cycle)
				{
					this.AttachResetMenusToWindow(cycle, SettingControlEntry.CycleGroupsWindow);
				}
			}

			foreach (SettingControlEntry entry in SettingControls.Entries)
			{
				if (!entry.HasSetter)
				{
					continue;
				}

				foreach (Control ctrl in this.FindControlsByName(entry.ControlName))
				{
					this.AttachResetMenu(ctrl, entry);
				}

				if (!string.IsNullOrEmpty(entry.LabelControlName) && !MainForm.SharedOverlayHeaders.Contains(entry.LabelControlName))
				{
					foreach (Control lbl in this.FindControlsByName(entry.LabelControlName))
					{
						if (!this._attachedResetControls.Contains(lbl))
						{
							this._attachedResetControls.Add(lbl);
							lbl.ContextMenuStrip = this._resetContextMenuStrip;
							this._controlToSettingEntry[lbl] = entry;
						}
					}
				}
			}
		}

		private IEnumerable<Control> FindControlsByName(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				yield break;
			}

			Control[] direct = this.Controls.Find(name, true);
			foreach (Control c in direct)
			{
				yield return c;
			}

			if (this.GeneralTabPage != null)
			{
				foreach (Control c in this.GeneralTabPage.Controls.Find(name, true))
				{
					yield return c;
				}
			}

			if (this._pages != null)
			{
				foreach (UserControl page in this._pages)
				{
					if (page != null)
					{
						foreach (Control c in page.Controls.Find(name, true))
						{
							yield return c;
						}
					}
				}
			}
		}

		public void ResetEntryToDefault(SettingControlEntry entry)
		{
			if (!MainForm.CanReset(entry))
			{
				return;
			}

			// Every setting with a setter has its own case, which resets it through its own path; there is no default branch
			// (SettingsWindowTests.EveryRegisteredEntryWithSetter_HasItsOwnCaseInResetEntryToDefault fails for a setting without one)
			switch (entry.PropertyName)
			{
				case "Language":
					// The setter shows the language in the open Preferences and look window and saves it as a pick in the window does
					this.Language = (string)entry.DefaultValue;
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "IconName":
					if (this.IconCombo != null)
					{
						string target = (string)entry.DefaultValue ?? AppIcon.DEFAULT_NAME;
						var match = this.IconCombo.Items.OfType<IconChoiceItem>().FirstOrDefault(i => string.Equals(i.Id, target, StringComparison.OrdinalIgnoreCase));
						if (match != null)
						{
							this.IconCombo.SelectedItem = match;
						}
						else
						{
							this.IconCombo.SelectedItem = target;
						}
					}
					break;
				case "DebugMode":
					// As the box's own tick: the presenter saves it and clears the reminder's counts (MainFormPresenter.SaveDebugMode)
					this.DebugModeChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "ShowAdvancedOptions":
					this.ShowAdvancedOptions = (bool)entry.DefaultValue;
					this.ShowAdvancedOptionsChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "KeepMenuOpen":
					this.SetKeepMenuOpen((bool)entry.DefaultValue, true);
					break;
				case "DarkMode":
					this.Theme = (AppTheme)entry.DefaultValue;
					this.ThemeChanged?.Invoke((AppTheme)entry.DefaultValue);
					break;
				case "MinimizeToTray":
					this.MinimizeToTray = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "MinimizeInactiveClients":
					this.MinimizeInactiveClients = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.MinimizeInactiveClientsCheckBox, EventArgs.Empty);
					break;
				case "UnminimizeNextInCycle":
					this.UnminimizeNextInCycle = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.UnminimizeNextInCycleCheckBox, EventArgs.Empty);
					break;
				case "UseLazyMinimize":
					this.UseLazyMinimize = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.UseLazyMinimizeCheckBox, EventArgs.Empty);
					break;
				case "HideActiveClientThumbnail":
					this.HideActiveClientThumbnail = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.HideActiveClientThumbnailCheckBox, EventArgs.Empty);
					break;
				case "ThumbnailsOpacity":
					this.ThumbnailOpacity = (double)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailOpacityTrackBar, EventArgs.Empty);
					break;
				case "ThumbnailSize":
					Size defThumbSize = (Size)entry.DefaultValue;
					bool isThumbHeight = entry.ControlName.EndsWith("HeightNumericEdit", StringComparison.OrdinalIgnoreCase);
					if (isThumbHeight)
					{
						this.ThumbnailSize = new Size(this.ThumbnailSize.Width, defThumbSize.Height);
					}
					else
					{
						this.ThumbnailSize = new Size(defThumbSize.Width, this.ThumbnailSize.Height);
					}

					// The presenter writes the reset size as it does a typed or chosen one
					this.ThumbnailsSizeChanged?.Invoke();
					break;
				case "PreventPreviews":
					this.PreventPreviews = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.PreventPreviewsCheckBox, EventArgs.Empty);
					break;
				case "PreventPreviewColor":
					this.PreventPreviewColor = (Color)entry.DefaultValue;
					this.OptionChanged_Handler(this.PreventPreviewColorButton, EventArgs.Empty);
					break;
				case "LockThumbnailSizeRatio":
					this.LockThumbnailSizeRatio = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailSizeEditor.LockToggle, EventArgs.Empty);
					break;
				case "LockThumbnailLocation":
					this.LockThumbnailLocation = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.LockThumbnailLocationCheckbox, EventArgs.Empty);
					break;
				case "ThumbnailSnapToGrid":
					this.ThumbnailSnapToGrid = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailSnapToGridCheckBox, EventArgs.Empty);
					break;
				case "ThumbnailSnapToGridSizeX":
					this.ThumbnailSnapToGridSizeX = (int)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailSnapToGridSizeXNumericEdit, EventArgs.Empty);
					break;
				case "ThumbnailSnapToGridSizeY":
					this.ThumbnailSnapToGridSizeY = (int)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailSnapToGridSizeYNumericEdit, EventArgs.Empty);
					break;
				case "EnableThumbnailZoom":
					this.EnableThumbnailZoom = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.EnableThumbnailZoomCheckBox, EventArgs.Empty);
					break;
				case "ThumbnailZoomFactor":
					this.ThumbnailZoomFactor = (int)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailZoomFactorNumericEdit, EventArgs.Empty);
					break;
				case "ThumbnailZoomAnchor":
					this.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert((ZoomAnchor)entry.DefaultValue);
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "ShowThumbnailsAlwaysOnTop":
					this.ShowThumbnailsAlwaysOnTop = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.ShowThumbnailsAlwaysOnTopCheckBox, EventArgs.Empty);
					break;
				case "HideThumbnailsOnLostFocus":
					this.HideThumbnailsOnLostFocus = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.HideThumbnailsOnLostFocusCheckBox, EventArgs.Empty);
					break;
				case "EnableClientLayoutTracking":
					this.EnableClientLayoutTracking = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.EnableClientLayoutTrackingCheckBox, EventArgs.Empty);
					break;
				case "EnablePerClientThumbnailLayouts":
					this.EnablePerClientThumbnailLayouts = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.EnablePerClientThumbnailsLayoutsCheckBox, EventArgs.Empty);
					break;
				case "EnableThumbnailSnap":
					this.EnableThumbnailSnap = (bool)entry.DefaultValue;
					this.EnableThumbnailSnapChanged?.Invoke((bool)entry.DefaultValue);
					// The Edge snapping card also held the preview size limits, which have no control now: this reset is the way back from
					// limits a profile holds (set by hand, or in the settings window of an earlier version), so they go back to their defaults too
					this.ThumbnailMinimumSizeChanged?.Invoke(ThumbnailLimits.ThumbnailMinimumSizeDefault);
					this.ThumbnailMaximumSizeChanged?.Invoke(ThumbnailLimits.ThumbnailMaximumSizeDefault);
					break;
				case "ShowThumbnailOverlays":
					this.ShowThumbnailOverlays = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.ShowThumbnailOverlaysCheckBox, EventArgs.Empty);
					break;
				case "ShowThumbnailFrames":
					this.ShowThumbnailFrames = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.ShowThumbnailFramesCheckBox, EventArgs.Empty);
					break;
				case "OverlayLabelAnchor":
					this.OverlayLabelAnchor = ViewZoomAnchorConverter.Convert((ZoomAnchor)entry.DefaultValue);
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "OverlayLabelColor":
					this.OverlayLabelColor = (Color)entry.DefaultValue;
					this.OptionChanged_Handler(this.OverlayLabelColorButton, EventArgs.Empty);
					break;
				case "OverlayLabelOutlineColor":
					this.OverlayLabelOutlineColor = (Color)entry.DefaultValue;
					this.OptionChanged_Handler(this.OverlayLabelOutlineColorButton, EventArgs.Empty);
					break;
				case "OverlayLabelOutlineSize":
					this.OverlayLabelOutlineSize = (int)entry.DefaultValue;
					this.OptionChanged_Handler(this.OverlayLabelOutlineSizeNumericEdit, EventArgs.Empty);
					break;
				case "OverlayLabelFont":
					this.OverlayLabelFont = (Font)entry.DefaultValue;
					this.OptionChanged_Handler(this.btnLabelFont, EventArgs.Empty);
					break;
				case "CycleGroupIndicatorAnchor":
					this.CycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert((ZoomAnchor)entry.DefaultValue);
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "EnableActiveClientHighlight":
					this.EnableActiveClientHighlight = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.EnableActiveClientHighlightCheckBox, EventArgs.Empty);
					break;
				case "ActiveClientHighlightColor":
					this.ActiveClientHighlightColor = (Color)entry.DefaultValue;
					this.OptionChanged_Handler(this.ActiveClientHighlightColorButton, EventArgs.Empty);
					break;
				case "ActiveClientHighlightDashStyle":
					this.ActiveClientOutlineStyle = ViewOutlineStyleConverter.Convert((OutlineStyle)entry.DefaultValue);
					this.OptionChanged_Handler(this.ActiveClientOutlineStyleCombo, EventArgs.Empty);
					break;
				case "ActiveClientHighlightThickness":
					this.ActiveClientHighlightThickness = (int)entry.DefaultValue;
					this.ActiveClientHighlightThicknessChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "ClientLabelAnchor":
					this.ClientLabelAnchor = (ZoomAnchor)entry.DefaultValue;
					this.ClientLabelAnchorChanged?.Invoke((ZoomAnchor)entry.DefaultValue);
					break;
				case "SystemNameLabelAnchor":
					this.SystemNameLabelAnchor = (ZoomAnchor)entry.DefaultValue;
					this.SystemNameLabelAnchorChanged?.Invoke((ZoomAnchor)entry.DefaultValue);
					break;
				case "SystemNameLabelColor":
					this.SystemNameLabelColor = (Color)entry.DefaultValue;
					this.SystemNameLabelColorChanged?.Invoke((Color)entry.DefaultValue);
					break;
				case "SystemNameLabelOutlineColor":
					this.SystemNameLabelOutlineColor = (Color)entry.DefaultValue;
					this.SystemNameLabelOutlineColorChanged?.Invoke((Color)entry.DefaultValue);
					break;
				case "SystemNameLabelOutlineSize":
					this.SystemNameLabelOutlineSize = (int)entry.DefaultValue;
					this.SystemNameLabelOutlineSizeChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "SystemNameLabelFont":
					this.SystemNameLabelFont = (Font)entry.DefaultValue;
					this.SystemNameLabelFontChanged?.Invoke((Font)entry.DefaultValue);
					break;
				case "ClientLabelEnabled":
					this.ClientLabelEnabled = (bool)entry.DefaultValue;
					this.ClientLabelEnabledChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "ClientLabelColor":
					this.ClientLabelColor = (Color)entry.DefaultValue;
					this.ClientLabelColorChanged?.Invoke((Color)entry.DefaultValue);
					break;
				case "ClientLabelOutlineColor":
					this.ClientLabelOutlineColor = (Color)entry.DefaultValue;
					this.ClientLabelOutlineColorChanged?.Invoke((Color)entry.DefaultValue);
					break;
				case "ClientLabelOutlineSize":
					this.ClientLabelOutlineSize = (int)entry.DefaultValue;
					this.ClientLabelOutlineSizeChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "ClientLabelFont":
					this.ClientLabelFont = (Font)entry.DefaultValue;
					this.ClientLabelFontChanged?.Invoke((Font)entry.DefaultValue);
					break;
				case "CaptionOnClientsStyle":
					this.CaptionOnClientsStyle = ViewCaptionBarStyleConverter.Convert((CaptionBarStyle)entry.DefaultValue);
					this.OptionChanged_Handler(this.CaptionBarStylePanel, EventArgs.Empty);
					break;
				case "WindowsAnimationStyle":
					MainForm.SetCheckedStyle(this._animationStyleRadios, (int)ViewAnimationStyleConverter.Convert((AnimationStyle)entry.DefaultValue));
					this.OptionChanged_Handler(this.AnimationStylePanel, EventArgs.Empty);
					break;
				case "ThumbnailRefreshPeriod":
					this.ThumbnailRefreshPeriod = (int)entry.DefaultValue;
					this.ThumbnailRefreshPeriodChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "ThumbnailResizeTimeoutPeriod":
					this.ThumbnailResizeTimeoutPeriod = (int)entry.DefaultValue;
					this.ThumbnailResizeTimeoutPeriodChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "WineCompatibilityMode":
					this.EnableWineCompatibilityMode = (bool)entry.DefaultValue;
					this.EnableWineCompatibilityModeChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "PriorityBoostEnabled":
					this.PriorityBoostEnabled = (bool)entry.DefaultValue;
					this.PriorityBoostEnabledChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "PriorityBoostNextInCycle":
					this.PriorityBoostNextInCycle = (bool)entry.DefaultValue;
					this.PriorityBoostNextInCycleChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "CycleKeepStackOrder":
					this.CycleKeepStackOrder = (bool)entry.DefaultValue;
					this.CycleKeepStackOrderChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "EveOPriorityHigh":
					this.EveOPriorityHigh = (bool)entry.DefaultValue;
					this.EveOPriorityHighChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "MinimizeAllClientsHotkeys":
					this.ResetHotkeyListToDefault(this._minimizeAllControl, ViewHotkeyList.MinimizeAll, entry.DefaultValue);
					break;
				case "RefreshMinimizedClientsHotkeys":
					this.ResetHotkeyListToDefault(this._refreshAllControl, ViewHotkeyList.RefreshAll, entry.DefaultValue);
					break;
				case "ToggleHideAllPreviewsHotkeys":
					this.ResetHotkeyListToDefault(this._hideAllPreviewsControl, ViewHotkeyList.HideAllPreviews, entry.DefaultValue);
					break;
				case "ToggleHotkeysHotkeys":
					this.ResetHotkeyListToDefault(this._toggleHotkeysControl, ViewHotkeyList.ToggleHotkeys, entry.DefaultValue);
					break;
				case "ContextualDisable":
					if (this._contextualDisableCheckBox != null)
					{
						this._contextualDisableCheckBox.Checked = (bool)entry.DefaultValue;
					}
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisableCheckBox?.Checked ?? false, (bool)entry.DefaultValue);
					break;
				case "CaretDisable":
					if (this._caretDisableCheckBox != null)
					{
						this._caretDisableCheckBox.Checked = (bool)entry.DefaultValue;
					}
					this.HotkeysOffSettingsChanged?.Invoke((bool)entry.DefaultValue, this._contextualDisableCheckBox?.Checked ?? false);
					break;
				case "CoreAffinity":
					this.CoreAffinityEdited((bool)entry.DefaultValue);
					break;
				case "DefaultCoreAffinity":
					this.DefaultCoreAffinityEdited((string)entry.DefaultValue);
					break;
				case "KeepCharacterAfterLogOff":
					this.KeepCharacterAfterLogOffEdited((bool)entry.DefaultValue);
					break;
				case "ExcludeLoginScreensTogether":
					this.ExcludeLoginScreensTogetherEdited((bool)entry.DefaultValue);
					break;
				case "HideLoginClientThumbnail":
					this.HideLoginClientThumbnailEdited((bool)entry.DefaultValue);
					break;
				case "LoginScreenCharacters":
					break;
				case "LoginThumbnailLocation":
					Point defLoc = (Point)entry.DefaultValue;
					Point curLoc = this.LoginThumbnailLocation;
					Point newLoc = entry.ControlName.EndsWith("YNumericEdit", StringComparison.OrdinalIgnoreCase)
						? new Point(curLoc.X, defLoc.Y)
						: new Point(defLoc.X, curLoc.Y);
					this.LoginThumbnailLocation = newLoc;
					this.LoginThumbnailLocationChanged?.Invoke(newLoc);
					break;
				case "TellLoginScreensApart":
					this.TellLoginScreensApartEdited((bool)entry.DefaultValue);
					if (this._loginScreensWindow != null)
					{
						this._loginScreensWindow.TellLoginScreensApartCheckBox.Checked = (bool)entry.DefaultValue;
					}
					break;
				case "LookUpCharacterNames":
					this.LookUpCharacterNamesEdited((bool)entry.DefaultValue);
					if (this._loginScreensWindow != null)
					{
						this._loginScreensWindow.LookUpCharacterNamesCheckBox.Checked = (bool)entry.DefaultValue;
					}
					break;
				case "CheckForUpdates":
					this.CheckForUpdatesEdited((bool)entry.DefaultValue);
					break;
				case "GameLogEnabled":
					this.GameLogChoicesEdited(choices => choices.Enabled = (bool)entry.DefaultValue);
					break;
				case "GameLogSystemName":
					this.GameLogChoicesEdited(choices => choices.SystemName = (bool)entry.DefaultValue);
					break;
				case "GameLogDisconnected":
					this.GameLogChoicesEdited(choices => choices.Disconnected = (bool)entry.DefaultValue);
					break;
				case "GameLogDecloak":
					this.GameLogChoicesEdited(choices => choices.Decloak = (bool)entry.DefaultValue);
					break;
				case "GameLogAutopilotArrived":
					this.GameLogChoicesEdited(choices => choices.AutopilotArrived = (bool)entry.DefaultValue);
					break;
				case "GameLogOutOfAmmo":
					this.GameLogChoicesEdited(choices => choices.OutOfAmmo = (bool)entry.DefaultValue);
					break;
				case "GameLogInvites":
					this.GameLogChoicesEdited(choices => choices.Invites = (bool)entry.DefaultValue);
					break;
				case "GameLogAggression":
					this.GameLogChoicesEdited(choices => choices.Aggression = (bool)entry.DefaultValue);
					break;
				case "GameLogUnderFire":
					this.GameLogChoicesEdited(choices => choices.UnderFire = (bool)entry.DefaultValue);
					break;
				case "GameLogBountyTicks":
					this.GameLogChoicesEdited(choices => choices.BountyTicks = (bool)entry.DefaultValue);
					break;
				case "GameLogIskCounter":
					this.GameLogChoicesEdited(choices => choices.IskCounter = (bool)entry.DefaultValue);
					break;
				case "GameLogRattingIdle":
					this.GameLogChoicesEdited(choices => choices.RattingIdle = (bool)entry.DefaultValue);
					break;
				case "GameLogIconAnchor":
					this.GameLogChoicesEdited(choices => choices.IconAnchor = (ZoomAnchor)entry.DefaultValue);
					break;
				case "GameLogIconSizePercent":
					this.GameLogChoicesEdited(choices => choices.IconSizePercent = (int)entry.DefaultValue);
					break;
				case "GameLogFolder":
					this.GameLogChoicesEdited(choices => choices.Folder = (string)entry.DefaultValue);
					break;
				case "GameLogWarpScramble":
					this.GameLogChoicesEdited(choices => choices.WarpScramble = (bool)entry.DefaultValue);
					break;
				case "GameLogWarpDisruption":
					this.GameLogChoicesEdited(choices => choices.WarpDisruption = (bool)entry.DefaultValue);
					break;
				case "GameLogDidntWarp":
					this.GameLogChoicesEdited(choices => choices.DidntWarp = (bool)entry.DefaultValue);
					break;
				case "GameLogEnergyOnYou":
					this.GameLogChoicesEdited(choices => choices.NeutralizerOnYou = (bool)entry.DefaultValue);
					break;
				case "GameLogNosferatuOnYou":
					this.GameLogChoicesEdited(choices => choices.NosferatuOnYou = (bool)entry.DefaultValue);
					break;
				case "GameLogStatusBleed":
					this.GameLogChoicesEdited(choices => choices.StatusBleed = (bool)entry.DefaultValue);
					break;
				case "GameLogStatusBleedPulse":
					this.GameLogChoicesEdited(choices => choices.StatusBleedPulse = (bool)entry.DefaultValue);
					break;
				case "GameLogDecloakEffect":
					this.GameLogChoicesEdited(choices => choices.DecloakEffect = (bool)entry.DefaultValue);
					break;
				// A status effect's bleed reach, strength or colour: the reset leaves it unset, which is the default look, and the effect's
				// row shows that look at once
				case "GameLogUnderFireBleedReach":
				case "GameLogUnderFireBleedStrength":
				case "GameLogUnderFireBleedColor":
				case "GameLogWarpScrambleBleedReach":
				case "GameLogWarpScrambleBleedStrength":
				case "GameLogWarpScrambleBleedColor":
				case "GameLogWarpDisruptionBleedReach":
				case "GameLogWarpDisruptionBleedStrength":
				case "GameLogWarpDisruptionBleedColor":
				case "GameLogDidntWarpBleedReach":
				case "GameLogDidntWarpBleedStrength":
				case "GameLogDidntWarpBleedColor":
				case "GameLogNeutralizerOnYouBleedReach":
				case "GameLogNeutralizerOnYouBleedStrength":
				case "GameLogNeutralizerOnYouBleedColor":
				case "GameLogNosferatuOnYouBleedReach":
				case "GameLogNosferatuOnYouBleedStrength":
				case "GameLogNosferatuOnYouBleedColor":
				case "GameLogDecloakEffectBleedReach":
				case "GameLogDecloakEffectBleedStrength":
				case "GameLogDecloakEffectBleedColor":
					this.ResetBleedSetting(entry.PropertyName);
					break;
				// The bleeds' order: the default order, the rows with it, saved as unset
				case "GameLogStatusEffectOrder":
					this.StatusEffectOrderEdited(BleedOrder.DefaultKinds);
					break;
				case "IntelButtonEnabled":
					this.IntelButtonEnabledEdited((bool)entry.DefaultValue);
					break;
				// The hide boxes and the intel paste key: a box's reset unticks it, the key's clears it
				case "IntelButtonHidden":
					this.IntelButtonHiddenEdited((bool)entry.DefaultValue);
					break;
				case "IntelClipboardHotkey":
					this.IntelClipboardHotkeyEdited(HotkeyText.Parse((string)entry.DefaultValue));
					break;
				// The one size of both buttons
				case "IntelButtonScalePercent":
					this.IntelButtonScalePercentEdited((int)entry.DefaultValue);
					break;
				case "DotlanButtonEnabled":
					this.DotlanButtonEnabledEdited((bool)entry.DefaultValue);
					break;
				case "DotlanButtonHidden":
					this.DotlanButtonHiddenEdited((bool)entry.DefaultValue);
					break;
				case "DotlanButtonPage":
					this.DotlanButtonPageEdited((DotlanPage)entry.DefaultValue);
					break;
				// The Dotlan button's actions and their keys: a reset of either action puts the default pair back (the presenter swaps the
				// other); a key's reset clears it
				case "DotlanMainAction":
					this.DotlanMainActionEdited((DotlanAction)entry.DefaultValue);
					break;
				case "DotlanSideAction":
					this.DotlanSideActionEdited((DotlanAction)entry.DefaultValue);
					break;
				case "DotlanSystemHotkey":
					this.DotlanSystemHotkeyEdited(HotkeyText.Parse((string)entry.DefaultValue));
					break;
				case "DotlanClipboardHotkey":
					this.DotlanClipboardHotkeyEdited(HotkeyText.Parse((string)entry.DefaultValue));
					break;
			}

			// A reset of a place the open Where things sit window shows
			this._previewLayoutWindow?.ShowValues();
		}

		public Action<ViewHotkeyList, List<string>> HotkeyListResetRequested { get; set; }

		// Reset to default on a global hotkey row: the box shows the default's first key at once, and the presenter resets the whole
		// list to the default list (extra keys gone), or refuses and pushes the list's first key back
		private void ResetHotkeyListToDefault(HotkeyInputControl box, ViewHotkeyList list, object defaultValue)
		{
			box?.SetHotkeySilently(GetFirstHotkey(defaultValue));
			this.HotkeyListResetRequested?.Invoke(list, (defaultValue as List<string>) ?? new List<string>());
		}

		private static Keys GetFirstHotkey(object defaultValue)
		{
			if (defaultValue is List<string> list && list.Count > 0)
			{
				return HotkeyText.Parse(list[0]);
			}

			return Keys.None;
		}
	}
}
