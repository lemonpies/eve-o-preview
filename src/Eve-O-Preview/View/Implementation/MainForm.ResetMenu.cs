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
		}

		private void ResetContextMenuStrip_Opening(object sender, System.ComponentModel.CancelEventArgs e)
		{
			Control source = this._resetContextMenuStrip.SourceControl;
			if (source != null && !this._controlToSettingEntry.ContainsKey(source))
			{
				Form parentForm = source.FindForm();
				if (parentForm != null && parentForm != this)
				{
					if (string.Equals(parentForm.Name, "PreferencesForm", StringComparison.OrdinalIgnoreCase))
					{
						this.AttachResetMenusToWindow(parentForm, SettingControlEntry.PreferencesWindow);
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

			if (!string.IsNullOrEmpty(entry.LabelControlName))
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

				if (!string.IsNullOrEmpty(entry.LabelControlName))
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

			// Every setting of an old page with a setter has its own case, which resets it through its own path; there is no default branch.
			// A drawn page's settings have none: a canvas has no reset menu
			switch (entry.PropertyName)
			{
				case "Language":
					// The setter shows the language in the open Preferences and look window and saves it as a pick in the window does
					this.Language = (string)entry.DefaultValue;
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "DebugMode":
					// As the box's own tick: the presenter saves it and clears the reminder's counts (MainFormPresenter.SaveDebugMode)
					this.DebugModeChanged?.Invoke((bool)entry.DefaultValue);
					break;
				case "ShowAdvancedOptions":
					this.ShowAdvancedOptions = (bool)entry.DefaultValue;
					this.ShowAdvancedOptionsChanged?.Invoke((bool)entry.DefaultValue);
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
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "UnminimizeNextInCycle":
					this.UnminimizeNextInCycle = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
				case "UseLazyMinimize":
					this.UseLazyMinimize = (bool)entry.DefaultValue;
					this.OptionChanged_Handler(this, EventArgs.Empty);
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
					this.ResetHotkeyListToDefault(ViewHotkeyList.MinimizeAll, entry.DefaultValue);
					break;
				case "RefreshMinimizedClientsHotkeys":
					this.ResetHotkeyListToDefault(ViewHotkeyList.RefreshAll, entry.DefaultValue);
					break;
				case "ToggleHideAllPreviewsHotkeys":
					this.ResetHotkeyListToDefault(ViewHotkeyList.HideAllPreviews, entry.DefaultValue);
					break;
				case "ToggleHotkeysHotkeys":
					this.ResetHotkeyListToDefault(ViewHotkeyList.ToggleHotkeys, entry.DefaultValue);
					break;
				case "ContextualDisable":
					this._contextualDisable = (bool)entry.DefaultValue;
					this.ShowGeneralValues();
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisable, this._contextualDisable);
					break;
				case "CaretDisable":
					this._caretDisable = (bool)entry.DefaultValue;
					this.ShowGeneralValues();
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisable, this._contextualDisable);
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
					Point newLoc = entry.ControlName == "num#1"
						? new Point(curLoc.X, defLoc.Y)
						: new Point(defLoc.X, curLoc.Y);
					this.LoginThumbnailLocation = newLoc;
					this.LoginThumbnailLocationChanged?.Invoke(newLoc);
					break;
				case "TellLoginScreensApart":
					this.TellLoginScreensApartEdited((bool)entry.DefaultValue);
					break;
				case "CheckForUpdates":
					this.CheckForUpdatesEdited((bool)entry.DefaultValue);
					break;
			}
		}

		public Action<ViewHotkeyList, List<string>> HotkeyListResetRequested { get; set; }

		// Reset to default on a global hotkey row: the box shows the default's first key at once, and the presenter resets the whole
		// list to the default list (extra keys gone), or refuses and pushes the list's first key back
		private void ResetHotkeyListToDefault(ViewHotkeyList list, object defaultValue)
		{
			this.SetGlobalHotkey(list, GetFirstHotkey(defaultValue));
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
