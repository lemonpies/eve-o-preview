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
			page.KeepStackedChanged = value =>
			{
				this._cycleKeepStackOrder = value;
				this.CycleKeepStackOrderChanged?.Invoke(value);
			};
			page.MinimizeInactiveChanged = value =>
			{
				this._minimizeInactiveClients = value;
				this.ApplicationSettingsChanged?.Invoke();
			};
			page.PrewarmChanged = value =>
			{
				this._unminimizeNextInCycle = value;
				this.ApplicationSettingsChanged?.Invoke();
			};
			page.LazyMinimizeChanged = value =>
			{
				this._useLazyMinimize = value;
				this.ApplicationSettingsChanged?.Invoke();
			};
			page.RaiseActiveChanged = value =>
			{
				this._priorityBoostEnabled = value;
				this.PriorityBoostEnabledChanged?.Invoke(value);
			};
			page.RaiseNextChanged = value =>
			{
				this._priorityBoostNextInCycle = value;
				this.PriorityBoostNextInCycleChanged?.Invoke(value);
			};
			page.RaiseEveOChanged = value =>
			{
				this._eveOPriorityHigh = value;
				this.EveOPriorityHighChanged?.Invoke(value);
			};
			page.MinimizeAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.MinimizeAll, key, this.MinimizeAllHotkeyChanged);
			page.RefreshAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.RefreshAll, key, this.RefreshAllHotkeyChanged);
			page.HideAllPreviewsHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.HideAllPreviews, key, this.HideAllPreviewsHotkeyChanged);
			page.ToggleHotkeysHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.ToggleHotkeys, key, this.ToggleHotkeysHotkeyChanged);
			page.MinimizeAllKeysClicked = () => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.MinimizeAll, -1);
			page.RefreshAllKeysClicked = () => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.RefreshAll, -1);
			page.HideAllPreviewsKeysClicked = () => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.HideAllPreviews, -1);
			page.ToggleHotkeysKeysClicked = () => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.ToggleHotkeys, -1);
			page.ContextualDisableChanged = value =>
			{
				this._contextualDisable = value;
				this.HotkeysOffSettingsChanged?.Invoke(this._caretDisable, value);
			};
			page.CaretDisableChanged = value =>
			{
				this._caretDisable = value;
				this.HotkeysOffSettingsChanged?.Invoke(value, this._contextualDisable);
			};
			page.LoginScreensClicked = () => this.ShowLoginScreensWindow();
		}

		private void GlobalHotkeyEdited(ViewHotkeyList list, Keys key, Action<Keys> raise)
		{
			this._globalHotkeys[(int)list] = key;
			raise?.Invoke(key);
		}

		// The values the window keeps, shown on the page without raising its Actions (the page's own greyed rules follow)
		private void ShowGeneralValues()
		{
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
			page.ShowStates();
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
			this._generalView.ShowRefusal(list, this._generalView.Row(refusal.Row, refusal.Key, holder));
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
			this.ShowMenuItem(SettingsShell.GeneralItem, null);
			this._generalView?.FocusSearchHit(element);
		}
	}
}
