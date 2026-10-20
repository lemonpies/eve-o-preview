using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Cores…" window of the Characters page (CoresForm), seen from the main window: the values of its three settings, which the
	// window shows while it is open and the presenter reads whether or not it is, and the actions it reports its edits through. The
	// settings were on the Windows and CPU page; they keep their keys, their presenter methods (SaveApplicationSettings for Enforce Core
	// Affinity, an action of its own for the other two) and their save timing. The window is made when the button is clicked and
	// disposed when it closes (plan 9.2 rule 1): nothing of it exists at start-up or while it is closed.
	public partial class MainForm
	{
		// The open window, or null
		private CoresForm _coresWindow;

		private bool _coreAffinity;
		// The "0"/"1" text CoreAffinityMask reads; "All cores" is the empty text
		private string _defaultCoreAffinity = string.Empty;
		private bool _eveOPriorityHigh = true;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and
		// no window is shown
		internal Action<DialogBase> CoresWindowRun { get; set; }

		// The open window, or null
		internal CoresForm CoresWindow => this._coresWindow;

		public Action<string> DefaultCoreAffinityChanged { get; set; }
		public Action<bool> EveOPriorityHighChanged { get; set; }

		public bool CoreAffinity
		{
			get => this._coreAffinity;
			set
			{
				this._coreAffinity = value;
				this._coresWindow?.ShowValues();
			}
		}

		public string DefaultCoreAffinity
		{
			get => this._defaultCoreAffinity;
			set
			{
				this._defaultCoreAffinity = value ?? string.Empty;
				this._coresWindow?.ShowValues();
			}
		}

		public bool EveOPriorityHigh
		{
			get => this._eveOPriorityHigh;
			set
			{
				this._eveOPriorityHigh = value;
				this._coresWindow?.ShowValues();
			}
		}

		// Enforce Core Affinity was ticked or unticked: saved with the rest of the settings the page's changed event saved
		internal void CoreAffinityEdited(bool value)
		{
			this._coreAffinity = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		internal void DefaultCoreAffinityEdited(string mask)
		{
			this._defaultCoreAffinity = mask ?? string.Empty;
			this.DefaultCoreAffinityChanged?.Invoke(this._defaultCoreAffinity);
		}

		internal void EveOPriorityHighEdited(bool value)
		{
			this._eveOPriorityHigh = value;
			this.EveOPriorityHighChanged?.Invoke(value);
		}

		// The window as the button makes it: built, wired, registered as the open one until it is disposed
		internal CoresForm BuildCoresWindow()
		{
			CoresForm window = new CoresForm(this);
			this.ThemeSettingsPopup(window);
			this._coresWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._coresWindow, window))
				{
					this._coresWindow = null;
				}
			};
			return window;
		}

		// The "Cores…" button was clicked (or the search chose a setting inside the window): the window, until it is closed.
		// focusControl: the name of the control to focus, or null
		internal void ShowCoresWindow(string focusControl = null)
		{
			if (this._coresWindow != null)
			{
				return;
			}

			using (CoresForm window = this.BuildCoresWindow())
			{
				this.RunPopup(window, this.CoresWindowRun, focusControl);
			}
		}
	}
}
