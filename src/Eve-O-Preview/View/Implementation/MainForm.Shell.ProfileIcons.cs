using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private ProfileIconsControl _profileIconsRow;
		private readonly Dictionary<string, string> _profileIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public ProfileIconsControl ProfileIconsRow => this._profileIconsRow;

		private void InitProfileIconsRow()
		{
			this._profileIconsRow = new ProfileIconsControl
			{
				Name = "ProfileIconsRow",
				Height = this.LogicalToDeviceUnits(24)
			};

			this._profileIconsRow.ProfileActivateRequested = name =>
			{
				this.ProfileActivateRequested?.Invoke(name);
			};

			this._profileIconsRow.IconNameResolver = this.ResolveProfileIconName;

			this._topBarPanel.Controls.Add(this._profileIconsRow);
		}

		private string ResolveProfileIconName(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return AppIcon.DEFAULT_NAME;
			}

			if (string.Equals(profileName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return this.IconName ?? AppIcon.DEFAULT_NAME;
			}

			if (this._profileIcons.TryGetValue(profileName, out string cached) && !string.IsNullOrEmpty(cached))
			{
				return cached;
			}

			if (!string.IsNullOrEmpty(this._profilesDirectory))
			{
				try
				{
					string filePath = Path.Combine(this._profilesDirectory, profileName + ".json");
					if (File.Exists(filePath))
					{
						string content = File.ReadAllText(filePath);
						Match match = Regex.Match(content, @"""IconName""\s*:\s*""([^""]*)""");
						if (match.Success)
						{
							string icon = match.Groups[1].Value;
							string normalized = string.IsNullOrEmpty(icon) ? AppIcon.DEFAULT_NAME : icon;
							this._profileIcons[profileName] = normalized;
							return normalized;
						}
					}
				}
				catch (Exception)
				{
					// Ignore profile read errors and fall back to default icon
				}
			}

			return AppIcon.DEFAULT_NAME;
		}

		public void SetProfileIcon(string profileName, string iconName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return;
			}

			string normalized = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
			this._profileIcons[profileName] = normalized;
			this._profileIconsRow?.SetProfileIcon(profileName, normalized);
		}

		private void SetProfileIconsRowProfiles(IReadOnlyList<string> names, string activeName, IReadOnlyDictionary<string, string> icons = null)
		{
			if (icons != null)
			{
				foreach (KeyValuePair<string, string> pair in icons)
				{
					if (!string.IsNullOrEmpty(pair.Key))
					{
						this._profileIcons[pair.Key] = string.IsNullOrEmpty(pair.Value) ? AppIcon.DEFAULT_NAME : pair.Value;
					}
				}
			}

			if (!string.IsNullOrEmpty(activeName) && !string.IsNullOrEmpty(this.IconName))
			{
				this._profileIcons[activeName] = this.IconName;
			}

			this._profileIconsRow?.SetProfiles(names, activeName, this._profileIcons);
		}
	}
}
