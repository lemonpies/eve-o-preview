using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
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

			// Strip BOM if present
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

			// Check whether any known key or retired key exists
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

			// Default instance to supply defaults for unparseable or disabled keys
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			// Parsed section containers
			ParsedSections parsed = ParseAllSections(root, defaults, kept, changed, dropped);

			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = enabledSections =>
			{
				ThumbnailConfiguration config = new ThumbnailConfiguration();
				ApplySectionsToConfiguration(config, parsed, defaults, enabledSections);
				config.ConfigVersion = Math.Max(config.ConfigVersion, 2);
				config.ApplyRestrictions();

				// Import-only clamping for per-client thumbnail sizes
				ClampPerClientSizes(config, config.ThumbnailMinimumSize, config.ThumbnailMaximumSize, null, null);

				return config;
			};

			return new ProfileImportReport(sourcePath, true, null, kept, changed, dropped, factory);
		}

		private sealed class ParsedSections
		{
			public readonly Dictionary<string, object> Previews = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
			public readonly Dictionary<string, object> PerClient = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
			public readonly Dictionary<string, object> CycleAndHotkeys = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
			public readonly Dictionary<string, object> ColorsAndOverlay = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
			public readonly Dictionary<string, object> Behaviour = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		}

		private static void ApplySectionsToConfiguration(
			ThumbnailConfiguration config,
			ParsedSections parsed,
			ThumbnailConfiguration defaults,
			ISet<ProfileImportSection> enabledSections)
		{
			bool previewsOn = enabledSections == null || enabledSections.Contains(ProfileImportSection.Previews);
			bool perClientOn = enabledSections == null || enabledSections.Contains(ProfileImportSection.PerClient);
			bool cycleAndHotkeysOn = enabledSections == null || enabledSections.Contains(ProfileImportSection.CycleAndHotkeys);
			bool colorsAndOverlayOn = enabledSections == null || enabledSections.Contains(ProfileImportSection.ColorsAndOverlay);
			bool behaviourOn = enabledSections == null || enabledSections.Contains(ProfileImportSection.Behaviour);

			if (previewsOn)
			{
				ApplyDictionary(parsed.Previews, config);
			}
			if (perClientOn)
			{
				ApplyDictionary(parsed.PerClient, config);
			}
			if (cycleAndHotkeysOn)
			{
				ApplyDictionary(parsed.CycleAndHotkeys, config);
			}
			if (colorsAndOverlayOn)
			{
				ApplyDictionary(parsed.ColorsAndOverlay, config);
			}
			if (behaviourOn)
			{
				ApplyDictionary(parsed.Behaviour, config);
			}
		}

		private static void ApplyDictionary(Dictionary<string, object> dict, ThumbnailConfiguration config)
		{
			foreach (var kvp in dict)
			{
				var prop = typeof(ThumbnailConfiguration).GetProperty(kvp.Key, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
				if (prop != null && prop.CanWrite)
				{
					prop.SetValue(config, kvp.Value);
				}
				else
				{
					var field = typeof(ThumbnailConfiguration).GetField(kvp.Key, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
					if (field != null)
					{
						field.SetValue(config, kvp.Value);
					}
				}
			}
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
				int w = Clamp(current.Width, minSize.Width, maxSize.Width);
				int h = Clamp(current.Height, minSize.Height, maxSize.Height);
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
			}
		}
	}
}
