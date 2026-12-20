using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard's Step 7's own rules (the hand half of page_code_gen.py's SetupWizardDonePage, README 9.15): the summary's values from
	/// the settings in the drawn rows and their twins (W29, W30: at most two lines of groups, then "+ {0} more ({1} groups total)", measured
	/// in the language at the window's width; "None" with no group), and the storage card's state by where the settings are kept (W32, W33:
	/// 07-setup-wizard-states excerpt-1 to 3, their header, lines, box look and hint)
	/// </summary>
	internal sealed partial class SetupWizardDonePage
	{
		private const string LanguageThemeValue = "sum-v#0";
		private const string GroupsValue = "sum-v#1";
		private const string SwitchingValue = "sum-v:d7fa7abdbd";
		private const string PreviewsValue = "sum-v:11bcea6bb5";
		private const string LoginValue = "sum-v:c3e90d5cc6";
		private const string IntelValue = "sum-v:7c8536d51a";

		// "{0} · {1}", the drawn joint of two values (78edd11d8a); None (6eef664840); "+ {0} more ({1} groups total)" (c10e72a394)
		private const string PairRow = "78edd11d8a";
		private const string NoneRow = "6eef664840";
		private const string MoreRow = "c10e72a394";

		// The theme names in AppTheme's order: Dark, Light, Follow Windows
		private static readonly string[] ThemeRows = { "ae1ef01432", "a36ef8aba2", "3b8e54a628" };

		// A group's line by its count (many, one) and keys (both, forward only, backward only, none): b5f99fafef and its seven twins
		private static readonly string[,] GroupRows =
		{
			{ "b5f99fafef", "f102790861", "a606ac9e42", "aef8b4c936" },
			{ "10153f37f4", "5affb26868", "d93f67d182", "1eb2417527" },
		};

		// Switching's line: minimize on/off by prewarm on/off (d7fa7abdbd and its three twins)
		private static readonly string[,] SwitchingRows = { { "e2f2b1d91f", "580e5581d8" }, { "9a5bab6fbe", "d7fa7abdbd" } };

		// Previews' line: snap on/off by active client on/off (11bcea6bb5 and its three twins)
		private static readonly string[,] PreviewsRows = { { "11bcea6bb5", "0cdd68cbdb" }, { "d1e7377572", "c1d1f5f488" } };

		// Login screens' line: keep on/off by tell apart on/off (c3e90d5cc6 and its three twins)
		private static readonly string[,] LoginRows = { { "c3e90d5cc6", "3ed2a52967" }, { "441248e95e", "7decd6ee7c" } };

		// Intel & Dotlan's line with Dotlan on (7c8536d51a) or off (2940cb10fc); each mode's name in IntelMode's order (Off, On, Hotkey only)
		private const string IntelRow = "7c8536d51a";
		private const string IntelDotlanOffRow = "2940cb10fc";
		private static readonly string[] ModeRows = { "e3de5ab0ca", "e0049a6651", "95da874226" };

		// The storage card's drawn lines and hint (the default, AppData) and each state's (excerpt-1 to 3)
		private const string CardHeader = "chdr#2";
		private const string CardTitle = "ct:5777a433a7";
		private const string FirstLine = "wiz-hint-txt:fb394f624e";
		private const string SecondLine = "wiz-hint-txt:c966578c5b";
		private const string Hint = "hint.ind16:4d97d6e6c6";
		private const string Card = "card.grow";
		private const string StatesRecord = "07-setup-wizard-states";

		private static LayoutData _states;

		private readonly Dictionary<StorageLocationSource, (Element Meta, Element Hint)> _stateParts = new Dictionary<StorageLocationSource, (Element Meta, Element Hint)>();

		// The portable box's look as its step draws it (wizard-8: unticked), put back where the box is not locked
		private (bool Checked, bool Disabled, Token? Back, Token? Border, Token? Tick)? _drawnLook;

		/// <summary>The storage state shown (W33).</summary>
		internal StorageLocationSource StorageShown { get; private set; } = StorageLocationSource.DefaultAppData;

		/// <summary>The summary's values in the canvas's language, the Intel and Dotlan buttons' modes as their cards' bars show them.</summary>
		internal void ShowSummary(WizardSummary summary, IntelMode intelMode, IntelMode dotlanMode)
		{
			string language = this.Canvas.Language;
			int index = SetupPage.Languages.ToList().FindIndex(code => string.Equals(code, summary.Language, StringComparison.OrdinalIgnoreCase));
			string name = index >= 0 ? SetupPage.LanguageNames[index] : summary.Language ?? string.Empty;
			this.Canvas.SetNodeText(LanguageThemeValue, this.Pair(name, SetupPage.Plain(ThemeRows[Math.Max(0, Math.Min(2, (int)summary.Theme))], language)));
			this.ShowGroups(summary.Groups);
			this.Canvas.SetNodeText(SwitchingValue, SetupPage.Plain(SwitchingRows[summary.MinimizeInactive ? 0 : 1, summary.Prewarm ? 0 : 1], language));
			CultureInfo culture = CultureInfo.GetCultureInfo(language);
			this.Canvas.SetNodeText(PreviewsValue, SetupPage.Plain(PreviewsRows[summary.SnapToGrid ? 0 : 1, summary.ActiveClient ? 0 : 1], language,
				summary.PreviewSize.Width.ToString(culture), summary.PreviewSize.Height.ToString(culture), summary.OpacityPercent.ToString(culture)));
			this.Canvas.SetNodeText(LoginValue, SetupPage.Plain(LoginRows[summary.KeepCharacter ? 0 : 1, summary.TellApart ? 0 : 1], language));
			string intel = SetupPage.Plain(ModeRows[(int)intelMode], language);
			this.Canvas.SetNodeText(IntelValue, dotlanMode == IntelMode.Off
				? SetupPage.Plain(IntelDotlanOffRow, language, intel)
				: SetupPage.Plain(IntelRow, language, intel, SetupPage.Plain(ModeRows[(int)dotlanMode], language),
					SetupPage.Plain(IntelPage.PageRows[IntelPage.IndexOfPage(summary.DotlanPage)], language)));
		}

		/// <summary>
		/// The storage card as the place the settings are kept says (W33): the default AppData as drawn; portable mode active with the box
		/// ticked and locked; --userappdata or the automatic AppData fallback with the box greyed, each with its header, lines and hint
		/// </summary>
		internal void ShowStorage(StorageLocationSource source, string folder)
		{
			string excerpt = source == StorageLocationSource.ApplicationDirectory ? "excerpt-1"
				: source == StorageLocationSource.UserAppdata ? "excerpt-2"
				: source == StorageLocationSource.AutomaticAppDataFallback ? "excerpt-3"
				: null;
			this.StorageShown = excerpt == null ? StorageLocationSource.DefaultAppData : source;
			foreach ((Element meta, Element hint) in this._stateParts.Values)
			{
				meta.Visible = false;
				hint.Visible = false;
			}

			this.Built.Elements[Hint].Visible = excerpt == null;
			if (excerpt == null)
			{
				this.Canvas.SetNodeRunText(FirstLine, SetupPage.Filled("fb394f624e", this.Canvas.Language));
				this.Canvas.SetNodeRunText(SecondLine, SetupPage.Filled("c966578c5b", this.Canvas.Language));
				this.Quietly(() => this._portableCheckBox.Enabled = true);
				this._portableCheckBox.DrawnLook = this._drawnLook;
				this.Canvas.LayOut();
				return;
			}

			ViewData view = (SetupWizardDonePage._states ??= LayoutData.Load(StatesRecord)).View(excerpt);
			if (!this._stateParts.TryGetValue(source, out (Element Meta, Element Hint) parts))
			{
				ElementData meta = view.Elements.First(e => e.Name.StartsWith("chdr-meta:", StringComparison.Ordinal));
				ElementData hint = view.Elements.First(e => e.Name.StartsWith("hint", StringComparison.Ordinal));
				parts = (PageFromData.Attach(this.Canvas, this.Built, meta, CardHeader, CardTitle), PageFromData.Attach(this.Canvas, this.Built, hint, Card, Hint));
				this._stateParts[source] = parts;
			}

			parts.Meta.Visible = true;
			parts.Hint.Visible = true;
			string[] lines = view.Elements.Where(e => e.Name.StartsWith("body-copy:", StringComparison.Ordinal)).Select(e => e.Text.Key).ToArray();
			this.Canvas.SetNodeRunText(FirstLine, SetupPage.Filled(lines[0], this.Canvas.Language, folder ?? string.Empty));
			this.Canvas.SetNodeRunText(SecondLine, SetupPage.Filled(lines[1], this.Canvas.Language));
			// portable mode active: the box ticked in its own look, locked (Bound puts a change back); the other two greyed and unticked
			bool locked = source == StorageLocationSource.ApplicationDirectory;
			if (!locked)
			{
				PageFromData.TakeDisabledLook(this._portableCheckBox, view.Elements.First(e => e.Kind == nameof(ElementKind.CheckBox)));
			}

			this._portableCheckBox.DrawnLook = locked ? SetupWizardDonePage.TickedLook(view) : this._drawnLook;

			this.Quietly(() =>
			{
				this._portableCheckBox.Checked = locked;
				this._portableCheckBox.Enabled = locked;
			});
			this.Canvas.LayOut();
		}

		/// <summary>Whether the portable box shows a choice the player can make (the default AppData), not the place the settings are locked to.</summary>
		internal bool PortableChoosable => this.StorageShown == StorageLocationSource.DefaultAppData;

		/// <summary>The portable box's value, shown without raising PortableChanged (the choice kept while the wizard is open).</summary>
		internal void ShowPortable(bool wanted)
		{
			if (this.PortableChoosable)
			{
				this.Quietly(() => this._portableCheckBox.Checked = wanted);
			}
		}

		// The groups' line (W30, UW6): "None" with none, else as many groups as two lines hold at the window's width in the language, then
		// "+ {0} more ({1} groups total)" for the rest, every value joined by the drawn "{0} · {1}"
		private void ShowGroups(IReadOnlyList<WizardSummaryGroup> groups)
		{
			string language = this.Canvas.Language;
			if (groups.Count == 0)
			{
				this.Canvas.SetNodeText(GroupsValue, SetupPage.Plain(NoneRow, language));
				return;
			}

			List<string> lines = groups.Select(g => this.GroupText(g)).ToList();
			CultureInfo culture = CultureInfo.GetCultureInfo(language);
			for (int shown = lines.Count; shown >= 1; shown--)
			{
				string text = lines.Take(shown).Aggregate(this.Pair);
				if (shown < lines.Count)
				{
					text = this.Pair(text, SetupPage.Plain(MoreRow, language, (lines.Count - shown).ToString(culture), lines.Count.ToString(culture)));
				}

				this.Canvas.SetNodeText(GroupsValue, text);
				this.Canvas.FlushLayout();
				if (shown == 1 || (this.Built.Elements[GroupsValue].LayoutLines?.Count ?? 1) <= 2)
				{
					return;
				}
			}
		}

		private string GroupText(WizardSummaryGroup group)
		{
			string language = this.Canvas.Language;
			int keys = group.Forward != null ? (group.Backward != null ? 0 : 1) : (group.Backward != null ? 2 : 3);
			string row = GroupRows[group.Members == 1 ? 1 : 0, keys];
			string count = group.Members.ToString(CultureInfo.GetCultureInfo(language));
			switch (keys)
			{
				case 0:
					return SetupPage.Plain(row, language, group.Name, count, group.Forward, group.Backward);
				case 1:
					return SetupPage.Plain(row, language, group.Name, count, group.Forward);
				case 2:
					return SetupPage.Plain(row, language, group.Name, count, group.Backward);
				default:
					return SetupPage.Plain(row, language, group.Name, count);
			}
		}

		private string Pair(string first, string second) => SetupPage.Plain(PairRow, this.Canvas.Language, first, second);

		// The ticked look a state draws the portable box in: its ticked part's fill, border and tick (excerpt-1's .ck.lock .g.on, greyed)
		private static (bool Checked, bool Disabled, Token? Back, Token? Border, Token? Tick) TickedLook(ViewData view)
		{
			ElementData box = view.Elements.First(e => e.Kind == nameof(ElementKind.CheckBox));
			ElementData tick = box.Descendants().First(d => d.DrawnBy == box.Name && d.State == nameof(ElementStates.Checked));
			Token? Of(string channel) => tick.Tokens.TryGetValue(channel, out string name) && Enum.TryParse(name, out Token token) ? token : (Token?)null;
			return (true, false, Of("fill"), Of("border"), Of("text"));
		}

		private partial void Bound()
		{
			// The summary and the storage card are filled as the step shows (ShowSummary, ShowStorage); the locked box of portable mode active
			// stays ticked whatever is clicked
			this._drawnLook = this._portableCheckBox.DrawnLook;
			this._portableCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this.StorageShown == StorageLocationSource.ApplicationDirectory && !this._portableCheckBox.Checked)
				{
					this.Quietly(() => this._portableCheckBox.Checked = true);
				}
			};
		}
	}
}
