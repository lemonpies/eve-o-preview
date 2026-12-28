using System;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 02 Previews page's two tabs (A3): Preview settings (PreviewsPage, the record's page view) and Status markers (PreviewsMarkersPage,
	/// its Tab 2 view), each built by PageFromData on a canvas of its own with the shell round it, as one window can't hold both views'
	/// elements; the tab strip shows one canvas at a time, and each canvas's strip shows its own tab. Open dummy preview stands on both and
	/// opens the Dummy preview beside the window (one window: shown again, it comes to the front); Other settings…, Mouse actions on previews… and
	/// Custom log folder… open their dialogs over it. The window gives each dialog its values as it opens (DialogOpening, DummyOpening)
	/// </summary>
	internal sealed class PreviewsTabs
	{
		/// <summary>Tab 1's view (the record's page view) and Tab 2's.</summary>
		internal const string SettingsView = "page";
		internal const string MarkersView = "page-1b-default-minimum-size-930-560-px-tab-2";

		/// <summary>The Dummy preview's view: the record's drawn window (the companions draw its other states).</summary>
		internal const string DummyView = "dialog-dummy-preview";

		private PreviewsTabs(Canvas settings, Canvas markers, ViewData settingsView, ViewData markersView, Func<Canvas, ViewData, Func<LayoutTexts, PageFromData.Built>, SettingsShell> shell)
		{
			this.SettingsCanvas = settings;
			this.MarkersCanvas = markers;
			this.SettingsShell = shell(settings, settingsView, texts =>
			{
				this.Settings = PreviewsPage.Build(settings, settingsView, texts);
				return this.Settings.Built;
			});
			this.MarkersShell = shell(markers, markersView, texts =>
			{
				this.Markers = PreviewsMarkersPage.Build(markers, markersView, texts);
				return this.Markers.Built;
			});
			this.Settings.TabChanged = this.ShowTab;
			this.Markers.TabChanged = this.ShowTab;
			this.Settings.OpenDummyClicked = this.OpenDummy;
			this.Markers.OpenDummyClicked = this.OpenDummy;
			PreviewsTabs.BindDialogs(this.Settings, () => this.Owner, () => this.DialogOpening);
			this.ShowTab(0);
		}

		/// <summary>
		/// Other settings…, Mouse actions on previews… and Custom log folder… of a Preview settings tab open their dialogs over their owner window, modal, in the
		/// tab's language, each given its values as it opens (the page's tabs, and the setup wizard's Step 5 that draws the tab again)
		/// </summary>
		internal static void BindDialogs(PreviewsPage settings, Func<Form> owner, Func<Action<PreviewsDialog>> opening)
		{
			void Open(Func<string, LayoutTexts, PreviewsDialog> make) =>
				PreviewsTabs.AfterClick(settings.Canvas, () => PreviewsTabs.OpenDialog(settings.Canvas.Language, make, owner(), opening()));
			settings.OtherSettingsClicked = () => Open(PreviewsDialog.OtherSettings);
			settings.MouseActionsOnPreviewsClicked = () => Open(PreviewsDialog.MouseOnPreviews);
			settings.CustomLogFolderClicked = () => Open(PreviewsDialog.CustomLogFolder);
		}

		// MainForm.RunAfterClick for a canvas of any window: on a shown one the dialog opens on the next message-loop turn, so the click (a
		// UI Automation Invoke too) returns first; on an unshown one (unit tests) at once
		private static void AfterClick(Canvas canvas, Action open)
		{
			if (canvas.IsHandleCreated && canvas.Visible)
			{
				canvas.BeginInvoke((Action)(() =>
				{
					if (!canvas.IsDisposed && canvas.IsHandleCreated && canvas.Visible)
					{
						open();
					}
				}));
			}
			else
			{
				open();
			}
		}

		/// <summary>Tab 1, Preview settings.</summary>
		internal PreviewsPage Settings { get; private set; }

		/// <summary>Tab 2, Status markers.</summary>
		internal PreviewsMarkersPage Markers { get; private set; }

		internal Canvas SettingsCanvas { get; }

		internal Canvas MarkersCanvas { get; }

		/// <summary>The shell round Tab 1's canvas.</summary>
		internal SettingsShell SettingsShell { get; }

		/// <summary>The shell round Tab 2's canvas.</summary>
		internal SettingsShell MarkersShell { get; }

		/// <summary>The tab shown: 0 Preview settings, 1 Status markers.</summary>
		internal int Tab { get; private set; } = -1;

		/// <summary>The canvas of the tab shown.</summary>
		internal Canvas ShownCanvas => this.Tab == 1 ? this.MarkersCanvas : this.SettingsCanvas;

		/// <summary>The shell of the tab shown.</summary>
		internal SettingsShell ShownShell => this.Tab == 1 ? this.MarkersShell : this.SettingsShell;

		/// <summary>The window the dialogs open over and the Dummy preview beside (the settings window).</summary>
		internal Form Owner { get; set; }

		/// <summary>The Dummy preview open now, or null.</summary>
		internal PreviewsDummyWindow Dummy { get; private set; }

		/// <summary>The Dummy preview's dialog window open now, or null.</summary>
		internal DialogWindow DummyDialog { get; private set; }

		/// <summary>A dialog is about to show: the window gives it its values and takes its edits.</summary>
		internal Action<PreviewsDialog> DialogOpening { get; set; }

		/// <summary>The Dummy preview is about to show: the window gives it its chips and its parts' places, and takes its edits.</summary>
		internal Action<PreviewsDummyWindow> DummyOpening { get; set; }

		/// <summary>Another tab shows (its index): the window shows its canvas.</summary>
		internal Action<int> TabShown { get; set; }

		/// <summary>
		/// Builds the two tabs on their canvases, each with the shell round it (SettingsShell.Around), in the canvases' language: from the
		/// record's two tab views, or from the views given (a stand-in's or a companion's drawing of a tab)
		/// </summary>
		internal static PreviewsTabs Build(Canvas settings, Canvas markers, ViewData settingsView = null, ViewData markersView = null)
		{
			return new PreviewsTabs(settings, markers, settingsView ?? PreviewsPage.Data.View(PreviewsTabs.SettingsView),
				markersView ?? PreviewsPage.Data.View(PreviewsTabs.MarkersView), SettingsShell.Around);
		}

		/// <summary>Closes the Dummy preview where it is open (another page shows, the settings window hides or closes).</summary>
		internal void CloseDummy()
		{
			if (this.DummyDialog != null && !this.DummyDialog.IsDisposed)
			{
				this.DummyDialog.Close();
			}
		}

		// The Dummy preview beside the window, from the record's Dummy view: one window, an open one comes to the front (E1)
		private void OpenDummy()
		{
			if (this.DummyDialog != null && !this.DummyDialog.IsDisposed && this.DummyDialog.Answer == DialogResult.None)
			{
				this.DummyDialog.ShowBeside(this.Owner);
				return;
			}

			DialogWindow dialog = PreviewsTabs.NewDummy(this.SettingsCanvas.Language, out PreviewsDummyWindow dummy);
			// Disposed, not FormClosed: the settings window closing to the tray disposes its modeless windows, which raises no FormClosed, and
			// a Dummy still held keeps the pages from being taken down on every later hide
			dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this.DummyDialog, dialog))
				{
					this.Dummy = null;
					this.DummyDialog = null;
				}
			};
			this.Dummy = dummy;
			this.DummyDialog = dialog;
			this.DummyOpening?.Invoke(dummy);
			PreviewsTabs.ShowDummyBeside(dialog, this.Owner);
		}

		/// <summary>
		/// Shows a new Dummy preview beside its owner, laid out at its owner window's monitor's DPI: a dialog not shown yet has no window, and its canvas
		/// answers the system DPI, so on a monitor of another DPI it was placed beside its owner at one size and then grew or shrank about its
		/// centre once shown, over its owner or away from it. From then on the canvas takes the DPI of the monitor its window moves to, as before
		/// </summary>
		internal static void ShowDummyBeside(DialogWindow dialog, Form owner)
		{
			Canvas canvas = dialog.DialogCanvas;
			// before the scale: the Dummy fits its canvas at it, to the screen of the window it opens beside (PreviewsDummyWindow.FitStage)
			dialog.OpensBeside = owner;
			canvas.UseScale(Ui.Dpi(owner) / 96f);
			dialog.DpiChanged += (sender, e) => canvas.UseScale(e.DeviceDpiNew / 96f);
			dialog.ShowBeside(owner);
		}

		/// <summary>
		/// A Dummy preview's window in a language, from the record's Dummy view, its Close and × closing it and the window disposed once closed
		/// (the page's tabs, and the setup wizard's Step 5); the caller gives it its values and shows it beside its owner
		/// </summary>
		internal static DialogWindow NewDummy(string language, out PreviewsDummyWindow dummy)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Cycle);
			dialog.DialogCanvas.Language = language;
			PreviewsDummyWindow made = PreviewsDummyWindow.Host(dialog, PreviewsPage.Data.View(PreviewsTabs.DummyView));
			made.CloseClicked = dialog.Close;
			made.CloseXClicked = dialog.Close;
			dialog.FormClosed += (sender, e) => dialog.Dispose();
			dummy = made;
			return dialog;
		}

		// A dialog over its owner window, modal, from its factory in a language, given its values as it opens
		private static void OpenDialog(string language, Func<string, LayoutTexts, PreviewsDialog> make, Form owner, Action<PreviewsDialog> opening)
		{
			using (PreviewsDialog dialog = make(language, null))
			{
				opening?.Invoke(dialog);
				dialog.Dialog.ShowOver(owner);
			}
		}

		/// <summary>Shows a tab (the window shows its canvas: TabShown), each canvas's strip on its own tab.</summary>
		internal void ShowTab(int tab)
		{
			int shown = tab == 1 ? 1 : 0;
			this.Settings.Quietly(() => this.Settings.Element<TabStripElement>("tabstrip").SelectedIndex = 0);
			this.Markers.Quietly(() => this.Markers.Element<TabStripElement>("tabstrip").SelectedIndex = 1);
			if (shown == this.Tab)
			{
				return;
			}

			this.Tab = shown;
			this.TabShown?.Invoke(shown);
		}
	}
}
