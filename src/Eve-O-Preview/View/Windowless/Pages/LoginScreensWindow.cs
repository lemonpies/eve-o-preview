using System;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Login screens window (01's window 2a, view dialog-login-screens of 01-general): the settings of the clients at the login screen,
	/// drawn on DialogWindow. It keeps no setting: the main window shows its values (ShowValues) and takes its edits (the Actions), as the old
	/// window did. The launcher-log box is greyed while Clients keep their character is off (G, L7) and the Accounts button while the
	/// launcher-log box is off or greyed (L8); the preview's X and Y stay usable while No preview is ticked
	/// </summary>
	internal sealed class LoginScreensWindow
	{
		internal const string DataName = GeneralPage.DataName;
		internal const string ViewName = "dialog-login-screens";
		internal const string WindowName = "01-general/dialog-login-screens";

		// The spin boxes' range (the code moves a place off the screen onto it where it uses it) and their step (L12)
		internal const int LocationMinimum = -32768;
		internal const int LocationMaximum = 32767;
		internal const int LocationStep = 5;

		// The rows of the two axis labels and the Login screen preview X / Y row's label (L14: the screen-reader name is the three together)
		internal const string PreviewRow = "ca1f62a3c5";
		internal const string AxisXRow = "c032adc1ff";
		internal const string AxisYRow = "23eb4d3f41";
		private const string CloseRow = "bbfa773e5a";

		private readonly PageFromData.Built _built;
		private readonly CheckBoxElement _exclude;
		private readonly CheckBoxElement _hide;
		private readonly NumberBoxElement _x;
		private readonly NumberBoxElement _y;
		private readonly CheckBoxElement _keep;
		private readonly CheckBoxElement _tell;
		private readonly ButtonElement _accounts;
		private readonly ButtonElement _close;
		private readonly ButtonElement _closeX;
		private bool _quiet;

		private LoginScreensWindow(DialogWindow dialog, string language)
		{
			this.Dialog = dialog;
			this.Language = language;
			ViewData view = GeneralPage.Data.View(LoginScreensWindow.ViewName);
			this._built = dialog.HostView(view, LayoutPass.LocaleText, LoginScreensWindow.WindowName);
			this.Canvas = dialog.DialogCanvas;
			this._exclude = this.Find<CheckBoxElement>("ck@fa298a6f06");
			this._hide = this.Find<CheckBoxElement>("ck@39fa96fd2c");
			this._x = this.Find<NumberBoxElement>("num#0");
			this._y = this.Find<NumberBoxElement>("num#1");
			this._keep = this.Find<CheckBoxElement>("ck");
			this._tell = this.Find<CheckBoxElement>("ck@396b92b5a3");
			this._accounts = this.Find<ButtonElement>("btn:7739789b3f");
			this._close = this.Find<ButtonElement>("btn.pri:bbfa773e5a");
			this._closeX = this.Find<ButtonElement>("ms-x@9d75863878");
			this._closeX.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = LoginScreensWindow.CloseRow, Locale = "Windowless.t." + LoginScreensWindow.CloseRow }, language, DialogWindow.EnglishCloseName);
			dialog.BindHostedButtons(this._close, null, this._closeX);
			foreach (NumberBoxElement box in new[] { this._x, this._y })
			{
				box.Minimum = LoginScreensWindow.LocationMinimum;
				box.Maximum = LoginScreensWindow.LocationMaximum;
				box.Increment = LoginScreensWindow.LocationStep;
			}

			// L14: the boxes are named by their row's label and their axis
			this._x.ScreenReaderName = ProfilesPage.Row(LoginScreensWindow.PreviewRow, language) + " " + ProfilesPage.Row(LoginScreensWindow.AxisXRow, language);
			this._y.ScreenReaderName = ProfilesPage.Row(LoginScreensWindow.PreviewRow, language) + " " + ProfilesPage.Row(LoginScreensWindow.AxisYRow, language);
			this._exclude.CheckedChanged += (sender, e) => this.Raise(() => this.ExcludeChanged?.Invoke(this._exclude.Checked));
			this._hide.CheckedChanged += (sender, e) => this.Raise(() => this.HideChanged?.Invoke(this._hide.Checked));
			this._keep.CheckedChanged += (sender, e) =>
			{
				this.ShowChain();
				this.Raise(() => this.KeepChanged?.Invoke(this._keep.Checked));
			};
			this._tell.CheckedChanged += (sender, e) =>
			{
				this.ShowChain();
				this.Raise(() => this.TellChanged?.Invoke(this._tell.Checked));
			};
			this._x.NumberChanged += (sender, e) => this.Raise(() => this.LocationEdited?.Invoke(true, (int)this._x.Number));
			this._y.NumberChanged += (sender, e) => this.Raise(() => this.LocationEdited?.Invoke(false, (int)this._y.Number));
			this._accounts.Clicked += (sender, e) => this.Raise(() => this.AccountsClicked?.Invoke());
			this.ShowChain();
		}

		/// <summary>The dialog the window is hosted in.</summary>
		internal DialogWindow Dialog { get; }

		internal Canvas Canvas { get; }

		internal string Language { get; }

		internal PageFromData.Built Built => this._built;

		internal Action<bool> ExcludeChanged { get; set; }

		internal Action<bool> HideChanged { get; set; }

		internal Action<bool> KeepChanged { get; set; }

		internal Action<bool> TellChanged { get; set; }

		/// <summary>A coordinate was edited: true for X, with its value.</summary>
		internal Action<bool, int> LocationEdited { get; set; }

		internal Action AccountsClicked { get; set; }

		/// <summary>The window as a modal dialog in a language (the caller fills it, shows it and disposes the dialog).</summary>
		internal static LoginScreensWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Keycap);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				LoginScreensWindow window = new LoginScreensWindow(dialog, language);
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

		/// <summary>The settings as the main window keeps them, shown without raising the window's Actions.</summary>
		internal void ShowValues(bool exclude, bool hide, bool keep, bool tell, Point place)
		{
			this.Quietly(() =>
			{
				this._exclude.Checked = exclude;
				this._hide.Checked = hide;
				this._keep.Checked = keep;
				this._tell.Checked = tell;
				// the place as the profile has it; the boxes show it clamped to their range
				this._x.Number = Math.Clamp(place.X, LoginScreensWindow.LocationMinimum, LoginScreensWindow.LocationMaximum);
				this._y.Number = Math.Clamp(place.Y, LoginScreensWindow.LocationMinimum, LoginScreensWindow.LocationMaximum);
			});
			this.ShowChain();
		}

		/// <summary>Typed numbers are taken whichever way the window closes: Esc and the X skip the validation that Close causes.</summary>
		internal void CommitNumbers()
		{
			this._x.Commit();
			this._y.Commit();
		}

		/// <summary>A settings-search hit (L13): the control of the setting takes the keyboard focus.</summary>
		internal void FocusSearchHit(string controlName)
		{
			if (this._built.Elements.TryGetValue(controlName, out Element hit))
			{
				this.Canvas.FocusElement(hit);
			}
		}

		// The launcher-log box needs the keep-character one: greyed (keeping its value) while that is off; the Accounts button works while the
		// launcher-log box is on and usable
		private void ShowChain()
		{
			this._tell.Enabled = this._keep.Checked;
			this._accounts.Enabled = this._tell.Enabled && this._tell.Checked;
		}

		private T Find<T>(string key)
			where T : Element
		{
			return this._built.Elements.TryGetValue(key, out Element element) && element is T found
				? found
				: throw new InvalidOperationException(LoginScreensWindow.DataName + " draws no " + typeof(T).Name + " " + key);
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
