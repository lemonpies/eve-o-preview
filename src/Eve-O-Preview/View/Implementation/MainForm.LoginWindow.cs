using System;
using System.Drawing;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The "Login screens" window of the General page (LoginScreensWindow), seen from the main window: the values of its settings, which the
	// window shows while it is open and the presenter reads whether or not it is, and the actions it reports its edits through. These
	// settings were on the Login screens page; they keep their keys, their presenter methods (SaveApplicationSettings for the three that
	// were read there, an action of their own for the other two) and their save timing. The window is made when the button is clicked and
	// disposed when it closes (plan 9.2 rule 1): nothing of it exists at start-up or while it is closed.
	public partial class MainForm
	{
		// The spin boxes take this range; the code moves a place off the screen onto it where it uses it
		// (ThumbnailManager.GetClampedThumbnailLocation), so the range only keeps the boxes usable
		internal const int LoginLocationMinimum = -32768;
		internal const int LoginLocationMaximum = 32767;

		// The open window, or null
		private Windowless.Pages.LoginScreensWindow _loginScreensWindow;

		private bool _excludeLoginScreensTogether;
		private bool _keepCharacterAfterLogOff = true;
		private bool _tellLoginScreensApart;
		private bool _hideLoginClientThumbnail;
		// The place as the profile has it, or as the user last typed it. The boxes show it clamped to their range; an edit sends the
		// place with only the edited coordinate changed, so a value the boxes can't show stays as the profile has it
		private Point _loginThumbnailLocation;

		// The open window, or null (a test reads it from inside DialogWindow.ShowHook)
		internal Windowless.Pages.LoginScreensWindow OpenLoginScreensWindow => this._loginScreensWindow;

		public Action<bool> HideLoginClientThumbnailChanged { get; set; }
		public Action<Point> LoginThumbnailLocationChanged { get; set; }
		public Action LoginScreensRequested { get; set; }

		public bool ExcludeLoginScreensTogether
		{
			get => this._excludeLoginScreensTogether;
			set
			{
				this._excludeLoginScreensTogether = value;
				this.ShowLoginScreensValues();
			}
		}

		public bool KeepCharacterAfterLogOff
		{
			get => this._keepCharacterAfterLogOff;
			set
			{
				this._keepCharacterAfterLogOff = value;
				this.ShowLoginScreensValues();
			}
		}

		public bool TellLoginScreensApart
		{
			get => this._tellLoginScreensApart;
			set
			{
				this._tellLoginScreensApart = value;
				this.ShowLoginScreensValues();
			}
		}

		public bool HideLoginClientThumbnail
		{
			get => this._hideLoginClientThumbnail;
			set
			{
				this._hideLoginClientThumbnail = value;
				this.ShowLoginScreensValues();
			}
		}

		public Point LoginThumbnailLocation
		{
			get => this._loginThumbnailLocation;
			set
			{
				this._loginThumbnailLocation = value;
				this.ShowLoginScreensValues();
			}
		}

		// What the window keeps, shown in the window while it is open
		private void ShowLoginScreensValues()
		{
			this._loginScreensWindow?.ShowValues(this._excludeLoginScreensTogether, this._hideLoginClientThumbnail, this._keepCharacterAfterLogOff,
				this._tellLoginScreensApart, this._loginThumbnailLocation);
		}

		// The three that the page's settings changed event saved (SaveApplicationSettings, which reads them back through the view)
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

		internal void HideLoginClientThumbnailEdited(bool value)
		{
			this._hideLoginClientThumbnail = value;
			this.HideLoginClientThumbnailChanged?.Invoke(value);
		}

		// A box's edit (not while the window is filled): sends the place with its one coordinate changed
		internal void LoginThumbnailCoordinateEdited(bool horizontal, int value)
		{
			this._loginThumbnailLocation = horizontal
				? new Point(value, this._loginThumbnailLocation.Y)
				: new Point(this._loginThumbnailLocation.X, value);
			this.LoginThumbnailLocationChanged?.Invoke(this._loginThumbnailLocation);
		}

		// The window as the button makes it: built, filled and wired to the window's edits, registered as the open one until it is disposed
		internal Windowless.Pages.LoginScreensWindow BuildLoginScreensWindow()
		{
			Windowless.Pages.LoginScreensWindow window = Windowless.Pages.LoginScreensWindow.Open(LocalizationExtensions.CurrentLanguage);
			window.ExcludeChanged = this.ExcludeLoginScreensTogetherEdited;
			window.HideChanged = this.HideLoginClientThumbnailEdited;
			window.KeepChanged = this.KeepCharacterAfterLogOffEdited;
			window.TellChanged = this.TellLoginScreensApartEdited;
			window.LocationEdited = this.LoginThumbnailCoordinateEdited;
			window.AccountsClicked = () => this.RunAfterClick(() => this.LoginScreensRequested?.Invoke());
			this._loginScreensWindow = window;
			this.ShowLoginScreensValues();
			window.Dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._loginScreensWindow, window))
				{
					this._loginScreensWindow = null;
				}
			};
			return window;
		}

		// The Login screens button was clicked (or the search chose a setting inside the window): the window, until it is closed, over the
		// window that opens it. Typed numbers are taken whichever way it closes. focusControl: the key of the element to focus, or null
		internal void ShowLoginScreensWindow(string focusControl = null)
		{
			if (this._loginScreensWindow != null)
			{
				return;
			}

			Windowless.Pages.LoginScreensWindow window = this.BuildLoginScreensWindow();
			DialogWindow dialog = window.Dialog;
			if (focusControl != null)
			{
				window.FocusSearchHit(focusControl);
			}

			this._openPopups.Add(dialog);
			try
			{
				dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this);
			}
			finally
			{
				window.CommitNumbers();
				this._openPopups.Remove(dialog);
				dialog.Dispose();
			}
		}
	}
}
