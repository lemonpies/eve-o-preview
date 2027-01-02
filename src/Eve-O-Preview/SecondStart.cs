using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview
{
	// What a second start of EVE-O does while a copy already runs
	internal enum SecondStartAction
	{
		// Bring the running copy to the front and end, without a word: what a second start always did (the --show switch, or nobody to ask)
		ShowQuietly,

		// Say that EVE-BridgeView is already running, which version and in which folder, and let the player choose
		AskWithVersion,

		// The same for a running copy that did not tell its version (an older one, or one run as administrator)
		AskWithoutVersion
	}

	// The words of the message of a second start, in the player's language
	internal sealed class SecondStartPrompt
	{
		public string Title { get; }
		public string Headline { get; }

		// "8.0.2.84 in C:\Tools\EVE-O"; null when the running copy's version is not known
		public string Details { get; }
		public string ShowButtonText { get; }
		public string CloseButtonText { get; }

		public SecondStartPrompt(string title, string headline, string details, string showButtonText, string closeButtonText)
		{
			this.Title = title;
			this.Headline = headline;
			this.Details = details;
			this.ShowButtonText = showButtonText;
			this.CloseButtonText = closeButtonText;
		}
	}

	// The second start: EVE-O allows one copy (Program.Main holds a mutex), so a start that finds another copy running ends here. Without
	// a switch it tells the player which copy runs and lets the player bring that copy to the front (Show it) or leave it (Close). The
	// switch --show brings the running copy to the front and ends without a word, as every second start did before; the test suite's
	// settings steps use it. The decisions are pure functions, so tests run them without a window or a running copy.
	internal static class SecondStart
	{
		public const string ShowSwitch = "--show";

		// The name of the product in a window's title: a name, the same in every language
		internal const string ProductName = "EVE-BridgeView";

		internal const string KeyAlreadyRunning = "MainForm.SecondStart.AlreadyRunning";
		internal const string KeyAnotherCopyRunning = "MainForm.SecondStart.AnotherCopyRunning";
		internal const string KeyRunningIn = "MainForm.SecondStart.RunningIn";
		internal const string KeyShowButton = "MainForm.SecondStart.ShowButton";
		internal const string KeyNotShown = "MainForm.SecondStart.NotShown";
		// The settings window's own Close button text (translated in every language already)
		internal const string KeyCloseButton = "MainForm.DialogCloseButton";

		// The English texts: what shows when the locale file has none
		internal const string EnglishAlreadyRunning = "EVE-BridgeView is already running";
		internal const string EnglishAnotherCopyRunning = "Another copy of EVE-BridgeView is already running";
		internal const string EnglishRunningIn = "{0} in {1}";
		internal const string EnglishShowButton = "Show it";
		internal const string EnglishNotShown = "EVE-BridgeView did not come to the front. It may be running as administrator: open it from its icon in the system tray.";
		internal const string EnglishCloseButton = "Close";

		// Whether the command line has the --show switch (any case, like --userappdata)
		internal static bool HasShowSwitch(IEnumerable<string> args)
		{
			return (args != null) && args.Any(a => string.Equals(a, SecondStart.ShowSwitch, StringComparison.OrdinalIgnoreCase));
		}

		// The decision: quiet with the switch, and when no one can answer a message (a start that is not interactive, such as a
		// scheduled task); otherwise a message, with the version when the running copy told it
		internal static SecondStartAction Decide(bool showSwitch, bool interactive, RunningInstanceInfo running)
		{
			if (showSwitch || !interactive)
			{
				return SecondStartAction.ShowQuietly;
			}

			return (running != null) ? SecondStartAction.AskWithVersion : SecondStartAction.AskWithoutVersion;
		}

		// The whole second start, with its effects passed in so that a test runs it with no window and no running copy. Returns whether
		// the running copy was brought to the front. The quiet path reads nothing and asks nothing: it is the start it always was.
		internal static bool Execute(
			IEnumerable<string> args,
			bool interactive,
			Func<RunningInstanceInfo> readRunning,
			Func<RunningInstanceInfo, bool> ask,
			Action bringForward)
		{
			return SecondStart.Execute(args, interactive, readRunning, ask, () =>
			{
				bringForward();
				return RestorePostResult.Delivered;
			}, null);
		}

		// The same, with what the post came to: tellNotShown runs when the player chose Show it and Windows refused every post (a
		// copy run as administrator, Program.NotifyRunningInstance). The quiet path never tells: --show and a start nobody can answer
		// stay silent
		internal static bool Execute(
			IEnumerable<string> args,
			bool interactive,
			Func<RunningInstanceInfo> readRunning,
			Func<RunningInstanceInfo, bool> ask,
			Func<RestorePostResult> bringForward,
			Action tellNotShown)
		{
			bool showSwitch = SecondStart.HasShowSwitch(args);
			RunningInstanceInfo running = (showSwitch || !interactive) ? null : readRunning();
			SecondStartAction action = SecondStart.Decide(showSwitch, interactive, running);
			bool asked = action != SecondStartAction.ShowQuietly;
			bool show = !asked || ask(running);
			if (show)
			{
				RestorePostResult posted = bringForward();
				if (asked && (posted == RestorePostResult.Refused))
				{
					tellNotShown?.Invoke();
				}
			}

			return show;
		}

		// The second start of the program (Program.Main)
		internal static void Run(string[] args)
		{
			SecondStart.Execute(
				args,
				Environment.UserInteractive,
				() => RunningInstanceBlock.Read(RunningInstanceBlock.BlockName),
				SecondStart.AskPlayer,
				SecondStart.BringRunningCopyForward,
				SecondStart.TellNotShown);
		}

		// The code that was in Program.Main before: asks the running copy to restore its window, never by broadcast and never of EVE
		private static RestorePostResult BringRunningCopyForward()
		{
			uint message = Services.Interop.User32NativeMethods.RegisterWindowMessage(Program.RESTORE_INSTANCE_MESSAGE_NAME);
			if (message == 0)
			{
				return RestorePostResult.NoWindow;
			}

			return Program.NotifyRunningInstance(message);
		}

		// After Show it, when the running copy's window refused the post. AskPlayer set the language
		private static void TellNotShown()
		{
			try
			{
				SecondStartDialog.Tell(SecondStart.BuildNotShownPrompt(LocalizationExtensions.GetString));
			}
			catch (Exception)
			{
				// Protects the second start's end: the notice is a courtesy, so a window or locale failure ends the start as it did before
				// the notice, without a word
			}
		}

		// Shows the message and returns whether the player chose Show it
		private static bool AskPlayer(RunningInstanceInfo running)
		{
			try
			{
				LocalizationExtensions.SetLanguage(SecondStart.PickLanguage(CultureInfo.CurrentUICulture.Name, LocalizationExtensions.GetLanguages()));
				return SecondStartDialog.Ask(SecondStart.BuildPrompt(running, LocalizationExtensions.GetString));
			}
			catch (Exception)
			{
				// Protects the second start: the message is a courtesy, so a window or locale failure (a WinForms set-up that cannot be done in
				// this process, a damaged locale file) must not leave the player with no running copy shown; it does what the start always did
				return true;
			}
		}

		// The language of the message: the Windows display language when the locale file has it (the exact code, or another region of
		// the same language, such as de-AT for de-DE), otherwise English. The running copy's own language setting is in a profile that
		// this process does not read.
		internal static string PickLanguage(string cultureName, IEnumerable<string> available)
		{
			string[] codes = (available == null) ? Array.Empty<string>() : available.ToArray();
			if (!string.IsNullOrEmpty(cultureName))
			{
				string exact = codes.FirstOrDefault(code => string.Equals(code, cultureName, StringComparison.OrdinalIgnoreCase));
				if (exact != null)
				{
					return exact;
				}

				// The locale file holds Norwegian as Bokmal (nb-NO): Nynorsk (nn) and the general code (no) read it
				string language = SecondStart.LanguageOf(cultureName);
				if ((language == "nn") || (language == "no"))
				{
					language = "nb";
				}

				string sameLanguage = codes.FirstOrDefault(code => string.Equals(SecondStart.LanguageOf(code), language, StringComparison.OrdinalIgnoreCase));
				if (sameLanguage != null)
				{
					return sameLanguage;
				}
			}

			return "en-US";
		}

		// "de" of "de-AT"
		private static string LanguageOf(string code)
		{
			int dash = code.IndexOf('-');
			return (dash < 0) ? code : code.Substring(0, dash);
		}

		// The words of the message. getString looks a key up in the current language (LocalizationExtensions.GetString) and gives the
		// second argument, the English text, when there is none.
		internal static SecondStartPrompt BuildPrompt(RunningInstanceInfo running, Func<string, string, string> getString)
		{
			string headline = (running != null)
				? getString(SecondStart.KeyAlreadyRunning, SecondStart.EnglishAlreadyRunning)
				: getString(SecondStart.KeyAnotherCopyRunning, SecondStart.EnglishAnotherCopyRunning);
			string details = (running != null)
				? SecondStart.FormatDetails(getString(SecondStart.KeyRunningIn, SecondStart.EnglishRunningIn), running)
				: null;
			return new SecondStartPrompt(
				SecondStart.ProductName,
				headline,
				details,
				getString(SecondStart.KeyShowButton, SecondStart.EnglishShowButton),
				getString(SecondStart.KeyCloseButton, SecondStart.EnglishCloseButton));
		}

		// The notice after Show it when the running copy's window refused the post: no Show it, Close only. The text says "may": a copy
		// run as administrator is the usual cause, but a window that closed or a full message queue refuses a post too
		internal static SecondStartPrompt BuildNotShownPrompt(Func<string, string, string> getString)
		{
			return new SecondStartPrompt(
				SecondStart.ProductName,
				getString(SecondStart.KeyNotShown, SecondStart.EnglishNotShown),
				null,
				null,
				getString(SecondStart.KeyCloseButton, SecondStart.EnglishCloseButton));
		}

		// A text of the locale file is formatted only through LocalizationExtensions.Format, which shows the English text when a translation's
		// placeholders are broken (LocaleFormatSourceScanTests)
		private static string FormatDetails(string template, RunningInstanceInfo running)
		{
			return LocalizationExtensions.Format(template, SecondStart.EnglishRunningIn, running.Version, running.Folder);
		}
	}
}
