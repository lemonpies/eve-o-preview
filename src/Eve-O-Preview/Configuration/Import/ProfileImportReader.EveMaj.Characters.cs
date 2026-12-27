using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// The characters of an EVE-Maj Preview profile: each entry's place, size, look, hotkey and client window. Its names have no "EVE - "
	public static partial class ProfileImportReader
	{
		private sealed partial class EveMajConversion
		{
			private readonly Dictionary<string, Point> _places = new Dictionary<string, Point>(StringComparer.Ordinal);
			private readonly Dictionary<string, Size> _sizes = new Dictionary<string, Size>(StringComparer.Ordinal);
			private readonly Dictionary<string, ClientLayout> _windows = new Dictionary<string, ClientLayout>(StringComparer.Ordinal);
			private readonly Dictionary<string, Color> _borderColors = new Dictionary<string, Color>(StringComparer.Ordinal);
			private readonly Dictionary<string, string> _displayNames = new Dictionary<string, string>(StringComparer.Ordinal);
			private readonly Dictionary<string, int> _opacities = new Dictionary<string, int>(StringComparer.Ordinal);
			private readonly Dictionary<string, bool> _noLivePreviews = new Dictionary<string, bool>(StringComparer.Ordinal);
			private readonly Dictionary<string, Color> _blankColors = new Dictionary<string, Color>(StringComparer.Ordinal);
			private readonly Dictionary<string, string> _characterHotkeys = new Dictionary<string, string>(StringComparer.Ordinal);
			private readonly Dictionary<string, bool> _hidden = new Dictionary<string, bool>(StringComparer.Ordinal);

			private void ConvertCharacters()
			{
				if (!(this._root["characters"] is JArray characters))
				{
					return;
				}

				this._root.Remove("characters");
				List<string> order = new List<string>();
				List<string> neverMinimized = new List<string>();
				// The titles seen, so a long list is not scanned once per name: of two entries of one name, the first counts
				HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
				foreach (JToken token in characters)
				{
					JObject character = token as JObject;
					string name = EveMajConversion.StringOf(character?["name"]);
					string title = this.TitleOf(name, "characters", ProfileImportSection.PerClient);
					if ((title == null) || !seen.Add(title))
					{
						continue;
					}

					character.Remove("name");
					order.Add(title);
					this.ConvertCharacter(character, title, "characters[" + name.Trim() + "]", neverMinimized);
				}

				this.ConvertCharacterHotkeys();

				if (order.Count > 0)
				{
					this._eveo["CharacterOrder"] = JArray.FromObject(order);
					this.Kept("CharacterOrder", ProfileImportSection.PerClient, "characters", string.Join(", ", order));
				}

				if (neverMinimized.Count > 0)
				{
					this._eveo["PriorityClients"] = JArray.FromObject(neverMinimized);
				}

				ProfileImportHelpers.ClampPerClientSizes(this._sizes, this._kept, this._changed);
				this.Write("FlatLayout", this._places);
				this.Write("PerClientThumbnailSize", this._sizes);
				this.Write("ClientLayout", this._windows);
				this.Write("PerClientActiveClientHighlightColor", this._borderColors);
				this.Write("PerClientOpacity", this._opacities);
				this.Write("PerClientPreventPreviews", this._noLivePreviews);
				this.Write("PerClientPreventPreviewColor", this._blankColors);
				this.Write("ClientHotkey", this._characterHotkeys);
				this.Write("DisableThumbnail", this._hidden);
				this.WriteDisplayNames();

				if ((this._places.Count > 0) && (this._formatVersion < 2))
				{
					// The first format saved places without the display's scaling
					this._changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "FlatLayout", ImportEntryKind.Changed, "characters", "FlatLayout", "dpi note",
						"positions saved by an early EVE-Maj version may be off on a scaled display"));
				}
			}

			private void Write<T>(string key, Dictionary<string, T> values)
			{
				if (values.Count > 0)
				{
					this._eveo[key] = JObject.FromObject(values);
				}
			}

			// A display name stands in the character name's place, as the aliases of an older EVE-O did: written as those, each becomes the
			// character's label with its name hidden and the labels switched on (MigrateAliases). The label takes the name's look with it. With its
			// names not shown at all, its display names weren't either: the labels then stay off
			private void WriteDisplayNames()
			{
				if (this._displayNames.Count == 0)
				{
					return;
				}

				this.Write("PerClientAliases", this._displayNames);
				if (!this._namesShown)
				{
					this._eveo["ClientLabelEnabled"] = false;
				}

				foreach (string part in new[] { "Color", "Anchor", "Font" })
				{
					if (this._eveo["OverlayLabel" + part] is JToken look)
					{
						this._eveo["ClientLabel" + part] = look.DeepClone();
					}
				}
			}

			// The client title of a character's name, or null (reported) for one that is no character's
			private string TitleOf(string name, string path, ProfileImportSection section)
			{
				string trimmed = name?.Trim() ?? string.Empty;
				string key = $"{path}[{trimmed}]";
				if (ProfileImportSections.IsSamplePlaceholder(trimmed))
				{
					this._dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, trimmed, null, "placeholder", "sample placeholder skipped"));
					return null;
				}

				string title = this._otherPrograms.Contains(trimmed) ? null : ProfileImportReader.NormalizeClientName(trimmed);
				if (title == null)
				{
					this.NoEquivalent(key, section, null);
				}

				return title;
			}

			private void ConvertCharacter(JObject character, string title, string path, List<string> neverMinimized)
			{
				const ProfileImportSection own = ProfileImportSection.PerClient;
				const ProfileImportSection previews = ProfileImportSection.Previews;
				if (this.TakePair(character, "position", path, previews, "x", "y", out int x, out int y))
				{
					this._places[title] = new Point(x, y);
					this.Kept($"FlatLayout[{title}]", previews, path + ".position", $"{x}, {y}");
				}

				this.ConvertThumbnailSize(character, title, path);
				this.ConvertClientWindow(character, title, path);

				JObject colors = EveMajConversion.Section(character, "borderColors");
				if (this.TakeColor(colors, "activeBorderColor", path + ".borderColors.activeBorderColor", own, out Color border))
				{
					this._borderColors[title] = border;
					this.Kept($"PerClientActiveClientHighlightColor[{title}]", own, path + ".borderColors.activeBorderColor", EveMajConversion.Text(border));
				}

				string displayName = EveMajConversion.StringOf(character["displayName"]);
				if (displayName != null)
				{
					character.Remove("displayName");
					if (!string.IsNullOrWhiteSpace(displayName))
					{
						string label = ThumbnailConfiguration.CapClientLabel(displayName);
						this._displayNames[title] = label;
						this.Kept($"PerClientLabels[{title}]", own, path + ".displayName", label);
					}
				}

				if (this.TakeInt(character, "opacity", path + ".opacity", own, out int opacity))
				{
					int percent = EveMajConversion.OpacityPercent(opacity);
					this._opacities[title] = percent;
					this.Converted($"PerClientOpacity[{title}]", own, path + ".opacity", EveMajConversion.Text(opacity), EveMajConversion.Text(percent));
				}

				string preview = EveMajConversion.StringOf(character["preview"]);
				if ((preview == "Live") || (preview == "Blank") || (preview == "Default"))
				{
					character.Remove("preview");
					if (preview != "Default")
					{
						bool blank = preview == "Blank";
						this._noLivePreviews[title] = blank;
						this.Converted($"PerClientPreventPreviews[{title}]", own, path + ".preview", preview, blank.ToString());
					}
				}

				if (this.TakeColor(character, "blankThumbnailColor", path + ".blankThumbnailColor", own, out Color fill))
				{
					this._blankColors[title] = fill;
					this.Kept($"PerClientPreventPreviewColor[{title}]", own, path + ".blankThumbnailColor", EveMajConversion.Text(fill));
				}

				if (this.TakeBool(character, "excludeFromMinimize", path + ".excludeFromMinimize", own, out bool keepOpen) && keepOpen)
				{
					neverMinimized.Add(title);
					this.Kept($"PriorityClients[{title}]", own, path + ".excludeFromMinimize", title);
				}

				if (this.TakeBool(character, "hideThumbnail", path + ".hideThumbnail", own, out bool hidden) && hidden)
				{
					this._hidden[title] = true;
					this.Kept($"DisableThumbnail[{title}]", own, path + ".hideThumbnail", hidden.ToString());
				}

				this.TakeCharacterHotkeys(character, title, path + ".hotkey");
				this.DropItemRest(character, path, own);
			}

			// A side the entry doesn't give is the profile's own
			private void ConvertThumbnailSize(JObject character, string title, string path)
			{
				const ProfileImportSection own = ProfileImportSection.PerClient;
				if (!(character["thumbnailSize"] is JObject size))
				{
					return;
				}

				character.Remove("thumbnailSize");
				bool hasWidth = this.TakeInt(size, "width", path + ".thumbnailSize.width", own, out int width);
				bool hasHeight = this.TakeInt(size, "height", path + ".thumbnailSize.height", own, out int height);
				if (hasWidth || hasHeight)
				{
					this._sizes[title] = new Size(hasWidth ? width : this._previewSize.Width, hasHeight ? height : this._previewSize.Height);
				}
			}

			// EVE-O keeps a client window's place and size as one: a place without a size stays behind, as does the window of a character that is
			// not to be moved
			private void ConvertClientWindow(JObject character, string title, string path)
			{
				const ProfileImportSection previews = ProfileImportSection.Previews;
				bool stays = ProfileImportReader.TryReadValue(character["excludeFromAutoMove"], out bool excluded) && excluded;
				if (stays || !(character["windowPosition"] is JObject) || !(character["windowSize"] is JObject))
				{
					return;
				}

				bool placed = this.TakePair(character, "windowPosition", path, previews, "x", "y", out int x, out int y);
				bool sized = this.TakePair(character, "windowSize", path, previews, "width", "height", out int width, out int height);
				if (placed && sized && (width > 0) && (height > 0))
				{
					this._windows[title] = new ClientLayout(x, y, width, height, false);
					this.Kept($"ClientLayout[{title}]", previews, path + ".windowPosition, windowSize", $"{x}, {y}, {width}, {height}");
				}
			}

			// Two whole numbers written as one object, a place or a size
			private bool TakePair(JObject from, string key, string path, ProfileImportSection section, string firstKey, string secondKey, out int first, out int second)
			{
				first = 0;
				second = 0;
				JToken token = this.TakeToken(from, key);
				if (token == null)
				{
					return false;
				}

				if ((token is JObject pair) && EveMajConversion.TryReadInt(pair[firstKey], out first) && EveMajConversion.TryReadInt(pair[secondKey], out second))
				{
					return true;
				}

				this.Unparseable(path + "." + key, section, token, "not two whole numbers");
				return false;
			}

			// What is left of a character or a hotkey group. All their switches are off by default, and one that is off asks for nothing EVE-O lacks
			private void DropItemRest(JObject item, string path, ProfileImportSection section)
			{
				foreach (JProperty property in item.Properties())
				{
					JToken value = property.Value;
					bool off = (value.Type == JTokenType.Boolean) && !value.Value<bool>();
					if (off || (value.Type == JTokenType.Null))
					{
						continue;
					}

					if ((property.Name == "borderColors") && (value is JObject colors))
					{
						this.DropItemRest(colors, path + ".borderColors", section);
						continue;
					}

					this.NoEquivalent(path + "." + property.Name, section, value);
				}
			}
		}
	}
}
