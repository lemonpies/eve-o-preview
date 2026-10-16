using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace EveOPreview.Configuration.Import
{
	public static class ProfileImportReader
	{
		private static readonly KeysConverter HotkeyConverter = new KeysConverter();
		private static readonly SizeConverter SizeConv = new SizeConverter();
		private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
		{
			ObjectCreationHandling = ObjectCreationHandling.Replace,
			ContractResolver = ImportContractResolver.Instance
		};

		public static ProfileImportReport Read(string sourcePath)
		{
			string json;
			try
			{
				json = File.ReadAllText(sourcePath, Encoding.UTF8);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Source file missing, locked or inaccessible
				return new ProfileImportReport(sourcePath, false, "Could not read file: " + ex.Message, null, null, null, null);
			}

			return ReadJson(json, sourcePath);
		}

		public static ProfileImportReport ReadJson(string json, string sourcePath = "")
		{
			if (string.IsNullOrWhiteSpace(json))
			{
				return new ProfileImportReport(sourcePath, false, "File is empty.", null, null, null, null);
			}

			// Strip UTF-8 BOM if present
			if (json.Length > 0 && json[0] == '\uFEFF')
			{
				json = json.Substring(1);
			}

			JObject root;
			try
			{
				using (StringReader sr = new StringReader(json))
				using (JsonTextReader reader = new JsonTextReader(sr))
				{
					root = JObject.Load(reader, new JsonLoadSettings
					{
						CommentHandling = CommentHandling.Ignore,
						DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Replace
					});
				}
			}
			catch (Exception ex) when (ex is JsonException || ex is IOException)
			{
				// Malformed JSON syntax
				return new ProfileImportReport(sourcePath, false, "Not a valid JSON file: " + ex.Message, null, null, null, null);
			}

			if (root == null || !root.HasValues)
			{
				return new ProfileImportReport(sourcePath, false, "Not an EVE-O profile (no configuration data found).", null, null, null, null);
			}

			// Validate presence of at least one known or retired key
			bool hasKnownKey = false;
			foreach (JProperty property in root.Properties())
			{
				if (ProfileImportSections.TryGetSection(property.Name, out _) || ProfileImportSections.IsRetiredKey(property.Name))
				{
					hasKnownKey = true;
					break;
				}
			}

			if (!hasKnownKey)
			{
				return new ProfileImportReport(sourcePath, false, "Not an EVE-O profile (no known configuration keys found).", null, null, null, null);
			}

			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>();

			// Step 1: Pre-process root for retired/unknown keys, renames, placeholders, and hotkeys
			PreProcessRoot(root, kept, changed, dropped);

			// Step 2: Per-key scratch populate to drop unparseable values
			foreach (JProperty prop in root.Properties().ToList())
			{
				ThumbnailConfiguration scratch = new ThumbnailConfiguration();
				JObject singleProp = new JObject(new JProperty(prop.Name, prop.Value));
				try
				{
					JsonConvert.PopulateObject(singleProp.ToString(Formatting.None), scratch, SerializerSettings);
				}
				catch (Exception ex) when (ex is JsonException || ex is NotSupportedException || ex is ArgumentException)
				{
					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					dropped.Add(new ProfileImportEntry(sec, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "unparseable", "invalid or unparseable format"));
					prop.Remove();
				}
			}

			// Step 3: Populate rawConfig (pre-restrictions) and restrictedConfig (post-restrictions)
			ThumbnailConfiguration rawConfig = new ThumbnailConfiguration();
			JsonConvert.PopulateObject(root.ToString(Formatting.None), rawConfig, SerializerSettings);

			ThumbnailConfiguration restrictedConfig = new ThumbnailConfiguration();
			JsonConvert.PopulateObject(root.ToString(Formatting.None), restrictedConfig, SerializerSettings);
			restrictedConfig.ConfigVersion = Math.Max(restrictedConfig.ConfigVersion, 2);
			restrictedConfig.ApplyRestrictions();

			// Step 4: Import-only clamp for per-client thumbnail sizes
			ClampPerClientSizes(restrictedConfig, restrictedConfig.ThumbnailMinimumSize, restrictedConfig.ThumbnailMaximumSize, kept, changed);

			// Step 5: Compare values before and after ApplyRestrictions() to record Kept vs Changed
			CompareProperties(root, rawConfig, restrictedConfig, kept, changed);

			// Step 6: Factory lambda for building final configuration based on enabled sections
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = enabledSections =>
			{
				ThumbnailConfiguration config = new ThumbnailConfiguration();
				JObject filtered = new JObject();
				foreach (JProperty prop in root.Properties())
				{
					ProfileImportSection sec = ProfileImportSection.Behaviour;
					if (ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection s))
					{
						sec = s;
					}
					if (enabledSections == null || enabledSections.Contains(sec))
					{
						filtered.Add(prop.Name, prop.Value.DeepClone());
					}
				}

				JsonConvert.PopulateObject(filtered.ToString(Formatting.None), config, SerializerSettings);
				config.ConfigVersion = Math.Max(config.ConfigVersion, 2);
				config.ApplyRestrictions();

				if (enabledSections == null || enabledSections.Contains(ProfileImportSection.PerClient))
				{
					ClampPerClientSizes(config, config.ThumbnailMinimumSize, config.ThumbnailMaximumSize, null, null);
				}

				return config;
			};

			return new ProfileImportReport(sourcePath, true, null, kept, changed, dropped, factory);
		}

		private static void PreProcessRoot(
			JObject root,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			// 1. Retired and unknown keys
			foreach (JProperty prop in root.Properties().ToList())
			{
				if (ProfileImportSections.IsRetiredKey(prop.Name))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "retired", "key is retired in EVE-O Preview heavy"));
					prop.Remove();
					continue;
				}

				if (!ProfileImportSections.TryGetSection(prop.Name, out _))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "unknown", "unknown configuration key"));
					prop.Remove();
				}
			}

			// 2. Renames / Legacy conversions
			// CompatibilityMode
			if (root.Property("CompatibilityMode") != null)
			{
				JToken compatTok = root["CompatibilityMode"];
				root.Remove("CompatibilityMode");
#if LINUX
				if (bool.TryParse(compatTok?.ToString(), out bool compat))
				{
					root["WineCompatibilityMode"] = compat;
					changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "CompatibilityMode", ImportEntryKind.Changed, compat.ToString(), compat.ToString(), "renamed", "renamed to WineCompatibilityMode"));
				}
