namespace EveOPreview.View
{
	/// <summary>
	/// The Profiles page's messages after an action (06 B54): -approved rows the view shows in the drawn dialog style (README section 6;
	/// ids 06-2 to 06-16). Each says what its arguments are
	/// </summary>
	public enum ProfilesMessage
	{
		/// <summary>06-2: one profile was imported and not activated ({0} the profile).</summary>
		Imported,

		/// <summary>06-3: several profiles were imported ({0} the count, {1} the profiles, comma-separated).</summary>
		ImportedSeveral,

		/// <summary>06-4: some imported profiles were not saved ({0} the profiles, comma-separated).</summary>
		ImportNotSaved,

		/// <summary>06-5c: the imported profile could not be saved (no arguments).</summary>
		ImportNothingSaved,

		/// <summary>06-7a: the active profile was saved to a file ({0} the profile, {1} the file).</summary>
		Exported,

		/// <summary>06-7b: the active profile could not be saved to the file ({0} the profile, {1} the file).</summary>
		NotExported,

		/// <summary>06-11: the active profile can't be deleted ({0} the profile).</summary>
		DeleteRefused,

		/// <summary>06-12: the switch to a profile failed ({0} the profile).</summary>
		NotActivated,

		/// <summary>06-13: the switch was not made, as the active profile's changes could not be saved first ({0} the profile asked for, {1} the active one).</summary>
		NotActivatedUnsaved,

		/// <summary>06-14: another profile's icon could not be written to its file ({0} the profile).</summary>
		IconNotSaved,

		/// <summary>06-15 (its first form): the key already switches to another profile ({0} the key, {1} that profile).</summary>
		HotkeySwitchesToProfile,

		/// <summary>
		/// 06-15b (its second form): a key a profile uses itself ({0} the key, {1} that profile, {2} the use's approved drawn name: its row
		/// key and that row's one argument, which the view fills in).
		/// </summary>
		HotkeyUsedInProfile,

		/// <summary>
		/// 06-16: profile hotkeys the newly active profile uses itself ({0} the profile; then, two by two, each key and the profile it
		/// switches to, which the view lists as "key (profile “name”)", comma-separated).
		/// </summary>
		HotkeysAlsoUsed,

		/// <summary>B25: a file chosen for import could not be read as a configuration file, no position known (no arguments).</summary>
		FileNotRead,

		/// <summary>B25: a file chosen for import could not be read as a configuration file ({0} the line of the error).</summary>
		FileNotReadAtLine,
	}
}
