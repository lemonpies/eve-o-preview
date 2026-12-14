namespace EveOPreview.View
{
	/// <summary>The 05 Intel page's three key boxes: the Intel card's Paste hotkey, the Dotlan card's Current system and Copied name hotkeys</summary>
	public enum IntelHotkeyBox
	{
		Paste,
		CurrentSystem,
		CopiedName,
	}

	/// <summary>
	/// Why a key box refused a key at its capture (05 D44, T7), as the approved rows say it: the row's key (Windowless.t.&lt;row&gt;: c220764313
	/// and its family), the refused key's text ({0}), and what holds it ({1}): a name (a profile, a cycle group, a character, an app), or the
	/// approved row of a hotkey's drawn name, which the window writes in its language
	/// </summary>
	public sealed class HotkeyRefusal
	{
		public HotkeyRefusal(string row, string key, string holder = null, string holderRow = null)
		{
			this.Row = row;
			this.Key = key;
			this.Holder = holder;
			this.HolderRow = holderRow;
		}

		public string Row { get; }

		public string Key { get; }

		public string Holder { get; }

		public string HolderRow { get; }
	}
}
