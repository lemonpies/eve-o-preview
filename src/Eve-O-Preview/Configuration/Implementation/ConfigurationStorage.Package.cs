using System;
using System.IO;
using System.Text.RegularExpressions;

namespace EveOPreview.Configuration.Implementation
{
	// A copy the Microsoft Store installed (an MSIX package): the Store updates it, and its own folder can't be written
	sealed partial class ConfigurationStorage
	{
		private const string PACKAGES_FOLDER_NAME = "WindowsApps";

		// A package's full name: name_version_architecture_resource id (mostly empty)_publisher id (13 characters)
		private static readonly Regex PackageFullName = new Regex(@"^[a-z0-9.-]+_[0-9]+(\.[0-9]+){3}_[a-z0-9]+_[^_]*_[a-z0-9]{13}$",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		// This copy runs from a package Windows installed
		internal static bool IsStoreCopy()
		{
			return IsPackageFolder(GetExeDirectory());
		}

		// The folder is a package's, or one inside it. Told by the path alone, with no call to Windows: Windows installs every package
		// in a folder of the package's full name in a WindowsApps folder, on whichever drive. A folder somebody only named WindowsApps
		// is not taken for one. Never on Linux: Wine installs no packages
		internal static bool IsPackageFolder(string directory)
		{
			if (IsLinuxPlatform || string.IsNullOrEmpty(directory))
			{
				return false;
			}

			for (DirectoryInfo folder = new DirectoryInfo(directory); folder.Parent != null; folder = folder.Parent)
			{
				if (string.Equals(folder.Parent.Name, PACKAGES_FOLDER_NAME, StringComparison.OrdinalIgnoreCase) && PackageFullName.IsMatch(folder.Name))
				{
					return true;
				}
			}

			return false;
		}
	}
}
