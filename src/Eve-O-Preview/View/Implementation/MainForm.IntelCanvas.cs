using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the Intel item shows the drawn page 05 (05-intel.layout.json, view page), on a canvas of its own as the Profiles item shows 06: the
	// record draws the whole window, the shell round its page, and SettingsShell.Around binds the shell's parts in it. The page shows what the
	// window keeps of the intel and Dotlan buttons (MainForm.Intel.cs, MainForm.Dotlan.cs) and hands its edits on as theirs: each card's mode
	// bar as the feature's switch and its hide setting, its keys, the Page list and each card's Button size, and the shared bar's box and
	// Reset positions under both cards (1263e). While it is shown (or the setup wizard's Step 6, which draws the same cards) it tells where
	// its spawn slots are on the screen (05 D13, D26), shows the refusal lines under its key boxes (D44, D45) and makes the window taller
	// while a line needs the room (D45b, item 30)
	public partial class MainForm
	{
		// The old Intel page's name: the settings it had are registered on it still (SettingControls.IntelPageName), and the setup wizard's
		// Dotlan page words keep its locale keys
		internal const string IntelPage = SettingControls.IntelPageName;

		private Canvas _intelCanvas;
		private SettingsShell _intelShell;
		private Windowless.Pages.IntelPage _intelView;
		// The key boxes whose key another program held at the presenter's last registration (D45), for a page built again
		private IReadOnlyCollection<IntelHotkeyBox> _intelHeld = Array.Empty<IntelHotkeyBox>();
		// The spawn slots' centres the page last told (null: not shown)
		private (Point? Intel, Point? Dotlan) _intelSlotsTold;
		// The window was made taller for a refusal line (D45b), and is given its size back once no line needs it
		private bool _intelGrown;
		// The shared bar's box (1263e): both buttons drawn only while an EVE client or EVE-O has the focus
		private bool _intelButtonsOnlyWhenFocused = true;

		public Action<bool> IntelButtonsOnlyWhenFocusedChanged { get; set; }

		// The shared bar's box, pushed without an event
		public bool IntelButtonsOnlyWhenFocused
		{
			get => this._intelButtonsOnlyWhenFocused;
			set
			{
				this._intelButtonsOnlyWhenFocused = value;
				this.ShowIntelFocusBar();
			}
		}

		// The box was ticked or unticked: kept, shown and reported (the presenter saves it and shows or hides both buttons at once)
		internal void IntelButtonsOnlyWhenFocusedEdited(bool value)
		{
			this.IntelButtonsOnlyWhenFocused = value;
			this.IntelButtonsOnlyWhenFocusedChanged?.Invoke(value);
		}

		/// <summary>The Intel item's canvas: page 05's whole window (test seam).</summary>
		internal Canvas IntelCanvas => this._intelCanvas;

		/// <summary>The drawn Intel page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal Windowless.Pages.IntelPage IntelView
		{
			get
			{
				this.EnsureShell();
				return this._intelView;
			}
		}

		// The mode a card's bar shows for what the window keeps (item 28): Off while the feature is off, Hotkey only while it is on and hidden
		private static IntelMode ModeOf(bool enabled, bool hidden)
		{
			return !enabled ? IntelMode.Off : hidden ? IntelMode.HotkeyOnly : IntelMode.On;
		}

		// Builds the page with the shell round it, as BuildProfilesCanvas builds 06, in the window's language
		private void BuildIntelCanvas()
		{
			Canvas canvas = this._intelCanvas;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = Windowless.Pages.IntelPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(Windowless.Pages.IntelPage.Data, view);
			this._intelShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._intelView = Windowless.Pages.IntelPage.Build(canvas, view, texts);
				return this._intelView.Built;
			});
			this._intelShell.PageChosen = this.MenuItemChosen;
			this._intelShell.MinimizeRequested = this.ClickMinimizeButton;
			this._intelShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._intelShell);
			if (this._shownMenuItem >= 0)
			{
				this._intelShell.ShowItem(this._shownMenuItem);
			}

			this._intelShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this._intelView.DrawSlotsEmpty();
			this.BindIntelPage(this._intelView);
			this._intelView.LinesChanged = this.RestIntelHeight;
			this.ShowIntelCard();
			this.ShowDotlanCard();
			this.ShowIntelFocusBar();
			this._intelView.SetHeld(this._intelHeld);
			this.ShowItemCanvas();
		}

		// The page's edits as the window's own (the *Edited methods report them to the presenter), the setup wizard's Step 6 included (it draws
		// the page's cards: MainForm.Wizard.cs)
		private void BindIntelPage(Windowless.Pages.IntelPage page)
		{
			page.IntelModeChanged = mode => this.IntelModeEdited(page, (IntelMode)mode);
			page.IntelHotkeyChanged = this.IntelClipboardHotkeyEdited;
			page.IntelSizeChanged = this.IntelButtonScalePercentEdited;
			page.DotlanModeChanged = mode => this.DotlanModeEdited(page, (IntelMode)mode);
			page.DotlanPageChanged = index => this.DotlanButtonPageEdited(Windowless.Pages.IntelPage.PageAt(index));
			page.DotlanSystemHotkeyChanged = this.DotlanSystemHotkeyEdited;
			page.DotlanClipboardHotkeyChanged = this.DotlanClipboardHotkeyEdited;
			page.DotlanSizeChanged = this.DotlanButtonScalePercentEdited;
			page.OnlyShowWhenFocusedChanged = this.IntelButtonsOnlyWhenFocusedEdited;
			page.ResetPositionsClicked = this.IntelResetPositionsClicked;
		}

		// Reset positions (1263e): every button that is On goes onto its card's spawn slot, as each card's reset put it there (the presenter
		// saves each place as a drag's end). The slots are told first, so the place is the slot the page shows now
		private void IntelResetPositionsClicked()
		{
			this.TellIntelSlots();
			if (MainForm.ModeOf(this._intelButtonEnabled, this._intelButtonHidden) == IntelMode.On)
			{
				this.IntelButtonPositionResetRequested?.Invoke();
			}

			if (MainForm.ModeOf(this._dotlanButtonEnabled, this._dotlanButtonHidden) == IntelMode.On)
			{
				this.DotlanButtonPositionResetRequested?.Invoke();
			}
		}

		// The shared bar's box as the window keeps it, on every live page
		private void ShowIntelFocusBar()
		{
			foreach (Windowless.Pages.IntelPage page in this.IntelPages)
			{
				page.SetOnlyShowWhenFocused(this._intelButtonsOnlyWhenFocused);
			}
		}

		// The Intel page and the setup wizard's Step 6 while it shows: both show what the window keeps
		private IEnumerable<Windowless.Pages.IntelPage> IntelPages => new[] { this._intelView, this._wizardIntel }.Where(page => page != null);

		// The Intel card as the window keeps it
		private void ShowIntelCard()
		{
			foreach (Windowless.Pages.IntelPage page in this.IntelPages)
			{
				page.ShowIntel(MainForm.ModeOf(this._intelButtonEnabled, this._intelButtonHidden), this._intelClipboardHotkey, this._intelButtonScalePercent);
			}
		}

		// The Dotlan card as the window keeps it
		private void ShowDotlanCard()
		{
			foreach (Windowless.Pages.IntelPage page in this.IntelPages)
			{
				page.ShowDotlan(MainForm.ModeOf(this._dotlanButtonEnabled, this._dotlanButtonHidden), this._dotlanButtonPage,
					this._dotlanSystemHotkey, this._dotlanClipboardHotkey, this._dotlanButtonScalePercent);
			}
		}

		// The Intel card's bar (item 28): Off is the feature off, its hide setting kept; On and Hotkey only are the feature on, drawn or not.
		// The page shows the mode's states first, so a button switched on while never placed goes to the slot the mode shows (D42)
		private void IntelModeEdited(Windowless.Pages.IntelPage page, IntelMode mode)
		{
			page.ShowStates();
			this.TellIntelSlots();
			if (mode == IntelMode.Off)
			{
				this.IntelButtonEnabledEdited(false);
				return;
			}

			if (!this._intelButtonEnabled)
			{
				this.IntelButtonEnabledEdited(true);
			}

			bool hidden = mode == IntelMode.HotkeyOnly;
			if (this._intelButtonHidden != hidden)
			{
				this.IntelButtonHiddenEdited(hidden);
			}
		}

		// The Dotlan card's bar, as the Intel card's. Leaving Off asks the game-log question first (D33): declined, the presenter pushes the
		// switch back off and the bar shows Off again, the hide setting untouched
		private void DotlanModeEdited(Windowless.Pages.IntelPage page, IntelMode mode)
		{
			page.ShowStates();
			this.TellIntelSlots();
			if (mode == IntelMode.Off)
			{
				this.DotlanButtonEnabledEdited(false);
				return;
			}

			if (!this._dotlanButtonEnabled)
			{
				this.DotlanButtonEnabledEdited(true);
				if (!this._dotlanButtonEnabled)
				{
					return;
				}
			}

			bool hidden = mode == IntelMode.HotkeyOnly;
			if (this._dotlanButtonHidden != hidden)
			{
				this.DotlanButtonHiddenEdited(hidden);
			}
		}

		// After each layout of the page: where its slots are now, and the window's height for its refusal lines
		private void IntelCanvasLaidOut()
		{
			this.TellIntelSlots();
			this.FitIntelHeight();
		}

		// The spawn slots' centres on the screen while the setup wizard's Step 6 or the Intel item shows them (the wizard's first: it is in
		// front of the window), null otherwise (MainForm.ShowIntelButtonSlot): a button standing on a slot follows it, and Reset positions
		// puts a button there (D13, D26). Told only when one changed
		private void TellIntelSlots()
		{
			Point? intel = null;
			Point? dotlan = null;
			if (this._wizardIntel != null && this._wizard != null)
			{
				intel = MainForm.SlotCentreOnScreen(this._wizardIntel, this._wizard.Canvas, false);
				dotlan = MainForm.SlotCentreOnScreen(this._wizardIntel, this._wizard.Canvas, true);
			}
			else if (this._intelView != null && this._shownMenuItem == SettingsShell.IntelItem && this._intelCanvas.Visible)
			{
				intel = MainForm.SlotCentreOnScreen(this._intelView, this._intelCanvas, false);
				dotlan = MainForm.SlotCentreOnScreen(this._intelView, this._intelCanvas, true);
			}

			if (this._intelSlotsTold.Intel != intel)
			{
				this._intelSlotsTold.Intel = intel;
				this.ShowIntelButtonSlot(intel);
			}

			if (this._intelSlotsTold.Dotlan != dotlan)
			{
				this._intelSlotsTold.Dotlan = dotlan;
				this.ShowDotlanButtonSlot(dotlan);
			}
		}

		// A card's slot centre in screen px on the page's canvas, or null while the page doesn't show it (Off, Hotkey only)
		private static Point? SlotCentreOnScreen(Windowless.Pages.IntelPage page, Canvas canvas, bool dotlan)
		{
			RectangleF? slot = page.SlotBounds(dotlan);
			if (!slot.HasValue)
			{
				return null;
			}

			Rectangle device = canvas.ToDevice(slot.Value);
			return canvas.PointToScreen(new Point(device.Left + (device.Width / 2), device.Top + (device.Height / 2)));
		}

		// D45b (item 30): while the Intel item is shown and its laid-out view is taller than the window (a refusal line), the window grows to
		// the view's height, at most 672 px logical; no scroll bar, window-sizes.tsv unchanged. Only while the window is shown in the normal
		// state: shown from the tray, it builds the page while still minimized, and a size set then (from the minimized window's tiny client
		// area) is the size it restores to, over the player's; the resize pass after the restore fits it
		private void FitIntelHeight()
		{
			if (this.WindowState != FormWindowState.Normal || !this.Visible)
			{
				return;
			}

			if (this._intelView == null || this._shownMenuItem != SettingsShell.IntelItem || this._intelCanvas.LayoutResult == null)
			{
				return;
			}

			float scale = this._intelCanvas.EngineScale;
			float needed = Math.Min(this._intelCanvas.LayoutResult.Size.Height, LayoutPass.CeilingHeight);
			int height = (int)Math.Ceiling(needed * scale);
			if (height <= this.ClientSize.Height)
			{
				return;
			}

			this._intelGrown = true;
			this._updatingAutomaticWindowSize = true;
			try
			{
				this.ClientSize = new Size(this.ClientSize.Width, height);
			}
			finally
			{
				this._updatingAutomaticWindowSize = false;
			}
		}

		// The window's size back (ShellWindowSize, as SizeWindowForShell gives it) after it grew for a line: a line cleared or changed (the
		// page lays out again, and FitIntelHeight grows it again where a line still needs it), or another item was shown. A window the user
		// resized keeps its size
		private void RestIntelHeight()
		{
			if (!this._intelGrown)
			{
				return;
			}

			this._intelGrown = false;
			if (!this._userResizedWindow)
			{
				this.SizeWindowForShell();
			}
		}

		// The Intel item was left: its capture refusal lines go (T7), its slots are no longer shown, the window has its size back
		private void LeaveIntelPage()
		{
			this._intelView?.ClearRefusals();
			this.RestIntelHeight();
			this.TellIntelSlots();
		}

		// D44: a key box refused a key at its capture, the reason in the approved rows of the window's language
		public void ShowIntelHotkeyRefusal(IntelHotkeyBox box, HotkeyRefusal refusal)
		{
			if (refusal == null)
			{
				return;
			}

			foreach (Windowless.Pages.IntelPage page in this.IntelPages)
			{
				string holder = refusal.Holder ?? ((refusal.HolderRow != null) ? page.Row(refusal.HolderRow) : null);
				page.ShowRefusal(box, page.Row(refusal.Row, UI.Hotkeys.HotkeyDisplay.OfStored(refusal.Key), holder));
			}
		}

		// D45: the boxes whose key another program holds
		public void SetIntelHotkeysHeld(IReadOnlyCollection<IntelHotkeyBox> held)
		{
			this._intelHeld = held?.ToList() ?? new List<IntelHotkeyBox>();
			foreach (Windowless.Pages.IntelPage page in this.IntelPages)
			{
				page.SetHeld(this._intelHeld);
			}
		}

		// D52: a page the intel or Dotlan button opens could not be opened, in the drawn message (README section 6) with its approved rows,
		// the Intel item's icon in its title bar
		public void ShowLinkNotOpened(string url)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row("876fb24e0b", language), ProfilesPage.Row("8a8b13a1e1", language, url),
				ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.MenuIntel), this.ModalWindowToOpenOver(null) ?? this);
		}

		// A settings-search hit on one of the page's settings (D48): the Intel item comes to the front and the setting's element takes the focus
		private void ShowIntelSearchHit(string element)
		{
			this.ShowMenuItem(SettingsShell.IntelItem);
			// the hit's mark shows, as a focus the keyboard moved
			this._intelCanvas.KeyboardUsed();
			this._intelView?.FocusSearchHit(element);
		}
	}
}
