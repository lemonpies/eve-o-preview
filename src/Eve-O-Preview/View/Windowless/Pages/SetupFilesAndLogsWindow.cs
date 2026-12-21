using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Eve-O-Preview files and logs window (07's dialog 2a, view dialog-eve-o-preview-files-and-logs of 07-setup; S29-S41), drawn on
	/// DialogWindow: the storage folders and who chose them, debug mode with its logs' count, size and folder, the folder buttons, Delete the
	/// logs (usable while a log file is there, debug mode on or off), Write a snapshot, and Collect diagnostics. It keeps no setting: the main
	/// window shows its values (ShowStorage, ShowDebugMode) and takes its presses (the Actions). A snapshot's or a zip's result takes the place
	/// of the hint line under its button, in the hint look, wrapping inside it; each result is a state of the window the size solver sizes with
	/// the drawn view (SolvedStates). A path is user data: one that doesn't fit ends with "…", is a Tab stop while it is cut and shows whole on
	/// hover or keyboard focus
	/// </summary>
	internal sealed class SetupFilesAndLogsWindow
	{
		internal const string DataName = SetupPage.DataName;
		internal const string ViewName = "dialog-eve-o-preview-files-and-logs";
		internal const string WindowName = DataName + "/" + ViewName;

		// The window's parts, by the record's ids
		internal const string StorageMeta = "chdr-meta:6c90853bc8";
		internal const string ProfilesPath = "path-v#0";
		internal const string AppSettingsPath = "path-v#1";
		internal const string LogsMeta = "chdr-meta:e572847afa";
		internal const string DebugModeBox = "ck";
		internal const string LogFolderPath = "path-v#2";
		internal const string LogsLine = "hint.pg-hint:b09790227d";
		internal const string OpenFolderButton = "btn:f963014162";
		internal const string OpenLogFolderButton = "btn:c849de5677";
		internal const string DeleteLogsButton = "btn.danger:ee43d9c6d0";
		internal const string WriteSnapshotButton = "btn:ee5423649d";
		internal const string SnapshotLine = "hint:5c50791f87";
		internal const string CollectButton = "btn.pri:abc58d8205";
		internal const string LeaveNamesOutBox = "ck.nw";
		internal const string ZipLine = "hint:05466caaed";
		internal const string CloseButton = "btn:bbfa773e5a";
		internal const string CloseXButton = "ms-x@96a7be0421";

		// "Location chosen by: {0}" (S30) and the logs' header and line (S32, S34), each with its one-log twin and its two empty states: off
		// with no log ("No logs", "No log files in the log folder."), on with none written yet ("No logs yet", "Not made yet: …")
		private const string StorageMetaRow = "6c90853bc8";
		private const string LogsMetaRow = "e572847afa";
		private const string LogsMetaOneRow = "a4ceb65977";
		private const string NoLogsRow = "223a140d4b";
		private const string NoLogsYetRow = "c7462a9dac";
		private const string LogsLineRow = "b09790227d";
		private const string LogsLineOneRow = "019e4e9900";
		private const string NoLogFilesRow = "d9c64cb99f";
		private const string NotMadeYetRow = "f6b73eecea";

		// The result lines (C2): a snapshot written or not, a zip made or not
		internal const string SnapshotWrittenRow = "148102be99";
		internal const string SnapshotFailedRow = "27261eccad";
		internal const string ZipMadeRow = "90fd1cc927";
		internal const string ZipFailedRow = "9ff1f00f84";
		private const string CloseRow = "bbfa773e5a";

		// The result states the size solver sizes with the drawn view: the line, its row and the sample its slot holds (a snapshot's and a
		// zip's file name as EVE-O names them, an error as Windows words a folder it may not write)
		private const string SampleError = "Access to the path is denied.";
		private static readonly (string Suffix, string Line, string Row, string Sample)[] ResultStates =
		{
			("-snapshot-written", SnapshotLine, SnapshotWrittenRow, "EVE-O-Preview-snapshot-20261219-120000-000.txt"),
			("-snapshot-failed", SnapshotLine, SnapshotFailedRow, SampleError),
			("-zip-made", ZipLine, ZipMadeRow, "EVE-O-Preview-diagnostics-9.0.0.0-2026-12-19.zip"),
			("-zip-failed", ZipLine, ZipFailedRow, SampleError),
		};

		private readonly PageFromData.Built _built;
		private readonly CheckBoxElement _debugMode;
		private readonly ButtonElement _delete;
		private bool _quiet;

		private SetupFilesAndLogsWindow(DialogWindow dialog, string language)
		{
			this.Dialog = dialog;
			this.Language = language;
			this._built = dialog.HostView(SetupPage.Data.View(ViewName), LayoutPass.LocaleText, WindowName);
			this.Canvas = dialog.DialogCanvas;
			this._debugMode = this.Find<CheckBoxElement>(DebugModeBox);
			this._delete = this.Find<ButtonElement>(DeleteLogsButton);
			// greyed, Delete the logs takes the look its row states draw it in (excerpt-10's plain greyed button, not the danger colours)
			ElementData greyed = LayoutData.Load(DataName + "-page-row-states").View("excerpt-10").Elements.First(e => e.Key == SetupPageRowStatesNames.Elements.BtnDeleteTheLogs);
			PageFromData.TakeDisabledLook(this._delete, greyed);
			ButtonElement closeX = this.Find<ButtonElement>(CloseXButton);
			closeX.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = CloseRow, Locale = "Windowless.t." + CloseRow }, language, DialogWindow.EnglishCloseName);
			dialog.BindHostedButtons(this.Find<ButtonElement>(CloseButton), null, closeX);
			foreach (string path in new[] { ProfilesPath, AppSettingsPath, LogFolderPath })
			{
				this.Find<LabelElement>(path).TakesFocus = true;
			}

			// the names choice as ticked, read when Collect diagnostics is pressed
			CheckBoxElement leaveNamesOut = this.Find<CheckBoxElement>(LeaveNamesOutBox);
			leaveNamesOut.CheckedChanged += (sender, e) => this.LeaveNamesOut = leaveNamesOut.Checked;
			this._debugMode.CheckedChanged += (sender, e) => this.Raise(() => this.DebugModeChanged?.Invoke(this._debugMode.Checked));
			this.Find<ButtonElement>(OpenFolderButton).Clicked += (sender, e) => this.Raise(() => this.OpenFolderClicked?.Invoke());
			this.Find<ButtonElement>(OpenLogFolderButton).Clicked += (sender, e) => this.Raise(() => this.OpenLogFolderClicked?.Invoke());
			this._delete.Clicked += (sender, e) => this.Raise(() => this.DeleteLogsClicked?.Invoke());
			this.Find<ButtonElement>(WriteSnapshotButton).Clicked += (sender, e) => this.Raise(() => this.WriteSnapshotClicked?.Invoke());
			this.Find<ButtonElement>(CollectButton).Clicked += (sender, e) => this.Raise(() => this.CollectClicked?.Invoke());
		}

		/// <summary>The dialog the window is hosted in.</summary>
		internal DialogWindow Dialog { get; }

		internal Canvas Canvas { get; }

		internal string Language { get; }

		internal PageFromData.Built Built => this._built;

		/// <summary>Whether "Leave character names out of the profile" is ticked (unticked as the window opens).</summary>
		internal bool LeaveNamesOut { get; private set; }

		/// <summary>Whether Delete the logs can be pressed: while the log folder holds a log file (S36).</summary>
		internal bool DeleteEnabled => this._delete.Enabled;

		internal Action<bool> DebugModeChanged { get; set; }

		internal Action OpenFolderClicked { get; set; }

		internal Action OpenLogFolderClicked { get; set; }

		internal Action DeleteLogsClicked { get; set; }

		internal Action WriteSnapshotClicked { get; set; }

		internal Action CollectClicked { get; set; }

		/// <summary>The window as a modal dialog in a language (the caller fills it, shows it and disposes the dialog).</summary>
		internal static SetupFilesAndLogsWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.MenuSetup);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				SetupFilesAndLogsWindow window = new SetupFilesAndLogsWindow(dialog, language);
				dialog.Text = window.Find<LabelElement>("ms-title:96a7be0421").Text;
				handedOver = true;
				return window;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>
		/// The states no record draws that the size solver sizes with 2a (C2): the drawn view with each result line in place of the hint under its
		/// button, one state per result; none for any other view
		/// </summary>
		internal static IEnumerable<ViewData> SolvedStates(string page, ViewData view)
		{
			if (page != DataName || view.Name != ViewName)
			{
				yield break;
			}

			foreach ((string suffix, string line, string row, string sample) in ResultStates)
			{
				ViewData state = ViewStates.Copy(view);
				state.Name = view.Name + suffix;
				state.SizedBy = view.Page + "/" + view.Name;
				TextData text = state.Root.Descendants().First(e => e.Key == line).Text;
				string english = SetupPage.Filled(row, LayoutPass.English, sample);
				text.Key = row;
				text.Locale = "Windowless.t." + row;
				text.Source = english;
				text.English = english;
				text.Slots = new List<TextSlot> { new TextSlot { Slot = 0, Source = sample } };
				text.Twins = new List<TextAlternate>();
				state.Root.Link(null);
				yield return state;
			}
		}

		/// <summary>The storage folders and the place's name in "Location chosen by: {0}" (S30, S31).</summary>
		internal void ShowStorage(string profilesFolder, string appSettingsFolder, Configuration.StorageLocationSource source)
		{
			this.Canvas.SetNodeText(StorageMeta, SetupFilesAndLogsWindow.Plain(StorageMetaRow, this.Language, SetupPage.StorageText(source, this.Language)));
			this.ShowPath(ProfilesPath, profilesFolder);
			this.ShowPath(AppSettingsPath, appSettingsFolder);
		}

		/// <summary>
		/// Debug mode as the presenter keeps it (S32-S36): the box, the log folder, the logs' header and line (their count and size, the one-log
		/// twin, or the empty state of on or off), and Delete the logs usable while a log file is there
		/// </summary>
		internal void ShowDebugMode(bool on, string folder, int logs, long bytes)
		{
			this.Quietly(() => this._debugMode.Checked = on);
			this.ShowPath(LogFolderPath, folder);
			string count = logs.ToString(CultureInfo.GetCultureInfo(this.Language));
			string size = SetupPage.SizeText(bytes, this.Language);
			this.Canvas.SetNodeText(LogsMeta, logs > 0
				? SetupFilesAndLogsWindow.Plain(logs == 1 ? LogsMetaOneRow : LogsMetaRow, this.Language, count, size)
				: SetupFilesAndLogsWindow.Plain(on ? NoLogsYetRow : NoLogsRow, this.Language));
			this.Canvas.SetNodeText(LogsLine, logs > 0
				? SetupFilesAndLogsWindow.Plain(logs == 1 ? LogsLineOneRow : LogsLineRow, this.Language, count, size)
				: SetupFilesAndLogsWindow.Plain(on ? NotMadeYetRow : NoLogFilesRow, this.Language));
			this._delete.Enabled = logs > 0;
		}

		/// <summary>The snapshot's result in place of the line under its button: its file's name, or why none was written (C2).</summary>
		internal void ShowSnapshotResult(string path, string error)
		{
			this.Canvas.SetNodeText(SnapshotLine, path != null
				? SetupFilesAndLogsWindow.Plain(SnapshotWrittenRow, this.Language, Path.GetFileName(path))
				: SetupFilesAndLogsWindow.Plain(SnapshotFailedRow, this.Language, error ?? string.Empty));
		}

		/// <summary>The zip's result in place of the line under Collect diagnostics: its file's name, or why none was made (C2).</summary>
		internal void ShowZipResult(string path, string error)
		{
			this.Canvas.SetNodeText(ZipLine, path != null
				? SetupFilesAndLogsWindow.Plain(ZipMadeRow, this.Language, Path.GetFileName(path))
				: SetupFilesAndLogsWindow.Plain(ZipFailedRow, this.Language, error ?? string.Empty));
		}

		/// <summary>A settings-search hit (C11): the setting's element takes the keyboard focus.</summary>
		internal void FocusSearchHit(string element)
		{
			if (this._built.Elements.TryGetValue(element, out Element hit))
			{
				this.Canvas.FocusElement(hit);
			}
		}

		// A row's text in a language with its slots filled, no run marker left (each of these texts is drawn whole)
		private static string Plain(string key, string language, params string[] args)
		{
			return TextRuns.Unescape(TextRuns.StripMarkers(SetupPage.Filled(key, language, args)));
		}

		// A path: user data, cut with "…" where its box ends and shown whole in the cut-name tooltip
		private void ShowPath(string node, string path)
		{
			string shown = path ?? string.Empty;
			this.Canvas.SetNodeText(node, shown, shown);
		}

		private T Find<T>(string key)
			where T : Element
		{
			return this._built.Elements.TryGetValue(key, out Element element) && element is T found
				? found
				: throw new InvalidOperationException(DataName + " draws no " + typeof(T).Name + " " + key);
		}

		private void Quietly(Action change)
		{
			bool before = this._quiet;
			this._quiet = true;
			try
			{
				change();
			}
			finally
			{
				this._quiet = before;
			}
		}

		private void Raise(Action raise)
		{
			if (!this._quiet)
			{
				raise();
			}
		}
	}
}
