using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		private static void ConvertEveOPlus(
			JObject root,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			// 1. Dropped, no equivalent in heavy
			const string regionDetail = "screen regions that previews dock into: no equivalent in heavy";
			DropEveOPlusNoEquivalent(root, "ThumbnailRegions", ProfileImportSection.Previews, dropped, regionDetail);
			DropEveOPlusNoEquivalent(root, "ClientRegionAssignments", ProfileImportSection.Previews, dropped, regionDetail);
			DropEveOPlusNoEquivalent(root, "FpsLimiterSettings", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "AudioMuteSettings", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "UiAccentColor", ProfileImportSection.ColorsAndOverlay, dropped);
			DropEveOPlusNoEquivalent(root, "EnableAutomaticCpuAffinity", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "IncludeLoginClients", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "CycleLoginClientsHotkey", ProfileImportSection.CycleAndHotkeys, dropped);
			DropEveOPlusNoEquivalent(root, "CycleSkipStyle", ProfileImportSection.CycleAndHotkeys, dropped);
			DropEveOPlusNoEquivalent(root, "SkipStyle", ProfileImportSection.CycleAndHotkeys, dropped);

			// 3. PreviewApplications -> ExecutablesToPreview
			if (root.TryGetValue("PreviewApplications", out JToken previewApps))
			{
				root.Remove("PreviewApplications");
				List<string> rawNames = new List<string>();
				if (previewApps is JArray arr)
				{
					foreach (JToken item in arr)
					{
						string s = item?.ToString();
						if (!string.IsNullOrWhiteSpace(s))
						{
							rawNames.Add(s);
						}
					}
				}
				else if (previewApps != null && previewApps.Type != JTokenType.Null)
				{
					string s = previewApps.ToString();
					if (!string.IsNullOrWhiteSpace(s))
					{
						rawNames.Add(s);
					}
				}

				List<string> normalized = NormalizeExecutablesToPreview(rawNames, out List<string> otherNames, out List<string> droppedNames);
				foreach (string droppedName in droppedNames)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "PreviewApplications", ImportEntryKind.Dropped, droppedName, null, "invalid process name", "contains path separators, control characters, or invalid length"));
				}
				root["ExecutablesToPreview"] = JArray.FromObject(normalized);

				string detail = FormatExecutablesReportDetail(otherNames);
				changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "PreviewApplications", ImportEntryKind.Changed, previewApps.ToString(Formatting.None), string.Join(", ", normalized), "converted", detail));
			}

			// 4. Single-string hotkeys to string lists
			if (root.TryGetValue("MinimizeAllClientsHotkey", out JToken minHkTok))
			{
				root.Remove("MinimizeAllClientsHotkey");
				string minHk = minHkTok?.ToString();
				if (!string.IsNullOrWhiteSpace(minHk))
				{
					root["MinimizeAllClientsHotkeys"] = new JArray { minHk };
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "MinimizeAllClientsHotkey", ImportEntryKind.Changed, minHk, $"[\"{minHk}\"]", "converted", "converted single string hotkey to MinimizeAllClientsHotkeys list"));
				}
			}

			if (root.TryGetValue("ToggleHideActiveClientsHotkey", out JToken hideHkTok))
			{
				root.Remove("ToggleHideActiveClientsHotkey");
				string hideHk = hideHkTok?.ToString();
				if (!string.IsNullOrWhiteSpace(hideHk))
				{
					root["ToggleHideAllPreviewsHotkeys"] = new JArray { hideHk };
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "ToggleHideActiveClientsHotkey", ImportEntryKind.Changed, hideHk, $"[\"{hideHk}\"]", "converted", "converted single string hotkey to ToggleHideAllPreviewsHotkeys list"));
				}
			}

			// 5. TitleFontSettings -> OverlayLabelFont, OverlayLabelColor, OverlayLabelOutline*
			if (root.TryGetValue("TitleFontSettings", out JToken fontSettingsTok) && fontSettingsTok is JObject fontObj)
			{
				root.Remove("TitleFontSettings");

				string family = fontObj["FontFamily"]?.ToString() ?? fontObj["Name"]?.ToString() ?? "Microsoft Sans Serif";
				float size = 12f;
				if (fontObj["FontSize"] != null && float.TryParse(fontObj["FontSize"].ToString(), out float fs) && fs > 0)
				{
					size = fs;
				}
				else if (fontObj["Size"] != null && float.TryParse(fontObj["Size"].ToString(), out fs) && fs > 0)
				{
					size = fs;
				}

				FontStyle style = FontStyle.Bold;
				if (fontObj["FontStyle"] != null && Enum.TryParse(fontObj["FontStyle"].ToString(), true, out FontStyle parsedStyle))
				{
					style = parsedStyle;
				}
				else if (fontObj["Style"] != null && Enum.TryParse(fontObj["Style"].ToString(), true, out parsedStyle))
				{
					style = parsedStyle;
				}

				Font font;
				try
				{
					font = new Font(family, size, style);
				}
				// Protect against unavailable font family on host OS
				catch (Exception)
				{
					font = new Font(ThumbnailLimits.DefaultFontFamily, size, style);
				}

				root["OverlayLabelFont"] = JToken.FromObject(font);

				string foreColor = fontObj["ForeColor"]?.ToString() ?? fontObj["Color"]?.ToString();
				if (!string.IsNullOrWhiteSpace(foreColor))
				{
					root["OverlayLabelColor"] = foreColor;
				}

				string outlineColor = fontObj["OutlineColor"]?.ToString();
				if (!string.IsNullOrWhiteSpace(outlineColor))
				{
					root["OverlayLabelOutlineColor"] = outlineColor;
				}

				if (fontObj["OutlineThickness"] != null && int.TryParse(fontObj["OutlineThickness"].ToString(), out int ot))
				{
					root["OverlayLabelOutlineSize"] = ot;
				}
				else if (fontObj["OutlineSize"] != null && int.TryParse(fontObj["OutlineSize"].ToString(), out ot))
				{
					root["OverlayLabelOutlineSize"] = ot;
				}

				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "TitleFontSettings", ImportEntryKind.Changed, fontSettingsTok.ToString(Formatting.None), "OverlayLabelFont/Color/Outline", "converted", "converted TitleFontSettings into OverlayLabelFont, OverlayLabelColor and outline settings"));
			}

			// 6. CycleGroups conversion (including ClientHk - X one-member groups to ClientHotkey)
			if (root.TryGetValue("CycleGroups", out JToken groupsTok) && groupsTok is JArray groupsArr)
			{
				JArray newCycleGroups = new JArray();
				foreach (JToken item in groupsArr)
				{
					if (item is JObject gObj)
					{
						string desc = gObj["Description"]?.ToString() ?? gObj["Name"]?.ToString();
						bool isClientHk = desc != null && desc.StartsWith("ClientHk - ", StringComparison.OrdinalIgnoreCase);

						if (isClientHk)
						{
							string charName = null;
							if (gObj["ClientsOrder"] is JObject coObj && coObj.Properties().Any())
							{
								charName = coObj.Properties().First().Value?.ToString();
							}

							if (string.IsNullOrWhiteSpace(charName) && desc.Length > "ClientHk - ".Length)
							{
								charName = desc.Substring("ClientHk - ".Length).Trim();
							}

							if (!string.IsNullOrWhiteSpace(charName))
							{
								if (!ProfileImportHelpers.IsEveLoginScreenTitle(charName))
								{
									charName = ProfileImportHelpers.NormalizeClientTitle(charName);
								}

								string hotkey = null;
								if (gObj["ForwardHotkeys"] is JArray fwd && fwd.Count > 0)
								{
									hotkey = fwd[0]?.ToString();
								}
								else if (gObj["BackwardHotkeys"] is JArray bwd && bwd.Count > 0)
								{
									hotkey = bwd[0]?.ToString();
								}

								if (!string.IsNullOrWhiteSpace(hotkey))
								{
									JObject clientHk = root["ClientHotkey"] as JObject;
									if (clientHk == null)
									{
										clientHk = new JObject();
										root["ClientHotkey"] = clientHk;
									}
									clientHk[charName] = hotkey;
								}

								changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{desc}]", ImportEntryKind.Changed, desc, $"ClientHotkey[{charName}] = {hotkey}", "converted", "one-member group converted to client hotkey"));
							}
						}
						else
						{
							string name = desc ?? "Group";
							gObj["Name"] = name;
							gObj.Remove("Description");

							if (gObj["ClientsOrder"] is JObject oldOrder)
							{
								JObject newOrder = new JObject();
								foreach (JProperty p in oldOrder.Properties())
								{
									string pilot = p.Value?.ToString() ?? "";
									if (!string.IsNullOrWhiteSpace(pilot))
									{
										if (!ProfileImportHelpers.IsEveLoginScreenTitle(pilot))
										{
											pilot = ProfileImportHelpers.NormalizeClientTitle(pilot);
										}
										int orderVal = int.TryParse(p.Name, out int ord) ? ord : 1;
										newOrder[pilot] = orderVal;
									}
								}
								gObj["ClientsOrder"] = newOrder;
							}

							gObj.Remove("SkipStyle");
							gObj.Remove("CycleSkipStyle");

							if (gObj["ClientsOrder"] is JObject finalOrder && finalOrder.Count > 0)
							{
								newCycleGroups.Add(gObj);
								changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Changed, desc, name, "converted", "converted Description to Name and ClientsOrder to title-to-order"));
							}
							else
							{
								dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Dropped, desc, null, "empty cycle group dropped", "empty cycle group dropped"));
							}
						}
					}
				}

				root["CycleGroups"] = newCycleGroups;
			}

			// 7. Ensure ConfigVersion matches heavy (avoiding ConfigVersion < 2 legacy migration)
			root["ConfigVersion"] = 2;
		}

		private static void DropEveOPlusNoEquivalent(JObject root, string key, ProfileImportSection section, List<ProfileImportEntry> dropped, string detail = "feature not supported in EVE-O Preview heavy")
		{
			if (root.Property(key) != null)
			{
				dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, root[key]?.ToString(Formatting.None), null, "no equivalent", detail));
				root.Remove(key);
			}
		}
	}
}
