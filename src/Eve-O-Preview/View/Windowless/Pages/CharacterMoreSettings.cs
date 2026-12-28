using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>Preview Mode's three radios (M5): no entry of the character's own; the live picture whatever the global setting says; the plain colour or image.</summary>
	internal enum CharacterPreviewChoice
	{
		FollowGlobal,
		OverrideGlobal,
		OverwriteWithImage,
	}

	/// <summary>One saved place of Saved Preview Positions (M10): the default layout's (no client in front), or the one used while a client is in front.</summary>
	internal sealed class SavedPlace
	{
		internal SavedPlace(string activeClientTitle, string activeClient, Point position)
		{
			this.ActiveClientTitle = activeClientTitle;
			this.ActiveClient = activeClient;
			this.Position = position;
		}

		/// <summary>The client's title the place is saved under, or null for the default layout.</summary>
		internal string ActiveClientTitle { get; }

		/// <summary>The name of the character in front while the place is used, or null for the default layout.</summary>
		internal string ActiveClient { get; }

		internal Point Position { get; }
	}

	/// <summary>
	/// What the More settings window of one row shows (M1-M14): the row's name, kind and state for the title bar and sub-bar, and each section's
	/// values. An override that is null follows the value in use without it (the Global... value), which its greyed controls show
	/// </summary>
	internal sealed class CharacterMoreSettings
	{
		/// <summary>
		/// The status markers of the Status markers table, in its order: names of GameLogFeature members. The last three are those no drawn view
		/// lists (CharactersMoreSettingsWindowWindow.FullView adds their rows)
		/// </summary>
		internal static readonly string[] StatusFeatures =
		{
			"Disconnected", "Decloak", "AutopilotArrived", "OutOfAmmo", "Invites", "Aggression", "BountyTicks", "IskCounter", "RattingIdle",
			"WarpScramble", "WarpDisruption", "DidntWarp", "UnderFire", "NeutralizerOnYou", "NosferatuOnYou",
			"EcmJammed", "FleetWarp", "FleetRegroup",
		};

		/// <summary>The status with a text and no marker (ISK counter): nothing bleeds for it, so its Status Bleeds box holds nothing.</summary>
		internal const string NoBleedStatus = "IskCounter";

		internal CharacterMoreSettings(string title, string name, bool application, bool online)
		{
			this.Title = title ?? throw new ArgumentNullException(nameof(title));
			this.Name = string.IsNullOrEmpty(name) ? title : name;
			this.Application = application;
			this.Online = online;
		}

		/// <summary>The key of the row's settings.</summary>
		internal string Title { get; }

		/// <summary>The name shown in the title and the sub-bar.</summary>
		internal string Name { get; }

		/// <summary>An application window's row (M14): CPU Affinity and Custom Marker Settings greyed, the App tag in the sub-bar.</summary>
		internal bool Application { get; }

		internal bool Online { get; }

		internal string Label { get; init; } = string.Empty;

		internal Keys Hotkey { get; init; }

		internal CharacterPreviewChoice PreviewChoice { get; init; }

		/// <summary>The colour in use for the plain preview: the character's own, else the global one.</summary>
		internal Color ImageColor { get; init; }

		/// <summary>The image file in use (empty: none).</summary>
		internal string ImageFile { get; init; } = string.Empty;

		internal Size? Size { get; init; }

		internal Size GlobalSize { get; init; } = new Size(384, 216);

		internal Size MinimumSize { get; init; } = new Size(64, 36);

		internal Size MaximumSize { get; init; } = new Size(960, 540);

		/// <summary>The opacity in percent.</summary>
		internal int? Opacity { get; init; }

		internal int GlobalOpacity { get; init; } = 100;

		/// <summary>The zoom factor (2 to 15) and its direction (ViewZoomAnchor's order), both or neither.</summary>
		internal int? ZoomFactor { get; init; }

		internal int? ZoomAnchor { get; init; }

		internal int GlobalZoomFactor { get; init; } = 2;

		internal int GlobalZoomAnchor { get; init; }

		internal Color? BorderColour { get; init; }

		internal Color GlobalBorderColour { get; init; }

		/// <summary>Whether the window keeps the size's ratio as one side is typed (the lock).</summary>
		internal bool RatioLocked { get; init; } = true;

		/// <summary>The cores of the machine; the mask has one entry per core.</summary>
		internal int CoreCount { get; init; } = Environment.ProcessorCount;

		/// <summary>The cores the character may run on (null: All cores).</summary>
		internal IReadOnlyList<bool> Cores { get; init; }

		internal IReadOnlyList<SavedPlace> Places { get; init; } = Array.Empty<SavedPlace>();

		internal bool HideName { get; init; }

		internal bool HideSystemName { get; init; }

		internal bool HideLabel { get; init; }

		internal bool HideHighlight { get; init; }

		internal bool HideDamageMeter { get; init; }

		internal bool HideWormholeClass { get; init; }

		/// <summary>Every status marker left out, symbols and bleeds, whatever RefusedSymbols and RefusedBleeds hold.</summary>
		internal bool HideStatusMarkers { get; init; }

		/// <summary>The status markers whose symbol the character's preview leaves out (StatusFeatures names).</summary>
		internal IReadOnlyCollection<string> RefusedSymbols { get; init; } = Array.Empty<string>();

		/// <summary>The status markers whose bleed the character's preview leaves out.</summary>
		internal IReadOnlyCollection<string> RefusedBleeds { get; init; } = Array.Empty<string>();

		/// <summary>How many of Custom Preview Settings' four rows hold a value of the character's own.</summary>
		internal int Overrides => (this.Size.HasValue ? 1 : 0) + (this.Opacity.HasValue ? 1 : 0) + (this.ZoomFactor.HasValue || this.ZoomAnchor.HasValue ? 1 : 0) + (this.BorderColour.HasValue ? 1 : 0);

		/// <summary>How many cores the character may run on.</summary>
		internal int AllowedCores => this.Cores == null ? this.CoreCount : this.Cores.Count(c => c);

		/// <summary>How many of Custom Marker Settings' ticks are ticked (its "{0} hidden").</summary>
		internal int Hidden => (this.HideName ? 1 : 0) + (this.HideSystemName ? 1 : 0) + (this.HideLabel ? 1 : 0) + (this.HideHighlight ? 1 : 0)
			+ (this.HideDamageMeter ? 1 : 0) + (this.HideWormholeClass ? 1 : 0) + (this.HideStatusMarkers ? 1 : 0)
			+ this.RefusedSymbols.Count(f => StatusFeatures.Contains(f, StringComparer.OrdinalIgnoreCase))
			+ this.RefusedBleeds.Count(f => !string.Equals(f, NoBleedStatus, StringComparison.OrdinalIgnoreCase) && StatusFeatures.Contains(f, StringComparer.OrdinalIgnoreCase));

		/// <summary>Whether Reset all to defaults has something to reset (M12): Preview Mode, Custom Preview Settings, CPU Affinity or Custom Marker Settings hold a value.</summary>
		internal bool Resettable => this.PreviewChoice != CharacterPreviewChoice.FollowGlobal || this.Overrides > 0 || (!this.Application && (this.Cores != null || this.Hidden > 0));
	}
}
