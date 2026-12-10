namespace EveOPreview.View
{
	/// <summary>
	/// The Profiles page's messages after an action (06 B54): -approved rows the view shows in the drawn dialog style (README section 6;
	/// ids 06-7a to 06-14). Each says what its arguments are
	/// </summary>
	public enum ProfilesMessage
	{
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
	}
}