#else
				changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "CompatibilityMode", ImportEntryKind.Changed, compatTok?.ToString(), "false", "renamed", "renamed to WineCompatibilityMode (ignored on Windows)"));
#endif
			}

			// PerClientThumbnailSizes -> PerClientThumbnailSize
			if (root.Property("PerClientThumbnailSizes") != null)
			{
				JToken sizesTok = root["PerClientThumbnailSizes"];
				root.Remove("PerClientThumbnailSizes");
				if (root.Property("PerClientThumbnailSize") == null)
				{
					root["PerClientThumbnailSize"] = sizesTok;
				}
				changed.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "PerClientThumbnailSizes", ImportEntryKind.Changed, "PerClientThumbnailSizes", "PerClientThumbnailSize", "renamed", "renamed to PerClientThumbnailSize"));
			}

			// OverlayLabelSize -> OverlayLabelFont size
			if (root.Property("OverlayLabelSize") != null)
			{
				JToken sizeTok = root["OverlayLabelSize"];
				root.Remove("OverlayLabelSize");
				if (int.TryParse(sizeTok?.ToString(), out int fontSize) && fontSize > 0)
				{
					if (root.Property("OverlayLabelFont") == null)
					{
						Font font = new Font(FontFamily.GenericSansSerif, (float)fontSize, FontStyle.Bold);
						root["OverlayLabelFont"] = JToken.FromObject(font);
					}
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelSize", ImportEntryKind.Changed, sizeTok?.ToString(), $"{fontSize}pt", "converted", "converted OverlayLabelSize into OverlayLabelFont size"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelSize", ImportEntryKind.Dropped, sizeTok?.ToString(), null, "unparseable", "invalid font size"));
				}
			}

			// 3. Dictionary collections: placeholders, hotkeys, sizes, and per-entry reporting
			foreach (JProperty prop in root.Properties().ToList())
			{
				if (prop.Value is JObject dictObj)
				{
					// Skip Font objects
					if (prop.Name == "OverlayLabelFont" || prop.Name == "SystemNameLabelFont")
					{
						continue;
					}

					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					foreach (JProperty child in dictObj.Properties().ToList())
					{
						string client = child.Name;
						if (ProfileImportSections.IsSamplePlaceholder(client))
						{
							child.Remove();
							dropped.Add(new ProfileImportEntry(sec, $"{prop.Name}[{client}]", ImportEntryKind.Dropped, child.Value?.ToString(Formatting.None), null, "placeholder", "sample placeholder skipped"));
							continue;
						}

						if (prop.Name == "ClientHotkey")
						{
							string raw = child.Value?.ToString();
							if (!ValidateHotkey(raw, out string refusal, out Keys parsedKey))
							{
								child.Remove();
								string reason = refusal != null ? "refused" : "unparseable";
								string detail = refusal ?? $"unparseable hotkey '{raw}'";
								dropped.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Dropped, raw, null, reason, detail));
							}
							else
							{
								string formatted = HotkeyText.Format(parsedKey);
								if (!string.Equals(raw, formatted, StringComparison.Ordinal))
								{
									child.Value = formatted;
									changed.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
								}
								else
								{
									kept.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Kept, null, formatted, null, null));
								}
							}
						}
						else if (prop.Name == "PerClientThumbnailSize")
						{
							if (!TryParseSize(child.Value, out _))
							{
								child.Remove();
								dropped.Add(new ProfileImportEntry(sec, $"PerClientThumbnailSize[{client}]", ImportEntryKind.Dropped, child.Value?.ToString(), null, "unparseable", "invalid size format"));
							}
						}
						else
						{
							kept.Add(new ProfileImportEntry(sec, $"{prop.Name}[{client}]", ImportEntryKind.Kept, null, child.Value?.ToString(), null, null));
						}
					}
				}
				else if (IsHotkeyListKey(prop.Name) && prop.Value is JArray hotkeysArr)
				{
					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					CleanHotkeyList(hotkeysArr, sec, prop.Name, kept, changed, dropped);
				}
			}

			// 4. CycleGroups array
			if (root.Property("CycleGroups") != null && root["CycleGroups"] is JArray groupsArr)
			{
				foreach (JToken groupTok in groupsArr)
				{
					if (groupTok is JObject groupObj)
					{
						string groupName = groupObj["Name"]?.ToString() ?? "CycleGroup";
						if (groupObj["ClientsOrder"] is JObject orderObj)
						{
							foreach (JProperty clientProp in orderObj.Properties().ToList())
							{
								string client = clientProp.Name;
								if (ProfileImportSections.IsSamplePlaceholder(client))
								{
									clientProp.Remove();
									dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{client}]", ImportEntryKind.Dropped, clientProp.Value?.ToString(Formatting.None), null, "placeholder", "sample placeholder skipped"));
								}
								else
								{
									kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{client}]", ImportEntryKind.Kept, null, clientProp.Value?.ToString(), null, null));
								}
							}
						}

						CleanHotkeyList(groupObj["ForwardHotkeys"] as JArray, ProfileImportSection.CycleAndHotkeys, $"{groupName}.ForwardHotkeys", kept, changed, dropped);
						CleanHotkeyList(groupObj["BackwardHotkeys"] as JArray, ProfileImportSection.CycleAndHotkeys, $"{groupName}.BackwardHotkeys", kept, changed, dropped);
					}
				}
			}
		}

		private static void CleanHotkeyList(
			JArray arr,
			ProfileImportSection section,
			string contextKey,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (arr == null) return;
			foreach (JToken item in arr.ToList())
			{
				string raw = item.ToString();
				if (!ValidateHotkey(raw, out string refusal, out Keys parsedKey))
				{
					item.Remove();
					string reason = refusal != null ? "refused" : "unparseable";
					string detail = refusal ?? $"unparseable hotkey '{raw}'";
					dropped.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Dropped, raw, null, reason, detail));
				}
				else
				{
					string formatted = HotkeyText.Format(parsedKey);
					if (!string.Equals(raw, formatted, StringComparison.Ordinal))
					{
						item.Replace(new JValue(formatted));
						changed.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
					}
					else
					{
						kept.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Kept, null, formatted, null, null));
					}
				}
			}
		}

		private static bool ValidateHotkey(string raw, out string refusal, out Keys parsedKeys)
		{
			refusal = null;
			parsedKeys = Keys.None;

			if (string.IsNullOrWhiteSpace(raw)) return false;

			if (!HotkeyText.TryParseWheel(raw, ParseHotkeyKeys, out parsedKeys))
			{
				parsedKeys = ParseHotkeyKeys(raw);
			}

			if (parsedKeys == Keys.None)
			{
				return false;
			}

			refusal = HotkeyText.RefusalReason(parsedKeys);
			return refusal == null;
		}

		private static Keys ParseHotkeyKeys(string hotkey)
		{
			if (string.IsNullOrWhiteSpace(hotkey)) return Keys.None;

			try
			{
				object val = HotkeyConverter.ConvertFromInvariantString(hotkey);
				if (val is Keys k) return k;
			}
			catch (Exception)
			{
			}

			string normalized = NormalizeHotkey(hotkey);
			if (normalized != null && !string.Equals(normalized, hotkey, StringComparison.Ordinal))
			{
				try
				{
					object val = HotkeyConverter.ConvertFromInvariantString(normalized);
					if (val is Keys k) return k;
				}
				catch (Exception)
				{
				}
			}

			return Keys.None;
		}

		private static string NormalizeHotkey(string hotkey)
		{
			string[] parts = hotkey.Split('+');
			for (int i = 0; i < parts.Length; i++)
			{
				string token = parts[i].Trim();
				if (token.Length == 0)
				{
					return null;
				}

				parts[i] = Enum.TryParse(token, ignoreCase: true, out Keys k) && Enum.IsDefined(typeof(Keys), k)
					? k.ToString()
					: token;
			}

			return string.Join("+", parts);
		}

		private static bool TryParseSize(JToken token, out Size size)
		{
			size = Size.Empty;
			if (token == null) return false;

			if (token is JObject obj)
			{
				int w = obj["Width"]?.Value<int>() ?? 0;
				int h = obj["Height"]?.Value<int>() ?? 0;
				size = new Size(w, h);
				return true;
			}

			string s = token.ToString();
			try
			{
				object converted = SizeConv.ConvertFromInvariantString(s);
				if (converted is Size sz)
				{
					size = sz;
					return true;
				}
			}
			catch (Exception)
			{
			}

			return false;
		}

		internal static void ClampPerClientSizes(
			ThumbnailConfiguration config,
			Size minSize,
			Size maxSize,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed)
		{
			if (config.PerClientThumbnailSize == null) return;

			var keys = config.PerClientThumbnailSize.Keys.ToList();
			foreach (string client in keys)
			{
				Size current = config.PerClientThumbnailSize[client];
				int w = Math.Clamp(current.Width, minSize.Width, maxSize.Width);
				int h = Math.Clamp(current.Height, minSize.Height, maxSize.Height);
				Size clamped = new Size(w, h);
				config.PerClientThumbnailSize[client] = clamped;

				if (clamped != current)
				{
					changed?.Add(new ProfileImportEntry(
						ProfileImportSection.PerClient,
						$"PerClientThumbnailSize[{client}]",
						ImportEntryKind.Changed,
						$"{current.Width}, {current.Height}",
						$"{clamped.Width}, {clamped.Height}",
						"clamped",
						$"clamped from {current.Width}x{current.Height} to {clamped.Width}x{clamped.Height}"));
				}
				else
				{
					kept?.Add(new ProfileImportEntry(
						ProfileImportSection.PerClient,
						$"PerClientThumbnailSize[{client}]",
						ImportEntryKind.Kept,
						null,
						$"{clamped.Width}, {clamped.Height}",
						null,
						null));
				}
			}
		}

		private static void CompareProperties(
			JObject root,
			ThumbnailConfiguration rawConfig,
			ThumbnailConfiguration restrictedConfig,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed)
		{
			foreach (JProperty prop in root.Properties())
			{
				string key = prop.Name;
				if (key == "PerClientThumbnailSize" || key == "ClientHotkey")
				{
					continue;
				}

				if (IsHotkeyListKey(key))
				{
					continue;
				}

				if (prop.Value == null || prop.Value.Type == JTokenType.Null)
				{
					continue;
				}

				if (prop.Value is JObject && key != "OverlayLabelFont" && key != "SystemNameLabelFont")
				{
					continue;
				}

				ProfileImportSections.TryGetSection(key, out ProfileImportSection section);

				if (key == "CycleGroups")
				{
					int count = restrictedConfig.CycleGroups?.Count ?? 0;
					kept.Add(new ProfileImportEntry(section, "CycleGroups", ImportEntryKind.Kept, null, $"{count} groups", null, null));
					continue;
				}

				PropertyInfo pi = GetThumbnailProperty(key);
				if (pi == null)
				{
					kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, prop.Value.ToString(Formatting.None), null, null));
					continue;
				}

				object rawVal = pi.GetValue(rawConfig);
				object restrictedVal = pi.GetValue(restrictedConfig);

				if (key == "ConfigVersion")
				{
					kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, FormatValue(rawVal), null, null));
					continue;
				}

				string rawJson = JsonConvert.SerializeObject(rawVal);
				string restrictedJson = JsonConvert.SerializeObject(restrictedVal);

				bool isChanged = !string.Equals(rawJson, restrictedJson, StringComparison.Ordinal);
				if (isChanged && rawVal is double d1 && restrictedVal is double d2)
				{
					isChanged = Math.Abs(d1 - d2) > 0.0001;
				}

				string rawStr = FormatValue(rawVal);
				string restrictedStr = FormatValue(restrictedVal);

				if (isChanged)
				{
					changed.Add(new ProfileImportEntry(
						section,
						key,
						ImportEntryKind.Changed,
						rawStr,
						restrictedStr,
						"clamped",
						$"clamped from {rawStr} to {restrictedStr}"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(
						section,
						key,
						ImportEntryKind.Kept,
						null,
						restrictedStr,
						null,
						null));
				}
			}
		}

		private static PropertyInfo GetThumbnailProperty(string key)
		{
			PropertyInfo pi = typeof(ThumbnailConfiguration).GetProperty(key, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (pi != null) return pi;

			switch (key)
			{
				case "ThumbnailOpacity":
				case "ThumbnailsOpacity":
					return typeof(ThumbnailConfiguration).GetProperty("ThumbnailOpacity");
				case "ThumbnailZoomEnabled":
				case "EnableThumbnailZoom":
					return typeof(ThumbnailConfiguration).GetProperty("ThumbnailZoomEnabled");
				case "CoreAffinity":
				case "CoreAfffinity":
					return typeof(ThumbnailConfiguration).GetProperty("CoreAffinity");
				case "WineCompatibilityMode":
				case "EnableWineCompatibilityMode":
				case "CompatibilityMode":
					return typeof(ThumbnailConfiguration).GetProperty("EnableWineCompatibilityMode");
				default:
					return null;
			}
		}

		private static bool IsHotkeyListKey(string key)
		{
			return key.EndsWith("Hotkeys", StringComparison.OrdinalIgnoreCase);
		}

		private static string FormatValue(object val)
		{
			if (val == null) return "null";
			if (val is Size s) return $"{s.Width}, {s.Height}";
			if (val is Point p) return $"{p.X}, {p.Y}";
			if (val is Color c) return c.IsNamedColor ? c.Name : $"{c.R},{c.G},{c.B}";
			if (val is Font f) return $"{f.FontFamily.Name}, {f.Size}pt";
			if (val is double d) return d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
			if (val is float fl) return fl.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
			if (val is IEnumerable<string> list && !(val is string)) return string.Join(", ", list);
			if (val is IFormattable formattable) return formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
			return val.ToString();
		}

		private sealed class ImportContractResolver : DefaultContractResolver
		{
			public static readonly ImportContractResolver Instance = new ImportContractResolver();

			protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
			{
				IList<JsonProperty> properties = base.CreateProperties(type, memberSerialization);
				if (type == typeof(ThumbnailConfiguration))
				{
					List<JsonProperty> extra = new List<JsonProperty>();
					foreach (JsonProperty prop in properties)
					{
						if (string.Equals(prop.PropertyName, "ThumbnailsOpacity", StringComparison.OrdinalIgnoreCase))
						{
							extra.Add(CreateAlias(prop, "ThumbnailOpacity"));
						}
						else if (string.Equals(prop.PropertyName, "EnableThumbnailZoom", StringComparison.OrdinalIgnoreCase))
						{
							extra.Add(CreateAlias(prop, "ThumbnailZoomEnabled"));
						}
						else if (string.Equals(prop.PropertyName, "CoreAfffinity", StringComparison.OrdinalIgnoreCase))
						{
							extra.Add(CreateAlias(prop, "CoreAffinity"));
						}
						else if (string.Equals(prop.PropertyName, "WineCompatibilityMode", StringComparison.OrdinalIgnoreCase))
						{
							extra.Add(CreateAlias(prop, "EnableWineCompatibilityMode"));
						}
					}

					foreach (JsonProperty alias in extra)
					{
						properties.Add(alias);
					}
				}

				return properties;
			}

			private static JsonProperty CreateAlias(JsonProperty original, string aliasName)
			{
				return new JsonProperty
				{
					PropertyName = aliasName,
					PropertyType = original.PropertyType,
					ValueProvider = original.ValueProvider,
					Readable = original.Readable,
					Writable = original.Writable,
					Converter = original.Converter,
					NullValueHandling = original.NullValueHandling,
					DefaultValueHandling = original.DefaultValueHandling
				};
			}
		}
	}
}
