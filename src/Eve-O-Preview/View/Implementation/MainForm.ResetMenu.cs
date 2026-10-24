using System;
using System.Collections.Generic;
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
	// Context menu "Reset to default (<default>)" for settings controls (plan 10.10 G8/SHOULD-9).
	// Right-clicking a registered setting's control shows this menu item, which restores the default value
	// through the presenter's normal edit path. JSON-only keys and the Characters grid get no menu.
	public partial class MainForm
	{
		private ContextMenuStrip _resetContextMenuStrip;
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
				this.HookResetMenusToPageHost();
				this.AttachResetMenusToAllPages();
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

			this.HookResetMenusToPageHost();
			this.AttachResetMenusToAllPages();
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
				}
			}

			SettingControlEntry entry = this.FindSettingEntry(source);
			if (entry == null || !entry.HasSetter)
			{
				e.Cancel = true;
				return;
			}

			this.PrepareResetMenuItem(entry);
		}

		private void ResetToDefaultMenuItem_Click(object sender, EventArgs e)
		{
			if (this._currentResetEntry != null && this._currentResetEntry.HasSetter)
			{
				this.ResetEntryToDefault(this._currentResetEntry);
			}
		}

		internal void PrepareResetMenuItem(SettingControlEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			this._currentResetEntry = entry;
			string defaultText = entry.GetDefaultValueDisplayText();
			string template = LocalizationExtensions.GetString("MainForm.ResetToDefaultMenuItem", "Reset to default ({0})");
			this._resetToDefaultMenuItem.Text = string.Format(template, defaultText);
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
			if (control == null || entry == null || !entry.HasSetter || this._attachedResetControls.Contains(control))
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

				this.AttachPairedNumericEdit(control, entry);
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

			if (!string.IsNullOrEmpty(entry.LabelControlName) && control.Parent != null)
			{
				Control[] labels = control.Parent.Controls.Find(entry.LabelControlName, true);
				if (labels.Length > 0 && !this._attachedResetControls.Contains(labels[0]))
				{
					this._attachedResetControls.Add(labels[0]);
					labels[0].ContextMenuStrip = this._resetContextMenuStrip;
					this._controlToSettingEntry[labels[0]] = entry;
				}
			}
		}

		private void AttachPairedNumericEdit(Control control, SettingControlEntry entry)
		{
			if (!(entry.DefaultValue is Size || entry.DefaultValue is Point))
			{
				return;
			}

			string pairedName = null;
			if (entry.ControlName.EndsWith("WidthNumericEdit", StringComparison.OrdinalIgnoreCase))
			{
				pairedName = entry.ControlName.Substring(0, entry.ControlName.Length - "WidthNumericEdit".Length) + "HeightNumericEdit";
			}
			else if (entry.ControlName.EndsWith("XNumericEdit", StringComparison.OrdinalIgnoreCase))
			{
				pairedName = entry.ControlName.Substring(0, entry.ControlName.Length - "XNumericEdit".Length) + "YNumericEdit";
			}

			if (pairedName != null)
			{
				foreach (Control paired in this.FindControlsByName(pairedName))
				{
					if (!this._attachedResetControls.Contains(paired))
					{
						this._attachedResetControls.Add(paired);
						paired.ContextMenuStrip = this._resetContextMenuStrip;
						this._controlToSettingEntry[paired] = entry;
						foreach (Control child in paired.Controls)
						{
							this._attachedResetControls.Add(child);
							child.ContextMenuStrip = this._resetContextMenuStrip;
							this._controlToSettingEntry[child] = entry;
						}
					}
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

			if (this._coresWindow != null)
			{
				this.AttachResetMenusToWindow(this._coresWindow, SettingControlEntry.CoresWindow);
			}

			if (this._loginScreensWindow != null)
			{
				this.AttachResetMenusToWindow(this._loginScreensWindow, SettingControlEntry.LoginScreensWindow);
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
			if (entry == null || !entry.HasSetter)
			{
				return;
			}

			switch (entry.PropertyName)
			{
				case "Language":
					this.Language = (string)entry.DefaultValue;
					if (this.LanguageCombo != null)
					{
						this.LanguageCombo.SelectedItem = entry.DefaultValue;
					}
					this.OptionChanged_Handler(this.LanguageCombo, EventArgs.Empty);
					break;
				case "IconName":
					if (this.IconCombo != null)
					{
						this.IconCombo.SelectedItem = (string)entry.DefaultValue ?? AppIcon.DEFAULT_NAME;
					}
					break;
				case "MinimizeToTray":
					this.MinimizeToTray = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.MinimizeToTrayCheckBox, EventArgs.Empty);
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
					this.ThumbnailSize = (Size)entry.DefaultValue;
					this.OptionChanged_Handler(this.ThumbnailsWidthNumericEdit, EventArgs.Empty);
					break;
				case "PreventPreviews":
					this.PreventPreviews = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.PreventPreviewsCheckBox, EventArgs.Empty);
					break;
				case "PreventPreviewColor":
					this.PreventPreviewColor = (Color)entry.DefaultValue;
					this.OptionChanged_Handler(this.PreventPreviewColorButton, EventArgs.Empty);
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
					this.OptionChanged_Handler(this.ZoomAnchorPanel, EventArgs.Empty);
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
				case "ThumbnailMinimumSize":
					this.ThumbnailMinimumSize = (Size)entry.DefaultValue;
					this.ThumbnailMinimumSizeChanged?.Invoke((Size)entry.DefaultValue);
					break;
				case "ThumbnailMaximumSize":
					this.ThumbnailMaximumSize = (Size)entry.DefaultValue;
					this.ThumbnailMaximumSizeChanged?.Invoke((Size)entry.DefaultValue);
					break;
				case "EnableThumbnailSnap":
					this.EnableThumbnailSnap = (bool)entry.DefaultValue;
					this.EnableThumbnailSnapChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "HideThumbnailsDelay":
					this.HideThumbnailsDelay = (int)entry.DefaultValue;
					this.HideThumbnailsDelayChanged?.Invoke((int)entry.DefaultValue);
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
					this.OptionChanged_Handler(this.OverlayLabelAnchorPicker, EventArgs.Empty);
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
					this.OptionChanged_Handler(this.CycleGroupIndicatorAnchorPicker, EventArgs.Empty);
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
				case "AlertColors":
					this.AlertColors = (Color[])SettingControlEntry.CloneDefaultValue(entry.DefaultValue);
					if (this._alertColors != null)
					{
						for (int i = 0; i < 5 && i < this._alertColors.Length; i++)
						{
							this.AlertColorSlotChanged?.Invoke(i, this._alertColors[i]);
						}
					}
					break;
				case "AgressionColor":
					this.AgressionColor = (Color)entry.DefaultValue;
					this.AgressionColorChanged?.Invoke((Color)entry.DefaultValue);
					break;
				case "AgressionAnchor":
					this.AgressionAnchor = (ZoomAnchor)entry.DefaultValue;
					this.AgressionAnchorChanged?.Invoke((ZoomAnchor)entry.DefaultValue);
					break;
				case "AlertSeconds":
					this.AlertSeconds = (int)entry.DefaultValue;
					this.AlertSecondsChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "AlertThickness":
					this.AlertThickness = (int)entry.DefaultValue;
					this.AlertThicknessChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "AgressionSeconds":
					this.AgressionSeconds = (int)entry.DefaultValue;
					this.AgressionSecondsChanged?.Invoke((int)entry.DefaultValue);
					break;
				case "AgressionSize":
					this.AgressionSize = (int)entry.DefaultValue;
					this.AgressionSizeChanged?.Invoke((int)entry.DefaultValue);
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
				case "PriorityBoostFrontGpu":
					this.PriorityBoostFrontGpu = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this.PriorityBoostFrontGpuCheckBox, EventArgs.Empty);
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
					Keys minKey = GetFirstHotkey(entry.DefaultValue);
					if (this._minimizeAllControl != null)
					{
						this._minimizeAllControl.SetHotkeySilently(minKey);
					}
					this.MinimizeAllHotkeyChanged?.Invoke(minKey);
					break;
				case "RefreshMinimizedClientsHotkeys":
					Keys refKey = GetFirstHotkey(entry.DefaultValue);
					if (this._refreshAllControl != null)
					{
						this._refreshAllControl.SetHotkeySilently(refKey);
					}
					this.RefreshAllHotkeyChanged?.Invoke(refKey);
					break;
				case "ToggleHideAllPreviewsHotkeys":
					Keys hideKey = GetFirstHotkey(entry.DefaultValue);
					if (this._hideAllPreviewsControl != null)
					{
						this._hideAllPreviewsControl.SetHotkeySilently(hideKey);
					}
					this.HideAllPreviewsHotkeyChanged?.Invoke(hideKey);
					break;
				case "ToggleHotkeysHotkeys":
					Keys togKey = GetFirstHotkey(entry.DefaultValue);
					if (this._toggleHotkeysControl != null)
					{
						this._toggleHotkeysControl.SetHotkeySilently(togKey);
					}
					this.ToggleHotkeysHotkeyChanged?.Invoke(togKey);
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
					this.LoginThumbnailLocation = (Point)entry.DefaultValue;
					this.LoginThumbnailLocationChanged?.Invoke(this.LoginThumbnailLocation);
					break;
				default:
					foreach (Control ctrl in this.FindControlsByName(entry.ControlName))
					{
						if (ctrl is CheckBox cb && entry.DefaultValue is bool b)
						{
							cb.Checked = b;
							this.OptionChanged_Handler(cb, EventArgs.Empty);
						}
						else if (ctrl is NumericUpDown nud)
						{
							nud.Value = Convert.ToDecimal(entry.DefaultValue);
							this.OptionChanged_Handler(nud, EventArgs.Empty);
						}
					}
					break;
			}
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
