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
		// the Preferences window of the Setup page; null: the control is on the page). The page is then the one whose button opens the window
		public string WindowName { get; }

		// The page whose block of the locale holds the control's texts, when that is not PageName (null: PageName). The texts of the CPU
		// cores… and Login screens… windows stayed in the Characters page's block when their buttons moved to the General page
		public string LocalePageName { get; }

		// The page and control (without the "MainForm.ContentTabControl." before it) whose locale block holds the tooltip and the search words
		// of the setting, when they are not the control's own: the rows of the "Where things sit on a preview…" window use the texts the
		// settings' pickers had on the pages (null: the control's own)
		public string TextsKey { get; }

		// The pages and controls (without the "MainForm.ContentTabControl." before them) whose .Search rows hold the search words of a drawn
		// page's setting: the rows the controls on its old page had, one or more (one drawn control can stand for several old ones: Tab 2's bleed
		// sliders for every effect's), read in place of TextsKey's for the search words only (empty: TextsKey's, then the control's own). A drawn
		// page shows no tooltips, so the old controls' tooltips are not read from them
		public IReadOnlyList<string> SearchWordsKeys { get; }

		// The separator of the rows in the constructor's searchWordsKey
		public const char SearchWordsSeparator = ';';

		private const string TextsKeyPrefix = "MainForm.ContentTabControl.";

		public const string LoginScreensWindow = "LoginScreens";

		// The Eve-O-Preview files and logs window of the Setup page (SetupFilesAndLogsWindow); its entry, debug mode, is on the Setup page
		public const string FilesAndLogsWindow = "FilesAndLogs";

		// A drawn page's label and context (05 D48): whole locale keys of the record's texts (Windowless.t.<key>), which name the setting in
		// place of an old page's control texts (null: LabelControlName and ContextControlName)
		public string LabelLocaleKey { get; }

		public string ContextLabelLocaleKey { get; }

		// False for a setting the search doesn't list on its own: one the same drawn control shows as another's (05's mode bar, which shows
		// both the feature's switch and its hide setting, D9)
		public bool Searchable { get; }

		public string LocaleKey => this.LabelLocaleKey ?? this.LocaleKeyOf(this.LabelControlName ?? this.ControlName);

		public string ContextLocaleKey => this.ContextLabelLocaleKey ?? ((this.ContextControlName == null) ? null : this.LocaleKeyOf(this.ContextControlName));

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
			string localePageName = null,
			string textsKey = null,
			string labelLocaleKey = null,
			string contextLabelLocaleKey = null,
			bool searchable = true,
			string searchWordsKey = null)
		{
			this.SearchWordsKeys = (searchWordsKey == null) ? Array.Empty<string>() : searchWordsKey.Split(SettingControlEntry.SearchWordsSeparator);
			this.LabelLocaleKey = labelLocaleKey;
			this.ContextLabelLocaleKey = contextLabelLocaleKey;
			this.Searchable = searchable;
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
			if (this.ContextLocaleKey == null)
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
			if (this.SearchWordsKeys.Count > 0)
			{
				// Each row's words once, in the rows' order: the bleed rows share their last words ("bleed reach, glow reach")
				return this.SearchWordsKeys.SelectMany(key => SettingsSearch.ParseSynonyms(lookup(TextsKeyPrefix + key + ".Search", null)))
					.Distinct(StringComparer.Ordinal).ToList();
			}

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

		// Controls the settings search finds that are no setting: they explain something, so they have no key, default or setter (null
		// PropertyName), and the search shows their page and focuses them as it does a setting's control. Kept out of Entries, which the
		// completeness, key order and reset read as the settings. the Previews page's "Mouse actions on previews…" button, which its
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
		public static IReadOnlyList<SettingControlEntry> SearchEntries => Entries.Where(entry => entry.Searchable).Concat(HelpEntries).ToList();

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

		static SettingControls()
		{
			RegisterSetupPageControls(new ThumbnailConfiguration());
			RegisterProfilesSearchControls();
			RegisterPreviewsPageControls();
			RegisterGeneralPageControls(new ThumbnailConfiguration());
			RegisterCharactersPageControls();
			RegisterCycleGroupsPageControls();
			RegisterHelpEntries();
		}

		// The help entries (HelpEntries): the label is the control's own text with its card's title before it ("Mouse on previews: All
		// mouse actions"), and the synonyms the .Search key of the old Previews page's Mouse actions on previews button
		private static void RegisterHelpEntries()
		{
			lock (_lock)
			{
				_helpEntries.Add(new SettingControlEntry(null, "btn.sm:d20dd6b6da", SettingControls.PreviewsPageName, SettingLevel.Normal, null, c => null, labelLocaleKey: "Windowless.t.d20dd6b6da",
					searchWordsKey: "ThumbnailTabPage.MouseActionsButton"));
				RegisterCharactersHelpEntries();
			}
		}

		// The Profiles card's colour and hotkey, for the search (06 B46): the drawn page 06's Profile color tile and key box have no right-click
		// reset (06 B37), so neither has a setter. The colour is the setting IconName ("icon" stays among its search words)
		private static void RegisterProfilesSearchControls()
		{
			Register(new SettingControlEntry("IconName", "IconCombo", "ProfilesTabPage", SettingLevel.Normal, "", c => c.IconName, null,
				labelLocaleKey: "Windowless.t.d81c124ef1", searchWordsKey: "ProfilesTabPage.IconCombo"));
			Register("ProfileHotkeys", "ProfileHotkeyInputControl", "ProfilesTabPage", SettingLevel.Normal, null, c => null, labelControlName: "ProfileHotkeyLabel");
		}
	}
}
