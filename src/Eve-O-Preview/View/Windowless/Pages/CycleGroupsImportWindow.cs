using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Import cycle groups window (04's windows 2a and 2b): the drawn window the cycle groups' import buttons open, whose drawn views are
	/// its states. Its two records are the window's two tabs (04-cycle-groups-import: part-import-launcher and part-import-file) and the
	/// launcher tab with the launcher table's companion drawing (04-cycle-groups-import-launcher-table: dialog-import-cycle-groups). The
	/// window's own rules, the tab, the rows and their ticks, the count line and Bring in, are in CycleGroupsImportWindow.Behaviour.cs; the
	/// window reads and saves nothing itself: Scan Launcher, the path and Bring in go to the presenter through the window's actions
	/// </summary>
	internal sealed partial class CycleGroupsImportWindow
	{
		internal const string DataName = "04-cycle-groups-import";
		internal const string TableDataName = "04-cycle-groups-import-launcher-table";
		internal const string LauncherName = "part-import-launcher";
		internal const string FileName = "part-import-file";
		internal const string TableName = "dialog-import-cycle-groups";

		// The window's elements by their ids in the records
		private const string CloseX = "ms-x@1accc83e0d";
		private const string TabsId = "tabs";
		private const string ScanId = "btn:8456ef9a1a";
		private const string TableId = "tbox";
		private const string LauncherHintId = "hint.mut:bfef8a0392";
		private const string LauncherCountId = "hint:168faa772c";
		private const string PathId = "tb";
		private const string BrowseId = "btn:c1b20f5242";
		private const string FileCountId = "hint:84f3e4019c";
		private const string BringInId = "btn.pri:8dab7b74b9";
		private const string CloseId = "btn:bbfa773e5a";

		// The window's title (row 1accc83e0d), the title of its Windows form too
		internal const string TitleRow = "1accc83e0d";

		private static LayoutData _data;
		private static LayoutData _tableData;

		private readonly string _language;

		private CycleGroupsImportWindow(DialogWindow dialog, string language)
		{
			this.Dialog = dialog;
			this._language = language;
			this.States = dialog.HostStates(CycleGroupsImportWindow.StateViews(), CycleGroupsImportWindow.LauncherName, null, CycleGroupsImportWindow.DataName);
			this.Built = this.States.Built;
			this.Canvas = dialog.DialogCanvas;
			this._closeX = this.Find<ButtonElement>(CycleGroupsImportWindow.CloseX);
			// An icon-only element, named for a screen reader in the window's language (row bbfa773e5a, the names of 2026-12-07)
			this._closeX.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = "bbfa773e5a", Locale = "Windowless.t.bbfa773e5a" }, language, DialogWindow.EnglishCloseName);
			this._tabs = this.Find<TabStripElement>(CycleGroupsImportWindow.TabsId);
			this._scanButton = this.Find<ButtonElement>(CycleGroupsImportWindow.ScanId);
			this._launcherHint = this.Find<LabelElement>(CycleGroupsImportWindow.LauncherHintId);
			this._launcherCount = this.Find<LabelElement>(CycleGroupsImportWindow.LauncherCountId);
			this._pathBox = this.Find<TextFieldElement>(CycleGroupsImportWindow.PathId);
			this._browseButton = this.Find<ButtonElement>(CycleGroupsImportWindow.BrowseId);
			this._fileCount = this.Find<LabelElement>(CycleGroupsImportWindow.FileCountId);
			this._bringInButton = this.Find<ButtonElement>(CycleGroupsImportWindow.BringInId);
			this._closeButton = this.Find<ButtonElement>(CycleGroupsImportWindow.CloseId);
			this._tableFrame = this.Find<Element>(CycleGroupsImportWindow.TableId);
			this.Rows = this.States.Table(CycleGroupsImportWindow.TableId);
			this.Bound();
		}

		/// <summary>The two tabs' record, read once.</summary>
		internal static LayoutData Data => CycleGroupsImportWindow._data ??= LayoutData.Load(CycleGroupsImportWindow.DataName);

		/// <summary>The launcher table's record, read once.</summary>
		internal static LayoutData TableData => CycleGroupsImportWindow._tableData ??= LayoutData.Load(CycleGroupsImportWindow.TableDataName);

		/// <summary>The dialog the window is hosted in.</summary>
		internal DialogWindow Dialog { get; }

		internal Canvas Canvas { get; }

		internal PageFromData.Built Built { get; }

		/// <summary>The window's drawn views as states (ViewStates): the one shown follows the tab and the launcher's rows.</summary>
		internal ViewStates States { get; }

		/// <summary>The table's runtime rows (the launch groups found, or the file's cycle groups).</summary>
		internal TableRows Rows { get; }

		/// <summary>The language of the window's texts.</summary>
		internal string Language => this._language;

		private readonly ButtonElement _closeX;
		private readonly TabStripElement _tabs;
		private readonly ButtonElement _scanButton;
		private readonly LabelElement _launcherHint;
		private readonly LabelElement _launcherCount;
		private readonly TextFieldElement _pathBox;
		private readonly ButtonElement _browseButton;
		private readonly LabelElement _fileCount;
		private readonly ButtonElement _bringInButton;
		private readonly ButtonElement _closeButton;
		private readonly Element _tableFrame;

		/// <summary>
		/// The window as a modal dialog in a language: Close and the "×" close it (Esc too); Bring in never closes it. The caller fills it,
		/// shows it (DialogWindow.ShowOver) and disposes the dialog
		/// </summary>
		internal static CycleGroupsImportWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Cycle);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				CycleGroupsImportWindow window = new CycleGroupsImportWindow(dialog, language);
				dialog.BindHostedButtons(window._closeButton, null, window._closeX);
				window.TakeEnter();
				dialog.Text = ProfilesPage.Row(CycleGroupsImportWindow.TitleRow, language);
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

		// The drawn views the window shows: the launcher tab first (the window opens on it), the config file tab, the launcher table with the
		// launcher table's companion drawing; then the states with lines under the table (KeyLineStates)
		private static IReadOnlyList<ViewData> StateViews()
		{
			return CycleGroupsImportWindow.Data.Views.Concat(CycleGroupsImportWindow.TableData.Views).Concat(CycleGroupsImportWindow.KeyLineStates()).ToList();
		}

		private T Find<T>(string key)
			where T : Element
		{
			return this.Built.Elements.TryGetValue(key, out Element element) && element is T found
				? found
				: throw new InvalidOperationException(CycleGroupsImportWindow.DataName + " draws no " + typeof(T).Name + " " + key);
		}
	}
}
