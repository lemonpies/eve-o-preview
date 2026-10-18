using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	public enum SettingLevel
	{
		Normal,
		Advanced
	}

	public sealed class SettingControlEntry
	{
		public string PropertyName { get; }
		public string ControlName { get; }
		public string PageName { get; }
		public SettingLevel Level { get; }
		public object DefaultValue { get; }
		public Func<IThumbnailConfiguration, object> Getter { get; }
		public Action<IThumbnailConfiguration, object> Setter { get; }

		public string LocaleKey => $"MainForm.ContentTabControl.{this.PageName}.{this.ControlName}";

		public SettingControlEntry(
			string propertyName,
			string controlName,
			string pageName,
			SettingLevel level,
			object defaultValue,
			Func<IThumbnailConfiguration, object> getter,
			Action<IThumbnailConfiguration, object> setter = null)
		{
			this.PropertyName = propertyName;
			this.ControlName = controlName;
			this.PageName = pageName;
			this.Level = level;
			this.DefaultValue = defaultValue;
			this.Getter = getter;
			this.Setter = setter;
		}

		public object GetValue(IThumbnailConfiguration config)
		{
			return this.Getter?.Invoke(config);
		}

		public void ResetToDefault(IThumbnailConfiguration config)
		{
			// A list default is copied: the configuration must not share the registry's default list, or a later change to the
			// configuration would change the default too
			object value = this.DefaultValue is List<string> defaultList ? new List<string>(defaultList) : this.DefaultValue;
			this.Setter?.Invoke(config, value);
		}

		public bool IsDefault(IThumbnailConfiguration config)
		{
			object val = this.GetValue(config);
			if (val == null && this.DefaultValue == null)
			{
				return true;
			}
			if (val == null || this.DefaultValue == null)
			{
				return false;
			}

			if (val is Array valArr && this.DefaultValue is Array defArr)
			{
				if (valArr.Length != defArr.Length)
				{
					return false;
				}
				for (int i = 0; i < valArr.Length; i++)
				{
					if (!Equals(valArr.GetValue(i), defArr.GetValue(i)))
					{
						return false;
					}
				}
				return true;
			}

			// Lists (LoginScreenCharacters) are compared by their items: a reference comparison is never equal to the default
			if (val is IEnumerable<string> valItems && this.DefaultValue is IEnumerable<string> defItems)
			{
				return valItems.SequenceEqual(defItems);
			}

			return Equals(val, this.DefaultValue);
		}
	}

	public static class SettingControls
	{
		private static readonly List<SettingControlEntry> _entries = new List<SettingControlEntry>();
		private static readonly object _lock = new object();

		public static IReadOnlyList<SettingControlEntry> Entries
		{
			get
			{
				lock (_lock)
				{
					return _entries.ToList();
				}
			}
		}

		public static IReadOnlyList<SettingControlEntry> StartPageControls =>
			Entries.Where(e => e.PageName == "GeneralTabPage").ToList();

		public static IReadOnlyList<SettingControlEntry> PreviewsPageControls =>
			Entries.Where(e => e.PageName == "ThumbnailTabPage").ToList();

		public static IReadOnlyList<SettingControlEntry> OverlayPageControls =>
			Entries.Where(e => e.PageName == "OverlayTabPage").ToList();

		public static IReadOnlyList<SettingControlEntry> WindowsCpuPageControls =>
			Entries.Where(e => e.PageName == "WindowsCpuTabPage").ToList();

		public static IReadOnlyList<SettingControlEntry> LoginScreensPageControls =>
			Entries.Where(e => e.PageName == "LoginScreensTabPage").ToList();

		public static IReadOnlyList<SettingControlEntry> CharactersPageControls =>
			Entries.Where(e => e.PageName == "CharactersTabPage").ToList();

		public static void Register(SettingControlEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			lock (_lock)
			{
				if (!_entries.Any(e => e.PropertyName == entry.PropertyName && e.ControlName == entry.ControlName && e.PageName == entry.PageName))
				{
					_entries.Add(entry);
				}
			}
		}

		public static void Register(
			string propertyName,
			string controlName,
			string pageName,
			SettingLevel level,
			object defaultValue,
			Func<IThumbnailConfiguration, object> getter,
			Action<IThumbnailConfiguration, object> setter = null)
		{
			Register(new SettingControlEntry(propertyName, controlName, pageName, level, defaultValue, getter, setter));
		}

		public static int CountDifferingAdvancedSettings(IThumbnailConfiguration config)
		{
			if (config == null)
			{
				return 0;
			}

			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			int count = 0;

			// Check all 30 Advanced settings defined in the plan inventory
			if (config.PriorityBoostAlwaysCpu != null && config.PriorityBoostAlwaysCpu.Count > 0) count++;
			if (!PerClientEntriesEqual(config.PerClientPreventPreviews, defaults.PerClientPreventPreviews)) count++;
			if (!PerClientEntriesEqual(config.PerClientPreventPreviewColor, defaults.PerClientPreventPreviewColor)) count++;
			if (!PerClientEntriesEqual(config.PerClientActiveClientHighlightColor, defaults.PerClientActiveClientHighlightColor)) count++;
			if (!PerClientEntriesEqual(config.PerClientThumbnailSize, defaults.PerClientThumbnailSize)) count++;
			if (!PerClientEntriesEqual(config.PerClientZoomAnchor, defaults.PerClientZoomAnchor)) count++;
			if (!PerClientEntriesEqual(config.PerClientCoreAffinity, defaults.PerClientCoreAffinity)) count++;
			if (config.ThumbnailMinimumSize != defaults.ThumbnailMinimumSize) count++;
			if (config.ThumbnailMaximumSize != defaults.ThumbnailMaximumSize) count++;
			if (config.EnableThumbnailSnap != defaults.EnableThumbnailSnap) count++;
			if (config.HideThumbnailsDelay != defaults.HideThumbnailsDelay) count++;
			if (config.ActiveClientHighlightThickness != defaults.ActiveClientHighlightThickness) count++;
			if (config.SystemNameLabelAnchor != defaults.SystemNameLabelAnchor) count++;
			if (config.SystemNameLabelColor != defaults.SystemNameLabelColor) count++;
			if (config.SystemNameLabelOutlineColor != defaults.SystemNameLabelOutlineColor) count++;
			if (config.SystemNameLabelOutlineSize != defaults.SystemNameLabelOutlineSize) count++;
			if (!Equals(config.SystemNameLabelFont, defaults.SystemNameLabelFont)) count++;
			if (config.AlertColors != null && defaults.AlertColors != null)
			{
				bool diff = false;
				for (int i = 0; i < Math.Min(config.AlertColors.Length, defaults.AlertColors.Length); i++)
				{
					if (config.AlertColors[i] != defaults.AlertColors[i]) { diff = true; break; }
				}
				if (diff) count++;
			}
			if (config.AgressionColor != defaults.AgressionColor) count++;
			if (config.AgressionAnchor != defaults.AgressionAnchor) count++;
			if (config.AlertSeconds != defaults.AlertSeconds) count++;
			if (config.AlertThickness != defaults.AlertThickness) count++;
			if (config.AgressionSeconds != defaults.AgressionSeconds) count++;
			if (config.AgressionSize != defaults.AgressionSize) count++;
			if (config.ThumbnailRefreshPeriod != defaults.ThumbnailRefreshPeriod) count++;
			if (config.ThumbnailResizeTimeoutPeriod != defaults.ThumbnailResizeTimeoutPeriod) count++;
			if (config.EnableWineCompatibilityMode != defaults.EnableWineCompatibilityMode) count++;
			if (config.EveOPriorityHigh != defaults.EveOPriorityHigh) count++;
			if (config.PriorityBoostNextInCycle != defaults.PriorityBoostNextInCycle) count++;
			if (config.LoginThumbnailLocation != defaults.LoginThumbnailLocation) count++;

			return count;
		}

		// The per-client entries of a profile as the defaults hold them, with one allowance: an example character's seeded entry
		// that is gone (Forget the examples, or removing it by hand) is no difference. Every other missing, added or changed entry is
		private static bool PerClientEntriesEqual<TVal>(Dictionary<string, TVal> a, Dictionary<string, TVal> b)
		{
			if (ReferenceEquals(a, b)) return true;
			if (a == null || b == null) return false;
			foreach (var kvp in a)
			{
				if (!b.TryGetValue(kvp.Key, out var val) || !EqualityComparer<TVal>.Default.Equals(kvp.Value, val))
				{
					return false;
				}
			}
			foreach (string key in b.Keys)
			{
				if (!a.ContainsKey(key) && !KnownCharacters.IsExample(key))
				{
					return false;
				}
			}
			return true;
		}

		static SettingControls()
		{
			RegisterStartPageControls();
			RegisterPreviewsPageControls();
			RegisterOverlayPageControls();
			RegisterWindowsCpuPageControls();
			RegisterLoginScreensPageControls();
			RegisterCharactersPageControls();
		}

		// The Characters page's daily columns (settings GUI plan 4.2): per-client settings keyed by title, so an entry has no
		// single default to reset to and no setter (the grid writes one title at a time); the getter answers the setting
		// itself. The control names are the grid's column names (the columns aren't controls; the grid is CharactersGrid)
		private static void RegisterCharactersPageControls()
		{
			Register("PerClientAliases", "AliasColumn", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientAliases);
			Register("ClientHotkey", "HotkeyColumn", "CharactersTabPage", SettingLevel.Normal, null, c => c.GetClientHotkeys());
			Register("DisableThumbnail", "HidePreviewColumn", "CharactersTabPage", SettingLevel.Normal, null, c => null);
			Register("CycleGroups", "CycleGroupColumns", "CharactersTabPage", SettingLevel.Normal, null, c => c.CycleGroups);
			Register("PriorityClients", "NeverAutoMinimizeColumn", "CharactersTabPage", SettingLevel.Normal, null, c => null);

			// The detail panel of the selected character (plan 4.2, rows 7 to 13; built on its first show with the switch on).
			// Each is an override: "no entry" (the global value) or an entry, so the default is no entry and the control is the
			// check box that switches the override on (the preview mode's is the panel with its three option buttons)
			Register("PerClientPreventPreviews", "CharacterPreviewModePanel", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientPreventPreviews);
			Register("PerClientPreventPreviewColor", "CharacterPlainColorCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientPreventPreviewColor);
			Register("PerClientActiveClientHighlightColor", "CharacterHighlightColorCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientActiveClientHighlightColor);
			Register("PerClientThumbnailSize", "CharacterSizeCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientThumbnailSize);
			Register("PerClientZoomAnchor", "CharacterZoomAnchorCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientZoomAnchor);
			Register("PerClientCoreAffinity", "CharacterCoreMaskCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PerClientCoreAffinity);
			Register("PriorityBoostAlwaysCpu", "CharacterAlwaysCpuCheckBox", "CharactersTabPage", SettingLevel.Advanced, null, c => c.PriorityBoostAlwaysCpu);
		}

		private static void RegisterStartPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			Register("Language", "LanguageCombo", "GeneralTabPage", SettingLevel.Normal, "en-US", c => c.Language, (c, v) => c.Language = (string)v);
			Register("IconName", "IconCombo", "ProfilesTabPage", SettingLevel.Normal, "", c => c.IconName, (c, v) => c.IconName = (string)v);
			Register("MinimizeToTray", "MinimizeToTrayCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.MinimizeToTray, c => c.MinimizeToTray, (c, v) => c.MinimizeToTray = (bool)v);
			Register("DarkMode", "ThemeComboBox", "GeneralTabPage", SettingLevel.Normal, AppTheme.Dark, c => AppTheme.Dark);
			Register("MinimizeInactiveClients", "MinimizeInactiveClientsCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.MinimizeInactiveClients, c => c.MinimizeInactiveClients, (c, v) => c.MinimizeInactiveClients = (bool)v);
			Register("UnminimizeNextInCycle", "UnminimizeNextInCycleCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.UnminimizeNextInCycle, c => c.UnminimizeNextInCycle, (c, v) => c.UnminimizeNextInCycle = (bool)v);
			Register("UseLazyMinimize", "UseLazyMinimizeCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.UseLazyMinimize, c => c.UseLazyMinimize, (c, v) => c.UseLazyMinimize = (bool)v);
			Register("HideActiveClientThumbnail", "HideActiveClientThumbnailCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.HideActiveClientThumbnail, c => c.HideActiveClientThumbnail, (c, v) => c.HideActiveClientThumbnail = (bool)v);
			Register("ShowThumbnailsAlwaysOnTop", "ShowThumbnailsAlwaysOnTopCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.ShowThumbnailsAlwaysOnTop, c => c.ShowThumbnailsAlwaysOnTop, (c, v) => c.ShowThumbnailsAlwaysOnTop = (bool)v);
			Register("HideThumbnailsOnLostFocus", "HideThumbnailsOnLostFocusCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.HideThumbnailsOnLostFocus, c => c.HideThumbnailsOnLostFocus, (c, v) => c.HideThumbnailsOnLostFocus = (bool)v);
			Register("EnableClientLayoutTracking", "EnableClientLayoutTrackingCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.EnableClientLayoutTracking, c => c.EnableClientLayoutTracking, (c, v) => c.EnableClientLayoutTracking = (bool)v);
			Register("EnablePerClientThumbnailLayouts", "EnablePerClientThumbnailsLayoutsCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.EnablePerClientThumbnailLayouts, c => c.EnablePerClientThumbnailLayouts, (c, v) => c.EnablePerClientThumbnailLayouts = (bool)v);
		}

		private static void RegisterPreviewsPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Visible (11 keys)
			Register("ThumbnailsOpacity", "ThumbnailOpacityTrackBar", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailOpacity, c => c.ThumbnailOpacity, (c, v) => c.ThumbnailOpacity = (double)v);
			Register("ThumbnailSize", "ThumbnailsWidthNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSize, c => c.ThumbnailSize, (c, v) => c.ThumbnailSize = (Size)v);
			Register("PreventPreviews", "PreventPreviewsCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.PreventPreviews, c => c.PreventPreviews, (c, v) => c.PreventPreviews = (bool)v);
			Register("PreventPreviewColor", "PreventPreviewColorButton", "ThumbnailTabPage", SettingLevel.Normal, defaults.PreventPreviewColor, c => c.PreventPreviewColor, (c, v) => c.PreventPreviewColor = (Color)v);
			Register("LockThumbnailLocation", "LockThumbnailLocationCheckbox", "ThumbnailTabPage", SettingLevel.Normal, defaults.LockThumbnailLocation, c => c.LockThumbnailLocation, (c, v) => c.LockThumbnailLocation = (bool)v);
			Register("ThumbnailSnapToGrid", "ThumbnailSnapToGridCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGrid, c => c.ThumbnailSnapToGrid, (c, v) => c.ThumbnailSnapToGrid = (bool)v);
			Register("ThumbnailSnapToGridSizeX", "ThumbnailSnapToGridSizeXNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGridSizeX, c => c.ThumbnailSnapToGridSizeX, (c, v) => c.ThumbnailSnapToGridSizeX = (int)v);
			Register("ThumbnailSnapToGridSizeY", "ThumbnailSnapToGridSizeYNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGridSizeY, c => c.ThumbnailSnapToGridSizeY, (c, v) => c.ThumbnailSnapToGridSizeY = (int)v);
			Register("EnableThumbnailZoom", "EnableThumbnailZoomCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailZoomEnabled, c => c.ThumbnailZoomEnabled, (c, v) => c.ThumbnailZoomEnabled = (bool)v);
			Register("ThumbnailZoomFactor", "ThumbnailZoomFactorNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailZoomFactor, c => c.ThumbnailZoomFactor, (c, v) => c.ThumbnailZoomFactor = (int)v);
			Register("ThumbnailZoomAnchor", "ZoomAnchorPanel", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailZoomAnchor, c => c.ThumbnailZoomAnchor, (c, v) => c.ThumbnailZoomAnchor = (ZoomAnchor)v);

			// Advanced (4 keys)
			Register("ThumbnailMinimumSize", "ThumbnailMinimumWidthNumericEdit", "ThumbnailTabPage", SettingLevel.Advanced, defaults.ThumbnailMinimumSize, c => c.ThumbnailMinimumSize, (c, v) => c.ThumbnailMinimumSize = (Size)v);
			Register("ThumbnailMaximumSize", "ThumbnailMaximumWidthNumericEdit", "ThumbnailTabPage", SettingLevel.Advanced, defaults.ThumbnailMaximumSize, c => c.ThumbnailMaximumSize, (c, v) => c.ThumbnailMaximumSize = (Size)v);
			Register("EnableThumbnailSnap", "EnableThumbnailSnapCheckBox", "ThumbnailTabPage", SettingLevel.Advanced, defaults.EnableThumbnailSnap, c => c.EnableThumbnailSnap, (c, v) => c.EnableThumbnailSnap = (bool)v);
			Register("HideThumbnailsDelay", "HideThumbnailsDelayNumericEdit", "ThumbnailTabPage", SettingLevel.Advanced, defaults.HideThumbnailsDelay, c => c.HideThumbnailsDelay, (c, v) => c.HideThumbnailsDelay = (int)v);
		}

		private static void RegisterOverlayPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Visible (11 keys)
			Register("ShowThumbnailOverlays", "ShowThumbnailOverlaysCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.ShowThumbnailOverlays, c => c.ShowThumbnailOverlays, (c, v) => c.ShowThumbnailOverlays = (bool)v);
			Register("ShowThumbnailFrames", "ShowThumbnailFramesCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.ShowThumbnailFrames, c => c.ShowThumbnailFrames, (c, v) => c.ShowThumbnailFrames = (bool)v);
			Register("OverlayLabelAnchor", "OverlayLabelAnchorPicker", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelAnchor, c => c.OverlayLabelAnchor, (c, v) => c.OverlayLabelAnchor = (ZoomAnchor)v);
			Register("OverlayLabelColor", "OverlayLabelColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelColor, c => c.OverlayLabelColor, (c, v) => c.OverlayLabelColor = (Color)v);
			Register("OverlayLabelOutlineColor", "OverlayLabelOutlineColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelOutlineColor, c => c.OverlayLabelOutlineColor, (c, v) => c.OverlayLabelOutlineColor = (Color)v);
			Register("OverlayLabelOutlineSize", "OverlayLabelOutlineSizeNumericEdit", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelOutlineSize, c => c.OverlayLabelOutlineSize, (c, v) => c.OverlayLabelOutlineSize = (int)v);
			Register("OverlayLabelFont", "btnLabelFont", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelFont, c => c.OverlayLabelFont, (c, v) => c.OverlayLabelFont = (Font)v);
			Register("CycleGroupIndicatorAnchor", "CycleGroupIndicatorAnchorPicker", "OverlayTabPage", SettingLevel.Normal, defaults.CycleGroupIndicatorAnchor, c => c.CycleGroupIndicatorAnchor, (c, v) => c.CycleGroupIndicatorAnchor = (ZoomAnchor)v);
			Register("EnableActiveClientHighlight", "EnableActiveClientHighlightCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.EnableActiveClientHighlight, c => c.EnableActiveClientHighlight, (c, v) => c.EnableActiveClientHighlight = (bool)v);
			Register("ActiveClientHighlightColor", "ActiveClientHighlightColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.ActiveClientHighlightColor, c => c.ActiveClientHighlightColor, (c, v) => c.ActiveClientHighlightColor = (Color)v);
			Register("ActiveClientHighlightDashStyle", "ActiveClientOutlineStyleCombo", "OverlayTabPage", SettingLevel.Normal, defaults.ActiveClientHighlightDashStyle, c => c.ActiveClientHighlightDashStyle, (c, v) => c.ActiveClientHighlightDashStyle = (OutlineStyle)v);

			// Advanced group "System label" (6 keys)
			Register("ActiveClientHighlightThickness", "ActiveClientHighlightThicknessNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.ActiveClientHighlightThickness, c => c.ActiveClientHighlightThickness, (c, v) => c.ActiveClientHighlightThickness = (int)v);
			Register("SystemNameLabelAnchor", "SystemNameLabelAnchorPicker", "OverlayTabPage", SettingLevel.Advanced, defaults.SystemNameLabelAnchor, c => c.SystemNameLabelAnchor, (c, v) => c.SystemNameLabelAnchor = (ZoomAnchor)v);
			Register("SystemNameLabelColor", "SystemNameLabelColorButton", "OverlayTabPage", SettingLevel.Advanced, defaults.SystemNameLabelColor, c => c.SystemNameLabelColor, (c, v) => c.SystemNameLabelColor = (Color)v);
			Register("SystemNameLabelOutlineColor", "SystemNameLabelOutlineColorButton", "OverlayTabPage", SettingLevel.Advanced, defaults.SystemNameLabelOutlineColor, c => c.SystemNameLabelOutlineColor, (c, v) => c.SystemNameLabelOutlineColor = (Color)v);
			Register("SystemNameLabelOutlineSize", "SystemNameLabelOutlineSizeNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.SystemNameLabelOutlineSize, c => c.SystemNameLabelOutlineSize, (c, v) => c.SystemNameLabelOutlineSize = (int)v);
			Register("SystemNameLabelFont", "SystemNameLabelFontButton", "OverlayTabPage", SettingLevel.Advanced, defaults.SystemNameLabelFont, c => c.SystemNameLabelFont, (c, v) => c.SystemNameLabelFont = (Font)v);

			// Advanced group "Alerts and markers" (7 keys)
			Register("AlertColors", "AlertColorsPanel", "OverlayTabPage", SettingLevel.Advanced, defaults.AlertColors, c => c.AlertColors, (c, v) => c.AlertColors = (Color[])v);
			Register("AgressionColor", "AgressionColorButton", "OverlayTabPage", SettingLevel.Advanced, defaults.AgressionColor, c => c.AgressionColor, (c, v) => c.AgressionColor = (Color)v);
			Register("AgressionAnchor", "AgressionAnchorPicker", "OverlayTabPage", SettingLevel.Advanced, defaults.AgressionAnchor, c => c.AgressionAnchor, (c, v) => c.AgressionAnchor = (ZoomAnchor)v);
			Register("AlertSeconds", "AlertSecondsNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.AlertSeconds, c => c.AlertSeconds, (c, v) => c.AlertSeconds = (int)v);
			Register("AlertThickness", "AlertThicknessNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.AlertThickness, c => c.AlertThickness, (c, v) => c.AlertThickness = (int)v);
			Register("AgressionSeconds", "AgressionSecondsNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.AgressionSeconds, c => c.AgressionSeconds, (c, v) => c.AgressionSeconds = (int)v);
			Register("AgressionSize", "AgressionSizeNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.AgressionSize, c => c.AgressionSize, (c, v) => c.AgressionSize = (int)v);
		}

		private static void RegisterWindowsCpuPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Group "Windows" (visible), moved from Start
			Register("CaptionOnClientsStyle", "CaptionBarStylePanel", "WindowsCpuTabPage", SettingLevel.Normal, defaults.CaptionOnClientsStyle, c => c.CaptionOnClientsStyle, (c, v) => c.CaptionOnClientsStyle = (CaptionBarStyle)v);
			Register("WindowsAnimationStyle", "AnimationStylePanel", "WindowsCpuTabPage", SettingLevel.Normal, defaults.WindowsAnimationStyle, c => c.WindowsAnimationStyle, (c, v) => c.WindowsAnimationStyle = (AnimationStyle)v);

			// Advanced group "Compatibility and timing" (3 keys)
			Register("ThumbnailRefreshPeriod", "ThumbnailRefreshPeriodNumericEdit", "WindowsCpuTabPage", SettingLevel.Advanced, defaults.ThumbnailRefreshPeriod, c => c.ThumbnailRefreshPeriod, (c, v) => c.ThumbnailRefreshPeriod = (int)v);
			Register("ThumbnailResizeTimeoutPeriod", "ThumbnailResizeTimeoutPeriodNumericEdit", "WindowsCpuTabPage", SettingLevel.Advanced, defaults.ThumbnailResizeTimeoutPeriod, c => c.ThumbnailResizeTimeoutPeriod, (c, v) => c.ThumbnailResizeTimeoutPeriod = (int)v);
			Register("WineCompatibilityMode", "EnableWineCompatibilityModeCheckBox", "WindowsCpuTabPage", SettingLevel.Advanced, defaults.EnableWineCompatibilityMode, c => c.EnableWineCompatibilityMode, (c, v) => c.EnableWineCompatibilityMode = (bool)v);

			// Group "Priority and CPU": 4 visible keys and 2 Advanced; GPU boost and core affinity moved from Start
			Register("PriorityBoostEnabled", "PriorityBoostEnabledCheckBox", "WindowsCpuTabPage", SettingLevel.Normal, defaults.PriorityBoostEnabled, c => c.PriorityBoostEnabled, (c, v) => c.PriorityBoostEnabled = (bool)v);
			Register("PriorityBoostFrontGpu", "PriorityBoostFrontGpuCheckBox", "WindowsCpuTabPage", SettingLevel.Normal, defaults.PriorityBoostFrontGpu, c => c.PriorityBoostFrontGpu, (c, v) => c.PriorityBoostFrontGpu = (bool)v);
			Register("CoreAffinity", "CoreAffinityCheckBox", "WindowsCpuTabPage", SettingLevel.Normal, defaults.CoreAffinity, c => c.CoreAffinity, (c, v) => c.CoreAffinity = (bool)v);
			Register("DefaultCoreAffinity", "DefaultCoreAffinityPicker", "WindowsCpuTabPage", SettingLevel.Normal, defaults.DefaultCoreAffinity, c => c.DefaultCoreAffinity, (c, v) => c.DefaultCoreAffinity = (string)v);
			Register("PriorityBoostNextInCycle", "PriorityBoostNextInCycleCheckBox", "WindowsCpuTabPage", SettingLevel.Advanced, defaults.PriorityBoostNextInCycle, c => c.PriorityBoostNextInCycle, (c, v) => c.PriorityBoostNextInCycle = (bool)v);
			Register("EveOPriorityHigh", "EveOPriorityHighCheckBox", "WindowsCpuTabPage", SettingLevel.Advanced, defaults.EveOPriorityHigh, c => c.EveOPriorityHigh, (c, v) => c.EveOPriorityHigh = (bool)v);
		}

		private static void RegisterLoginScreensPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Profile keys: 4 visible (KeepCharacterAfterLogOff and the Login screens button moved from Start, ExcludeLoginScreensTogether
			// from Overlay, HideLoginClientThumbnail is new) and 1 Advanced
			Register("KeepCharacterAfterLogOff", "KeepCharacterAfterLogOffCheckBox", "LoginScreensTabPage", SettingLevel.Normal, defaults.KeepCharacterAfterLogOff, c => c.KeepCharacterAfterLogOff, (c, v) => c.KeepCharacterAfterLogOff = (bool)v);
			Register("ExcludeLoginScreensTogether", "ExcludeLoginScreensTogetherCheckBox", "LoginScreensTabPage", SettingLevel.Normal, defaults.ExcludeLoginScreensTogether, c => c.ExcludeLoginScreensTogether, (c, v) => c.ExcludeLoginScreensTogether = (bool)v);
			Register("HideLoginClientThumbnail", "HideLoginClientThumbnailCheckBox", "LoginScreensTabPage", SettingLevel.Normal, defaults.HideLoginClientThumbnail, c => c.HideLoginClientThumbnail, (c, v) => c.HideLoginClientThumbnail = (bool)v);
			Register("LoginScreenCharacters", "LoginScreensButton", "LoginScreensTabPage", SettingLevel.Normal, defaults.LoginScreenCharacters, c => c.LoginScreenCharacters, (c, v) => c.LoginScreenCharacters = (List<string>)v);
			Register("LoginThumbnailLocation", "LoginThumbnailLocationXNumericEdit", "LoginScreensTabPage", SettingLevel.Advanced, defaults.LoginThumbnailLocation, c => c.LoginThumbnailLocation, (c, v) => c.LoginThumbnailLocation = (Point)v);

			// App-wide settings (the app settings file, not the profile): the registry reads the profile, so, as for DarkMode, the
			// getter answers the default
			Register("TellLoginScreensApart", "TellLoginScreensApartCheckBox", "LoginScreensTabPage", SettingLevel.Normal, false, c => false);
			Register("LookUpCharacterNames", "LookUpCharacterNamesCheckBox", "LoginScreensTabPage", SettingLevel.Normal, false, c => false);
		}
	}
}
