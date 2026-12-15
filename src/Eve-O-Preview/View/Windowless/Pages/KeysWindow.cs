using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Keys… window (01's window 2b): the drawn window every Keys… button opens, whose drawn views are its states. Its three records are
	/// the message line's six states and their first (01-general-keys-dialog-message-line), the window at rest (01-general-keys: the first
	/// view's geometry without its message line, RestView) and the list with a key Windows refused
	/// (01-general-refused-key-long-key-and-long-name-keys). The window's own rules, the list's keys, the key waiting in the box, the message
	/// line and the refused rows, are in KeysWindow.Behaviour.cs; the window decides nothing about saving, which the presenter does after
	/// every change
	/// </summary>
	internal sealed partial class KeysWindow
	{
		internal const string DataName = "01-general-keys-dialog-message-line";
		internal const string RestDataName = "01-general-keys";
		internal const string HeldDataName = "01-general-refused-key-long-key-and-long-name-keys";
		internal const string RestName = "part-keys";

		// The window's elements by their ids in the records
		private const string CloseX = "ms-x@71543dd264";
		private const string Title = "ms-title:71543dd264";
		private const string KeyBoxId = "keybox";
		private const string AddId = "btn.pri:61cc55aa04";
		private const string ReplaceId = "btn:a7cf7b25a7";
		private const string RemoveId = "btn:e963907dac";
		private const string OkId = "btn.pri:9ce3bd4224";
		private const string ListId = "klist";
		private const string HeldLineId = "kmsg.err:d73c85b6a1";

		// The title's rows: "Keys of {0}" with the list's label row, and a cycle group's two lists (D6)
		// The record's list rows pad their right side by 10 (klist-row pad=0/10/0/10)
		private const float RowPadding = 10f;
		internal const string TitleRow = "71543dd264";
		internal const string ForwardTitleRow = "6e4b6ef0f5";
		internal const string BackwardTitleRow = "0713b0697a";

		private static LayoutData _messageData;
		private static LayoutData _restData;
		private static LayoutData _heldData;

		private readonly KeyedRows _rows;
		private readonly string _language;
		private string _titleRow = KeysWindow.TitleRow;

		private KeysWindow(DialogWindow dialog, string language)
		{
			this.Dialog = dialog;
			this._language = language;
			// The title's text is the row the window's list names (D6): the texts wrapper gives that row for the title and the locale's for
			// every other text
			this.States = dialog.HostStates(KeysWindow.StateViews(), KeysWindow.RestName, this.Texts, KeysWindow.RestDataName);
			this.Built = this.States.Built;
			this.Canvas = dialog.DialogCanvas;
			this._closeX = this.Find<ButtonElement>(KeysWindow.CloseX);
			// An icon-only element, named for a screen reader in the window's language (row bbfa773e5a, the names of 2026-12-07)
			this._closeX.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = "bbfa773e5a", Locale = "Windowless.t.bbfa773e5a" }, language, DialogWindow.EnglishCloseName);
			this._title = this.Find<LabelElement>(KeysWindow.Title);
			this._keyBox = this.Find<KeyBoxElement>(KeysWindow.KeyBoxId);
			this._addButton = this.Find<ButtonElement>(KeysWindow.AddId);
			this._replaceButton = this.Find<ButtonElement>(KeysWindow.ReplaceId);
			this._removeButton = this.Find<ButtonElement>(KeysWindow.RemoveId);
			this._okButton = this.Find<ButtonElement>(KeysWindow.OkId);
			this._list = this.Find<ListBoxElement>(KeysWindow.ListId);
			this._template = this.Built.Templates[KeysWindow.ListId];
			// The states build the record's drawn row parts that sit outside a table's rows (the selected row's bar) as unplaced, hidden elements
			// of the list; the list's rows are the runtime ones, so these stand for nothing and are taken away
			foreach (Element stray in this._list.Children.Where(child => !(child is ListRowElement)).ToList())
			{
				this._list.Remove(stray);
			}
			this._rows = new KeyedRows(this._list, this.MakeRow, index => index % 2 == 1);
			this.Canvas.LayoutDone += (sender, e) => this.WidenKeys();
			this.Bound();
		}

		internal static LayoutData MessageData => KeysWindow._messageData ??= LayoutData.Load(KeysWindow.DataName);

		internal static LayoutData RestData => KeysWindow._restData ??= LayoutData.Load(KeysWindow.RestDataName);

		internal static LayoutData HeldData => KeysWindow._heldData ??= LayoutData.Load(KeysWindow.HeldDataName);

		/// <summary>The dialog the window is hosted in.</summary>
		internal DialogWindow Dialog { get; }

		internal Canvas Canvas { get; }

		internal PageFromData.Built Built { get; }

		/// <summary>The window's drawn views as states (ViewStates): the one shown follows the keys, the box and the message line.</summary>
		internal ViewStates States { get; }

		/// <summary>The language of the window's texts.</summary>
		internal string Language => this._language;

		private readonly ButtonElement _closeX;
		private readonly LabelElement _title;
		private readonly KeyBoxElement _keyBox;
		private readonly ButtonElement _addButton;
		private readonly ButtonElement _replaceButton;
		private readonly ButtonElement _removeButton;
		private readonly ButtonElement _okButton;
		private readonly ListBoxElement _list;
		private readonly RowTemplate _template;

		/// <summary>The window as a modal dialog in a language (the caller fills it, shows it and disposes the dialog).</summary>
		internal static KeysWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Keycap);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				KeysWindow window = new KeysWindow(dialog, language);
				dialog.BindHostedButtons(window._okButton, null, window._closeX);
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

		/// <summary>
		/// The window at rest (01-general-keys/part-keys, 416 x 266): the record's own view. The record names its key row's wrapper and its box
		/// as its own drawing does (div, keybox@e5f7dcbc27) where the message line's views have cap-row and keybox, and the states match
		/// elements by their places and keys, so the two are given the names the other views draw; every box stays as the record has it
		/// </summary>
		internal static ViewData RestView()
		{
			ViewData made = ViewStates.Copy(KeysWindow.RestData.Views.First(v => v.Name == KeysWindow.RestName));
			foreach ((string was, string now) in new[] { ("div", "cap-row"), ("keybox@e5f7dcbc27", "keybox") })
			{
				ElementData element = made.Elements.First(e => e.Key == was);
				// the wrapper has its name as its id; the box keeps its name (keybox.unset) and takes the id
				element.Name = element.Name == was ? now : element.Name;
				element.Id = now;
			}

			made.Root.Link(null);
			return made;
		}

		// The drawn views the window shows, the rest first: its six message states, and the list with a refused key (selected and not)
		private static IReadOnlyList<ViewData> StateViews()
		{
			return new[] { KeysWindow.RestView() }.Concat(KeysWindow.MessageData.Views).Concat(KeysWindow.HeldData.Views).ToList();
		}

		private static Dictionary<string, string> _viewOfLine;

		/// <summary>The message-line view that draws a line's element ("kmsg.err:c220764313" to the view's name).</summary>
		internal static string ViewOfLine(string element)
		{
			KeysWindow._viewOfLine ??= KeysWindow.MessageData.Views.ToDictionary(
				view => view.Elements.First(e => e.Key.StartsWith("kmsg.", StringComparison.Ordinal)).Key, view => view.Name);
			return KeysWindow._viewOfLine[element];
		}

		private T Find<T>(string key)
			where T : Element
		{
			return this.Built.Elements.TryGetValue(key, out Element element) && element is T found
				? found
				: throw new InvalidOperationException(KeysWindow.DataName + " draws no " + typeof(T).Name + " " + key);
		}

		// The wrapper of the window's texts: the title's row is the one the window's list names
		private string Text(ElementData element, string language)
		{
			if (element.Key == KeysWindow.Title && this._titleRow != KeysWindow.TitleRow)
			{
				return ProfilesPage.Row(this._titleRow, language);
			}

			return LayoutPass.LocaleText(element, language);
		}

		private LayoutTexts Texts => this.Text;

		/// <summary>The row of a list's label (Windowless.t.&lt;row&gt;) in the title of a global list.</summary>
		internal static string LabelRowOf(ViewHotkeyList list)
		{
			switch (list)
			{
				case ViewHotkeyList.MinimizeAll:
					return "d5203c1894";
				case ViewHotkeyList.RefreshAll:
					return "576baf431f";
				case ViewHotkeyList.HideAllPreviews:
					return "f27c4a5686";
				case ViewHotkeyList.ToggleHotkeys:
					return "9142c635f7";
				default:
					return null;
			}
		}

		/// <summary>The title of a list in a language, as the window shows it and the Keys… buttons name themselves (D6).</summary>
		internal static string TitleOf(ViewHotkeyList list, string group, string language)
		{
			switch (list)
			{
				case ViewHotkeyList.CycleForward:
					return ProfilesPage.Row(KeysWindow.ForwardTitleRow, language, group ?? string.Empty);
				case ViewHotkeyList.CycleBackward:
					return ProfilesPage.Row(KeysWindow.BackwardTitleRow, language, group ?? string.Empty);
				default:
					return ProfilesPage.Row(KeysWindow.TitleRow, language, ProfilesPage.Row(KeysWindow.LabelRowOf(list), language));
			}
		}

		/// <summary>Names the list the window edits: its title, a cycle group's name being user data cut where the title ends (D6).</summary>
		internal void SetList(ViewHotkeyList list, string group)
		{
			this._titleRow = list == ViewHotkeyList.CycleForward ? KeysWindow.ForwardTitleRow : list == ViewHotkeyList.CycleBackward ? KeysWindow.BackwardTitleRow : KeysWindow.TitleRow;
			this.States.LayOut();
			string name = KeysWindow.IsCycle(list) ? group ?? string.Empty : ProfilesPage.Row(KeysWindow.LabelRowOf(list), this._language);
			this.Canvas.SetSlot(this._title, 0, name);
			if (KeysWindow.IsCycle(list))
			{
				this._title.UserData = true;
				this._title.NamePart = name;
			}

			this.Dialog.Text = KeysWindow.TitleOf(list, group, this._language);
			// The list is named for a screen reader as the window is: its title (the list holds the keys the title names)
			this._list.ScreenReaderName = this.Dialog.Text;
		}

		private static bool IsCycle(ViewHotkeyList list)
		{
			return list == ViewHotkeyList.CycleForward || list == ViewHotkeyList.CycleBackward;
		}
	}
}
