using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 07 Setup page's own rules (the hand half of page_code_gen.py's SetupPage, README 9.15): the Language list's rows (S12), the styles the Caption bar and Animation options stand for (S22, S23),
	/// the Debug mode summary's states (S26, S27) and the Import configuration… menu, which holds 06's Import… menu rows and runs 06's import (S8)
	/// </summary>
	internal sealed partial class SetupPage
	{
		/// <summary>The Debug mode summary line, the Import configuration… button and the Language list.</summary>
		internal const string DebugSummary = "span:adf038a9bb";
		internal const string ImportConfigurationButton = "btn:1af6f981ee";
		internal const string LanguageList = "cmb@89b86ab0e6";

		// The Debug mode summary's rows, each with its singular twin where it counts logs (S26, S27)
		private const string OnRow = "adf038a9bb";
		private const string OnOneRow = "1a8cd972ee";
		private const string OffRow = "f643f46abd";
		private const string OffOneRow = "79156fd145";
		private const string OffNoLogsRow = "74b4b669fd";
		private const string OnNoLogsRow = "21b71eb850";

		// The summary's value run, the record's inline element of the On drawings: red while debug mode is on, the line's own ink while off, as
		// 07-setup and 07-setup-page-row-states draw it (excerpt-1 and excerpt-2 Off, excerpt-3 On)
		private const string DebugValueRun = "dbg-on";

		// "Default" (S25), as "Default (AppData)" says it in every language; the profile's name "Default" is another word in Polish and Spanish
		private const string DefaultStorageLocale = "Common.DefaultWord";

		// The size texts (S26): "{0} KB" below a megabyte, whole numbers; "{0} MB" from there, one decimal
		internal const string KilobytesRow = "49102c787f";
		internal const string MegabytesRow = "b53a89825f";

		// 06's Import… menu rows (part-import-menu): Import from config file, Import automatically (S8)
		private static readonly string[] ImportMenuRows = { "dd-item.no-chk:878cee4006", "dd-item.no-chk:1607416b55" };

		/// <summary>The Language list's languages, in the drawn order (00:3248-3255, then the four the list adds after them).</summary>
		internal static readonly IReadOnlyList<string> Languages = new[] { "en-US", "de-DE", "ru-RU", "zh-CN", "fr-FR", "es-ES", "pl-PL", "nl-NL", "sv-SE", "da-DK", "fi-FI", "nb-NO" };

		/// <summary>Each language in its own name, the same in every language (00:3248-3255 draws the first eight).</summary>
		internal static readonly IReadOnlyList<string> LanguageNames = new[] { "English", "Deutsch", "Русский", "中文（简体）", "Français", "Español", "Polski", "Nederlands", "Svenska", "Dansk", "Suomi", "Norsk" };

		/// <summary>The theme each Theme option stands for, in the drawn order (the Setup page's bar and the setup wizard's Step 1): OS default, Light, Dark.</summary>
		internal static readonly IReadOnlyList<AppTheme> Themes = new[] { AppTheme.FollowWindows, AppTheme.Light, AppTheme.Dark };

		/// <summary>The style each Caption bar option stands for: Shown (Windows' own), Hidden (for the EVE windows only).</summary>
		internal static readonly IReadOnlyList<ViewCaptionBarStyle> CaptionBarStyles = new[] { ViewCaptionBarStyle.DoNothing, ViewCaptionBarStyle.ForceNoCaptionBar };

		/// <summary>The style each Animation option stands for: Shown (Windows' own), Hidden (for the EVE windows only).</summary>
		internal static readonly IReadOnlyList<ViewAnimationStyle> AnimationStyles = new[] { ViewAnimationStyle.OriginalAnimation, ViewAnimationStyle.NoAnimationEve };

		private static readonly Regex Placeholder = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);

		private ButtonElement _importConfigurationButton;

		/// <summary>A row of Import configuration…'s menu was chosen: 0 Import from config file, 1 Import automatically (06's ImportChosen).</summary>
		internal Action<int> ImportConfigurationChosen { get; set; }

		/// <summary>An approved row in the canvas's language, its slots filled (its run markers kept: SetNodeRunText takes them).</summary>
		internal string Row(string key, params string[] args) => SetupPage.Filled(key, this.Canvas.Language, args);

		/// <summary>
		/// A row's text in a language with its slots filled by values escaped for the text's runs: a "{n}" with a "{/n}" after it is a run's
		/// marker and stays, any other "{n}" takes the value n
		/// </summary>
		internal static string Filled(string key, string language, params string[] args)
		{
			string english = TextAlternates.Text(new TextAlternate { Key = key, Locale = "Windowless.t." + key }, LayoutPass.English, string.Empty);
			string text = TextAlternates.Text(new TextAlternate { Key = key, Locale = "Windowless.t." + key }, language, english);
			return Placeholder.Replace(text, m =>
			{
				int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
				bool run = text.IndexOf("{/" + m.Groups[1].Value + "}", m.Index, StringComparison.Ordinal) >= 0;
				return run || n >= args.Length ? m.Value : TextRuns.Escape(args[n]);
			});
		}

		/// <summary>A size in a language: whole KB below a megabyte, MB with one decimal from there, in the language's own number format.</summary>
		internal static string SizeText(long bytes, string language)
		{
			CultureInfo culture = CultureInfo.GetCultureInfo(language);
			if (bytes < 1024 * 1024)
			{
				return SetupPage.Plain(KilobytesRow, language, ((bytes + 1023) / 1024).ToString("N0", culture));
			}

			return SetupPage.Plain(MegabytesRow, language, (bytes / (1024.0 * 1024.0)).ToString("N1", culture));
		}

		/// <summary>The storage place's name, a Step 7 header row: the value of "Location chosen by: {0}", and of "Storage: {0}" (ShowStorage).</summary>
		internal static string StorageText(Configuration.StorageLocationSource source, string language)
		{
			switch (source)
			{
				case Configuration.StorageLocationSource.ApplicationDirectory:
					return SetupPage.Plain("3b8ac376f0", language);
				case Configuration.StorageLocationSource.UserAppdata:
					return SetupPage.Plain("999d7db9c2", language);
				case Configuration.StorageLocationSource.AutomaticAppDataFallback:
					return SetupPage.Plain("74a9192f82", language);
				default:
					return SetupPage.Plain("e22bb5c6da", language);
			}
		}

		/// <summary>A row's text with its slots filled and its run markers gone (a value that stands in another text's slot, a dialog's text).</summary>
		internal static string Plain(string key, string language, params string[] args)
		{
			return TextRuns.Unescape(TextRuns.StripMarkers(SetupPage.Filled(key, language, args)));
		}

		/// <summary>
		/// The Debug mode summary (S26, S27): On or Off with the logs' count and size (the count's singular twin for one log), Off with no logs, or
		/// On with none written yet; the value is drawn red when debug mode is on and in the line's own ink when it is off
		/// </summary>
		internal void ShowDebugMode(bool on, int logs, long bytes)
		{
			string size = SetupPage.SizeText(bytes, this.Canvas.Language);
			string count = logs.ToString(CultureInfo.GetCultureInfo(this.Canvas.Language));
			string text = logs <= 0 ? this.Row(on ? OnNoLogsRow : OffNoLogsRow)
				: this.Row(on ? (logs == 1 ? OnOneRow : OnRow) : (logs == 1 ? OffOneRow : OffRow), count, size);
			if (this.Built.Elements.TryGetValue(DebugSummary, out Element summary) && summary is LabelElement label)
			{
				label.RunInks = new Dictionary<string, Token> { [DebugValueRun] = on ? Token.SetupDiagMetaDbgOnText : Token.SetupDiagMetaText };
			}

			this.Canvas.SetNodeRunText(DebugSummary, SetupPage.DrawnRuns(text));
		}

		// The slot rows number their run after their two values ("{2}On ({0} logs, {1}){/2}"), the drawn text's run is its first (the record's
		// markers): the markers take the drawn numbers, as SlotFill gives them to a sample text, so the run finds its element and its ink
		private static string DrawnRuns(string text)
		{
			ElementData node = SetupPage.Data.View("page").Elements.First(e => e.Name == DebugSummary);
			foreach (KeyValuePair<int, int> marker in node.Text.Markers)
			{
				text = text.Replace("{" + marker.Key + "}", "{" + marker.Value + "}").Replace("{/" + marker.Key + "}", "{/" + marker.Value + "}");
			}

			return text;
		}

		/// <summary>The storage place in "Storage: {0}" (S25): the default place is just "Default" here, the Files and logs window names its folder.</summary>
		internal void ShowStorage(Configuration.StorageLocationSource source)
		{
			this.SetStorage(source == Configuration.StorageLocationSource.DefaultAppData
				? TextAlternates.Text(new TextAlternate { Locale = DefaultStorageLocale }, this.Canvas.Language, string.Empty)
				: SetupPage.StorageText(source, this.Canvas.Language));
		}

		/// <summary>A settings-search hit (S11, C11): the setting's element takes the keyboard focus.</summary>
		internal void FocusSearchHit(string element)
		{
			if (this.Built.Elements.TryGetValue(element, out Element hit))
			{
				this.Canvas.FocusElement(hit);
			}
		}

		private partial void Bound()
		{
			string language = this.Canvas.Language;
			this.Quietly(() => this._languageDropDown.SetItems(SetupPage.LanguageNames.Select(name => new DropDownItem(name))));
			// A language chosen builds every page again: an arrow on the closed list opens it, so the keyboard steps through the languages
			// before one is chosen (DropDownElement.ArrowOpensList)
			this._languageDropDown.ArrowOpensList = true;
			// The list and the three bars, named for a screen reader by the labels beside them (README 6), not by the item they show
			this._languageDropDown.ScreenReaderName = SetupPage.Plain("89b86ab0e6", language);
			this._themeSegmented.ScreenReaderName = SetupPage.Plain("a797e30923", language);
			this._captionBarSegmented.ScreenReaderName = SetupPage.Plain("2a4f1f70eb", language);
			this._animationSegmented.ScreenReaderName = SetupPage.Plain("62afd21e88", language);
			this._importConfigurationButton = this.Find<ButtonElement>(ImportConfigurationButton);
			ViewData part = ProfilesPage.Data.View(ProfilesNames.Views.PartImportMenu);
			this._importConfigurationButton.MenuItems = ImportMenuRows.Select(key => part.Elements.First(e => e.Key == key))
				.Select(row => row.Text != null ? row : row.Descendants().First(d => d.Text != null))
				.Select(text => TextRuns.StripMarkers(this._given(text, language)))
				.ToArray();
			// 06's rows, but 07's own menu width (00 section 3: min-width 176 px under "Import configuration…")
			this._importConfigurationButton.MenuWidth = 176f;
			this._importConfigurationButton.MenuChosen += (sender, index) => this.Raise(() => this.ImportConfigurationChosen?.Invoke(index));
		}
	}
}
