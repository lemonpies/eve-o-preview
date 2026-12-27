using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Diagnostics
{
	// The names the diagnostics zip leaves out and what stands for each: a character is "Character 1", "Character 2", ..., another program's
	// window "Window 1", "Window 2", ..., and the label the player gave a client is that client's. One object for the profile and every log, so
	// a client has one number in the whole zip. The names come from the caller, the profile, the app settings (DiagnosticsScrub) and the
	// logs themselves (LearnFrom). The same name in another case is the same client (the profile compares login screen names so). The login
	// screens' own title "EVE" names nobody and stays
	sealed class DiagnosticsNames
	{
		private const string CharacterStand = "Character ";
		private const string WindowStand = "Window ";
		// A shorter text, or one without a letter, is a word or a number of the log's own as often as not: it goes only where it is a whole field
		private const int ShortestInText = 3;

		// The columns of the logs that hold a client's title and nothing else, by the names in their header rows
		private static readonly string[] TitleColumns = { "client", "from", "to", "target", "in_front" };
		// Never a window's title: the words HotkeyHold.Check writes in in_front for a window that is no client's, which stand in the logs' own
		// lines too, and the user's folder, which is all UserProfilePath.Hide leaves of some titles and starts other paths as well
		private static readonly HashSet<string> NotTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "EVE-O", "desktop", "another application", "%USERPROFILE%" };
		// The first column of every log's header row
		private static readonly string[] FirstColumns = { "time", "key_time" };
		// A title inside a detail: of the window log's rows (ThumbnailManager.VanishGrace: vanished, returned and freed), and of the prewarm
		// log's, where it is the last value
		private static readonly Regex TitleInDetail = new Regex(@"^(?<title>.+?): (?:main window not found while|the same window is back after) "
			+ @"|^(?<title>.+): [^:]+ \(-?\d+ ms after it vanished\); closed$|(?:^| )(?:front|from)=(?<title>.+?)(?: pending_ms=\d+)?$", RegexOptions.CultureInvariant);
		// A character's bare name inside a detail of the identity log: what a launch was matched to (LaunchLineRoute.Describe) and what the
		// identity store learned (LauncherIdentityStore). A name that was replaced or forgotten stands nowhere else
		private static readonly Regex NameInDetail = new Regex(@"^(?:character launch of (?!a character not seen before$)(?<name>.+)|login launch of the account of (?<name>.+)"
			+ @"|(?:Launcher identity: )?(?:a launch's first title named another known character \((?<name>.+)\); no name was replaced"
			+ @"|a character's name was replaced \(was (?<name>.+), now (?<name>.+)\)|the character (?<name>.+) moved to another account"
			+ @"|the name (?<name>.+) was another character's entry, which was dropped))$", RegexOptions.CultureInvariant);
		// A character's title anywhere: EVE's names are up to three words
		private static readonly Regex CharacterTitle = new Regex(@"\bEVE(?: Frontier)? - +(?<name>[\p{L}\p{N}][\p{L}\p{N}'.\-]*(?: [\p{L}\p{N}][\p{L}\p{N}'.\-]*){0,2})", RegexOptions.CultureInvariant);

		private readonly Dictionary<string, string> _characters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, string> _windows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, string> _labels = new Dictionary<string, string>(StringComparer.Ordinal);
		private int _windowCount;

		// The patterns, made when a text is asked for and again after a new name
		private Regex _inText;
		private Regex _inLog;
		// What the log's pattern finds, as a log spells it, and what stands for it
		private Dictionary<string, string> _logStands;

		// "EVE - " or "EVE Frontier - " as a character's title starts with it; empty for any other title
		internal static string PrefixOf(string title)
		{
			string trimmed = (title ?? string.Empty).Trim();
			KnownCharacterKind kind = KnownCharacters.KindOf(trimmed);
			return ((kind == KnownCharacterKind.Character) || (kind == KnownCharacterKind.FrontierCharacter))
				? trimmed.Substring(0, trimmed.IndexOf(" - ", StringComparison.Ordinal) + 3)
				: string.Empty;
		}

		// A title without that start, or a name as it is
		private static string NameOf(string text)
		{
			return (text ?? string.Empty).Trim().Substring(DiagnosticsNames.PrefixOf(text).Length).Trim();
		}

		// A character, by its name alone or its title
		internal void AddCharacter(string text)
		{
			string name = DiagnosticsNames.NameOf(text);
			if ((name.Length > 0) && (KnownCharacters.KindOf(name) != KnownCharacterKind.LoginScreens)
				&& this._characters.TryAdd(name, CharacterStand + (this._characters.Count + 1).ToString(CultureInfo.InvariantCulture)))
			{
				this.Forget();
			}
		}

		// A client's title: a character's, or a program's window (which a character's bare name in the same place is not)
		internal void AddTitle(string title)
		{
			if (DiagnosticsNames.PrefixOf(title).Length > 0)
			{
				this.AddCharacter(title);
			}
			else
			{
				this.AddWindows(new[] { title });
			}
		}

		// The texts one window goes by (an entry's name and the title it looks for): one number for all of them, that of the first already known
		internal void AddWindows(IEnumerable<string> texts)
		{
			List<string> named = texts.Where(DiagnosticsNames.IsWindowName).Select(text => text.Trim()).Where(text => !this._characters.ContainsKey(text)).ToList();
			List<string> added = named.Where(text => !this._windows.ContainsKey(text)).ToList();
			if (added.Count == 0)
			{
				return;
			}

			string known = named.Concat(named.Select(UserProfilePath.Hide)).FirstOrDefault(text => this._windows.ContainsKey(text));
			string stand = (known != null) ? this._windows[known] : WindowStand + (++this._windowCount).ToString(CultureInfo.InvariantCulture);
			foreach (string text in added)
			{
				// The logs cut a title, and CsvLog.Write then hides the user's folder in the line: what they hold is the same window
				this._windows[text] = stand;
				string cut = CsvLog.Cut(text);
				foreach (string logged in new[] { cut, UserProfilePath.Hide(text), UserProfilePath.Hide(cut) }.Select(form => form.Trim()).Where(DiagnosticsNames.IsWindowName))
				{
					this._windows.TryAdd(logged, stand);
				}
			}

			this.Forget();
		}

		// The player's own name for a client, whose title is known by now
		internal void AddLabel(string label, string title)
		{
			string trimmed = (label ?? string.Empty).Trim();
			if ((trimmed.Length > 0) && (KnownCharacters.KindOf(trimmed) != KnownCharacterKind.LoginScreens) && this._labels.TryAdd(trimmed, this.SwapClient(DiagnosticsNames.NameOf(title))))
			{
				this.Forget();
			}
		}

		// The names a log holds that nobody else knows: the titles in its columns and details, the bare names in the identity log's details,
		// then every character's title in its other texts.
		// A window's title changes as its program works, so a log names windows that are open no more
		internal void LearnFrom(string log)
		{
			int[] columns = Array.Empty<int>();
			foreach (string line in log.Split('\n'))
			{
				if (CsvLog.IsComment(line) || (line.Length == 0))
				{
					continue;
				}

				List<string> fields = DiagnosticsNames.FieldsOf(line.TrimEnd('\r'));
				if (DiagnosticsNames.FirstColumns.Contains(fields[0].TrimStart('\uFEFF')))
				{
					columns = Enumerable.Range(0, fields.Count).Where(at => DiagnosticsNames.TitleColumns.Contains(fields[at])).ToArray();
					continue;
				}

				foreach (int at in columns.Where(at => at < fields.Count))
				{
					this.LearnTitle(fields[at]);
				}

				string detail = fields[fields.Count - 1];
				Match inDetail = DiagnosticsNames.TitleInDetail.Match(detail);
				if (inDetail.Success)
				{
					this.LearnTitle(inDetail.Groups["title"].Value);
				}

				foreach (Capture name in DiagnosticsNames.NameInDetail.Match(detail).Groups["name"].Captures)
				{
					this.AddCharacter(name.Value);
				}
			}

			foreach (Match title in DiagnosticsNames.CharacterTitle.Matches(log))
			{
				string name = title.Groups["name"].Value.TrimEnd('\'', '.', '-');
				if (!this.StartsWithACharacter(name))
				{
					this.AddCharacter(name);
				}
			}
		}

		// What a log has where a title goes: no window, a window's handle and a label the profile gave are no titles
		private void LearnTitle(string text)
		{
			if ((text != "none") && !text.StartsWith("0x", StringComparison.Ordinal) && !this._labels.ContainsKey(text.Trim()))
			{
				this.AddTitle(text);
			}
		}

		// A value that is a character's name or title as a whole
		internal string SwapCharacter(string text)
		{
			return this._characters.TryGetValue(DiagnosticsNames.NameOf(text), out string stand) ? DiagnosticsNames.PrefixOf(text) + stand : text;
		}

		// A value or key that is a client's title: a character's or a window's
		internal string SwapClient(string text)
		{
			string character = this.SwapCharacter(text);
			return ((character == text) && this._windows.TryGetValue(text.Trim(), out string stand)) ? stand : character;
		}

		// Every name inside a text the player wrote: a character's wherever it stands, a window's as words of its own
		internal string SwapInText(string text)
		{
			this._inText ??= DiagnosticsNames.PatternOf(this._characters.Keys.Select(name => (name, Regex.Escape(name)))
				.Concat(this._windows.Keys.Select(title => (title, DiagnosticsNames.AsWords(Regex.Escape(title))))));
			return this._inText.Replace(text, match => this.SwapClient(match.Value));
		}

		// Every name inside a log: a character's, a window's and a label, each as words of its own and spelled as a log spells it
		internal string SwapInLog(string log)
		{
			if (this._inLog == null)
			{
				this._logStands = new Dictionary<string, string>(StringComparer.Ordinal);
				var patterns = new List<(string Text, string Pattern)>();
				foreach (KeyValuePair<string, string> name in this._characters.Concat(this._windows))
				{
					this.AddLogPattern(patterns, name, true);
				}

				foreach (KeyValuePair<string, string> label in this._labels.Where(label => !this._characters.ContainsKey(label.Key) && !this._windows.ContainsKey(label.Key)))
				{
					this.AddLogPattern(patterns, label, false);
				}

				this._inLog = DiagnosticsNames.PatternOf(patterns);
			}

			// A letter the pattern takes for another's case and the key does not (the Kelvin sign for a k): the name goes, without its number
			return this._inLog.Replace(log, match => (this._logStands.TryGetValue(match.Value, out string stand) || this._logStands.TryGetValue(match.Value.ToUpperInvariant(), out stand))
				? stand : WindowStand.TrimEnd());
		}

		private void AddLogPattern(List<(string Text, string Pattern)> patterns, KeyValuePair<string, string> name, bool anyCase)
		{
			// As a quoted field holds it, without its own two quotes
			string quoted = CsvLog.Quote(name.Key);
			string text = quoted.Substring(1, quoted.Length - 2);
			if (this._logStands.TryAdd(anyCase ? text.ToUpperInvariant() : text, name.Value))
			{
				string pattern = anyCase ? Regex.Escape(text) : "(?-i:" + Regex.Escape(text) + ")";
				bool inText = (text.Length >= ShortestInText) && text.Any(char.IsLetter);
				patterns.Add((text, inText ? DiagnosticsNames.AsWords(pattern) : "(?<=(?:^|,)\")" + pattern + "(?=\"(?:,|\r?$))"));
			}
		}

		// The longest first, so "Foo Bar" goes as one name and not as "Foo" and a rest; without a name, a pattern that finds nothing
		private static Regex PatternOf(IEnumerable<(string Text, string Pattern)> names)
		{
			string pattern = string.Join("|", names.OrderByDescending(name => name.Text.Length).ThenBy(name => name.Text, StringComparer.Ordinal).Select(name => name.Pattern));
			return new Regex((pattern.Length > 0) ? pattern : "(?!)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);
		}

		private static string AsWords(string pattern)
		{
			return @"(?<![\p{L}\p{N}])" + pattern + @"(?![\p{L}\p{N}])";
		}

		// Not the login screens' title, not one of NotTitles, and not a pattern that says nothing of a window ("*": every window)
		private static bool IsWindowName(string text)
		{
			return !string.IsNullOrWhiteSpace(text) && (text.Trim(' ', '*').Length > 0) && !DiagnosticsNames.NotTitles.Contains(text.Trim()) && (KnownCharacters.KindOf(text) == KnownCharacterKind.OtherProgram);
		}

		private bool StartsWithACharacter(string name)
		{
			for (int end = name.Length; end > 0; end = name.LastIndexOf(' ', end - 1))
			{
				if (this._characters.ContainsKey(name.Substring(0, end)))
				{
					return true;
				}
			}

			return false;
		}

		// A log row's fields, a quoted one without its quotes (CsvLog.Quote writes them)
		private static List<string> FieldsOf(string line)
		{
			var fields = new List<string>();
			int at = 0;
			do
			{
				int end;
				if ((at < line.Length) && (line[at] == '"'))
				{
					end = at + 1;
					while ((end < line.Length) && ((line[end] != '"') || ((end + 1 < line.Length) && (line[end + 1] == '"'))))
					{
						end += (line[end] == '"') ? 2 : 1;
					}

					fields.Add(line.Substring(at + 1, Math.Min(end, line.Length) - at - 1).Replace("\"\"", "\""));
					end = (end < line.Length) ? line.IndexOf(',', end) : -1;
				}
				else
				{
					end = line.IndexOf(',', at);
					fields.Add((end < 0) ? line.Substring(at) : line.Substring(at, end - at));
				}

				at = end + 1;
			}
			while (at > 0);

			return fields;
		}

		private void Forget()
		{
			this._inText = null;
			this._inLog = null;
		}
	}
}
