using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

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

		// The control whose locale text names this setting when the setting's own control has none: the label next to a number
		// box, a colour button, a combo or a group of option buttons (null: the control's own text, as for a check box)
		public string LabelControlName { get; }

		// A control whose locale text goes before the label ("Zoom on hover: Factor"), for labels that repeat on a page (Color:,
		// Outline size:, X:); a group box or a check box (null: the label stands alone)
		public string ContextControlName { get; }

		// The window the control is in, when it is in one of the small windows (the CPU cores… and Login screens… windows of the General page,
		// the Cycle groups window of the Characters page, the Preferences window of the Setup page; null: the control is on the page). The
		// page is then the one whose button opens the window
		public string WindowName { get; }

		// The page whose block of the locale holds the control's texts, when that is not PageName (null: PageName). The texts of the CPU
		// cores… and Login screens… windows stayed in the Characters page's block when their buttons moved to the General page
		public string LocalePageName { get; }

		// True when the check box shows the opposite of the setting ("Hide advanced options" for ShowAdvancedOptions: ticked = off), so the
		// default it names (the tooltip and the Reset menu) is the box's state, not the setting's
		public bool ShownInverted { get; }

		// The page and control (without the "MainForm.ContentTabControl." before it) whose locale block holds the tooltip and the search words
		// of the setting, when they are not the control's own: the rows of the "Where things sit on a preview…" window use the texts the
		// settings' pickers had on the pages (null: the control's own)
		public string TextsKey { get; }

		// The words the tooltip and the Reset menu name the default in, for a setting whose default is that it is unset (DefaultValue null) and
		// whose control shows what the unset setting draws: a status effect's bleed sliders and colour (null: the default is DefaultValue's text)
		private readonly Func<string> _defaultText;

		public bool HasDefaultText => this._defaultText != null;

		private const string TextsKeyPrefix = "MainForm.ContentTabControl.";

		public const string CoresWindow = "Cores";
		public const string LoginScreensWindow = "LoginScreens";
		public const string CycleGroupsWindow = "CycleGroups";

		// The "Preferences and look…" window of the Setup page (Language, Theme, Minimize to tray); its entries stay on the Setup page
		// (page key GeneralTabPage, whose locale keys they keep)
		public const string PreferencesWindow = "Preferences";

		// The "EVE-O files and logs…" window of the Setup page (FilesAndLogsForm), which holds the card that was on the Profiles page; its
		// entry (debug mode) is on the Setup page, whose locale keys the card took
		public const string FilesAndLogsWindow = "FilesAndLogs";

		// The "Where things sit on a preview…" window (PreviewLayoutForm), which the Previews page's zoom anchor line opens; one row per
		// place, its entries are on the Overlay page (the zoom anchor's text is on the Previews page's block)
		public const string PreviewLayoutWindow = "PreviewLayout";

		public bool IsOtherWindow => SettingControls.IsOtherWindowControl(this.ControlName);

		public string LocaleKey => this.LocaleKeyOf(this.LabelControlName ?? this.ControlName);

		public string ContextLocaleKey => (this.ContextControlName == null) ? null : this.LocaleKeyOf(this.ContextControlName);

		public SettingControlEntry(
			string propertyName,
			string controlName,
			string pageName,
			SettingLevel level,
			object defaultValue,
			Func<IThumbnailConfiguration, object> getter,
			Action<IThumbnailConfiguration, object> setter = null,
			string labelControlName = null,
			string contextControlName = null,
			string windowName = null,
			bool shownInverted = false,
			string localePageName = null,
			string textsKey = null,
			Func<string> defaultText = null)
		{
			this._defaultText = defaultText;
			this.TextsKey = textsKey;
			this.LocalePageName = localePageName;
			this.PropertyName = propertyName;
			this.ControlName = controlName;
			this.PageName = pageName;
			this.Level = level;
			this.DefaultValue = defaultValue;
			this.Getter = getter;
			this.Setter = setter;
			this.LabelControlName = labelControlName;
			this.ContextControlName = contextControlName;
			this.WindowName = windowName;
			this.ShownInverted = shownInverted;
		}

		private string LocaleKeyOf(string controlName)
		{
			return $"MainForm.ContentTabControl.{this.LocalePageName ?? this.PageName}.{controlName}";
		}

		// The text the search shows and matches for this setting, from the locale: the label, with the context before it when
		// there is one, without a trailing colon ("Highlight thickness (px):" is shown as "Highlight thickness (px)"). `lookup` is
		// LocalizationExtensions.GetString (the window's language) or GetEnglishString (en-US); a label with no text falls back
		// to the JSON key, which the registry test forbids
		public string GetSearchLabel(Func<string, string, string> lookup)
		{
			string label = TrimLabel(lookup(this.LocaleKey, this.PropertyName));
			if (this.ContextControlName == null)
			{
				return label;
			}

			string context = TrimLabel(lookup(this.ContextLocaleKey, string.Empty));
			return (context.Length == 0) ? label : context + ": " + label;
		}

		public string GetSearchTooltip(Func<string, string, string> lookup)
		{
			string tooltip = (this.TextsKey == null) ? null : lookup(TextsKeyPrefix + this.TextsKey + ".ToolTip", null);
			tooltip ??= lookup(this.LocaleKeyOf(this.ControlName) + ".ToolTip", null);
			if (tooltip == null && this.ControlName.EndsWith("XNumericEdit", StringComparison.Ordinal))
			{
				tooltip = lookup(this.LocaleKeyOf(this.ControlName.Substring(0, this.ControlName.Length - 12) + "NumericEdit") + ".ToolTip", null);
			}
			if (tooltip == null && this.LabelControlName != null)
			{
				tooltip = lookup(this.LocaleKeyOf(this.LabelControlName) + ".ToolTip", null);
			}
			if (tooltip == null)
			{
				tooltip = lookup(this.LocaleKeyOf(this.PropertyName) + ".ToolTip", null);
			}

			return tooltip ?? string.Empty;
		}

		public IReadOnlyList<string> GetSearchSynonyms(Func<string, string, string> lookup)
		{
			string synonymsRaw = ((this.TextsKey == null) ? null : lookup(TextsKeyPrefix + this.TextsKey + ".Search", null))
				?? lookup(this.LocaleKeyOf(this.ControlName) + ".Search", null)
				?? lookup(this.LocaleKeyOf(this.PropertyName) + ".Search", null);
			if (string.IsNullOrEmpty(synonymsRaw))
			{
				return Array.Empty<string>();
			}

			return SettingsSearch.ParseSynonyms(synonymsRaw);
		}

		private static string TrimLabel(string text)
		{
			// A colon at the end of a label (the Chinese locale uses the full-width one) or the "..." of a button that opens a dialog is the
			// form's punctuation, not part of the name
			return (text ?? string.Empty).Trim().TrimEnd(':', (char)0xFF1A, (char)0x2026, ' ');
		}

		public object GetValue(IThumbnailConfiguration config)
		{
			return this.Getter?.Invoke(config);
		}

		public bool HasSetter => this.Setter != null;

		public void ResetToDefault(IThumbnailConfiguration config)
		{
			// A list default is copied: the configuration must not share the registry's default list, or a later change to the
			// configuration would change the default too
			object value = this.DefaultValue is List<string> defaultList ? new List<string>(defaultList) : this.DefaultValue;
			this.Setter?.Invoke(config, value);
		}

		// The default word for a setting with no value: a tooltip and the Reset menu name it in the language of the window
		private static string NoneDefaultText()
		{
			return LocalizationExtensions.GetString("MainForm.ResetDefault.None", "none");
		}

		public string GetDefaultValueDisplayText()
		{
			if (this._defaultText != null)
			{
				return this._defaultText();
			}

			if (this.DefaultValue == null)
			{
				return NoneDefaultText();
			}

			if (this.DefaultValue is bool b)
			{
				bool shown = this.ShownInverted ? !b : b;
				return LocalizationExtensions.GetString(shown ? "MainForm.ResetDefault.On" : "MainForm.ResetDefault.Off", shown ? "On" : "Off");
			}

			if (this.DefaultValue is Size s)
			{
				if (this.ControlName.EndsWith("WidthNumericEdit", StringComparison.OrdinalIgnoreCase) ||
					this.ControlName.Contains("Width", StringComparison.OrdinalIgnoreCase))
				{
					return s.Width.ToString();
				}

				if (this.ControlName.EndsWith("HeightNumericEdit", StringComparison.OrdinalIgnoreCase) ||
					this.ControlName.Contains("Height", StringComparison.OrdinalIgnoreCase))
				{
					return s.Height.ToString();
				}

				return $"{s.Width}x{s.Height}";
			}

			if (this.DefaultValue is Point p)
			{
				if (this.ControlName.Contains("XNumeric", StringComparison.OrdinalIgnoreCase))
				{
					return p.X.ToString();
				}

				if (this.ControlName.Contains("YNumeric", StringComparison.OrdinalIgnoreCase))
				{
					return p.Y.ToString();
				}

				return $"{p.X}, {p.Y}";
			}

			if (this.DefaultValue is Color c)
			{
				return c.IsNamedColor ? c.Name : $"#{c.R:X2}{c.G:X2}{c.B:X2}";
			}

			if (this.DefaultValue is Font f)
			{
				return $"{f.FontFamily.Name}, {f.SizeInPoints}pt{(f.Bold ? ", Bold" : "")}";
			}

			if (this.DefaultValue is double d)
			{
				if (d <= 1.0)
				{
					return $"{(int)Math.Round(d * 100)}%";
				}

				return d.ToString();
			}

			if (this.DefaultValue is CaptionBarStyle cbs)
			{
				string key = cbs switch
				{
					CaptionBarStyle.DoNothing => "MainForm.ContentTabControl.ProfileGeneralTabPage.CaptionBarDoNothingRadioButton",
					CaptionBarStyle.ForceCaptionBar => "MainForm.ContentTabControl.ProfileGeneralTabPage.CaptionBarForceCaptionRadioButton",
					CaptionBarStyle.ForceNoCaptionBar => "MainForm.ContentTabControl.ProfileGeneralTabPage.CaptionBarForceNoCaptionRadioButton",
					_ => null
				};
				string fallback = cbs switch
				{
					CaptionBarStyle.DoNothing => "Windows default",
					CaptionBarStyle.ForceCaptionBar => "Show caption bar",
					CaptionBarStyle.ForceNoCaptionBar => "Hide caption bar",
					_ => cbs.ToString()
				};
				return (key != null) ? LocalizationExtensions.GetString(key, fallback) : fallback;
			}

			if (this.DefaultValue is AnimationStyle ans)
			{
				string key = ans switch
				{
					AnimationStyle.NoAnimationGlobal => "MainForm.ContentTabControl.ProfileGeneralTabPage.AnimationNoGlobalRadioButton",
					AnimationStyle.NoAnimationEve => "MainForm.ContentTabControl.ProfileGeneralTabPage.AnimationNoEveRadioButton",
					AnimationStyle.OriginalAnimation => "MainForm.ContentTabControl.ProfileGeneralTabPage.AnimationOriginalRadioButton",
					_ => null
				};
				string fallback = ans switch
				{
					AnimationStyle.NoAnimationGlobal => "No animation (all windows)",
					AnimationStyle.NoAnimationEve => "No animation (EVE)",
					AnimationStyle.OriginalAnimation => "Original animation",
					_ => ans.ToString()
				};
				return (key != null) ? LocalizationExtensions.GetString(key, fallback) : fallback;
			}

			if (this.DefaultValue is AppTheme theme)
			{
				string key = theme switch
				{
					AppTheme.Dark => "MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark",
					AppTheme.Light => "MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Light",
					AppTheme.FollowWindows => "MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows",
					_ => null
				};
				string fallback = theme switch
				{
					AppTheme.Dark => "Dark",
					AppTheme.Light => "Light",
					AppTheme.FollowWindows => "Follow Windows",
					_ => theme.ToString()
				};
				return (key != null) ? LocalizationExtensions.GetString(key, fallback) : fallback;
			}

			if (this.DefaultValue is ZoomAnchor za)
			{
				// The Overlay page's Position dropdowns list places by name; the remaining anchors stay compass codes
				return (this.PropertyName == "GameLogIconAnchor" || this.PropertyName == "SystemNameLabelAnchor" || this.PropertyName == "ClientLabelAnchor")
					? EveOPreview.View.Controls.AnchorCellNames.Of(za)
					: za.ToString();
			}

			if (this.DefaultValue is OutlineStyle os)
			{
				return MainForm.OutlineStyleText(os);
			}

			if (this.DefaultValue is DotlanPage page)
			{
				return MainForm.DotlanPageText(page);
			}

			if (this.DefaultValue is DotlanAction action)
			{
				return MainForm.DotlanActionText(action);
			}

			if (this.DefaultValue is IEnumerable<string> list)
			{
				List<string> items = list.ToList();
				return items.Count == 0 ? NoneDefaultText() : string.Join(", ", items);
			}

			if (this.PropertyName == "IconName")
			{
				return MainForm.IconNameText("IconDefault");
			}

			if (this.PropertyName == "Language")
			{
				return LanguageNames.Of((string)this.DefaultValue);
			}

			if (this.DefaultValue is string str)
			{
				return string.IsNullOrEmpty(str) ? NoneDefaultText() : str;
			}

			return this.DefaultValue.ToString();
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

			if (this.PropertyName == "IconName")
			{
				string current = val as string;
				return string.IsNullOrEmpty(current) || string.Equals(current, "IconDefault", StringComparison.OrdinalIgnoreCase);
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

			if (val is Size valSize && this.DefaultValue is Size defSize)
			{
				if (this.ControlName.EndsWith("WidthNumericEdit", StringComparison.OrdinalIgnoreCase))
				{
					return valSize.Width == defSize.Width;
				}
				if (this.ControlName.EndsWith("HeightNumericEdit", StringComparison.OrdinalIgnoreCase))
				{
					return valSize.Height == defSize.Height;
				}
			}

			if (val is Point valPt && this.DefaultValue is Point defPt)
			{
				if (this.ControlName.EndsWith("XNumericEdit", StringComparison.OrdinalIgnoreCase))
				{
					return valPt.X == defPt.X;
				}
				if (this.ControlName.EndsWith("YNumericEdit", StringComparison.OrdinalIgnoreCase))
				{
					return valPt.Y == defPt.Y;
				}
			}

			return Equals(val, this.DefaultValue);
		}
	}

	public static partial class SettingControls
	{
		private static readonly List<SettingControlEntry> _entries = new List<SettingControlEntry>();
		private static readonly List<SettingControlEntry> _helpEntries = new List<SettingControlEntry>();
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

		// The settings on the Setup page itself: not the ones in its Preferences and look window
		public static IReadOnlyList<SettingControlEntry> StartPageControls =>
			Entries.Where(e => e.PageName == "GeneralTabPage" && e.WindowName == null).ToList();

		public static IReadOnlyList<SettingControlEntry> PreviewsPageControls =>
			Entries.Where(e => e.PageName == "ThumbnailTabPage").ToList();

		// The settings on the Overlay page itself: not the ones in its "Where things sit on a preview…" window
		public static IReadOnlyList<SettingControlEntry> OverlayPageControls =>
			Entries.Where(e => e.PageName == "OverlayTabPage" && e.WindowName == null).ToList();

		public static IReadOnlyList<SettingControlEntry> ProfileGeneralPageControls =>
			Entries.Where(e => e.PageName == "ProfileGeneralTabPage" && e.WindowName == null).ToList();

		// The settings inside the CPU cores… and Login screens… windows of the General page
		public static IReadOnlyList<SettingControlEntry> CoresWindowControls =>
			Entries.Where(e => e.WindowName == SettingControlEntry.CoresWindow).ToList();

		public static IReadOnlyList<SettingControlEntry> LoginScreensWindowControls =>
			Entries.Where(e => e.WindowName == SettingControlEntry.LoginScreensWindow).ToList();

		public static IReadOnlyList<SettingControlEntry> CycleGroupsWindowControls =>
			Entries.Where(e => e.WindowName == SettingControlEntry.CycleGroupsWindow).ToList();

		// The settings inside the Setup page's "Preferences and look…" window
		public static IReadOnlyList<SettingControlEntry> PreferencesWindowControls =>
			Entries.Where(e => e.WindowName == SettingControlEntry.PreferencesWindow).ToList();

		public static IReadOnlyList<SettingControlEntry> PreviewLayoutWindowControls =>
			Entries.Where(e => e.WindowName == SettingControlEntry.PreviewLayoutWindow).ToList();

		public static bool IsOtherWindowControl(string controlName)
		{
			return controlName switch
			{
				"CharacterPreviewModePanel" or "CharacterPlainColorCheckBox" or "CharacterPreventPreviewImageCheckBox" or
				"CharacterHighlightColorCheckBox" or "CharacterSizeCheckBox" or
				"CharacterZoomAnchorCheckBox" or "CharacterCoreMaskCheckBox" or
				"CharacterGameLogOptOutCheckBox" => true,
				_ => false
			};
		}

		public static IReadOnlyList<SettingControlEntry> CharactersPageControls =>
			Entries.Where(e => e.PageName == "CharactersTabPage" && e.WindowName == null).ToList();

		// Controls the settings search finds that are no setting: they explain something, so they have no key, default or setter (null
		// PropertyName), and the search shows their page and focuses them as it does a setting's control. Kept out of Entries, which the
		// completeness, key order, reset and Advanced count read as the settings. the Previews page's "Mouse action list…" button, which its
		// .Search words make found by Shift, click, exclude, minimize, move, resize and the like
		public static IReadOnlyList<SettingControlEntry> HelpEntries
		{
			get
			{
				lock (_lock)
				{
					return _helpEntries.ToList();
				}
			}
		}

		// What the search ranks: the settings, then the help entries
		public static IReadOnlyList<SettingControlEntry> SearchEntries => Entries.Concat(HelpEntries).ToList();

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
			Action<IThumbnailConfiguration, object> setter = null,
			string labelControlName = null,
			string contextControlName = null)
		{
			Register(new SettingControlEntry(propertyName, controlName, pageName, level, defaultValue, getter, setter, labelControlName, contextControlName));
		}

		public static int CountDifferingAdvancedSettings(IThumbnailConfiguration config)
		{
			if (config == null)
			{
				return 0;
			}

			// Restrictions apply to the defaults as they did to the configuration being counted
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			defaults.ApplyRestrictions();
			int count = 0;

			// The registry is the one inventory of what is Advanced: every distinct property with an Advanced entry, compared with a fresh
			// configuration (a character's own overrides are not among them: the "Other…" window that holds them is there with the switch off)
			foreach (SettingControlEntry entry in AdvancedPropertyEntries())
			{
				if (!SettingValuesEqual(entry.Getter(config), entry.Getter(defaults)))
				{
					count++;
				}
			}

			return count;
		}

		// One entry per Advanced property (LoginThumbnailLocation is registered twice, for its X and Y boxes)
		public static IEnumerable<SettingControlEntry> AdvancedPropertyEntries()
		{
			return Entries
				.Where(e => e.Level == SettingLevel.Advanced && e.Getter != null)
				.GroupBy(e => e.PropertyName)
				.Select(g => g.First());
		}

		// Reference equality will not do: SystemNameLabelFont is a Font, and the default configuration holds its own instance, so
		// equal values sit in different objects. Point is a struct and compares by value through Equals.
		private static bool SettingValuesEqual(object current, object fallback)
		{
			if (current is Font currentFont && fallback is Font defaultFont)
			{
				return currentFont.Name == defaultFont.Name
					&& currentFont.Size == defaultFont.Size
					&& currentFont.Style == defaultFont.Style
					&& currentFont.Unit == defaultFont.Unit
					&& currentFont.GdiCharSet == defaultFont.GdiCharSet;
			}

			return Equals(current, fallback);
		}

		static SettingControls()
		{
			RegisterStartPageControls();
			RegisterPreviewsPageControls();
			RegisterOverlayPageControls();
			RegisterProfileGeneralPageControls();
			RegisterPopupControls();
			RegisterCharactersPageControls();
			RegisterHotkeysPageControls();
			RegisterOtherProgramsControls();
			RegisterHelpEntries();
		}

		// The help entries (HelpEntries): the label is the control's own text with its card's title before it ("Mouse on previews: All
		// mouse actions"), and the synonyms its .Search key
		private static void RegisterHelpEntries()
		{
			lock (_lock)
			{
				_helpEntries.Add(new SettingControlEntry(null, "MouseActionsButton", "ThumbnailTabPage", SettingLevel.Normal, null, c => null, contextControlName: "MouseGroupBox"));
			}
		}

		// The Hotkeys page's key lists (settings GUI plan 3.9, step 10): each list's "Keys..." button is the control the search
		// focuses. The four global lists are profile keys; the two cycle lists belong to the selected cycle group, so, as on the
		// Characters page, the entry has no single default or setter, and its label is the page's "Cycle Groups" header and the
		// list's own label
		private static void RegisterHotkeysPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			Register("MinimizeAllClientsHotkeys", "MinimizeAllKeysButton", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.MinimizeAllClientsHotkeys, c => c.MinimizeAllClientsHotkeys, (c, v) => c.MinimizeAllClientsHotkeys = (List<string>)v, labelControlName: "MinimizeAllLabel");
			Register("RefreshMinimizedClientsHotkeys", "RefreshAllKeysButton", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.RefreshMinimizedClientsHotkeys, c => c.RefreshMinimizedClientsHotkeys, (c, v) => c.RefreshMinimizedClientsHotkeys = (List<string>)v, labelControlName: "RefreshAllLabel");
			Register("ToggleHideAllPreviewsHotkeys", "HideAllPreviewsKeysButton", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.ToggleHideAllPreviewsHotkeys, c => c.ToggleHideAllPreviewsHotkeys, (c, v) => c.ToggleHideAllPreviewsHotkeys = (List<string>)v, labelControlName: "HideAllPreviewsLabel");
			Register("ToggleHotkeysHotkeys", "ToggleHotkeysKeysButton", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.ToggleHotkeysHotkeys, c => c.ToggleHotkeysHotkeys, (c, v) => c.ToggleHotkeysHotkeys = (List<string>)v, labelControlName: "ToggleHotkeysLabel");
			Register(new SettingControlEntry("CycleGroups", "CycleForwardKeysButton", "CharactersTabPage", SettingLevel.Normal, null, c => c.CycleGroups, labelControlName: "CycleGroupForwardLabel", contextControlName: "CycleGroupsLabel", windowName: SettingControlEntry.CycleGroupsWindow));
			Register(new SettingControlEntry("CycleGroups", "CycleBackwardKeysButton", "CharactersTabPage", SettingLevel.Normal, null, c => c.CycleGroups, labelControlName: "CycleGroupBackLabel", contextControlName: "CycleGroupsLabel", windowName: SettingControlEntry.CycleGroupsWindow));

			// The two switches that hold the hotkeys back (found by the completeness test)
			Register("ContextualDisable", "ContextualDisableCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.ContextualDisable, c => c.ContextualDisable, (c, v) => c.ContextualDisable = (bool)v);
			Register("CaretDisable", "CaretDisableCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.CaretDisable, c => c.CaretDisable, (c, v) => c.CaretDisable = (bool)v);
			Register(new SettingControlEntry("CycleGroups", "CycleGroupKeepPlaceCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.CycleGroups, windowName: SettingControlEntry.CycleGroupsWindow));
		}

		// Other programs: the program list (ExecutablesToPreview) and each program's entries and Preview setting (OtherPrograms). Since GUI
		// G7 step 3 they have no page of their own: a program and its first entry are added by ticking one of its windows on the Characters
		// page's Other programs tab (Application… of "+ Add…" previously), and every window that goes by a name is a row of that page, with
		// the entry's and the program's settings in its Other… window. Neither is a single value, so, as for the page's columns, the
		// entries have no default or setter and the getter answers null (the presenter edits them). The search opens the Characters page on
		// its Other programs tab (ShowsOtherPrograms) and focuses the tab's list of open windows; the program list is named by the list's
		// Program column, with search words of its own (textsKey)
		private static void RegisterOtherProgramsControls()
		{
			Register(new SettingControlEntry("ExecutablesToPreview", "OpenWindowsList", "CharactersTabPage", SettingLevel.Normal, null, c => null,
				labelControlName: "OpenWindowProgramColumn", contextControlName: "CharactersTabs.OtherProgramsTabPage", textsKey: "CharactersTabPage.OpenWindowProgramColumn"));
			Register(new SettingControlEntry("OtherPrograms", "OpenWindowsList", "CharactersTabPage", SettingLevel.Normal, null, c => null,
				labelControlName: "CharactersTabs.OtherProgramsTabPage"));
		}

		// The two settings of other programs, whose search result opens the Characters page's Other programs tab
		public static bool ShowsOtherPrograms(SettingControlEntry entry)
		{
			return (entry != null) && (entry.PageName == "CharactersTabPage")
				&& ((entry.PropertyName == "ExecutablesToPreview") || (entry.PropertyName == "OtherPrograms"));
		}

		// The Characters page's daily settings (settings GUI plan 4.2): per-client settings keyed by title, so an entry has no single
		// default to reset to and no setter (the page writes one title at a time); the getter answers the setting itself. The hotkey
		// and a member's place in a cycle group are named by the grid's columns (the columns aren't controls; the grid is
		// CharactersGrid); the character order by the Available characters tab, whose rows it orders (a drag changes it); the label
		// and the tick boxes by their controls in the Settings column, where they moved from the grid's row
		// (MainForm.CharacterPanelTicks.cs). The label's texts stay the Label column's, which still shows it on the row
		private static void RegisterCharactersPageControls()
		{
			Register(new SettingControlEntry("CharacterOrder", "AvailableCharactersTabPage", "CharactersTabPage", SettingLevel.Normal, null, c => c.CharacterOrder,
				labelControlName: "CharactersTabs.AvailableCharactersTabPage"));
			Register("PerClientHideName", "ShowNameCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientHideName);
			Register(new SettingControlEntry("PerClientLabels", "CharacterLabelBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientLabels,
				labelControlName: "CharacterLabelLabel", textsKey: "CharactersTabPage.LabelColumn"));
			Register("ClientHotkey", "HotkeyColumn", "CharactersTabPage", SettingLevel.Normal, null, c => c.GetClientHotkeys());
			Register("DisableThumbnail", "HidePreviewCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => null);
			Register(new SettingControlEntry("CycleGroups", "PlaceColumn", "CharactersTabPage", SettingLevel.Normal, null, c => c.CycleGroups,
				labelControlName: "CharactersTabs.CycleGroupsTabPage"));
			Register("PriorityClients", "NeverAutoMinimizeCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => null);

			// The "Other…" window of a character (plan 4.2, rows 7 to 13; made when a row's button is clicked).
			// Each is an override: "no entry" (the global value) or an entry, so the default is no entry and the control is the
			// check box that switches the override on (the preview mode's is the panel with its three option buttons)
			Register("PerClientPreventPreviews", "CharacterPreviewModePanel", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientPreventPreviews);
			Register("PerClientPreventPreviewColor", "CharacterPlainColorCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientPreventPreviewColor);
			Register("PerClientPreventPreviewImage", "CharacterPreventPreviewImageCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientPreventPreviewImage);
			Register("PerClientActiveClientHighlightColor", "CharacterHighlightColorCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientActiveClientHighlightColor);
			Register("PerClientThumbnailSize", "CharacterSizeCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientThumbnailSize);
			Register("PerClientZoomAnchor", "CharacterZoomAnchorCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientZoomAnchor);
			Register("PerClientCoreAffinity", "CharacterCoreMaskCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => c.PerClientCoreAffinity);
			// App-wide (the app settings file), one character at a time: no single default or setter, as the entries above
			Register("GameLogOptedOutCharacters", "CharacterGameLogOptOutCheckBox", "CharactersTabPage", SettingLevel.Normal, null, c => null);
		}

		private static void RegisterStartPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Language, Theme and Minimize to tray are in the "Preferences and look…" window the Setup page opens (a PreferencesForm made when
			// the button is clicked): the search opens the window, a right click in it resets
			Register(new SettingControlEntry("Language", "LanguageCombo", "GeneralTabPage", SettingLevel.Normal, "en-US", c => c.Language, (c, v) => c.Language = (string)v, labelControlName: "LanguageLabel", windowName: SettingControlEntry.PreferencesWindow));
			Register("IconName", "IconCombo", "ProfilesTabPage", SettingLevel.Normal, "", c => c.IconName, (c, v) => c.IconName = (string)v, labelControlName: "ProfileIconLabel");
			Register("ProfileHotkeys", "ProfileHotkeyInputControl", "ProfilesTabPage", SettingLevel.Normal, null, c => null, labelControlName: "ProfileHotkeyLabel");
			// Debug mode, on the Files and logs card of the Setup page's "EVE-O files and logs…" window (the card was on the Profiles page):
			// the search opens the window. App-wide by design (the app settings file, not the profile): as for DarkMode the registry reads
			// the profile, so the getter answers the default. No setter: turning it on or off also starts or clears the reminder's counts,
			// which only the card's own path does (MainFormPresenter.Profiles.cs), so its reset menu goes through that path
			// (MainForm.ResetMenu.cs, AttachDebugModeResetMenu) and not through the registry's
			Register(new SettingControlEntry("DebugMode", "DebugModeCheckBox", "GeneralTabPage", SettingLevel.Normal, false, c => false, windowName: SettingControlEntry.FilesAndLogsWindow));
			Register(new SettingControlEntry("MinimizeToTray", "MinimizeToTrayCheckBox", "GeneralTabPage", SettingLevel.Normal, defaults.MinimizeToTray, c => c.MinimizeToTray, (c, v) => c.MinimizeToTray = (bool)v, windowName: SettingControlEntry.PreferencesWindow));

			// App-wide, in the app settings file (as DarkMode is): the registry reads the profile, so the getter answers the default
			// The box says "Hide advanced options" (ticked = hidden), so its default state is Off while the setting's default is true
			Register(new SettingControlEntry("ShowAdvancedOptions", "ShowAdvancedCheckBox", "GeneralTabPage", SettingLevel.Normal, true, c => true, (c, v) => { }, shownInverted: true));
			// The toggle at the bottom of the page list (a control of the window, not of the page): found by its name on the window The toggle
			// says "Minimize menu" (checked = minimized), so its default state is Off while the setting's default is true
			Register(new SettingControlEntry("KeepMenuOpen", "NavKeepOpenToggle", "GeneralTabPage", SettingLevel.Normal, true, c => true, (c, v) => { }, shownInverted: true));
			Register(new SettingControlEntry("DarkMode", "SegmentOption_0", "GeneralTabPage", SettingLevel.Normal, AppTheme.Dark, c => AppTheme.Dark, (c, v) => { }, labelControlName: "ThemeLabel", windowName: SettingControlEntry.PreferencesWindow));
			Register("MinimizeInactiveClients", "MinimizeInactiveClientsCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.MinimizeInactiveClients, c => c.MinimizeInactiveClients, (c, v) => c.MinimizeInactiveClients = (bool)v);
			Register("UnminimizeNextInCycle", "UnminimizeNextInCycleCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.UnminimizeNextInCycle, c => c.UnminimizeNextInCycle, (c, v) => c.UnminimizeNextInCycle = (bool)v);
			Register("UseLazyMinimize", "UseLazyMinimizeCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.UseLazyMinimize, c => c.UseLazyMinimize, (c, v) => c.UseLazyMinimize = (bool)v);
			Register("HideActiveClientThumbnail", "HideActiveClientThumbnailCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.HideActiveClientThumbnail, c => c.HideActiveClientThumbnail, (c, v) => c.HideActiveClientThumbnail = (bool)v);
		}

		private static void RegisterPreviewsPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Visible (12 keys)
			Register("ThumbnailsOpacity", "ThumbnailOpacityTrackBar", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailOpacity, c => c.ThumbnailOpacity, (c, v) => c.ThumbnailOpacity = (double)v, labelControlName: "OpacityLabel");
			Register("ThumbnailSize", "ThumbnailsWidthNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSize, c => c.ThumbnailSize, (c, v) => c.ThumbnailSize = new Size(((Size)v).Width, c.ThumbnailSize.Height), labelControlName: "WidthLabel", contextControlName: "DisplayGroupBox");
			Register("ThumbnailSize", "ThumbnailsHeightNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSize, c => c.ThumbnailSize, (c, v) => c.ThumbnailSize = new Size(c.ThumbnailSize.Width, ((Size)v).Height), labelControlName: "HeigthLabel", contextControlName: "DisplayGroupBox");
			Register("LockThumbnailSizeRatio", "ThumbnailSizeRatioLockToggle", "ThumbnailTabPage", SettingLevel.Normal, defaults.LockThumbnailSizeRatio, c => c.LockThumbnailSizeRatio, (c, v) => c.LockThumbnailSizeRatio = (bool)v, contextControlName: "DisplayGroupBox");
			Register("PreventPreviews", "PreventPreviewsCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.PreventPreviews, c => c.PreventPreviews, (c, v) => c.PreventPreviews = (bool)v);
			Register("PreventPreviewColor", "PreventPreviewColorButton", "ThumbnailTabPage", SettingLevel.Normal, defaults.PreventPreviewColor, c => c.PreventPreviewColor, (c, v) => c.PreventPreviewColor = (Color)v, labelControlName: "DoNotDisplayPreviewColour", contextControlName: "PreventPreviewsCheckBox");
			Register("ShowThumbnailFrames", "ShowThumbnailFramesCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ShowThumbnailFrames, c => c.ShowThumbnailFrames, (c, v) => c.ShowThumbnailFrames = (bool)v, contextControlName: "DisplayGroupBox");
			Register("LockThumbnailLocation", "LockThumbnailLocationCheckbox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.LockThumbnailLocation, c => c.LockThumbnailLocation, (c, v) => c.LockThumbnailLocation = (bool)v);
			Register("ThumbnailSnapToGrid", "ThumbnailSnapToGridCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGrid, c => c.ThumbnailSnapToGrid, (c, v) => c.ThumbnailSnapToGrid = (bool)v);
			Register("ThumbnailSnapToGridSizeX", "ThumbnailSnapToGridSizeXNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGridSizeX, c => c.ThumbnailSnapToGridSizeX, (c, v) => c.ThumbnailSnapToGridSizeX = (int)v, labelControlName: "SnapXLabel", contextControlName: "GridGroupBox");
			Register("ThumbnailSnapToGridSizeY", "ThumbnailSnapToGridSizeYNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailSnapToGridSizeY, c => c.ThumbnailSnapToGridSizeY, (c, v) => c.ThumbnailSnapToGridSizeY = (int)v, labelControlName: "SnapYLabel", contextControlName: "GridGroupBox");
			Register("EnableThumbnailZoom", "EnableThumbnailZoomCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailZoomEnabled, c => c.ThumbnailZoomEnabled, (c, v) => c.ThumbnailZoomEnabled = (bool)v);
			Register("ThumbnailZoomFactor", "ThumbnailZoomFactorNumericEdit", "ThumbnailTabPage", SettingLevel.Normal, defaults.ThumbnailZoomFactor, c => c.ThumbnailZoomFactor, (c, v) => c.ThumbnailZoomFactor = (int)v, labelControlName: "ZoomFactorLabel", contextControlName: "ZoomGroupBox");

			// Card "Previews and layouts" (4 keys), moved from Start
			Register("ShowThumbnailsAlwaysOnTop", "ShowThumbnailsAlwaysOnTopCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.ShowThumbnailsAlwaysOnTop, c => c.ShowThumbnailsAlwaysOnTop, (c, v) => c.ShowThumbnailsAlwaysOnTop = (bool)v);
			Register("HideThumbnailsOnLostFocus", "HideThumbnailsOnLostFocusCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.HideThumbnailsOnLostFocus, c => c.HideThumbnailsOnLostFocus, (c, v) => c.HideThumbnailsOnLostFocus = (bool)v);
			Register("EnableClientLayoutTracking", "EnableClientLayoutTrackingCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.EnableClientLayoutTracking, c => c.EnableClientLayoutTracking, (c, v) => c.EnableClientLayoutTracking = (bool)v);
			Register("EnablePerClientThumbnailLayouts", "EnablePerClientThumbnailsLayoutsCheckBox", "ThumbnailTabPage", SettingLevel.Normal, defaults.EnablePerClientThumbnailLayouts, c => c.EnablePerClientThumbnailLayouts, (c, v) => c.EnablePerClientThumbnailLayouts = (bool)v);

			// Advanced (1 key): the card Edge snapping. The size limits and the hide delay that were in it have no control any more
			// (ThumbnailMinimumSize, ThumbnailMaximumSize and HideThumbnailsDelay are JSON-only keys)
			Register("EnableThumbnailSnap", "EnableThumbnailSnapCheckBox", "ThumbnailTabPage", SettingLevel.Advanced, defaults.EnableThumbnailSnap, c => c.EnableThumbnailSnap, (c, v) => c.EnableThumbnailSnap = (bool)v);

			// The overwrite's image, on the Display card under the colour. Last here, so its key keeps the page's last Order (418) in the
			// file. No default (none) and no setter: the button opens a file dialog, and the row's Remove takes the image away
			Register("PreventPreviewImage", "PreventPreviewImageButton", "ThumbnailTabPage", SettingLevel.Normal, null, c => c.PreventPreviewImage, labelControlName: "PreventPreviewImageLabel", contextControlName: "PreventPreviewsCheckBox");
		}

		private static void RegisterOverlayPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// The page as drawn: the components' rows, each setting's label the column's heading and its context the row's box ("Character
			// name: Font color"). The order is the profile file's (SettingsWindowTests.KeyOrder): the keys keep their places from the cards
			// the page had before. The places are the rows of the Preview layout window, below; the Position dropdowns set the same keys
			Register("ShowThumbnailOverlays", "ShowThumbnailOverlaysCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.ShowThumbnailOverlays, c => c.ShowThumbnailOverlays, (c, v) => c.ShowThumbnailOverlays = (bool)v);
			Register("OverlayLabelColor", "OverlayLabelColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelColor, c => c.OverlayLabelColor, (c, v) => c.OverlayLabelColor = (Color)v, labelControlName: "FontColorHeaderLabel", contextControlName: "ShowThumbnailOverlaysCheckBox");
			Register("OverlayLabelOutlineColor", "OverlayLabelOutlineColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelOutlineColor, c => c.OverlayLabelOutlineColor, (c, v) => c.OverlayLabelOutlineColor = (Color)v, labelControlName: "EdgeColorHeaderLabel", contextControlName: "ShowThumbnailOverlaysCheckBox");
			Register("OverlayLabelOutlineSize", "OverlayLabelOutlineSizeNumericEdit", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelOutlineSize, c => c.OverlayLabelOutlineSize, (c, v) => c.OverlayLabelOutlineSize = (int)v, labelControlName: "EdgeThicknessHeaderLabel", contextControlName: "ShowThumbnailOverlaysCheckBox");
			Register("OverlayLabelFont", "btnLabelFont", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelFont, c => c.OverlayLabelFont, (c, v) => c.OverlayLabelFont = (Font)v, labelControlName: "FontHeaderLabel", contextControlName: "ShowThumbnailOverlaysCheckBox");
			Register("EnableActiveClientHighlight", "EnableActiveClientHighlightCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.EnableActiveClientHighlight, c => c.EnableActiveClientHighlight, (c, v) => c.EnableActiveClientHighlight = (bool)v);
			Register("ActiveClientHighlightColor", "ActiveClientHighlightColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.ActiveClientHighlightColor, c => c.ActiveClientHighlightColor, (c, v) => c.ActiveClientHighlightColor = (Color)v, labelControlName: "HighlightColorLabel");
			Register("ActiveClientHighlightDashStyle", "ActiveClientOutlineStyleCombo", "OverlayTabPage", SettingLevel.Normal, defaults.ActiveClientHighlightDashStyle, c => c.ActiveClientHighlightDashStyle, (c, v) => c.ActiveClientHighlightDashStyle = (OutlineStyle)v, labelControlName: "ActiveClientOutlineStyleLabel");

			Register("ActiveClientHighlightThickness", "ActiveClientHighlightThicknessNumericEdit", "OverlayTabPage", SettingLevel.Advanced, defaults.ActiveClientHighlightThickness, c => c.ActiveClientHighlightThickness, (c, v) => c.ActiveClientHighlightThickness = (int)v, labelControlName: "HighlightThicknessLabel");

			// The System name's row (4 keys here), shown with the switch off too, so Normal
			Register("SystemNameLabelColor", "SystemNameLabelColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.SystemNameLabelColor, c => c.SystemNameLabelColor, (c, v) => c.SystemNameLabelColor = (Color)v, labelControlName: "FontColorHeaderLabel", contextControlName: "GameLogSystemNameCheckBox");
			Register("SystemNameLabelOutlineColor", "SystemNameLabelOutlineColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.SystemNameLabelOutlineColor, c => c.SystemNameLabelOutlineColor, (c, v) => c.SystemNameLabelOutlineColor = (Color)v, labelControlName: "EdgeColorHeaderLabel", contextControlName: "GameLogSystemNameCheckBox");
			Register("SystemNameLabelOutlineSize", "SystemNameLabelOutlineSizeNumericEdit", "OverlayTabPage", SettingLevel.Normal, defaults.SystemNameLabelOutlineSize, c => c.SystemNameLabelOutlineSize, (c, v) => c.SystemNameLabelOutlineSize = (int)v, labelControlName: "EdgeThicknessHeaderLabel", contextControlName: "GameLogSystemNameCheckBox");
			Register("SystemNameLabelFont", "SystemNameLabelFontButton", "OverlayTabPage", SettingLevel.Normal, defaults.SystemNameLabelFont, c => c.SystemNameLabelFont, (c, v) => c.SystemNameLabelFont = (Font)v, labelControlName: "FontHeaderLabel", contextControlName: "GameLogSystemNameCheckBox");

			// The Custom label's row: the per-character label of the Characters page, with its own switch and look
			Register("ClientLabelEnabled", "ClientLabelEnabledCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelEnabled, c => c.ClientLabelEnabled, (c, v) => c.ClientLabelEnabled = (bool)v);
			Register("ClientLabelColor", "ClientLabelColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelColor, c => c.ClientLabelColor, (c, v) => c.ClientLabelColor = (Color)v, labelControlName: "FontColorHeaderLabel", contextControlName: "ClientLabelEnabledCheckBox");
			Register("ClientLabelOutlineColor", "ClientLabelOutlineColorButton", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelOutlineColor, c => c.ClientLabelOutlineColor, (c, v) => c.ClientLabelOutlineColor = (Color)v, labelControlName: "EdgeColorHeaderLabel", contextControlName: "ClientLabelEnabledCheckBox");
			Register("ClientLabelOutlineSize", "ClientLabelOutlineSizeNumericEdit", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelOutlineSize, c => c.ClientLabelOutlineSize, (c, v) => c.ClientLabelOutlineSize = (int)v, labelControlName: "EdgeThicknessHeaderLabel", contextControlName: "ClientLabelEnabledCheckBox");
			Register("ClientLabelFont", "ClientLabelFontButton", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelFont, c => c.ClientLabelFont, (c, v) => c.ClientLabelFont = (Font)v, labelControlName: "FontHeaderLabel", contextControlName: "ClientLabelEnabledCheckBox");

			// Status events' box: the game log's main switch, which the setup wizard's refusal turns off
			Register("GameLogEnabled", "GameLogEnabledCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogEnabled, c => c.GameLogEnabled, (c, v) => c.GameLogEnabled = (bool)v);
			RegisterGameLogControls(defaults);
			RegisterBleedControls();
			RegisterPreviewLayoutWindow(defaults);

			// The Intel page's card "Intel button": its on/off box. Its window's place is JSON-only; the card's button resets it
			Register("IntelButtonEnabled", "IntelButtonCheckBox", "IntelTabPage", SettingLevel.Normal, defaults.IntelButtonEnabled, c => c.IntelButtonEnabled, (c, v) => c.IntelButtonEnabled = (bool)v);
			// Its hide box and its paste hotkey, under its box in the card's order
			Register("IntelButtonHidden", "IntelButtonHideCheckBox", "IntelTabPage", SettingLevel.Normal, defaults.IntelButtonHidden, c => c.IntelButtonHidden, (c, v) => c.IntelButtonHidden = (bool)v, contextControlName: "IntelGroupBox");
			Register("IntelClipboardHotkey", "IntelClipboardHotkeyControl", "IntelTabPage", SettingLevel.Normal, defaults.IntelClipboardHotkey, c => c.IntelClipboardHotkey, (c, v) => c.IntelClipboardHotkey = (string)v, labelControlName: "IntelClipboardHotkeyLabel", contextControlName: "IntelGroupBox");

			// The Intel page's card "Dotlan button": its on/off box and its page. Its window's place is JSON-only, as the intel button's
			Register("DotlanButtonEnabled", "DotlanButtonCheckBox", "IntelTabPage", SettingLevel.Normal, defaults.DotlanButtonEnabled, c => c.DotlanButtonEnabled, (c, v) => c.DotlanButtonEnabled = (bool)v);
			// Its hide box, under its box
			Register("DotlanButtonHidden", "DotlanButtonHideCheckBox", "IntelTabPage", SettingLevel.Normal, defaults.DotlanButtonHidden, c => c.DotlanButtonHidden, (c, v) => c.DotlanButtonHidden = (bool)v, contextControlName: "DotlanGroupBox");
			Register("DotlanButtonPage", "DotlanPageCombo", "IntelTabPage", SettingLevel.Normal, defaults.DotlanButtonPage, c => c.DotlanButtonPage, (c, v) => c.DotlanButtonPage = (DotlanPage)v, labelControlName: "DotlanPageLabel", contextControlName: "DotlanGroupBox");
			// Its two actions and their hotkeys, in the card's order under the page
			Register("DotlanMainAction", "DotlanMainActionCombo", "IntelTabPage", SettingLevel.Normal, defaults.DotlanMainAction, c => c.DotlanMainAction, (c, v) => c.DotlanMainAction = (DotlanAction)v, labelControlName: "DotlanMainActionLabel", contextControlName: "DotlanGroupBox");
			Register("DotlanSideAction", "DotlanSideActionCombo", "IntelTabPage", SettingLevel.Normal, defaults.DotlanSideAction, c => c.DotlanSideAction, (c, v) => c.DotlanSideAction = (DotlanAction)v, labelControlName: "DotlanSideActionLabel", contextControlName: "DotlanGroupBox");
			Register("DotlanSystemHotkey", "DotlanSystemHotkeyControl", "IntelTabPage", SettingLevel.Normal, defaults.DotlanSystemHotkey, c => c.DotlanSystemHotkey, (c, v) => c.DotlanSystemHotkey = (string)v, labelControlName: "DotlanSystemHotkeyLabel", contextControlName: "DotlanGroupBox");
			Register("DotlanClipboardHotkey", "DotlanClipboardHotkeyControl", "IntelTabPage", SettingLevel.Normal, defaults.DotlanClipboardHotkey, c => c.DotlanClipboardHotkey, (c, v) => c.DotlanClipboardHotkey = (string)v, labelControlName: "DotlanClipboardHotkeyLabel", contextControlName: "DotlanGroupBox");

			// The one size of both buttons, in the Intel button card below its other rows
			Register("IntelButtonScalePercent", "IntelButtonScaleSlider", "IntelTabPage", SettingLevel.Normal, defaults.IntelButtonScalePercent, c => c.IntelButtonScalePercent, (c, v) => c.IntelButtonScalePercent = (int)v, labelControlName: "IntelButtonScaleLabel", contextControlName: "IntelGroupBox");
		}

		// The "Where things sit on a preview…" window: one row per place, the only control of its setting (the pages show them in a line of
		// words). The row's text is its search label, with the window's title before it; the import summary names a setting by it
		private static void RegisterPreviewLayoutWindow(ThumbnailConfiguration defaults)
		{
			const string window = SettingControlEntry.PreviewLayoutWindow;
			const string title = "PreviewLayoutWindowTitle";
			Register(new SettingControlEntry("OverlayLabelAnchor", "PreviewLayoutNameRow", "OverlayTabPage", SettingLevel.Normal, defaults.OverlayLabelAnchor, c => c.OverlayLabelAnchor, (c, v) => c.OverlayLabelAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "OverlayTabPage.OverlayLabelAnchorPicker"));
			Register(new SettingControlEntry("ClientLabelAnchor", "PreviewLayoutLabelRow", "OverlayTabPage", SettingLevel.Normal, defaults.ClientLabelAnchor, c => c.ClientLabelAnchor, (c, v) => c.ClientLabelAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "OverlayTabPage.ClientLabelAnchorPicker"));
			Register(new SettingControlEntry("SystemNameLabelAnchor", "PreviewLayoutSystemNameRow", "OverlayTabPage", SettingLevel.Normal, defaults.SystemNameLabelAnchor, c => c.SystemNameLabelAnchor, (c, v) => c.SystemNameLabelAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "OverlayTabPage.SystemNameLabelAnchorPicker"));
			Register(new SettingControlEntry("GameLogIconAnchor", "PreviewLayoutIconRow", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogIconAnchor, c => c.GameLogIconAnchor, (c, v) => c.GameLogIconAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "OverlayTabPage.GameLogIconAnchorPicker"));
			Register(new SettingControlEntry("CycleGroupIndicatorAnchor", "PreviewLayoutCycleGroupRow", "OverlayTabPage", SettingLevel.Normal, defaults.CycleGroupIndicatorAnchor, c => c.CycleGroupIndicatorAnchor, (c, v) => c.CycleGroupIndicatorAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "OverlayTabPage.CycleGroupIndicatorAnchorPicker"));
			Register(new SettingControlEntry("ThumbnailZoomAnchor", "PreviewLayoutZoomRow", "OverlayTabPage", SettingLevel.Normal, defaults.ThumbnailZoomAnchor, c => c.ThumbnailZoomAnchor, (c, v) => c.ThumbnailZoomAnchor = (ZoomAnchor)v, contextControlName: title, windowName: window, textsKey: "ThumbnailTabPage.ZoomAnchorPicker"));
		}

		// The game log's settings on the Overlay page: the System name's box, the two lists' boxes under their titles ("Status events
		// (symbols): Disconnected"), the status events' size and place and the alternative logs location. In the order the "Which events…"
		// window had them, which the profile file keeps
		private static void RegisterGameLogControls(ThumbnailConfiguration defaults)
		{
			const string events = "StatusEventsTitleLabel";
			const string effects = "StatusEffectsTitleLabel";
			Register(new SettingControlEntry("GameLogSystemName", "GameLogSystemNameCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogSystemName, c => c.GameLogSystemName, (c, v) => c.GameLogSystemName = (bool)v));
			Register(new SettingControlEntry("GameLogDisconnected", "GameLogDisconnectedCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogDisconnected, c => c.GameLogDisconnected, (c, v) => c.GameLogDisconnected = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogDecloak", "GameLogDecloakCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogDecloak, c => c.GameLogDecloak, (c, v) => c.GameLogDecloak = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogAutopilotArrived", "GameLogAutopilotArrivedCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogAutopilotArrived, c => c.GameLogAutopilotArrived, (c, v) => c.GameLogAutopilotArrived = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogOutOfAmmo", "GameLogOutOfAmmoCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogOutOfAmmo, c => c.GameLogOutOfAmmo, (c, v) => c.GameLogOutOfAmmo = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogInvites", "GameLogInvitesCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogInvites, c => c.GameLogInvites, (c, v) => c.GameLogInvites = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogAggression", "GameLogAggressionCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogAggression, c => c.GameLogAggression, (c, v) => c.GameLogAggression = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogUnderFire", "GameLogUnderFireCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogUnderFire, c => c.GameLogUnderFire, (c, v) => c.GameLogUnderFire = (bool)v, contextControlName: effects));
			Register(new SettingControlEntry("GameLogBountyTicks", "GameLogBountyTicksCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogBountyTicks, c => c.GameLogBountyTicks, (c, v) => c.GameLogBountyTicks = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogIskCounter", "GameLogIskCounterCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogIskCounter, c => c.GameLogIskCounter, (c, v) => c.GameLogIskCounter = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogRattingIdle", "GameLogRattingIdleCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogRattingIdle, c => c.GameLogRattingIdle, (c, v) => c.GameLogRattingIdle = (bool)v, contextControlName: events));
			Register(new SettingControlEntry("GameLogIconAnchor", "GameLogIconAnchorPicker", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogIconAnchor, c => c.GameLogIconAnchor, (c, v) => c.GameLogIconAnchor = (ZoomAnchor)v, labelControlName: "StatusPositionHeaderLabel", contextControlName: "GameLogEnabledCheckBox"));
			Register(new SettingControlEntry("GameLogIconSizePercent", "GameLogIconSizeSlider", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogIconSizePercent, c => c.GameLogIconSizePercent, (c, v) => c.GameLogIconSizePercent = (int)v, labelControlName: "StatusSizeHeaderLabel", contextControlName: "GameLogEnabledCheckBox"));
			Register(new SettingControlEntry("GameLogFolder", "GameLogFolderTextBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogFolder, c => c.GameLogFolder, (c, v) => c.GameLogFolder = (string)v, labelControlName: "GameLogFolderCheckBox"));
			// The list "Status effects (bleed effects)" (status-effects design 3.3)
			Register(new SettingControlEntry("GameLogWarpScramble", "GameLogWarpScrambleCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogWarpScramble, c => c.GameLogWarpScramble, (c, v) => c.GameLogWarpScramble = (bool)v, contextControlName: effects));
			Register(new SettingControlEntry("GameLogWarpDisruption", "GameLogWarpDisruptionCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogWarpDisruption, c => c.GameLogWarpDisruption, (c, v) => c.GameLogWarpDisruption = (bool)v, contextControlName: effects));
			Register(new SettingControlEntry("GameLogDidntWarp", "GameLogDidntWarpCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogDidntWarp, c => c.GameLogDidntWarp, (c, v) => c.GameLogDidntWarp = (bool)v, contextControlName: effects));
			Register(new SettingControlEntry("GameLogEnergyOnYou", "GameLogEnergyOnYouCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogEnergyOnYou, c => c.GameLogEnergyOnYou, (c, v) => c.GameLogEnergyOnYou = (bool)v, contextControlName: effects));
			Register(new SettingControlEntry("GameLogNosferatuOnYou", "GameLogNosferatuOnYouCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogNosferatuOnYou, c => c.GameLogNosferatuOnYou, (c, v) => c.GameLogNosferatuOnYou = (bool)v, contextControlName: effects));
			// The Decloak effect, under the list's title ("Status effects (bleed effects): Decloak"), apart from the Decloaked status
			// event
			Register(new SettingControlEntry("GameLogDecloakEffect", "GameLogDecloakEffectCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogDecloakEffect, c => c.GameLogDecloakEffect, (c, v) => c.GameLogDecloakEffect = (bool)v,
				contextControlName: effects));
			// Status effects' box, the colour bleed's switch
			Register(new SettingControlEntry("GameLogStatusBleed", "GameLogStatusBleedCheckBox", "OverlayTabPage", SettingLevel.Normal, defaults.GameLogStatusBleed, c => c.GameLogStatusBleed, (c, v) => c.GameLogStatusBleed = (bool)v));
		}

		// The General page: Switching, Performance, EVE windows and the Advanced card Compatibility and timing
		private static void RegisterProfileGeneralPageControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Card "EVE windows" (visible), moved from Start through the old Windows and CPU page
			Register("CaptionOnClientsStyle", "CaptionBarStylePanel", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.CaptionOnClientsStyle, c => c.CaptionOnClientsStyle, (c, v) => c.CaptionOnClientsStyle = (CaptionBarStyle)v, labelControlName: "captionBarStyleLabel");
			Register("WindowsAnimationStyle", "AnimationStylePanel", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.WindowsAnimationStyle, c => c.WindowsAnimationStyle, (c, v) => c.WindowsAnimationStyle = (AnimationStyle)v, labelControlName: "animationStyleLabel");

			// Advanced card "Compatibility and timing" (3 keys)
			Register("ThumbnailRefreshPeriod", "ThumbnailRefreshPeriodNumericEdit", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.ThumbnailRefreshPeriod, c => c.ThumbnailRefreshPeriod, (c, v) => c.ThumbnailRefreshPeriod = (int)v, labelControlName: "ThumbnailRefreshPeriodLabel");
			Register("ThumbnailResizeTimeoutPeriod", "ThumbnailResizeTimeoutPeriodNumericEdit", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.ThumbnailResizeTimeoutPeriod, c => c.ThumbnailResizeTimeoutPeriod, (c, v) => c.ThumbnailResizeTimeoutPeriod = (int)v, labelControlName: "ThumbnailResizeTimeoutPeriodLabel");
			Register("WineCompatibilityMode", "EnableWineCompatibilityModeCheckBox", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.EnableWineCompatibilityMode, c => c.EnableWineCompatibilityMode, (c, v) => c.EnableWineCompatibilityMode = (bool)v);

			// Card "Performance": the priority boost (the one for the next client in the cycle is Advanced), Unminimize the next
			// client (with the Switching card's entries above) and Keep stack order, which was JSON-only before
			Register("PriorityBoostEnabled", "PriorityBoostEnabledCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.PriorityBoostEnabled, c => c.PriorityBoostEnabled, (c, v) => c.PriorityBoostEnabled = (bool)v);
			Register("PriorityBoostNextInCycle", "PriorityBoostNextInCycleCheckBox", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.PriorityBoostNextInCycle, c => c.PriorityBoostNextInCycle, (c, v) => c.PriorityBoostNextInCycle = (bool)v);
			Register("CycleKeepStackOrder", "CycleKeepStackOrderCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.CycleKeepStackOrder, c => c.CycleKeepStackOrder, (c, v) => c.CycleKeepStackOrder = (bool)v);
			Register("EveOPriorityHigh", "EveOPriorityHighCheckBox", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.EveOPriorityHigh, c => c.EveOPriorityHigh, (c, v) => c.EveOPriorityHigh = (bool)v);
		}

		// The settings inside the two windows of the Characters page. The locale keys are those of the Characters page; the search opens
		// the window (SettingControlEntry.WindowName) after the page
		private static void RegisterPopupControls()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// "Cores…": Enforce Core Affinity and the default mask
			Register(new SettingControlEntry("CoreAffinity", "CoreAffinityCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.CoreAffinity, c => c.CoreAffinity, (c, v) => c.CoreAffinity = (bool)v, windowName: SettingControlEntry.CoresWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("DefaultCoreAffinity", "DefaultCoreAffinityPicker", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.DefaultCoreAffinity, c => c.DefaultCoreAffinity, (c, v) => c.DefaultCoreAffinity = (string)v, labelControlName: "DefaultCoreAffinityLabel", windowName: SettingControlEntry.CoresWindow, localePageName: "CharactersTabPage"));

			// "Login screens…": 4 profile keys visible and 1 Advanced, and the two app-wide settings
			Register(new SettingControlEntry("KeepCharacterAfterLogOff", "KeepCharacterAfterLogOffCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.KeepCharacterAfterLogOff, c => c.KeepCharacterAfterLogOff, (c, v) => c.KeepCharacterAfterLogOff = (bool)v, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("ExcludeLoginScreensTogether", "ExcludeLoginScreensTogetherCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.ExcludeLoginScreensTogether, c => c.ExcludeLoginScreensTogether, (c, v) => c.ExcludeLoginScreensTogether = (bool)v, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("HideLoginClientThumbnail", "HideLoginClientThumbnailCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.HideLoginClientThumbnail, c => c.HideLoginClientThumbnail, (c, v) => c.HideLoginClientThumbnail = (bool)v, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("LoginScreenCharacters", "LoginScreensButton", "ProfileGeneralTabPage", SettingLevel.Normal, defaults.LoginScreenCharacters, c => c.LoginScreenCharacters, (c, v) => c.LoginScreenCharacters = (List<string>)v, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("LoginThumbnailLocation", "LoginThumbnailLocationXNumericEdit", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.LoginThumbnailLocation, c => c.LoginThumbnailLocation, (c, v) => c.LoginThumbnailLocation = new Point(((Point)v).X, c.LoginThumbnailLocation.Y), labelControlName: "LoginThumbnailLocationXLabel", contextControlName: "LoginPreviewsGroupBox", windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			Register(new SettingControlEntry("LoginThumbnailLocation", "LoginThumbnailLocationYNumericEdit", "ProfileGeneralTabPage", SettingLevel.Advanced, defaults.LoginThumbnailLocation, c => c.LoginThumbnailLocation, (c, v) => c.LoginThumbnailLocation = new Point(c.LoginThumbnailLocation.X, ((Point)v).Y), labelControlName: "LoginThumbnailLocationYLabel", contextControlName: "LoginPreviewsGroupBox", windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));

			// App-wide settings (the app settings file, not the profile): the registry reads the profile, so, as for DarkMode, the
			// getter answers the default
			Register(new SettingControlEntry("TellLoginScreensApart", "TellLoginScreensApartCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, false, c => false, (c, v) => { }, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			// The name lookup is an opt-out, on by default
			Register(new SettingControlEntry("LookUpCharacterNames", "LookUpCharacterNamesCheckBox", "ProfileGeneralTabPage", SettingLevel.Normal, true, c => true, (c, v) => { }, windowName: SettingControlEntry.LoginScreensWindow, localePageName: "CharactersTabPage"));
			// The update check at start, app-wide, in the Preferences window; on by default
			Register(new SettingControlEntry("CheckForUpdates", "CheckForUpdatesCheckBox", "GeneralTabPage", SettingLevel.Normal, true, c => true, (c, v) => { }, windowName: SettingControlEntry.PreferencesWindow));
		}
	}
}
