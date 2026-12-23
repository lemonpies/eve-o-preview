using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the General item shows the drawn page 01 (01-general.layout.json, view page), on a canvas of its own as the Intel item shows 05
	// (MainForm.IntelCanvas.cs): the record draws the whole window, the shell round its page, and SettingsShell.Around binds the shell's parts in
	// it. The window keeps the values of what the page shows (the old page's controls held them) and the presenter reads and pushes them through
	// the view's members as before; the page hands its edits on as the old controls did. The Keys... buttons open the list editor
	// (MainForm.HotkeysLists.cs) and the Login screens button the Login screens window (MainForm.LoginWindow.cs)
	public partial class MainForm
	{
		// The General page's name (the old page's: its settings are registered on it still, SettingControls.General.cs)
		internal const string ProfileGeneralTab = "ProfileGeneralTabPage";

		private Canvas _generalCanvas;
		private SettingsShell _generalShell;
		private Windowless.Pages.GeneralPage _generalView;

		/// <summary>The shell round the General page: its top bar's magnifier while the page is shown (test seam).</summary>
		internal SettingsShell GeneralShell
		{
			get
			{
				this.EnsureShell();
				return this._generalShell;
			}
		}

		private bool _minimizeInactiveClients;
		private bool _unminimizeNextInCycle;
		private bool _useLazyMinimize;
		private bool _priorityBoostEnabled;
		private bool _priorityBoostNextInCycle;
		private bool _eveOPriorityHigh;
		private bool _cycleKeepStackOrder;
		// The first key of each global list, in ViewHotkeyList order (MinimizeAll, RefreshAll, HideAllPreviews, ToggleHotkeys)
		private readonly Keys[] _globalHotkeys = new Keys[4];
		private bool _caretDisable;
		private bool _contextualDisable;
		private bool _switchKeysWithHeldModifiers;
		private bool _characterHotkeysWithHeldModifiers;
		// The lists whose first key another program held at the presenter's last registration (G30), for a page built again
		private IReadOnlyCollection<ViewHotkeyList> _generalHeld = Array.Empty<ViewHotkeyList>();

		public Action<bool> PriorityBoostEnabledChanged { get; set; }
		public Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		public Action<bool> CycleKeepStackOrderChanged { get; set; }
		public Action<bool> EveOPriorityHighChanged { get; set; }

		/// <summary>The General item's canvas: page 01's whole window (test seam).</summary>
		internal Canvas GeneralCanvas => this._generalCanvas;

		/// <summary>The drawn General page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal Windowless.Pages.GeneralPage GeneralView
		{
			get
			{
				this.EnsureShell();
				return this._generalView;
			}
		}

		public bool MinimizeInactiveClients
		{
			get => this._minimizeInactiveClients;
			set
			{
				this._minimizeInactiveClients = value;
				this.ShowGeneralValues();
			}
		}

		public bool UnminimizeNextInCycle
		{
			get => this._unminimizeNextInCycle;
			set
			{
				this._unminimizeNextInCycle = value;
				this.ShowGeneralValues();
			}
		}

		public bool UseLazyMinimize
		{
			get => this._useLazyMinimize;
			set
			{
				this._useLazyMinimize = value;
				this.ShowGeneralValues();
			}
		}

		public bool PriorityBoostEnabled
		{
			get => this._priorityBoostEnabled;
			set
			{
				this._priorityBoostEnabled = value;
				this.ShowGeneralValues();
			}
		}

		public bool PriorityBoostNextInCycle
		{
			get => this._priorityBoostNextInCycle;
			set
			{
				this._priorityBoostNextInCycle = value;
				this.ShowGeneralValues();
			}
		}

		public bool EveOPriorityHigh
		{
			get => this._eveOPriorityHigh;
			set
			{
				this._eveOPriorityHigh = value;
				this.ShowGeneralValues();
			}
		}

		public bool CycleKeepStackOrder
		{
			get => this._cycleKeepStackOrder;
			set
			{
				this._cycleKeepStackOrder = value;
				this.ShowGeneralValues();
			}
		}

		public void SetMinimizeAllHotkey(Keys hotkey)
		{
			this.SetGlobalHotkey(ViewHotkeyList.MinimizeAll, hotkey);
		}

		public void SetRefreshAllHotkey(Keys hotkey)
		{
			this.SetGlobalHotkey(ViewHotkeyList.RefreshAll, hotkey);
		}

		public void SetToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			this.SetGlobalHotkey(ViewHotkeyList.HideAllPreviews, hotkey);
		}

		public void SetToggleHotkeysHotkey(Keys hotkey)
		{
			this.SetGlobalHotkey(ViewHotkeyList.ToggleHotkeys, hotkey);
		}

		public void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			this._caretDisable = caretDisable;
			this._contextualDisable = contextualDisable;
			this.ShowGeneralValues();
		}

		public void SetSwitchKeysWithHeldModifiers(bool on)
		{
			this._switchKeysWithHeldModifiers = on;
			this.ShowGeneralValues();
		}

		public void SetCharacterHotkeysWithHeldModifiers(bool on)
		{
			this._characterHotkeysWithHeldModifiers = on;
			this.ShowGeneralValues();
		}

		private void SetGlobalHotkey(ViewHotkeyList list, Keys hotkey)
		{
			this._globalHotkeys[(int)list] = hotkey;
			this.ShowGeneralValues();
		}

		// Builds the page with the shell round it, as BuildIntelCanvas builds 05, in the window's language
		private void BuildGeneralCanvas()
		{
			Canvas canvas = this._generalCanvas;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = Windowless.Pages.GeneralPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(Windowless.Pages.GeneralPage.Data, view);
			this._generalShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._generalView = Windowless.Pages.GeneralPage.Build(canvas, view, texts);
				return this._generalView.Built;
			});
			this._generalShell.PageChosen = this.MenuItemChosen;
			this._generalShell.MinimizeRequested = this.ClickMinimizeButton;
			this._generalShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._generalShell);
			if (this._shownMenuItem >= 0)
			{
				this._generalShell.ShowItem(this._shownMenuItem);
			}

			this._generalShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BindGeneralPage();
			this.ShowGeneralValues();
			this._generalView.SetHeld(this._generalHeld);
			this.ShowItemCanvas();
		}

		// The page's edits as the old controls' own
		private void BindGeneralPage()
		{
			Windowless.Pages.GeneralPage page = this._generalView;
			page.KeepStackedChanged = this.KeepStackedEdited;
			page.MinimizeInactiveChanged = this.MinimizeInactiveEdited;
			page.PrewarmChanged = this.PrewarmEdited;
			page.LazyMinimizeChanged = this.LazyMinimizeEdited;
			page.RaiseActiveChanged = this.RaiseActiveEdited;
			page.RaiseNextChanged = this.RaiseNextEdited;
			page.RaiseEveOChanged = this.RaiseEveOEdited;
			page.MinimizeAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.MinimizeAll, key);
			page.RefreshAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.RefreshAll, key);
			page.HideAllPreviewsHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.HideAllPreviews, key);
			page.ToggleHotkeysHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.ToggleHotkeys, key);
			page.MinimizeAllKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.MinimizeAll);
			page.RefreshAllKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.RefreshAll);
			page.HideAllPreviewsKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.HideAllPreviews);
			page.ToggleHotkeysKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.ToggleHotkeys);
			page.ContextualDisableChanged = this.ContextualDisableEdited;
			page.CaretDisableChanged = this.CaretDisableEdited;
			page.SwitchKeysWithHeldModifiersChanged = this.SwitchKeysWithHeldModifiersEdited;
			page.CharacterHotkeysWithHeldModifiersChanged = this.CharacterHotkeysWithHeldModifiersEdited;
			page.LoginScreensClicked = () => this.RunAfterClick(() => this.ShowLoginScreensWindow());
			// a line under a key box came, went or took another text (G30, G31, G32): the page lays out again round it, as the wizard's
			// Step 6 does for its Intel lines (MainForm.Wizard.cs)
			page.LinesChanged = () => this._generalCanvas.LayOut();
		}

		// The page's edits, the setup wizard's Step 4 included (it draws the same settings: MainForm.Wizard.cs)
		private void KeepStackedEdited(bool value)
		{
			this._cycleKeepStackOrder = value;
			this.CycleKeepStackOrderChanged?.Invoke(value);
		}

		private void MinimizeInactiveEdited(bool value)
		{
			this._minimizeInactiveClients = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		private void PrewarmEdited(bool value)
		{
			this._unminimizeNextInCycle = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		private void LazyMinimizeEdited(bool value)
		{
			this._useLazyMinimize = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		private void RaiseActiveEdited(bool value)
		{
			this._priorityBoostEnabled = value;
			this.PriorityBoostEnabledChanged?.Invoke(value);
		}

		private void RaiseNextEdited(bool value)
		{
			this._priorityBoostNextInCycle = value;
			this.PriorityBoostNextInCycleChanged?.Invoke(value);
		}

		private void RaiseEveOEdited(bool value)
		{
			this._eveOPriorityHigh = value;
			this.EveOPriorityHighChanged?.Invoke(value);
		}

		private void ContextualDisableEdited(bool value)
		{
			this._contextualDisable = value;
			this.HotkeysOffSettingsChanged?.Invoke(this._caretDisable, value);
		}

		private void CaretDisableEdited(bool value)
		{
			this._caretDisable = value;
			this.HotkeysOffSettingsChanged?.Invoke(value, this._contextualDisable);
		}

		private void SwitchKeysWithHeldModifiersEdited(bool value)
		{
			this._switchKeysWithHeldModifiers = value;
			this.SwitchKeysWithHeldModifiersChanged?.Invoke(value);
		}

		private void CharacterHotkeysWithHeldModifiersEdited(bool value)
		{
			this._characterHotkeysWithHeldModifiers = value;
			this.CharacterHotkeysWithHeldModifiersChanged?.Invoke(value);
		}

		private void GlobalKeysClicked(ViewHotkeyList list)
		{
			this.HotkeyListEditRequested?.Invoke(list, -1);
		}

		private void GlobalHotkeyEdited(ViewHotkeyList list, Keys key)
		{
			this._globalHotkeys[(int)list] = key;
			Action<Keys> raise = (list == ViewHotkeyList.MinimizeAll) ? this.MinimizeAllHotkeyChanged
				: (list == ViewHotkeyList.RefreshAll) ? this.RefreshAllHotkeyChanged
				: (list == ViewHotkeyList.HideAllPreviews) ? this.HideAllPreviewsHotkeyChanged
				: this.ToggleHotkeysHotkeyChanged;
			raise?.Invoke(key);
		}

		// The values the window keeps, shown on the page without raising its Actions (the page's own greyed rules follow)
		private void ShowGeneralValues()
		{
			this.ShowSwitchingValues();
			Windowless.Pages.GeneralPage page = this._generalView;
			if (page == null)
			{
				return;
			}

			page.KeepStackedValue = this._cycleKeepStackOrder;
			page.MinimizeInactiveValue = this._minimizeInactiveClients;
			page.PrewarmValue = this._unminimizeNextInCycle;
			page.LazyMinimizeValue = this._useLazyMinimize;
			page.RaiseActiveValue = this._priorityBoostEnabled;
			page.RaiseNextValue = this._priorityBoostNextInCycle;
			page.RaiseEveOValue = this._eveOPriorityHigh;
			page.MinimizeAllHotkeyValue = this._globalHotkeys[(int)ViewHotkeyList.MinimizeAll];
			page.RefreshAllHotkeyValue = this._globalHotkeys[(int)ViewHotkeyList.RefreshAll];
			page.HideAllPreviewsHotkeyValue = this._globalHotkeys[(int)ViewHotkeyList.HideAllPreviews];
			page.ToggleHotkeysHotkeyValue = this._globalHotkeys[(int)ViewHotkeyList.ToggleHotkeys];
			page.ContextualDisableValue = this._contextualDisable;
			page.CaretDisableValue = this._caretDisable;
			page.SwitchKeysWithHeldModifiersValue = this._switchKeysWithHeldModifiers;
			page.CharacterHotkeysWithHeldModifiersValue = this._characterHotkeysWithHeldModifiers;
			page.ShowStates();
		}

		// The same values on the setup wizard's Step 4 while it shows
		private void ShowSwitchingValues()
		{
			this._wizardSwitching?.ShowValues(this._minimizeInactiveClients, this._unminimizeNextInCycle, this._cycleKeepStackOrder, this._useLazyMinimize,
				this._priorityBoostEnabled, this._priorityBoostNextInCycle, this._eveOPriorityHigh, this._globalHotkeys, this._contextualDisable, this._caretDisable);
		}

		// The General item was left: its capture refusal lines go (a held key's line stays while it is held)
		private void LeaveGeneralPage()
		{
			this._generalView?.ClearRefusals();
		}

		// G32 (C5 a): a key box refused a key another EVE-O hotkey holds, in the approved rows of the window's language; the box keeps its old key
		public void ShowGeneralHotkeyRefusal(ViewHotkeyList list, HotkeyRefusal refusal)
		{
			if (this._generalView == null || refusal == null)
			{
				return;
			}

			string holder = refusal.Holder ?? ((refusal.HolderRow != null) ? this._generalView.Row(refusal.HolderRow) : null);
			this._generalView.ShowRefusal(list, this._generalView.Row(refusal.Row, UI.Hotkeys.HotkeyDisplay.OfStored(refusal.Key), holder));
		}

		// G30: the lists whose first key another program holds
		public void SetGeneralHotkeysHeld(IReadOnlyCollection<ViewHotkeyList> held)
		{
			this._generalHeld = held?.ToList() ?? new List<ViewHotkeyList>();
			this._generalView?.SetHeld(this._generalHeld);
		}

		// A settings-search hit on one of the page's settings (G34): the General item comes to the front and the setting's element takes the focus
		private void ShowGeneralSearchHit(string element)
		{
			this.ShowMenuItem(SettingsShell.GeneralItem);
			// the hit's mark shows, as a focus the keyboard moved
			this._generalCanvas.KeyboardUsed();
			this._generalView?.FocusSearchHit(element);
		}
	}
}
