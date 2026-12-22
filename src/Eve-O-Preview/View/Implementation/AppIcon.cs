using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// EVE-O's own icon on its window and in the tray (IconName), without WinForms: the icon a name stands for, and whether
	// the icon shown has to change. MainForm loads it from the resources and applies it.
	public sealed class AppIcon
	{
		public const string DEFAULT_NAME = "IconDefault";

		// The names of the old colour icons a profile may still hold: they stay valid names, and Palette.SwatchOf maps them to a colour square
		private static readonly HashSet<string> LegacyNames = new HashSet<string>(StringComparer.Ordinal)
		{
			AppIcon.DEFAULT_NAME, "IconAmber", "IconBlue", "IconCherry", "IconDal", "IconDark", "IconMint", "IconPurple", "IconUrns"
		};

		// Whether the name is one of the old colour icons (the default included)
		public static bool IsLegacyName(string name)
		{
			return name != null && AppIcon.LegacyNames.Contains(name);
		}

		private readonly Func<string, bool> _exists;

		// exists: whether the resources have an icon by that name
		public AppIcon(Func<string, bool> exists)
		{
			this._exists = exists;
		}

		// The icon in effect, which IconName reads back (see Normalize); null before the first Set
		public string Name { get; private set; }

		// The icon the window and the tray show (see Applied); null while none has been applied
		public string Shown { get; private set; }

		// No name, or one the resources don't have (such as the old "IconOriginal"): the default icon. The profile keeps the
		// name it has until the next save of the settings
		public static string Normalize(string iconName, Func<string, bool> exists)
		{
			return (string.IsNullOrEmpty(iconName) || !exists(iconName)) ? AppIcon.DEFAULT_NAME : iconName;
		}

		// true when the icon has to be loaded and applied. Every load of the settings sets the name (each profile switch, a
		// reset, a reload of the edited file), and applying it reads the .ico (about 110 KB) from the resources, makes new
		// icon handles and updates the tray icon, a synchronous call into Explorer. From 8.0.2.59 that ran on every switch,
		// on the window thread that handles the keys pressed meanwhile. The name shown already isn't looked up again.
		public bool Set(string iconName)
		{
			this.Name = ((this.Shown != null) && (iconName == this.Shown)) ? this.Shown : AppIcon.Normalize(iconName, this._exists);
			return this.Name != this.Shown;
		}

		// The icon Name stands for is on the window and in the tray now
		public void Applied()
		{
			this.Shown = this.Name;
		}
	}
}
