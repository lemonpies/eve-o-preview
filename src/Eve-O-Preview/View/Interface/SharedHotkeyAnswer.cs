namespace EveOPreview.View
{
	/// <summary>The player's answer when a character gets a hotkey another character has, and the two are not known to be on one account</summary>
	public enum SharedHotkeyAnswer
	{
		/// <summary>Nothing changes</summary>
		Cancel,

		/// <summary>The characters share the hotkey</summary>
		SameAccount,

		/// <summary>The hotkey goes to this character alone</summary>
		Steal,
	}
}
