using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The bleed order as the kinds of the effects: the overlay's choice of the bleed (ThumbnailOverlay.TopBleedSlot), the rows of the
	// Overlay page's Status effects list and the Dummy preview's toggles. The names are the kinds' own (GameLogMarkerKind.ToString())
	public static partial class BleedOrder
	{
		// Made at its first use: a static field's initializer here could run before DefaultNames' in the other file
		private static IReadOnlyList<GameLogMarkerKind> _defaultKinds;

		// The default order, as kinds
		public static IReadOnlyList<GameLogMarkerKind> DefaultKinds => BleedOrder._defaultKinds ??= BleedOrder.KindsOf(null);

		// The order a profile's list stands for (Read's rule), as kinds
		public static IReadOnlyList<GameLogMarkerKind> KindsOf(IEnumerable<string> names)
		{
			return Array.AsReadOnly(BleedOrder.Read(names).Select(name => (GameLogMarkerKind)Enum.Parse(typeof(GameLogMarkerKind), name)).ToArray());
		}

		// What the profile keeps of an order of kinds: null for the default order
		public static List<string> SettingOf(IEnumerable<GameLogMarkerKind> kinds)
		{
			return BleedOrder.SettingOf(kinds?.Select(kind => kind.ToString()));
		}

		// The order of kinds with one kind moved up (step -1) or down (step +1) by one place
		public static IReadOnlyList<GameLogMarkerKind> Moved(IEnumerable<GameLogMarkerKind> kinds, GameLogMarkerKind kind, int step)
		{
			return BleedOrder.KindsOf(BleedOrder.Moved(kinds?.Select(each => each.ToString()), kind.ToString(), step));
		}
	}
}
