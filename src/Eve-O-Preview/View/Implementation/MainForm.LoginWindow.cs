using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Login screens…" window of the Characters page (LoginScreensForm), seen from the main window: the values of its settings,
	// which the window shows while it is open and the presenter reads whether or not it is, and the actions it reports its edits
	// through. These settings were on the Login screens page; they keep their keys, their presenter methods (SaveApplicationSettings
	// for the four that were read there, an action of their own for the other two) and their save timing. The window is made when
	// the button is clicked and disposed when it closes (plan 9.2 rule 1): nothing of it exists at start-up or while it is closed.
	public partial class MainForm
	{
		// The spin boxes take this range; the code moves a place off the screen onto it where it uses it
		// (ThumbnailManager.GetClampedThumbnailLocation), so the range only keeps the boxes usable
		internal const int LoginLocationMinimum = -32768;
		internal const int LoginLocationMaximum = 32767;

		// The open window, or null
		private LoginScreensForm _loginScreensWindow;

		private bool _excludeLoginScreensTogether;
		private bool _keepCharacterAfterLogOff = true;
		private bool _tellLoginScreensApart;
		private bool _lookUpCharacterNames;
		private bool _hideLoginClientThumbnail;
		// The place as the profile has it, or as the user last typed it. The boxes show it clamped to their range; an edit sends the
		// place with only the edited coordinate changed, so a value the boxes can't show stays as the profile has it
		private Point _loginThumbnailLocation;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and
		// no window is shown
		internal Action<DialogBase> LoginScreensWindowRun { get; set; }

		// The open window, or null
		internal LoginScreensForm LoginScreensWindow => this._loginScreensWindow;

		public Action<bool> HideLoginClientThumbnailChanged { get; set; }
		public Action<Point> LoginThumbnailLocationChanged { get; set; }
		public Action LoginScreensRequested { get; set; }

		public bool ExcludeLoginScreensTogether
		{
			get => this._excludeLoginScreensTogether;
			set
			{
				this._excludeLoginScreensTogether = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		public bool KeepCharacterAfterLogOff
		{
			get => this._keepCharacterAfterLogOff;
			set
			{
				this._keepCharacterAfterLogOff = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		public bool TellLoginScreensApart
		{
			get => this._tellLoginScreensApart;
			set
			{
				this._tellLoginScreensApart = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		public bool LookUpCharacterNames
		{
			get => this._lookUpCharacterNames;
			set
			{
				this._lookUpCharacterNames = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		public bool HideLoginClientThumbnail
		{
			get => this._hideLoginClientThumbnail;
			set
			{
				this._hideLoginClientThumbnail = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		public Point LoginThumbnailLocation
		{
			get => this._loginThumbnailLocation;
			set
			{
				this._loginThumbnailLocation = value;
				this._loginScreensWindow?.ShowValues();
			}
		}

		// The four that the page's settings changed event saved (SaveApplicationSettings, which reads them back through the view)
		internal void ExcludeLoginScreensTogetherEdited(bool value)
		{
			this._excludeLoginScreensTogether = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		internal void KeepCharacterAfterLogOffEdited(bool value)
		{
			this._keepCharacterAfterLogOff = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		internal void TellLoginScreensApartEdited(bool value)
		{
			this._tellLoginScreensApart = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		internal void LookUpCharacterNamesEdited(bool value)
		{
			this._lookUpCharacterNames = value;
			this.ApplicationSettingsChanged?.Invoke();
		}

		internal void HideLoginClientThumbnailEdited(bool value)
		{
			this._hideLoginClientThumbnail = value;
			this.HideLoginClientThumbnailChanged?.Invoke(value);
		}

		// A box's ValueChanged (not while the window is filled): sends the place with its one coordinate changed
		internal void LoginThumbnailCoordinateEdited(bool horizontal, int value)
		{
			this._loginThumbnailLocation = horizontal
				? new Point(value, this._loginThumbnailLocation.Y)
				: new Point(this._loginThumbnailLocation.X, value);
			this.LoginThumbnailLocationChanged?.Invoke(this._loginThumbnailLocation);
		}

		// The window as the button makes it: built, wired, registered as the open one until it is disposed
		internal LoginScreensForm BuildLoginScreensWindow()
		{
			LoginScreensForm window = new LoginScreensForm(this);
			this.ThemeSettingsPopup(window);
			this._loginScreensWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._loginScreensWindow, window))
				{
					this._loginScreensWindow = null;
				}
			};
			return window;
		}

		// The "Login screens…" button was clicked (or the search chose a setting inside the window): the window, until it is closed.
		// focusControl: the name of the control to focus, or null
		internal void ShowLoginScreensWindow(string focusControl = null)
		{
			if (this._loginScreensWindow != null)
			{
				return;
			}

			using (LoginScreensForm window = this.BuildLoginScreensWindow())
			{
				this.RunPopup(window, this.LoginScreensWindowRun, focusControl);
			}
		}
	}
}
