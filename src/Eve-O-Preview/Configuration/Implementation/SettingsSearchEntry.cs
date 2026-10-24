using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration.Implementation
{
	/// <summary>
	/// An entry in the settings search registry representing one setting control or column.
	/// </summary>
	public sealed class SettingsSearchEntry
	{
		private readonly string _label;
		private readonly Func<string> _labelFunc;
		private readonly string _englishLabel;
		private readonly Func<string> _englishLabelFunc;
		private readonly string _tooltip;
		private readonly Func<string> _tooltipFunc;
		private readonly string _englishTooltip;
		private readonly Func<string> _englishTooltipFunc;
		private readonly IReadOnlyList<string> _synonyms;
		private readonly Func<IReadOnlyList<string>> _synonymsFunc;

		public string JsonKey { get; }
		public string PageName { get; }
		public int PageOrder { get; }
		public bool IsAdvanced { get; }

		public string Label => this._labelFunc != null ? (this._labelFunc() ?? string.Empty) : (this._label ?? string.Empty);
		public string EnglishLabel => this._englishLabelFunc != null ? (this._englishLabelFunc() ?? string.Empty) : (this._englishLabel ?? string.Empty);
		public string Tooltip => this._tooltipFunc != null ? (this._tooltipFunc() ?? string.Empty) : (this._tooltip ?? string.Empty);
		public string EnglishTooltip => this._englishTooltipFunc != null ? (this._englishTooltipFunc() ?? string.Empty) : (this._englishTooltip ?? string.Empty);
		public IReadOnlyList<string> Synonyms => this._synonymsFunc != null ? (this._synonymsFunc() ?? Array.Empty<string>()) : (this._synonyms ?? Array.Empty<string>());

		public SettingsSearchEntry(
			string jsonKey,
			string pageName,
			bool isAdvanced,
			string label,
			string englishLabel = null,
			string tooltip = null,
			string englishTooltip = null,
			IReadOnlyList<string> synonyms = null,
			int pageOrder = 0)
		{
			this.JsonKey = jsonKey ?? string.Empty;
			this.PageName = pageName ?? string.Empty;
			this.IsAdvanced = isAdvanced;
			this.PageOrder = pageOrder != 0 ? pageOrder : ResolveDefaultPageOrder(pageName);
			this._label = label;
			this._englishLabel = englishLabel;
			this._tooltip = tooltip;
			this._englishTooltip = englishTooltip;
			this._synonyms = synonyms;
		}

		public SettingsSearchEntry(
			string jsonKey,
			string pageName,
			bool isAdvanced,
			Func<string> getLabel,
			Func<string> getEnglishLabel = null,
			Func<string> getTooltip = null,
			Func<string> getEnglishTooltip = null,
			Func<IReadOnlyList<string>> getSynonyms = null,
			int pageOrder = 0)
		{
			this.JsonKey = jsonKey ?? string.Empty;
			this.PageName = pageName ?? string.Empty;
			this.IsAdvanced = isAdvanced;
			this.PageOrder = pageOrder != 0 ? pageOrder : ResolveDefaultPageOrder(pageName);
			this._labelFunc = getLabel;
			this._englishLabelFunc = getEnglishLabel;
			this._tooltipFunc = getTooltip;
			this._englishTooltipFunc = getEnglishTooltip;
			this._synonymsFunc = getSynonyms;
		}

		internal static int ResolveDefaultPageOrder(string pageName)
		{
			if (string.IsNullOrEmpty(pageName))
			{
				return 999;
			}

			return pageName switch
			{
				"General" or "ProfileGeneralTabPage" => 1,
				"Characters" or "CharactersTabPage" => 2,
				"Hotkeys" or "HotkeysTabPage" => 3,
				"Previews" or "ThumbnailTabPage" => 4,
				"Overlay" or "OverlayTabPage" => 5,
				"Other programs" or "Other Programs" or "OtherProgramsTabPage" => 6,
				"Profiles" or "ProfilesTabPage" => 7,
				"Setup" or "Start" or "GeneralTabPage" => 8,
				"About" or "AboutTabPage" => 9,
				_ => 999
			};
		}
	}
}
