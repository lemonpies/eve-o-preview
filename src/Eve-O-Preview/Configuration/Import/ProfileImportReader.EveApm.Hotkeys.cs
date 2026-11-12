using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		public static bool TryConvertVkHotkey(string field, out Keys keys, out string formatted, out string refusal)
		{
			keys = Keys.None;
			formatted = null;
			refusal = null;

			if (string.IsNullOrWhiteSpace(field))
			{
				return false;
			}

			string[] parts = field.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 5)
			{
				return false;
			}

			string enabledStr = parts[0].Trim();
			bool isEnabled = enabledStr == "1" || string.Equals(enabledStr, "true", StringComparison.OrdinalIgnoreCase);
			if (!isEnabled)
			{
				refusal = "hotkey is disabled";
				return false;
			}

			if (!int.TryParse(parts[1].Trim(), out int vk) || vk <= 0)
			{
				refusal = "invalid virtual-key code";
				return false;
			}

			bool ctrl = parts[2].Trim() == "1" || string.Equals(parts[2].Trim(), "true", StringComparison.OrdinalIgnoreCase);
			bool alt = parts[3].Trim() == "1" || string.Equals(parts[3].Trim(), "true", StringComparison.OrdinalIgnoreCase);
			bool shift = parts[4].Trim() == "1" || string.Equals(parts[4].Trim(), "true", StringComparison.OrdinalIgnoreCase);

			Keys baseKey = (Keys)vk;

			// Check refusal for mouse buttons (e.g. LButton, RButton)
			string keyRefusal = HotkeyText.RefusalReason(baseKey);
			if (keyRefusal != null)
			{
				refusal = keyRefusal;
				return false;
			}

			List<string> tokens = new List<string>(4);
			if (ctrl) tokens.Add("Ctrl");
			if (alt) tokens.Add("Alt");
			if (shift) tokens.Add("Shift");

			string baseKeyName = HotkeyText.Format(baseKey);
			if (string.IsNullOrEmpty(baseKeyName))
			{
				refusal = $"unknown virtual-key code {vk}";
				return false;
			}
			tokens.Add(baseKeyName);

			string candidate = string.Join("+", tokens);
			keys = HotkeyText.Parse(candidate);

			if (keys == Keys.None)
			{
				refusal = $"unparseable hotkey candidate '{candidate}'";
				return false;
			}

			string refusalReason = HotkeyText.RefusalReason(keys);
			if (refusalReason != null)
			{
				keys = Keys.None;
				refusal = refusalReason;
				return false;
			}

			formatted = HotkeyText.Format(keys);
			return true;
		}

		private static void ConvertHotkeyList(
			string rawList,
			List<string> targetList,
			string targetName,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (string.IsNullOrWhiteSpace(rawList))
			{
				return;
			}

			string[] entries = rawList.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string e in entries)
			{
				if (TryConvertVkHotkey(e.Trim(), out _, out string formatted, out string refusal))
				{
					targetList.Add(formatted);
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, targetName, ImportEntryKind.Changed, e.Trim(), formatted, "converted", $"converted to {formatted}"));
				}
				else
				{
					string reason = refusal != null ? "refused" : "unparseable";
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, targetName, ImportEntryKind.Dropped, e.Trim(), null, reason, refusal ?? "unparseable hotkey"));
				}
			}
		}

		private static Font ParseApmFont(string fontStr)
		{
			if (string.IsNullOrWhiteSpace(fontStr))
			{
				return new Font(ThumbnailLimits.DefaultFontFamily, 12f, FontStyle.Bold);
			}

			try
			{
				// Format might be "Arial, 12pt" or "Segoe UI,12,-1,5,50,0,0,0,0,0" (QFont serialization)
				string[] parts = fontStr.Split(',');
				string family = parts[0].Trim();
				float size = 12f;
				if (parts.Length > 1)
				{
					string s = parts[1].Trim().Replace("pt", "");
					if (ProfileImportHelpers.TryParseFontSize(s, out float parsed))
					{
						size = parsed;
					}
				}

				return !string.IsNullOrWhiteSpace(family)
					? new Font(family, size, FontStyle.Bold)
					: new Font(ThumbnailLimits.DefaultFontFamily, size, FontStyle.Bold);
			}
			catch (Exception) // Protects against GDI+ ArgumentException when font family or size is invalid on this system
			{
				return new Font(ThumbnailLimits.DefaultFontFamily, 12f, FontStyle.Bold);
			}
		}

		private static ZoomAnchor ParseApmAnchor(string posStr)
		{
			if (string.IsNullOrWhiteSpace(posStr))
			{
				return ZoomAnchor.NW;
			}

			string lower = posStr.Trim().ToLowerInvariant();
			switch (lower)
			{
				case "topleft":
				case "0":
				case "nw":
					return ZoomAnchor.NW;
				case "topright":
				case "1":
				case "ne":
					return ZoomAnchor.NE;
				case "bottomleft":
				case "2":
				case "sw":
					return ZoomAnchor.SW;
				case "bottomright":
				case "3":
				case "se":
					return ZoomAnchor.SE;
				case "center":
				case "4":
				case "c":
					return ZoomAnchor.C;
				default:
					return ZoomAnchor.NW;
			}
		}
	}
}
