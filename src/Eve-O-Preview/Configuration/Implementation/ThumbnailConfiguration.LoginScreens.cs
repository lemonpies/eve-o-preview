using System.Collections.Generic;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The profile's login-screen preset (stage B, "Tell login screens apart by character IDs found in the launcher log"): character names only,
	// never a user id or a character id. A login screen started for an account goes by the first name here that is one of the
	// account's known characters (LauncherIdentityStore.Lookup), so each profile is a preset that profile switching changes.
	sealed partial class ThumbnailConfiguration
	{
		// Written only when something is listed. A profile without it (an older one) lists nothing
		[JsonProperty("LoginScreenCharacters", Order = 1017)]
		public List<string> LoginScreenCharacters { get; set; } = new List<string>();

		public bool ShouldSerializeLoginScreenCharacters() => (this.LoginScreenCharacters != null) && (this.LoginScreenCharacters.Count > 0);
	}
}
