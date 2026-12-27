using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// How EVE-Maj Preview writes its values, and the report's lines for them. An entry of a converted setting has EVE-O's key, so the Summary
	// names it as the settings window does, and its detail says which setting of the file it came from; an entry of a dropped one has the
	// file's own path
	public static partial class ProfileImportReader
	{
		private sealed partial class EveMajConversion
		{
			// The section's object, or an empty one where the file has none (or something else in its place, which is then reported as it stands)
			private static JObject Section(JObject parent, string name)
			{
				return parent[name] as JObject ?? new JObject();
			}

			private static string StringOf(JToken token)
			{
				return token?.Type == JTokenType.String ? token.Value<string>() : null;
			}

			private static List<string> StringsOf(JToken token)
			{
				return (token as JArray)?.Select(EveMajConversion.StringOf).Where(text => !string.IsNullOrWhiteSpace(text)).ToList() ?? new List<string>();
			}

			private static string Text(int number)
			{
				return number.ToString(CultureInfo.InvariantCulture);
			}

			private static string Text(Color color)
			{
				return $"{color.R},{color.G},{color.B}";
			}

			// Its opacity goes from 51 to 255, EVE-O's from 20 to 100 percent
			private static int OpacityPercent(int opacity)
			{
				return (int)Math.Clamp(Math.Round(opacity / 255.0 * 100.0, MidpointRounding.AwayFromZero), ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax);
			}

			// "0xAARRGGBB", also with 0X, # or no prefix, or without the alpha. EVE-O's colours are opaque, as its texts' are
			private static bool TryParseMajColor(JToken token, out Color color)
			{
				color = Color.Empty;
				string text = EveMajConversion.StringOf(token)?.Trim();
				if (string.IsNullOrEmpty(text))
				{
					return false;
				}

				string digits = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : text.TrimStart('#');
				if (((digits.Length != 6) && (digits.Length != 8)) || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint argb))
				{
					return false;
				}

				color = Color.FromArgb(unchecked((int)(argb | 0xFF000000)));
				return true;
			}

			// The Take methods below take a setting out of its section: true with its value, false where the file has none or one that isn't of
			// its kind, which is then reported. A null is a setting left unset
			private JToken TakeToken(JObject from, string key)
			{
				JToken token = from[key];
				if (token == null)
				{
					return null;
				}

				from.Remove(key);
				return token.Type == JTokenType.Null ? null : token;
			}

			private bool TakeBool(JObject from, string key, string path, ProfileImportSection section, out bool value)
			{
				value = false;
				JToken token = this.TakeToken(from, key);
				if (token == null)
				{
					return false;
				}

				if (token.Type == JTokenType.Boolean)
				{
					value = token.Value<bool>();
					return true;
				}

				this.Unparseable(path, section, token, "true or false expected");
				return false;
			}

			private bool TakeInt(JObject from, string key, string path, ProfileImportSection section, out int value)
			{
				value = 0;
				JToken token = this.TakeToken(from, key);
				if (token == null)
				{
					return false;
				}

				if (EveMajConversion.TryReadInt(token, out value))
				{
					return true;
				}

				this.Unparseable(path, section, token, "not a whole number");
				return false;
			}

			private static bool TryReadInt(JToken token, out int value)
			{
				value = 0;
				return (token?.Type == JTokenType.Integer) && ProfileImportReader.TryReadValue(token, out value);
			}

			private bool TakeColor(JObject from, string key, string path, ProfileImportSection section, out Color color)
			{
				color = Color.Empty;
				JToken token = this.TakeToken(from, key);
				if (token == null)
				{
					return false;
				}

				if (EveMajConversion.TryParseMajColor(token, out color))
				{
					return true;
				}

				this.Unparseable(path, section, token, "not a color");
				return false;
			}

			// A colour into EVE-O's setting of this name
			private bool TakeColor(JObject from, string key, string path, ProfileImportSection section, string target)
			{
				if (!this.TakeColor(from, key, path, section, out Color color))
				{
					return false;
				}

				this._eveo[target] = JToken.FromObject(color);
				this.Kept(target, section, path, EveMajConversion.Text(color));
				return true;
			}

			// A switch into EVE-O's setting of this name; inverted where EVE-O's says the opposite
			private void TakeSwitch(JObject from, string key, string path, ProfileImportSection section, string target, bool inverted = false)
			{
				if (!this.TakeBool(from, key, path, section, out bool value))
				{
					return;
				}

				// The entry has EVE-O's value alone: the file's opposite one beside it would read as EVE-O's setting changing
				bool result = value != inverted;
				this._eveo[target] = result;
				this.Kept(target, section, path, result.ToString());
			}

			private void Take(string target, JToken value, ProfileImportSection section, string path, string oldText, string newText, bool clamped)
			{
				this._eveo[target] = value;
				if (clamped)
				{
					this.Clamped(target, section, path, oldText, newText);
				}
				else
				{
					this.Kept(target, section, path, newText);
				}
			}

			private void Kept(string key, ProfileImportSection section, string path, string value, bool isSourceDefault = false)
			{
				this._kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, value, null, "from " + path) { IsSourceDefault = isSourceDefault });
			}

			private void Converted(string key, ProfileImportSection section, string path, string oldText, string newText)
			{
				this._changed.Add(new ProfileImportEntry(section, key, ImportEntryKind.Changed, oldText, newText, "converted", "converted from " + path));
			}

			private void Clamped(string key, ProfileImportSection section, string path, string oldText, string newText)
			{
				this._changed.Add(new ProfileImportEntry(section, key, ImportEntryKind.Changed, oldText, newText, "clamped", "clamped from " + path));
			}

			private void Unparseable(string path, ProfileImportSection section, JToken token, string detail)
			{
				this._dropped.Add(new ProfileImportEntry(section, path, ImportEntryKind.Dropped, token.ToString(Formatting.None), null, "unparseable", detail));
			}

			// Only a switch or a number is shown with the line: a text or a list may hold a folder or a chat channel
			private void NoEquivalent(string path, ProfileImportSection section, JToken token)
			{
				string value = (token?.Type == JTokenType.Boolean) || (token?.Type == JTokenType.Integer) ? token.ToString(Formatting.None) : null;
				this._dropped.Add(new ProfileImportEntry(section, path, ImportEntryKind.Dropped, value, null, "no equivalent", EveMajConversion.NoEquivalentDetail));
			}
		}
	}
}
