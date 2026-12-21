using System;
using System.Collections.Generic;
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

		/// <summary>The saved icon id (its colour square: Palette.SwatchOf).</summary>
		internal string IconId { get; }

		internal Keys Hotkey { get; }

		/// <summary>The hotkey failed to register (06 BM5/LM6): the key box takes the refused look.</summary>
		internal bool HotkeyRefused { get; }
	}

	/// <summary>
	/// The 06 Profiles page's own rules (the hand half of page_code_gen.py's ProfilesPage, README 9.15): the list's rows from the profiles (the
	/// active one in the row variant that draws the Active badge, each row's colour square and hotkey), and the settings block following the
	/// selection: its title names the selected profile, the Active pill shows while it is the active one, the icon box and the key box hold its
	/// values; with nothing selected the title is "Profile settings" (the SettingsTitle row), the boxes are disabled and empty, and Activate and
	/// Delete are disabled, as they are for the active profile (06 draws them disabled with the active profile selected)
	/// </summary>
	internal sealed partial class ProfilesPage
	{
		// The Active pill beside the settings block's title (the row's own badge is its variant's part)
		private const string ActivePillName = "sbadge.active:bc070aeb14#1";

		// The six colours in the Profile icon list's order (Palette.ProfileColours), by the saved id each stands for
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

		/// <summary>A settings-search hit on the card (06 B46): the Profile hotkey box, or the Profile icon list, takes the keyboard focus.</summary>
		internal void FocusSearchHit(bool hotkey)
		{
			Element hit = hotkey ? this._hotkeyKeyBox : this._iconDropDown;
			hit.Canvas?.FocusElement(hit);
		}

		/// <summary>The saved icon id of a Profile icon list row (its index in Palette.ProfileColours), or null for none.</summary>
		internal static string IconIdAt(int index)
		{
			return index >= 0 && index < ProfilesPage.ColourIds.Length ? ProfilesPage.ColourIds[index] : null;
		}

		/// <summary>
		/// The icon an imported profile takes: its own where it names a colour (one of the six, or an old icon's: Palette.SwatchOf); where it
		/// names none (no icon, the default icon, or one no colour stands for), the list's first colour that the fewest of the used icons show
		/// (the profiles there and those imported before it): each profile of an import its own colour, cycling only once all six are shown
		/// </summary>
		internal static string ImportedIcon(string iconId, IEnumerable<string> usedIconIds)
		{
			if (!string.IsNullOrEmpty(iconId) && !string.Equals(iconId, AppIcon.DEFAULT_NAME, StringComparison.OrdinalIgnoreCase) && Palette.HasSwatch(iconId))
			{
				return iconId;
			}

			List<Token> shown = (usedIconIds ?? Array.Empty<string>()).Select(Palette.SwatchOf).ToList();
			// OrderBy keeps the list's order among colours shown as often
			return ProfilesPage.ColourIds.OrderBy(id => shown.Count(token => token == Palette.SwatchOf(id))).First();
		}

		/// <summary>Whether a saved icon id is one of the Profile icon list's six colours (a pick saves it: AppIcon keeps it as the profile's icon).</summary>
		internal static bool IsColourId(string iconId)
		{
			return Array.IndexOf(ProfilesPage.ColourIds, iconId) >= 0;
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

		/// <summary>The Profile icon list's row of a saved icon id (by its colour square, Palette.SwatchOf).</summary>
		internal static int IndexOfIcon(string iconId)
		{
			return Palette.ProfileColours.ToList().IndexOf(Palette.SwatchOf(iconId));
		}

		private partial void Bound()
		{
			this._activePill = this.Find<Element>(ActivePillName);
			// The Profile icon list: the six colours with their names in the canvas's language, the entries of the list its part view draws
			// open (part-profile-icon-list's dd-list, README 5; drift D14: the page's cmb node records none)
			ElementData list = ProfilesPage.Data.View(ProfilesNames.Views.PartProfileIconList).Elements.First(e => e.Key == ProfilesNames.Elements.DdList);
			IReadOnlyList<(string Value, string Text)> entries = ListEntries.Of(list, this.Canvas.Language);
			this.Quietly(() => this._iconDropDown.SetItems(entries.Select((entry, index) => new DropDownItem(entry.Text, Palette.ProfileColours[index]))));
			this._profilesListBox.SelectionChanged += (sender, e) => this.ShowSelection();
			// Named for a screen reader by the labels beside them (README 6): the list by its card's title, the icon list and the key box by
			// their rows' labels
			this._profilesListBox.ScreenReaderName = ProfilesPage.Row("0c2a930099", this.Canvas.Language);
			this._iconDropDown.ScreenReaderName = ProfilesPage.Row("abf9613f23", this.Canvas.Language);
			this._hotkeyKeyBox.ScreenReaderName = ProfilesPage.Row("11e7468be9", this.Canvas.Language);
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
			this._iconDropDown.Enabled = !none;
			this._hotkeyKeyBox.Enabled = !none;
			this.Quietly(() =>
			{
				this._iconDropDown.SelectedIndex = none ? -1 : ProfilesPage.IndexOfIcon(selected.IconId);
				this._hotkeyKeyBox.Hotkey = none ? Keys.None : selected.Hotkey;
			});
			this._hotkeyKeyBox.Refused = !none && selected.HotkeyRefused;
		}
	}
}
