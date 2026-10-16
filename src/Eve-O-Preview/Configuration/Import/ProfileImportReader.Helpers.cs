using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		private static readonly KeysConverter HotkeyConverter = new KeysConverter();

		#region Parsing Helpers
		private static bool TryGetProperty(JObject root, string propertyName, out JToken token)
		{
			token = root[propertyName];
			return token != null && token.Type != JTokenType.Null;
		}

		private static int Clamp(int value, int min, int max)
		{
			if (value < min) return min;
			if (value > max) return max;
			return value;
		}

		private static string FormatValue(object val)
		{
			if (val is IFormattable formattable)
			{
				return formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
			}
			return val?.ToString();
		}

		private static void RecordClampedOrKept<T>(
			ProfileImportSection section,
			string key,
			T original,
			T clamped,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed)
		{
			if (!EqualityComparer<T>.Default.Equals(original, clamped))
			{
				changed.Add(new ProfileImportEntry(
					section,
					key,
					ImportEntryKind.Changed,
					FormatValue(original),
					FormatValue(clamped),
					"clamped",
					$"clamped from {FormatValue(original)} to {FormatValue(clamped)}"));
			}
			else
			{
				kept.Add(new ProfileImportEntry(
					section,
					key,
					ImportEntryKind.Kept,
					null,
					FormatValue(clamped),
					null,
					null));
			}
		}

		private static void RecordDropped(
			ProfileImportSection section,
			string key,
			JToken original,
			string reason,
			string detail,
			List<ProfileImportEntry> dropped)
		{
			dropped.Add(new ProfileImportEntry(
				section,
				key,
				ImportEntryKind.Dropped,
				original?.ToString(Formatting.None),
				null,
				reason,
				detail));
		}

		private static void ParseIntProperty(
			JObject root,
			string key,
			int defaultValue,
			int min,
			int max,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			if (int.TryParse(token.ToString(), out int val))
			{
				int clamped = Clamp(val, min, max);
				RecordClampedOrKept(section, key, val, clamped, kept, changed);
				target[key] = clamped;
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", $"invalid integer, defaulted to {defaultValue}", dropped);
			}
		}

		private static void ParseBoolProperty(
			JObject root,
			string jsonKey,
			string targetKey,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, jsonKey, out JToken token)) return;

			if (bool.TryParse(token.ToString(), out bool val))
			{
				target[targetKey] = val;
				kept.Add(new ProfileImportEntry(section, targetKey, ImportEntryKind.Kept, null, val.ToString(), null, null));
			}
			else
			{
				RecordDropped(section, targetKey, token, "unparseable", "invalid boolean", dropped);
			}
		}

		private static void ParseStringProperty(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			string s = token.Value<string>();
			target[key] = s;
			kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, s, null, null));
		}

		private static void ParseEnumProperty<T>(
			JObject root,
			string key,
			T defaultValue,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped) where T : struct, Enum
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			string raw = token.ToString();
			if (Enum.TryParse<T>(raw, true, out T parsed) && Enum.IsDefined(typeof(T), parsed))
			{
				target[key] = parsed;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, parsed.ToString(), null, null));
			}
			else if (int.TryParse(raw, out int intVal) && Enum.IsDefined(typeof(T), (T)(object)intVal))
			{
				T parsedFromInt = (T)(object)intVal;
				target[key] = parsedFromInt;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, parsedFromInt.ToString(), null, null));
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", $"unknown enum value '{raw}', defaulted to {defaultValue}", dropped);
			}
		}

		private static void ParseColorProperty(
			JObject root,
			string key,
			Color defaultValue,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			if (TryParseColor(token, out Color c))
			{
				target[key] = c;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, c.Name, null, null));
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", $"invalid colour value '{token}', defaulted to {defaultValue.Name}", dropped);
			}
		}

		private static void ParsePointProperty(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			if (TryParsePoint(token, out Point pt))
			{
				target[key] = pt;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, $"{pt.X}, {pt.Y}", null, null));
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", "invalid point format", dropped);
			}
		}

		private static void ParseFontProperty(
			JObject root,
			string key,
			Font defaultFont,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			if (TryParseFont(token, out Font font))
			{
				target[key] = font;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, $"{font.FontFamily.Name}, {font.Size}pt", null, null));
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", "invalid font format", dropped);
			}
		}

		private static void ParseColorArray(
			JObject root,
			string key,
			int expectedLength,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JArray arr)) return;

			Color[] colors = new Color[expectedLength];
			bool allOk = true;
			for (int i = 0; i < expectedLength && i < arr.Count; i++)
			{
				if (TryParseColor(arr[i], out Color c))
				{
					colors[i] = c;
				}
				else
				{
					allOk = false;
				}
			}

			if (allOk && arr.Count == expectedLength)
			{
				target[key] = colors;
				kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, $"{expectedLength} colours", null, null));
			}
			else
			{
				RecordDropped(section, key, token, "unparseable", "invalid color array format", dropped);
			}
		}

		private static void ParseStringList(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JArray arr)) return;

			List<string> list = new List<string>();
			foreach (JToken item in arr)
			{
				string s = item.Value<string>();
				if (string.IsNullOrWhiteSpace(s)) continue;

				if (ProfileImportSections.IsSamplePlaceholder(s))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{s}]", ImportEntryKind.Dropped, s, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				list.Add(s);
				kept.Add(new ProfileImportEntry(section, $"{key}[{s}]", ImportEntryKind.Kept, null, s, null, null));
			}
			target[key] = list;
		}

		private static void ParseHotkeyList(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token)) return;

			List<string> validated = CleanAndValidateHotkeys(token, section, key, kept, changed, dropped);
			target[key] = validated;
		}

		private static List<string> CleanAndValidateHotkeys(
			JToken token,
			ProfileImportSection section,
			string contextKey,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			List<string> result = new List<string>();
			if (!(token is JArray arr))
			{
				if (token != null && token.Type == JTokenType.String)
				{
					arr = new JArray(token);
				}
				else
				{
					return result;
				}
			}

			foreach (JToken item in arr)
			{
				string raw = item.Value<string>();
				if (string.IsNullOrWhiteSpace(raw)) continue;

				if (!ValidateHotkey(raw, out string refusal, out Keys keys))
				{
					if (refusal != null)
					{
						dropped.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Dropped, raw, null, "refused", refusal));
					}
					else
					{
						dropped.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Dropped, raw, null, "unparseable", $"unparseable hotkey '{raw}'"));
					}
					continue;
				}

				string formatted = HotkeyText.Format(keys);
				result.Add(formatted);
				if (!string.Equals(raw, formatted, StringComparison.OrdinalIgnoreCase))
				{
					changed.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Kept, null, formatted, null, null));
				}
			}

			return result;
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
			if (refusal != null)
			{
				return false;
			}

			return true;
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
				// KeysConverter throws on unrecognized key string
			}

			return Keys.None;
		}

		private static void ParseClientHotkeyDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, string> dict = new Dictionary<string, string>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				string raw = prop.Value?.ToString();
				if (!ValidateHotkey(raw, out string refusal, out Keys parsed))
				{
					if (refusal != null)
					{
						dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, raw, null, "refused", refusal));
					}
					else
					{
						dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, raw, null, "unparseable", $"unparseable hotkey '{raw}'"));
					}
					continue;
				}

				string formatted = HotkeyText.Format(parsed);
				dict[client] = formatted;
				if (!string.Equals(raw, formatted, StringComparison.OrdinalIgnoreCase))
				{
					changed.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, formatted, null, null));
				}
			}
			target[key] = dict;
		}

		private static List<CycleGroupConfiguration> ParseLegacyCycleGroups(
			JObject root,
			ProfileImportSection section,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			List<CycleGroupConfiguration> groups = new List<CycleGroupConfiguration>();

			for (int i = 1; i <= 5; i++)
			{
				string fwdKey = $"CycleGroup{i}ForwardHotkeys";
				string bwdKey = $"CycleGroup{i}BackwardHotkeys";
				string orderKey = $"CycleGroup{i}ClientsOrder";

				bool hasFwd = TryGetProperty(root, fwdKey, out JToken fwdTok);
				bool hasBwd = TryGetProperty(root, bwdKey, out JToken bwdTok);
				bool hasOrder = TryGetProperty(root, orderKey, out JToken orderTok);

				if (!hasFwd && !hasBwd && !hasOrder) continue;

				CycleGroupConfiguration group = new CycleGroupConfiguration { Name = $"Group {i}" };
				group.ForwardHotkeys = hasFwd ? CleanAndValidateHotkeys(fwdTok, section, $"{group.Name}.ForwardHotkeys", kept, changed, dropped) : new List<string>();
				group.BackwardHotkeys = hasBwd ? CleanAndValidateHotkeys(bwdTok, section, $"{group.Name}.BackwardHotkeys", kept, changed, dropped) : new List<string>();
				group.ClientsOrder = new Dictionary<string, int>();

				if (hasOrder && orderTok is JObject orderObj)
				{
					foreach (JProperty prop in orderObj.Properties())
					{
						if (ProfileImportSections.IsSamplePlaceholder(prop.Name))
						{
							dropped.Add(new ProfileImportEntry(section, $"{group.Name}.ClientsOrder[{prop.Name}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
							continue;
						}
						if (int.TryParse(prop.Value?.ToString(), out int pos))
						{
							group.ClientsOrder[prop.Name] = pos;
							kept.Add(new ProfileImportEntry(section, $"{group.Name}.ClientsOrder[{prop.Name}]", ImportEntryKind.Kept, null, pos.ToString(), null, null));
						}
					}
				}

				groups.Add(group);
			}

			return groups;
		}

		private static void ParseStringDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, string> dict = new Dictionary<string, string>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				string val = prop.Value?.ToString();
				dict[client] = val;
				kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, val, null, null));
			}
			target[key] = dict;
		}

		private static void ParseBoolDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, bool> dict = new Dictionary<string, bool>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				if (bool.TryParse(prop.Value?.ToString(), out bool b))
				{
					dict[client] = b;
					kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, b.ToString(), null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "unparseable", "invalid boolean"));
				}
			}
			target[key] = dict;
		}

		private static void ParseColorDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, Color> dict = new Dictionary<string, Color>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				if (TryParseColor(prop.Value, out Color c))
				{
					dict[client] = c;
					kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, c.Name, null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "unparseable", "invalid colour"));
				}
			}
			target[key] = dict;
		}

		private static void ParseEnumDictionary<T>(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped) where T : struct, Enum
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, T> dict = new Dictionary<string, T>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				string raw = prop.Value?.ToString();
				if (Enum.TryParse<T>(raw, true, out T parsed) && Enum.IsDefined(typeof(T), parsed))
				{
					dict[client] = parsed;
					kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, parsed.ToString(), null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, raw, null, "unparseable", $"unknown enum value '{raw}'"));
				}
			}
			target[key] = dict;
		}

		private static void ParsePointDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, Point> dict = new Dictionary<string, Point>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				if (TryParsePoint(prop.Value, out Point pt))
				{
					dict[client] = pt;
					kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, $"{pt.X}, {pt.Y}", null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "unparseable", "invalid point format"));
				}
			}
			target[key] = dict;
		}

		private static void ParseNestedPointDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject outerObj)) return;

			Dictionary<string, Dictionary<string, Point>> outerDict = new Dictionary<string, Dictionary<string, Point>>();
			foreach (JProperty outerProp in outerObj.Properties())
			{
				string outerClient = outerProp.Name;
				if (ProfileImportSections.IsSamplePlaceholder(outerClient))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{outerClient}]", ImportEntryKind.Dropped, outerProp.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				if (outerProp.Value is JObject innerObj)
				{
					Dictionary<string, Point> innerDict = new Dictionary<string, Point>();
					foreach (JProperty innerProp in innerObj.Properties())
					{
						string innerClient = innerProp.Name;
						if (ProfileImportSections.IsSamplePlaceholder(innerClient))
						{
							dropped.Add(new ProfileImportEntry(section, $"{key}[{outerClient}][{innerClient}]", ImportEntryKind.Dropped, innerProp.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
							continue;
						}
						if (TryParsePoint(innerProp.Value, out Point pt))
						{
							innerDict[innerClient] = pt;
							kept.Add(new ProfileImportEntry(section, $"{key}[{outerClient}][{innerClient}]", ImportEntryKind.Kept, null, $"{pt.X}, {pt.Y}", null, null));
						}
					}
					outerDict[outerClient] = innerDict;
				}
			}
			target[key] = outerDict;
		}

		private static void ParseClientLayoutDictionary(
			JObject root,
			string key,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, key, out JToken token) || !(token is JObject obj)) return;

			Dictionary<string, ClientLayout> dict = new Dictionary<string, ClientLayout>();
			foreach (JProperty prop in obj.Properties())
			{
				string client = prop.Name;
				if (ProfileImportSections.IsSamplePlaceholder(client))
				{
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				try
				{
					ClientLayout layout = prop.Value.ToObject<ClientLayout>();
					if (layout != null)
					{
						dict[client] = layout;
						kept.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Kept, null, $"{layout.X}, {layout.Y} ({layout.Width}x{layout.Height})", null, null));
					}
				}
				catch (Exception)
				{
					// Malformed ClientLayout structure
					dropped.Add(new ProfileImportEntry(section, $"{key}[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "unparseable", "invalid ClientLayout format"));
				}
			}
			target[key] = dict;
		}

		private static void ParseOtherPrograms(
			JObject root,
			ProfileImportSection section,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (!TryGetProperty(root, "OtherPrograms", out JToken token) || !(token is JArray arr)) return;

			try
			{
				List<OtherProgramConfiguration> list = arr.ToObject<List<OtherProgramConfiguration>>();
				if (list != null)
				{
					target["OtherPrograms"] = list;
					kept.Add(new ProfileImportEntry(section, "OtherPrograms", ImportEntryKind.Kept, null, $"{list.Count} program configs", null, null));
				}
			}
			catch (Exception)
			{
				// Malformed OtherProgramConfiguration list
				dropped.Add(new ProfileImportEntry(section, "OtherPrograms", ImportEntryKind.Dropped, token.ToString(), null, "unparseable", "invalid OtherPrograms format"));
			}
		}

		private static bool TryParseDouble(JToken token, out double result)
		{
			result = 0.0;
			if (token == null) return false;
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
			{
				result = token.Value<double>();
				return true;
			}
			return double.TryParse(token.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out result);
		}

		private static bool TryParseSize(JToken token, out Size size)
		{
			size = Size.Empty;
			if (token == null) return false;

			if (token is JObject obj)
			{
				int w = obj.Value<int?>("Width") ?? 0;
				int h = obj.Value<int?>("Height") ?? 0;
				if (w > 0 && h > 0)
				{
					size = new Size(w, h);
					return true;
				}
			}
			string str = token.Value<string>();
			if (!string.IsNullOrWhiteSpace(str))
			{
				string[] parts = str.Split(new[] { ',', 'x', 'X' }, StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int w) && int.TryParse(parts[1].Trim(), out int h))
				{
					size = new Size(w, h);
					return true;
				}
			}

			return false;
		}

		private static bool TryParsePoint(JToken token, out Point pt)
		{
			pt = Point.Empty;
			if (token == null) return false;

			if (token is JObject obj)
			{
				int x = obj.Value<int?>("X") ?? 0;
				int y = obj.Value<int?>("Y") ?? 0;
				pt = new Point(x, y);
				return true;
			}
			string str = token.Value<string>();
			if (!string.IsNullOrWhiteSpace(str))
			{
				string[] parts = str.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int x) && int.TryParse(parts[1].Trim(), out int y))
				{
					pt = new Point(x, y);
					return true;
				}
			}

			return false;
		}

		private static bool TryParseColor(JToken token, out Color color)
		{
			color = Color.Empty;
			if (token == null) return false;

			if (token.Type == JTokenType.Integer)
			{
				int argb = token.Value<int>();
				color = Color.FromArgb(argb);
				return true;
			}

			string str = token.Value<string>();
			if (string.IsNullOrWhiteSpace(str)) return false;

			// Hex colour (#RRGGBB or #AARRGGBB)
			if (str.StartsWith("#"))
			{
				try
				{
					color = ColorTranslator.FromHtml(str);
					return true;
				}
				catch (Exception)
				{
					// Invalid html colour
					return false;
				}
			}

			Color named = Color.FromName(str);
			if (named.IsKnownColor)
			{
				color = named;
				return true;
			}

			return false;
		}

		private static bool TryParseFont(JToken token, out Font font)
		{
			font = null;
			if (token == null) return false;

			try
			{
				font = token.ToObject<Font>();
				if (font != null) return true;
			}
			catch (Exception)
			{
				// Font JSON deserializer failure
			}

			return false;
		}
		#endregion
	}
}
