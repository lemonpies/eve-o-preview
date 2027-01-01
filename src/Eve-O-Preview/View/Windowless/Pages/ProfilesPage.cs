using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// A profile as the 06 Profiles page shows it: its name, whether it is the active one, its colour square, its hotkey and whether that
	/// hotkey failed to register.
	/// </summary>
	internal sealed class ProfileEntry
	{
		internal ProfileEntry(string name, bool active, string iconId, Keys hotkey, bool hotkeyRefused = false)
		{
			this.Name = name ?? throw new ArgumentNullException(nameof(name));
			this.Active = active;
			this.IconId = iconId;
			this.Hotkey = hotkey;
			this.HotkeyRefused = hotkeyRefused;
		}

		internal string Name { get; }

		internal bool Active { get; }

		/// <summary>The saved icon id: a named colour (one of the six, or an old icon's: Palette.SwatchOf) or a picked "#RRGGBB" (Palette.CustomColorOf).</summary>
		internal string IconId { get; }

		internal Keys Hotkey { get; }

		/// <summary>The hotkey failed to register (06 BM5/LM6): the key box takes the refused look.</summary>
		internal bool HotkeyRefused { get; }
	}

	/// <summary>
	/// The 06 Profiles page's own rules (the hand half of page_code_gen.py's ProfilesPage, README 9.15): the list's rows from the profiles (the
	/// active one in the row variant that draws the Active badge, each row's colour square and hotkey), and the settings block following the
	/// selection: its title names the selected profile, the Active pill shows while it is the active one, the colour tile and the key box hold its
	/// values; with nothing selected the title is "Profile settings" (the SettingsTitle row), the boxes are disabled and empty, and Activate and
	/// Delete are disabled, as they are for the active profile (06 draws them disabled with the active profile selected)
	/// </summary>
	internal sealed partial class ProfilesPage
	{
		// The Active pill beside the settings block's title (the row's own badge is its variant's part)
		private const string ActivePillName = "sbadge.active:bc070aeb14#1";

		// The six named colours, by the saved id each stands for: the ids older profiles hold, and the ones an import
		// without a colour of its own takes in turn
		private static readonly string[] ColourIds = { "Mint", "Sky", "Amber", "Grey", "Red", "Purple" };

		private readonly Dictionary<string, ProfileEntry> _entries = new Dictionary<string, ProfileEntry>(StringComparer.Ordinal);
		private Element _activePill;

		/// <summary>The profiles the list shows, in its order; null until the page is given them (it shows its drawn sample until then: the pictures).</summary>
		internal IReadOnlyList<ProfileEntry> Entries { get; private set; }

		/// <summary>The profile selected in the list, or null.</summary>
		internal ProfileEntry Selected => this.Profiles.SelectedKey != null && this._entries.TryGetValue(this.Profiles.SelectedKey, out ProfileEntry entry) ? entry : null;

		/// <summary>
		/// The profiles in the list's order: each row in its variant (the active profile's draws the Active badge), its name, its hotkey or the
		/// drawn "No hotkey set", its colour square; the selection stays on its profile where it is still there (BM8). The Backup &amp; reset
		/// block names the active profile
		/// </summary>
		internal void SetProfiles(IReadOnlyList<ProfileEntry> entries)
		{
			this.Entries = entries.ToList();
			this._entries.Clear();
			foreach (ProfileEntry entry in this.Entries)
			{
				this._entries[entry.Name] = entry;
			}

			string noHotkey = this._texts(this.View.Elements.First(e => e.Key == ProfilesRow.Part(ProfilesRow.Plain, "pmain/psub")), this.Canvas.Language);
			this.SetProfilesRows(this.Entries.Select(entry => new ProfilesRow(entry.Name, entry.Active ? ProfilesRow.Sel : ProfilesRow.Plain)
			{
				Pname = entry.Name,
				Psub = entry.Hotkey != Keys.None ? HotkeyDisplay.Format(entry.Hotkey) : noHotkey,
				Pico = Palette.SwatchOf(entry.IconId),
			}));
			this.ShowPickedColours();
			this.Canvas.SetRowCount(ProfilesNames.Elements.Plist, this.Entries.Count);
			string active = this.Entries.FirstOrDefault(e => e.Active)?.Name ?? string.Empty;
			this.SetActiveName(active);
			this.SetExportName(active);
			this.SetResetName(active);
			this.ShowSelection();
		}

		/// <summary>Selects a profile's row (null: none) without raising the page's Actions; the settings block follows.</summary>
		internal void SelectProfile(string name)
		{
			this.Quietly(() => this.Profiles.SelectedKey = name);
			this.ShowSelection();
		}

		/// <summary>The Duplicate Profile dialog with the copy's name selected in its box, as 04's Duplicate dialog opens: Enter takes it, typing replaces it.</summary>
		internal static DialogFromData DuplicateDialog(string language, string copyName)
		{
			DialogFromData made = ProfilesPage.DuplicateProfileDialog(language, copyName);
			made.Field.Box.SelectAll();
			return made;
		}

		/// <summary>
		/// A settings-search hit on the page (06 B46) takes the keyboard focus: the element of the key. Delete is greyed for the active profile,
		/// so its hit then focuses the list, where another profile is picked
		/// </summary>
		internal void FocusSearchHit(string element)
		{
			if (this.Built.Elements.TryGetValue(element, out Element hit))
			{
				this.Canvas.FocusElement(hit.IsLive ? hit : this.Built.Elements[ProfilesNames.Elements.Plist]);
			}
		}

		/// <summary>The Profile hotkey box, or the Profile color tile, takes the keyboard focus (a search hit on one of the card's two settings).</summary>
		internal void FocusSearchHit(bool hotkey)
		{
			Element hit = hotkey ? this._hotkeyKeyBox : this._colorColorTile;
			hit.Canvas?.FocusElement(hit);
		}

		/// <summary>
		/// The icon an imported profile takes: its own where it names a colour (a picked "#RRGGBB", one of the six, or an old icon's: Palette.SwatchOf);
		/// where it names none (no icon, the default icon, or one no colour stands for), the first of the six colours that the fewest of the used
		/// icons show (the profiles there and those imported before it): each profile of an import its own colour, cycling only once all six are shown
		/// </summary>
		internal static string ImportedIcon(string iconId, IEnumerable<string> usedIconIds)
		{
			if (Palette.CustomColorOf(iconId).HasValue
				|| (!string.IsNullOrEmpty(iconId) && !string.Equals(iconId, AppIcon.DEFAULT_NAME, StringComparison.OrdinalIgnoreCase) && Palette.HasSwatch(iconId)))
			{
				return iconId;
			}

			List<Token> shown = (usedIconIds ?? Array.Empty<string>()).Select(Palette.SwatchOf).ToList();
			// OrderBy keeps the list's order among colours shown as often
			return ProfilesPage.ColourIds.OrderBy(id => shown.Count(token => token == Palette.SwatchOf(id))).First();
		}

		/// <summary>Whether a saved icon id is a colour: one of the six, or a picked "#RRGGBB" (a pick saves it: AppIcon keeps it as the profile's icon).</summary>
		internal static bool IsColourId(string iconId)
		{
			return Array.IndexOf(ProfilesPage.ColourIds, iconId) >= 0 || Palette.CustomColorOf(iconId).HasValue;
		}

		/// <summary>
		/// An approved row of the page's dialogs and messages in a language (Windowless.t.&lt;key&gt;, approved-texts.md), its slots filled; English's
		/// row stands in where the language's is missing or its slots are wrong (LocalizationExtensions.Format)
		/// </summary>
		internal static string Row(string key, string language, params string[] args)
		{
			string english = TextAlternates.Text(new TextAlternate { Key = key, Locale = "Windowless.t." + key }, LayoutPass.English, string.Empty);
			string text = TextAlternates.Text(new TextAlternate { Key = key, Locale = "Windowless.t." + key }, language, english);
			return args.Length == 0 ? text : LocalizationExtensions.Format(text, english, args.Cast<object>().ToArray());
		}

		/// <summary>An approved row in a language, its slots filled and its markers gone (the pages' and windows' own Row).</summary>
		internal static string PlainRow(string key, string language, params string[] args)
		{
			return TextRuns.StripMarkers(ProfilesPage.Row(key, language, args));
		}

		private partial void Bound()
		{
			this._activePill = this.Find<Element>(ActivePillName);
			this._profilesListBox.SelectionChanged += (sender, e) => this.ShowSelection();
			// Named for a screen reader by the labels beside them (README 6): the list by its card's title, the colour tile and the key box by
			// their rows' labels
			this._profilesListBox.ScreenReaderName = ProfilesPage.Row("0c2a930099", this.Canvas.Language);
			this._colorColorTile.ScreenReaderName = ProfilesPage.Row("d81c124ef1", this.Canvas.Language);
			this._hotkeyKeyBox.ScreenReaderName = ProfilesPage.Row("11e7468be9", this.Canvas.Language);
		}

		// A picked colour ("#RRGGBB") on its profile's colour square in the list: the row's swatch draws it in place of the token's colour
		private void ShowPickedColours()
		{
			foreach (ProfileEntry entry in this.Entries)
			{
				if (Palette.CustomColorOf(entry.IconId) is Color picked
					&& this.Profiles.RowOf(entry.Name) is TemplateRowElement row
					&& row.Part(ProfilesRow.Part(entry.Active ? ProfilesRow.Sel : ProfilesRow.Plain, "pico")) is SwatchElement swatch)
				{
					swatch.Custom = picked;
				}
			}
		}

		// The settings block and the buttons that act on the selection, from the selected profile, once the page was given its profiles (the
		// sample feed of the pictures gives rows only: the page stays as drawn)
		private void ShowSelection()
		{
			if (this.Entries == null)
			{
				return;
			}

			ProfileEntry selected = this.Selected;
			bool none = selected == null;
			this.SettingsTitle = none ? SettingsTitleState.NoneSelected : SettingsTitleState.Drawn;
			if (!none)
			{
				this.SetSettingsName(selected.Name);
			}

			this._activePill.Visible = selected?.Active ?? false;
			// As the old page had them (06 B3, B26, B28-B30: same): the selection's acts off with nothing selected, Activate and Delete off
			// for the active profile (the last profile is always the active one)
			this._activateButton.Enabled = !none && !selected.Active;
			this._duplicateButton.Enabled = !none;
			this._renameButton.Enabled = !none;
			this._deleteButton.Enabled = !none && !selected.Active;
			this._colorColorTile.Enabled = !none;
			this._hotkeyKeyBox.Enabled = !none;
			this.Quietly(() =>
			{
				this._hotkeyKeyBox.Hotkey = none ? Keys.None : selected.Hotkey;
			});
			this._colorColorTile.Color = none ? Color.Empty : Palette.ProfileColorOf(selected.IconId);
			this._hotkeyKeyBox.Refused = !none && selected.HotkeyRefused;
		}
	}
}
