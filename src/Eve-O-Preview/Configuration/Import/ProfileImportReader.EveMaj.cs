using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		// One profile of EVE-Maj Preview (profiles\<name>.json, recognised by ProfileImportDialect.Detect) as an EVE-O profile. What it reads is
		// a fixed list: a setting is taken out of the root when it is converted, and everything still there at the end is reported as not
		// imported, so a setting no line here names is never taken over in silence
		private static ProfileImportReport ReadEveMaj(JObject root, string sourcePath)
		{
			return new EveMajConversion(root).Convert(sourcePath);
		}

		private sealed partial class EveMajConversion
		{
			// The sizes a setting has when its key is missing, and the accent colour of a new EVE-Maj profile
			private const int DefaultWidth = 282;
			private const int DefaultHeight = 158;
			private const int DefaultAccent = unchecked((int)0xFFD9A441);
			// Its font sizes are pixels at 96 DPI, EVE-O's are points
			private const float PointsPerPixel = 72f / 96f;
			// A text stands this far in from the edges its place touches unless the player moved it
			private const int DefaultTextInset = 5;

			private const string GameLogDetail = "game-log features are set up in EVE-BridgeView itself";
			private const string NoEquivalentDetail = "has no equivalent in EVE-BridgeView";

			// What it takes from the chat and game logs, its log folders included: only the section is named, nothing in it is read
			private static readonly HashSet<string> GameLogPaths = new HashSet<string>(StringComparer.Ordinal)
			{
				"chatlog", "notifications", "chatAlerts", "combat", "bounty", "thumbnail.combatText.shown", "thumbnail.bountyText", "thumbnail.alertText"
			};

			// The sections reported setting by setting; any other one has nothing EVE-O could take and is one line
			private static readonly HashSet<string> ListedSections = new HashSet<string>(StringComparer.Ordinal)
			{
				"thumbnail", "thumbnail.characterNameText", "thumbnail.characterNameText.style", "thumbnail.systemNameText", "thumbnail.systemNameText.style",
				"thumbnail.combatText", "thumbnail.combatText.incoming", "thumbnail.combatText.outgoing", "display", "interaction", "snapping", "timer",
				"autoMinimize", "autoMovePosition", "hotkeys"
			};

			private readonly JObject _root;
			private readonly int _formatVersion;
			private readonly List<ProfileImportEntry> _kept = new List<ProfileImportEntry>();
			private readonly List<ProfileImportEntry> _changed = new List<ProfileImportEntry>();
			private readonly List<ProfileImportEntry> _dropped = new List<ProfileImportEntry>();
			private readonly JObject _eveo = new JObject { ["ConfigVersion"] = 2 };

			// The names its window filters give windows that aren't EVE's: such a name in the character list is no character
			private readonly HashSet<string> _otherPrograms = new HashSet<string>(StringComparer.Ordinal);
			private Size _previewSize = new Size(EveMajConversion.DefaultWidth, EveMajConversion.DefaultHeight);
			private bool _namesShown = true;

			internal EveMajConversion(JObject root)
			{
				this._root = root;
				// A profile without the key is of its first format
				this._formatVersion = ProfileImportReader.TryReadValue(root["formatVersion"], out int version) ? version : 1;
				root.Remove("app");
				root.Remove("formatVersion");
			}

			internal ProfileImportReport Convert(string sourcePath)
			{
				this.MoveOlderKeys();
				JObject thumbnail = EveMajConversion.Section(this._root, "thumbnail");
				this.ConvertPreviews(thumbnail);
				this.ConvertBorder(thumbnail);
				this.ConvertTexts(thumbnail);
				this.ConvertBehaviour();
				this.ConvertWindowFilters();
				this.ConvertHotkeys();
				this.ConvertCharacters();
				this.ConvertHotkeyGroups();
				this.WriteCycleGroups();
				this.DropRest(this._root, string.Empty);
				return new ProfileImportReport(sourcePath, true, null, ProfileImportDialect.EveMaj, this._kept, this._changed, this._dropped,
					ProfileImportHelpers.CreateFilteredConfigFactory(this._eveo));
			}

			// The keys an older format kept elsewhere, put where format 11 has them; a key already in its new place wins
			private void MoveOlderKeys()
			{
				if (!(this._root["thumbnail"] is JObject thumbnail))
				{
					return;
				}

				if (this._formatVersion < 11)
				{
					EveMajConversion.MoveTextKeys(thumbnail, "characterName", "characterNameText", "showCharacterName", "useUniqueCharacterNameColors");
					EveMajConversion.MoveTextKeys(thumbnail, "systemName", "systemNameText", "showSystemName", "useUniqueSystemColors");
				}

				if (this._formatVersion < 10)
				{
					this.MoveDamageColors(thumbnail);
				}

				// Before format 5 an untouched border colour was written out as the accent colour of a new profile
				if ((this._formatVersion < 5) && EveMajConversion.TryParseMajColor(thumbnail["borderColor"], out Color border) && (border.ToArgb() == EveMajConversion.DefaultAccent))
				{
					thumbnail.Remove("borderColor");
				}
			}

			// The damage meter's two colours: under thumbnail.combatText itself up to format 9 (in snake_case up to 8), and in the combat section up
			// to 7. Only the colours, as in the later formats: the meter stays off, and the other keys are left to be reported
			private void MoveDamageColors(JObject thumbnail)
			{
				JObject tracker = EveMajConversion.Section(this._root, "combat");
				foreach (string text in new[] { "incoming", "outgoing" })
				{
					JObject color = new JObject();
					if (thumbnail["combatText"] is JObject combat)
					{
						EveMajConversion.MoveKey(combat, text + "Color", color, "color");
						EveMajConversion.MoveKey(combat, text + "_color", color, "color");
					}

					EveMajConversion.MoveKey(tracker, text + "_color", color, "color");
					if (!color.HasValues)
					{
						continue;
					}

					if (!(thumbnail["combatText"] is JObject combatText))
					{
						thumbnail["combatText"] = combatText = new JObject();
					}

					if (!(combatText[text] is JObject section))
					{
						combatText[text] = section = new JObject();
					}

					EveMajConversion.MoveKey(color, "color", section, "color");
				}
			}

			private static void MoveTextKeys(JObject thumbnail, string prefix, string textKey, string shownKey, string uniqueColorsKey)
			{
				if (!(thumbnail[textKey] is JObject text))
				{
					thumbnail[textKey] = text = new JObject();
				}

				if (!(text["style"] is JObject style))
				{
					text["style"] = style = new JObject();
				}

				EveMajConversion.MoveKey(thumbnail, shownKey, text, "shown");
				EveMajConversion.MoveKey(thumbnail, uniqueColorsKey, text, "usesUniqueColors");
				EveMajConversion.MoveKey(thumbnail, prefix + "Color", text, "color");
				foreach (string name in new[] { "Position", "OffsetX", "OffsetY", "FontName", "FontSize", "FontWeight", "BgColor" })
				{
					EveMajConversion.MoveKey(thumbnail, prefix + name, style, char.ToLowerInvariant(name[0]) + name.Substring(1));
				}
			}

			private static void MoveKey(JObject from, string fromKey, JObject to, string toKey)
			{
				JToken value = from[fromKey];
				if (value == null)
				{
					return;
				}

				from.Remove(fromKey);
				if (to[toKey] == null)
				{
					to[toKey] = value;
				}
			}

			private void ConvertPreviews(JObject thumbnail)
			{
				const ProfileImportSection section = ProfileImportSection.Previews;
				bool hasWidth = this.TakeInt(thumbnail, "width", "thumbnail.width", section, out int width);
				bool hasHeight = this.TakeInt(thumbnail, "height", "thumbnail.height", section, out int height);
				if (hasWidth || hasHeight)
				{
					this._previewSize = new Size(hasWidth ? width : EveMajConversion.DefaultWidth, hasHeight ? height : EveMajConversion.DefaultHeight);
					Size min = ThumbnailLimits.ThumbnailMinimumSizeDefault;
					Size max = ThumbnailLimits.ThumbnailMaximumSizeDefault;
					Size size = new Size(Math.Clamp(this._previewSize.Width, min.Width, max.Width), Math.Clamp(this._previewSize.Height, min.Height, max.Height));
					this.Take("ThumbnailSize", JToken.FromObject(size), section, "thumbnail.width, thumbnail.height",
						$"{this._previewSize.Width}, {this._previewSize.Height}", $"{size.Width}, {size.Height}", size != this._previewSize);
				}

				if (this.TakeInt(thumbnail, "thumbnailOpacity", "thumbnail.thumbnailOpacity", section, out int opacity))
				{
					int percent = EveMajConversion.OpacityPercent(opacity);
					this._eveo["ThumbnailsOpacity"] = percent / 100.0;
					this.Converted("ThumbnailsOpacity", section, "thumbnail.thumbnailOpacity", EveMajConversion.Text(opacity),
						(percent / 100.0).ToString("0.##", CultureInfo.InvariantCulture));
				}

				this.TakeSwitch(thumbnail, "activeThumbnailHidden", "thumbnail.activeThumbnailHidden", section, "HideActiveClientThumbnail");
				this.TakeSwitch(thumbnail, "hideWhenNoEveFocus", "thumbnail.hideWhenNoEveFocus", section, "HideThumbnailsOnLostFocus");
				this.TakeSwitch(thumbnail, "showLivePreview", "thumbnail.showLivePreview", section, "PreventPreviews", true);
				this.TakeColor(thumbnail, "blankThumbnailColor", "thumbnail.blankThumbnailColor", section, "PreventPreviewColor");
			}

			private void ConvertBorder(JObject thumbnail)
			{
				const ProfileImportSection section = ProfileImportSection.ColorsAndOverlay;
				this.TakeSwitch(thumbnail, "showBorderWhenFocused", "thumbnail.showBorderWhenFocused", section, "EnableActiveClientHighlight");
				if (this.TakeInt(thumbnail, "borderWidth", "thumbnail.borderWidth", section, out int width))
				{
					int thickness = Math.Clamp(width, ThumbnailLimits.ActiveClientHighlightThicknessMin, ThumbnailLimits.ActiveClientHighlightThicknessMax);
					this.Take("ActiveClientHighlightThickness", thickness, section, "thumbnail.borderWidth", EveMajConversion.Text(width), EveMajConversion.Text(thickness), thickness != width);
				}

				// A border colour that isn't set follows the profile's accent colour, whose other uses are its own windows
				if (!this.TakeColor(thumbnail, "borderColor", "thumbnail.borderColor", section, "ActiveClientHighlightColor"))
				{
					this.TakeColor(this._root, "accentColor", "accentColor", section, "ActiveClientHighlightColor");
				}

				string styleText = EveMajConversion.StringOf(thumbnail["borderStyle"]);
				OutlineStyle? style = EveMajConversion.OutlineOf(styleText);
				if (style.HasValue)
				{
					thumbnail.Remove("borderStyle");
					this._eveo["ActiveClientHighlightDashStyle"] = (int)style.Value;
					if (style.Value == OutlineStyle.Solid)
					{
						this.Kept("ActiveClientHighlightDashStyle", section, "thumbnail.borderStyle", style.Value.ToString());
					}
					else
					{
						this.Converted("ActiveClientHighlightDashStyle", section, "thumbnail.borderStyle", styleText, style.Value.ToString());
					}
				}
			}

			// Its broken lines are EVE-O's Dash; a double, hatched or cornered border has no equivalent (null)
			private static OutlineStyle? OutlineOf(string style)
			{
				switch (style)
				{
					case "Solid":
						return OutlineStyle.Solid;
					case "Dashed":
					case "Dotted":
					case "DashDot":
						return OutlineStyle.Dash;
					default:
						return null;
				}
			}

			private void ConvertTexts(JObject thumbnail)
			{
				const ProfileImportSection section = ProfileImportSection.ColorsAndOverlay;
				// Its master switch for every text: with it off, neither text is shown whatever its own switch says
				bool hasMaster = this.TakeBool(thumbnail, "showText", "thumbnail.showText", section, out bool showText);
				bool allOff = hasMaster && !showText;
				string master = hasMaster ? ", thumbnail.showText" : string.Empty;

				JObject name = EveMajConversion.Section(thumbnail, "characterNameText");
				this._namesShown = this.ConvertTextSwitch(name, "thumbnail.characterNameText.shown", master, allOff, "ShowThumbnailOverlays") ?? true;
				this.ConvertTextLook(name, "thumbnail.characterNameText", "OverlayLabel", ZoomAnchor.NW);

				// The system name's switch is the profile's own box, on in a new EVE-O profile: whether EVE-O may read the game log at all is asked
				// and kept by EVE-O itself, and no import answers that
				JObject system = EveMajConversion.Section(thumbnail, "systemNameText");
				this.ConvertTextSwitch(system, "thumbnail.systemNameText.shown", master, allOff, "GameLogSystemName");
				this.ConvertTextLook(system, "thumbnail.systemNameText", "SystemNameLabel", ZoomAnchor.SW);

				// The damage meter's colours only: it is off in a new EVE-O profile, and an import never switches a game log feature on
				JObject combat = EveMajConversion.Section(thumbnail, "combatText");
				this.TakeColor(EveMajConversion.Section(combat, "incoming"), "color", "thumbnail.combatText.incoming.color", section, "GameLogDamageIncomingColor");
				this.TakeColor(EveMajConversion.Section(combat, "outgoing"), "color", "thumbnail.combatText.outgoing.color", section, "GameLogDamageOutgoingColor");
			}

			// A text's own switch, off with the master switch off: the value taken, or null where the file says nothing of it
			private bool? ConvertTextSwitch(JObject text, string path, string master, bool allOff, string target)
			{
				const ProfileImportSection section = ProfileImportSection.ColorsAndOverlay;
				bool given = this.TakeBool(text, "shown", path, section, out bool shown);
				if (!given && !allOff)
				{
					return null;
				}

				bool value = !allOff && shown;
				this._eveo[target] = value;
				if (given && (value != shown))
				{
					this.Converted(target, section, path + master, shown.ToString(), value.ToString());
				}
				else
				{
					this.Kept(target, section, path + master, value.ToString());
				}

				return value;
			}

			// A text's colour, place and font, for EVE-O's label of this name ("OverlayLabel" + Color, Anchor, Font). ownPlace: where the text
			// stands in a new EVE-Maj profile, which is no choice of the player's
			private void ConvertTextLook(JObject text, string path, string label, ZoomAnchor ownPlace)
			{
				const ProfileImportSection section = ProfileImportSection.ColorsAndOverlay;
				this.TakeColor(text, "color", path + ".color", section, label + "Color");

				JObject style = EveMajConversion.Section(text, "style");
				ZoomAnchor? anchor = EveMajConversion.AnchorOf(EveMajConversion.StringOf(style["position"]));
				if (anchor.HasValue)
				{
					style.Remove("position");
					this._eveo[label + "Anchor"] = (int)anchor.Value;
					this.Kept(label + "Anchor", section, path + ".style.position", anchor.Value.ToString(), anchor.Value == ownPlace);
				}

				// The inset every text starts with is no choice of the player's; an offset beyond it stays and is reported
				foreach (string key in new[] { "offsetX", "offsetY" })
				{
					if (ProfileImportReader.TryReadValue(style[key], out int offset) && ((offset == 0) || (Math.Abs((long)offset) == EveMajConversion.DefaultTextInset)))
					{
						style.Remove(key);
					}
				}

				this.ConvertFont(style, path + ".style", label + "Font");
			}

			private void ConvertFont(JObject style, string path, string target)
			{
				string family = EveMajConversion.StringOf(style["fontName"]);
				bool hasSize = ProfileImportReader.TryReadValue(style["fontSize"], out double pixels)
					&& ProfileImportHelpers.TryImportedFontSize(pixels * EveMajConversion.PointsPerPixel, out _);
				if (string.IsNullOrWhiteSpace(family) && !hasSize)
				{
					return;
				}

				float size = ProfileImportHelpers.DefaultImportedFontSize * EveMajConversion.PointsPerPixel;
				if (hasSize)
				{
					ProfileImportHelpers.TryImportedFontSize(pixels * EveMajConversion.PointsPerPixel, out size);
				}

				FontStyle weight = EveMajConversion.WeightOf(EveMajConversion.StringOf(style["fontWeight"]));
				// A family this PC doesn't have, as its own Geist, which comes with the program, becomes Windows' sans serif, EVE-O's default family
				using (Font font = ProfileImportHelpers.ImportedFont(family, size, weight))
				{
					this._eveo[target] = JToken.FromObject(font);
					string old = hasSize ? string.Create(CultureInfo.InvariantCulture, $"{family} {pixels}px").Trim() : family;
					this.Converted(target, ProfileImportSection.ColorsAndOverlay, path + ".fontName, fontSize, fontWeight", old,
						string.Create(CultureInfo.InvariantCulture, $"{font.FontFamily.Name} {font.Size}pt"));
				}

				style.Remove("fontName");
				style.Remove("fontSize");
				style.Remove("fontWeight");
			}

			private static FontStyle WeightOf(string weight)
			{
				switch (weight)
				{
					case "Bold":
						return FontStyle.Bold;
					case "Italic":
						return FontStyle.Italic;
					case "BoldItalic":
						return FontStyle.Bold | FontStyle.Italic;
					default:
						return FontStyle.Regular;
				}
			}

			private static ZoomAnchor? AnchorOf(string position)
			{
				switch (position)
				{
					case "TopLeft":
						return ZoomAnchor.NW;
					case "TopCenter":
						return ZoomAnchor.N;
					case "TopRight":
						return ZoomAnchor.NE;
					case "LeftCenter":
						return ZoomAnchor.W;
					case "Center":
						return ZoomAnchor.C;
					case "RightCenter":
						return ZoomAnchor.E;
					case "BottomLeft":
						return ZoomAnchor.SW;
					case "BottomCenter":
						return ZoomAnchor.S;
					case "BottomRight":
						return ZoomAnchor.SE;
					default:
						return null;
				}
			}

			private void ConvertBehaviour()
			{
				const ProfileImportSection previews = ProfileImportSection.Previews;
				JObject interaction = EveMajConversion.Section(this._root, "interaction");
				this.TakeSwitch(interaction, "enableDragging", "interaction.enableDragging", previews, "LockThumbnailLocation", true);
				this.TakeSwitch(interaction, "hoverZoomEnabled", "interaction.hoverZoomEnabled", previews, "EnableThumbnailZoom");
				if (this.TakeInt(interaction, "hoverZoomPercent", "interaction.hoverZoomPercent", previews, out int percent))
				{
					int wanted = (int)Math.Round(percent / 100.0, MidpointRounding.AwayFromZero);
					int factor = Math.Clamp(wanted, ThumbnailLimits.ZoomFactorMin, ThumbnailLimits.ZoomFactorMax);
					this._eveo["ThumbnailZoomFactor"] = factor;
					if (factor != wanted)
					{
						this.Clamped("ThumbnailZoomFactor", previews, "interaction.hoverZoomPercent", EveMajConversion.Text(percent), EveMajConversion.Text(factor));
					}
					else
					{
						this.Converted("ThumbnailZoomFactor", previews, "interaction.hoverZoomPercent", EveMajConversion.Text(percent), EveMajConversion.Text(factor));
					}
				}

				string zoomFrom = EveMajConversion.StringOf(interaction["hoverZoomAnchor"]);
				ZoomAnchor? anchor = EveMajConversion.AnchorOf(zoomFrom);
				if (anchor.HasValue)
				{
					interaction.Remove("hoverZoomAnchor");
					this._eveo["ThumbnailZoomAnchor"] = (int)anchor.Value;
					this.Converted("ThumbnailZoomAnchor", previews, "interaction.hoverZoomAnchor", zoomFrom, anchor.Value.ToString());
				}

				// Its NoAnimation switches Windows' animation off around its own calls and back on. EVE-O's match is NoAnimationEve: a loaded profile
				// holds no NoAnimationGlobal (LoadedAnimationStyle)
				string animation = EveMajConversion.StringOf(interaction["animationStyle"]);
				if ((animation == "NoAnimation") || (animation == "OriginalAnimation"))
				{
					interaction.Remove("animationStyle");
					AnimationStyle style = (animation == "NoAnimation") ? AnimationStyle.NoAnimationEve : AnimationStyle.OriginalAnimation;
					this._eveo["WindowsAnimationStyle"] = (int)style;
					this.Converted("WindowsAnimationStyle", ProfileImportSection.Behaviour, "interaction.animationStyle", animation, style.ToString());
				}

				this.TakeSwitch(EveMajConversion.Section(this._root, "snapping"), "enabled", "snapping.enabled", previews, "EnableThumbnailSnap");
				this.TakeSwitch(EveMajConversion.Section(this._root, "autoMinimize"), "enabled", "autoMinimize.enabled", ProfileImportSection.Behaviour, "MinimizeInactiveClients");
				this.TakeSwitch(EveMajConversion.Section(this._root, "autoMovePosition"), "enabled", "autoMovePosition.enabled", previews, "EnableClientLayoutTracking");
			}

			// The programs its window filters show beside EVE. EVE's own client is always in EVE-O's list, so its filter needs no line
			private void ConvertWindowFilters()
			{
				if (!(this._root["windowFilters"] is JArray filters))
				{
					return;
				}

				this._root.Remove("windowFilters");
				List<string> programs = new List<string>();
				List<(string Name, List<string> Executables)> shown = new List<(string Name, List<string> Executables)>();
				foreach (JToken token in filters)
				{
					JObject filter = token as JObject;
					string name = EveMajConversion.StringOf(filter?["name"]) ?? string.Empty;
					List<string> executables = EveMajConversion.StringsOf(filter?["executableNames"] ?? filter?["executable_names"]);
					if (executables.Any(EveMajConversion.IsEveProgram))
					{
						programs.AddRange(executables);
						continue;
					}

					if (name.Length > 0)
					{
						this._otherPrograms.Add(name);
					}

					bool off = ProfileImportReader.TryReadValue(filter?["enabled"], out bool enabled) && !enabled;
					if (off || (executables.Count == 0))
					{
						this.NoEquivalent($"windowFilters[{name}]", ProfileImportSection.Behaviour, null);
						continue;
					}

					programs.AddRange(executables);
					shown.Add((name.Trim(), executables));
					if (EveMajConversion.StringsOf(filter["classNames"] ?? filter["class_names"]).Count > 0)
					{
						this.NoEquivalent($"windowFilters[{name}].classNames", ProfileImportSection.Behaviour, null);
					}
				}

				List<string> toPreview = ProfileImportReader.NormalizeExecutablesToPreview(programs, out List<string> others, out List<string> refused);
				foreach (string program in refused)
				{
					this._dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "windowFilters", ImportEntryKind.Dropped, program, null,
						"invalid process name", "contains path separators, control characters, or invalid length"));
				}

				if (others.Count > 0)
				{
					this._eveo["ExecutablesToPreview"] = JArray.FromObject(toPreview);
					this._changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "ExecutablesToPreview", ImportEntryKind.Changed, string.Join(", ", programs),
						string.Join(", ", toPreview), "converted", ProfileImportReader.FormatExecutablesReportDetail(others)));
					this.NameProgramsByFilter(shown, others);
				}
			}

			// A filter of one program names that program's entry, when an entry can have the name; the first filter of a program counts.
			// Any other program gets an entry of its own name as the profile is made (OtherProgramMigration)
			private void NameProgramsByFilter(List<(string Name, List<string> Executables)> filters, List<string> listed)
			{
				List<OtherProgramConfiguration> records = new List<OtherProgramConfiguration>();
				HashSet<string> named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				HashSet<string> taken = new HashSet<string>(listed, StringComparer.OrdinalIgnoreCase);
				foreach ((string name, List<string> executables) in filters)
				{
					ProfileImportReader.NormalizeExecutablesToPreview(executables, out List<string> programs, out _);
					if ((programs.Count != 1) || named.Contains(programs[0]) || (taken.Contains(name) && !string.Equals(name, programs[0], StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}

					OtherProgramEntry entry = new OtherProgramEntry { Name = name, Match = EntryMatch.Process, Windows = EntryWindows.LastUsed };
					OtherProgramConfiguration record = new OtherProgramConfiguration { Executable = programs[0], Entries = new List<OtherProgramEntry> { entry } };
					if (WindowIdentity.ProblemWithEntryName(name, new[] { record }, entry) == EntryNameProblem.None)
					{
						records.Add(record);
						named.Add(programs[0]);
						taken.Add(name);
					}
				}

				if (records.Count > 0)
				{
					this._eveo["OtherPrograms"] = JArray.FromObject(records);
				}
			}

			private static bool IsEveProgram(string executable)
			{
				string name = executable.Trim();
				return string.Equals(name, EVE_PROCESS_NAME + ".exe", StringComparison.OrdinalIgnoreCase) || string.Equals(name, EVE_PROCESS_NAME, StringComparison.OrdinalIgnoreCase);
			}

			// Every setting still in the file: nothing took it, so it is reported as not imported, each of a listed section by itself
			private void DropRest(JObject from, string path)
			{
				foreach (JProperty property in from.Properties())
				{
					string key = path.Length == 0 ? property.Name : path + "." + property.Name;
					// A null is a setting the player left unset
					if (property.Value.Type == JTokenType.Null)
					{
						continue;
					}

					if ((property.Value is JObject inner) && EveMajConversion.ListedSections.Contains(key))
					{
						this.DropRest(inner, key);
						continue;
					}

					if (EveMajConversion.GameLogPaths.Contains(key))
					{
						this._dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, key, ImportEntryKind.Dropped, null, null, "not supported", EveMajConversion.GameLogDetail));
						continue;
					}

					this.NoEquivalent(key, EveMajConversion.SectionOf(key), property.Value);
				}
			}

			private static ProfileImportSection SectionOf(string path)
			{
				if (path.StartsWith("hotkeys", StringComparison.Ordinal) || path.StartsWith("hotkeyGroups", StringComparison.Ordinal))
				{
					return ProfileImportSection.CycleAndHotkeys;
				}

				if (path.StartsWith("thumbnail.", StringComparison.Ordinal))
				{
					return path.Contains("Text", StringComparison.Ordinal) || path.Contains("border", StringComparison.OrdinalIgnoreCase)
						? ProfileImportSection.ColorsAndOverlay
						: ProfileImportSection.Previews;
				}

				return path.StartsWith("characters", StringComparison.Ordinal) ? ProfileImportSection.PerClient
					: path.StartsWith("display", StringComparison.Ordinal) || path.StartsWith("snapping", StringComparison.Ordinal) ? ProfileImportSection.Previews
					: ProfileImportSection.Behaviour;
			}
		}
	}
}
