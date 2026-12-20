using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 07 Setup page's own rules (the hand half of page_code_gen.py's SetupPage, README 9.15): the three open lists' rows (S12, S22, S23),
	/// the update row's five lines and its button (S16-S20), the Debug mode summary's states (S26, S27) and the Import configuration… menu,
	/// which holds 06's Import… menu rows and runs 06's import (S8)
	/// </summary>
	internal sealed partial class SetupPage
	{
		/// <summary>The update row's line, the summary line and the button whose text and look follow the update state.</summary>
		internal const string UpdateLine = "hint:81f59da96d";
		internal const string DebugSummary = "span:adf038a9bb";
		internal const string ImportConfigurationButton = "btn:1af6f981ee";
		internal const string LanguageList = "cmb@89b86ab0e6";

		// The update row's lines (07-setup-page-row-states excerpt-1 to -4) and the button's newer-version text (S19)
		private const string NotCheckedRow = "81f59da96d";
		private const string CheckingRow = "a3ec582151";
		private const string NewestRow = "011b7c4692";
		private const string NewerRow = "be9c7516fd";
		private const string NoAnswerRow = "89654f67a3";
		private const string CheckNowRow = "2ce5dd0d6f";
		private const string OpenDownloadRow = "fd02659d03";

		// The Debug mode summary's rows, each with its singular twin where it counts logs (S26, S27)
		private const string OnRow = "adf038a9bb";
		private const string OnOneRow = "1a8cd972ee";
		private const string OffRow = "f643f46abd";
		private const string OffOneRow = "79156fd145";
		private const string OffNoLogsRow = "d5d0c6e76b";
		private const string OnNoLogsRow = "21b71eb850";

		// The size texts (S26): "{0} KB" below a megabyte, whole numbers; "{0} MB" from there, one decimal
		internal const string KilobytesRow = "49102c787f";
		internal const string MegabytesRow = "b53a89825f";

		// 06's Import… menu rows (part-import-menu): Import from config file, Import automatically (S8)
		private static readonly string[] ImportMenuRows = { "dd-item.no-chk:878cee4006", "dd-item.no-chk:1607416b55" };

		/// <summary>The Language list's languages, in the drawn order (00:3248-3255, then the four the list adds after them).</summary>
		internal static readonly IReadOnlyList<string> Languages = new[] { "en-US", "de-DE", "ru-RU", "zh-CN", "fr-FR", "es-ES", "pl-PL", "nl-NL", "sv-SE", "da-DK", "fi-FI", "nb-NO" };

		/// <summary>Each language in its own name, the same in every language (00:3248-3255 draws the first eight).</summary>
		internal static readonly IReadOnlyList<string> LanguageNames = new[] { "English", "Deutsch", "Русский", "中文（简体）", "Français", "Español", "Polski", "Nederlands", "Svenska", "Dansk", "Suomi", "Norsk" };

		/// <summary>The Caption bar style list's rows in the drawn order (00:3267-3269): Windows default, Always shown, Always hidden.</summary>
		internal static readonly IReadOnlyList<string> CaptionRows = new[] { "8b0b8f5d1a", "c20adab9be", "fbe3492329" };

		/// <summary>The Animation style list's rows in the drawn order (00:3280-3282).</summary>
		internal static readonly IReadOnlyList<string> AnimationRows = new[] { "f584853fda", "1331a5dcde", "8b0b8f5d1a" };

		/// <summary>The style each Animation style row stands for, in the list's order.</summary>
		internal static readonly IReadOnlyList<ViewAnimationStyle> AnimationStyles = new[] { ViewAnimationStyle.NoAnimationEve, ViewAnimationStyle.NoAnimationGlobal, ViewAnimationStyle.OriginalAnimation };

		private static readonly Regex Placeholder = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);

		private ButtonElement _importConfigurationButton;

		/// <summary>The update state the row shows now: while it is Newer the row's button is Open download page (S19), else Check now.</summary>
		internal UpdateStatusKind UpdateShown { get; private set; } = UpdateStatusKind.NotChecked;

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

		/// <summary>The storage place's name, a Step 7 header row: the value of "Storage: {0}" and "Location chosen by: {0}".</summary>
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
			return TextRuns.Unescape(Regex.Replace(SetupPage.Filled(key, language, args), @"\{/?\d+/?\}", string.Empty));
		}

		/// <summary>
		/// The update row as the state says (S16-S20): its drawn line (Not checked), Checking with the button greyed, Newest, Newer with the
		/// version's name and the primary Open download page in place of Check now, or No answer
		/// </summary>
		internal void ShowUpdateStatus(UpdateStatusKind kind, string name)
		{
			this.UpdateShown = kind;
			string row = kind == UpdateStatusKind.Checking ? CheckingRow
				: kind == UpdateStatusKind.Newest ? NewestRow
				: kind == UpdateStatusKind.Newer ? NewerRow
				: kind == UpdateStatusKind.NoAnswer ? NoAnswerRow
				: NotCheckedRow;
			this.Canvas.SetNodeRunText(UpdateLine, this.Row(row, name ?? string.Empty));
			bool newer = kind == UpdateStatusKind.Newer;
			this._checkNowButton.Text = TextRuns.Unescape(this.Row(newer ? OpenDownloadRow : CheckNowRow));
			this._checkNowButton.Style = newer ? ButtonStyle.Primary : ButtonStyle.Normal;
			this._checkNowButton.Enabled = kind != UpdateStatusKind.Checking;
			this.Canvas.LayOut();
		}

		/// <summary>
		/// The Debug mode summary (S26, S27): On or Off with the logs' count and size (the count's singular twin for one log), Off with no logs, or
		/// On with none written yet
		/// </summary>
		internal void ShowDebugMode(bool on, int logs, long bytes)
		{
			string size = SetupPage.SizeText(bytes, this.Canvas.Language);
			string count = logs.ToString(CultureInfo.GetCultureInfo(this.Canvas.Language));
			string text = logs <= 0 ? this.Row(on ? OnNoLogsRow : OffNoLogsRow)
				: this.Row(on ? (logs == 1 ? OnOneRow : OnRow) : (logs == 1 ? OffOneRow : OffRow), count, size);
			this.Canvas.SetNodeRunText(DebugSummary, text);
		}

		/// <summary>The storage place in "Storage: {0}" (S25).</summary>
		internal void ShowStorage(Configuration.StorageLocationSource source)
		{
			this.SetStorage(SetupPage.StorageText(source, this.Canvas.Language));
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
			this.Quietly(() =>
			{
				this._languageDropDown.SetItems(SetupPage.LanguageNames.Select(name => new DropDownItem(name)));
				this._captionBarStyleDropDown.SetItems(SetupPage.CaptionRows.Select(row => new DropDownItem(SetupPage.Plain(row, language))));
				this._animationStyleDropDown.SetItems(SetupPage.AnimationRows.Select(row => new DropDownItem(SetupPage.Plain(row, language))));
			});
			// A language chosen builds every page again: an arrow on the closed list opens it, so the keyboard steps through the languages
			// before one is chosen (DropDownElement.ArrowOpensList)
			this._languageDropDown.ArrowOpensList = true;
			// The lists and the Theme bar, named for a screen reader by the labels beside them (README 6), not by the item they show
			this._languageDropDown.ScreenReaderName = SetupPage.Plain("89b86ab0e6", language);
			this._themeSegmented.ScreenReaderName = SetupPage.Plain("a797e30923", language);
			this._captionBarStyleDropDown.ScreenReaderName = SetupPage.Plain("5011d81c03", language);
			this._animationStyleDropDown.ScreenReaderName = SetupPage.Plain("8e02b9835e", language);
			this._importConfigurationButton = this.Find<ButtonElement>(ImportConfigurationButton);
			ViewData part = ProfilesPage.Data.View(ProfilesNames.Views.PartImportMenu);
			this._importConfigurationButton.MenuItems = ImportMenuRows.Select(key => part.Elements.First(e => e.Key == key))
				.Select(row => row.Text != null ? row : row.Descendants().First(d => d.Text != null))
				.Select(text => Regex.Replace(this._given(text, language), @"\{/?\d+/?\}", string.Empty))
				.ToArray();
			this._importConfigurationButton.MenuChosen += (sender, index) => this.Raise(() => this.ImportConfigurationChosen?.Invoke(index));
		}
	}
}
