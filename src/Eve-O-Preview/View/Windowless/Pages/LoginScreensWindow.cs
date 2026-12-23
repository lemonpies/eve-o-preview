using System;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Character Selection Screen window (01's window 2a, view dialog-character-selection-screen of 01-general): the settings of the clients at the login screen,
	/// drawn on DialogWindow. It keeps no setting: the main window shows its values (ShowValues) and takes its edits (the Actions), as the old
	/// window did. The launcher-log box is greyed while Clients keep their character is off (G, L7) and the Accounts button while the
	/// launcher-log box is off or greyed (L8). "Show preview for a client at the login screen" is the profile's HideLoginClientThumbnail the
	/// other way round: ticked while that is off
	/// </summary>
	internal sealed class LoginScreensWindow
	{
		internal const string DataName = GeneralPage.DataName;
		internal const string ViewName = "dialog-character-selection-screen";
		internal const string WindowName = "01-general/dialog-character-selection-screen";

		private const string CloseRow = "bbfa773e5a";

		private readonly PageFromData.Built _built;
		private readonly CheckBoxElement _exclude;
		private readonly CheckBoxElement _show;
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
			// The record keys each of the two boxes by the other one's text: the Exclude box is ck@f9f7b3531e, the Show preview box ck@39fa96fd2c
			this._exclude = this.Find<CheckBoxElement>("ck@f9f7b3531e");
			this._show = this.Find<CheckBoxElement>("ck@39fa96fd2c");
			this._keep = this.Find<CheckBoxElement>("ck@5687777976");
			this._tell = this.Find<CheckBoxElement>("ck@396b92b5a3");
			this._accounts = this.Find<ButtonElement>("btn:7739789b3f");
			this._close = this.Find<ButtonElement>("btn.pri:bbfa773e5a");
			this._closeX = this.Find<ButtonElement>("ms-x@596436183c");
			this._closeX.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = LoginScreensWindow.CloseRow, Locale = "Windowless.t." + LoginScreensWindow.CloseRow }, language, DialogWindow.EnglishCloseName);
			dialog.BindHostedButtons(this._close, null, this._closeX);
			this._exclude.CheckedChanged += (sender, e) => this.Raise(() => this.ExcludeChanged?.Invoke(this._exclude.Checked));
			// the box shows a preview; the setting it edits hides one
			this._show.CheckedChanged += (sender, e) => this.Raise(() => this.HideChanged?.Invoke(!this._show.Checked));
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
			this._accounts.Clicked += (sender, e) => this.Raise(() => this.AccountsClicked?.Invoke());
			this.ShowChain();
		}

		/// <summary>The dialog the window is hosted in.</summary>
		internal DialogWindow Dialog { get; }

		internal Canvas Canvas { get; }

		internal string Language { get; }

		internal PageFromData.Built Built => this._built;

		internal Action<bool> ExcludeChanged { get; set; }

		/// <summary>The Show preview box was edited: true to hide the previews (the box unticked).</summary>
		internal Action<bool> HideChanged { get; set; }

		internal Action<bool> KeepChanged { get; set; }

		internal Action<bool> TellChanged { get; set; }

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

		/// <summary>The settings as the main window keeps them, shown without raising the window's Actions (hide: HideLoginClientThumbnail).</summary>
		internal void ShowValues(bool exclude, bool hide, bool keep, bool tell)
		{
			this.Quietly(() =>
			{
				this._exclude.Checked = exclude;
				this._show.Checked = !hide;
				this._keep.Checked = keep;
				this._tell.Checked = tell;
			});
			this.ShowChain();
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
