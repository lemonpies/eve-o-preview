using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	// The Keys… window's own rules: the list's keys, the key waiting in the box and what the message line says of it, the keys Windows
	// refused, and the drawn view each of those makes. The window decides nothing about saving: every Add, Replace and Remove goes to
	// Changed, which the presenter saves at once
	internal sealed partial class KeysWindow
	{
		// The message line's rows and the element each is drawn as (the six drawn states; a row no state draws takes the element of the
		// state that draws what it says: a character's or an app's key the single-line form, a cycle group's the long one)
		private const string InfoRow = "f4ba53a8b0";
		private const string EmptyRow = "fbac0a8a8b";
		private const string DuplicateRow = "ce32081cdd";
		private const string MouseRow = "fedf310e14";
		private const string HeldRow = "d73c85b6a1";
		private const string HeldViewName = "part-keys-held";
		private const string HeldSelectedViewName = "part-keys-held-selected";

		private readonly List<string> _keys = new List<string>();
		private readonly HashSet<Keys> _held = new HashSet<Keys>();
		private KeysLine _note;
		private bool _quiet;

		/// <summary>The window's list after a change the player made (Add, Replace, Remove): the presenter saves it.</summary>
		internal Action<IReadOnlyList<string>> Changed { get; set; }

		/// <summary>Why a key can't join the list, or null: what holds it (the presenter's check, the list's own keys left out).</summary>
		internal Func<string, HotkeyRefusal> RefusalOf { get; set; }

		/// <summary>The list's keys as the window holds them.</summary>
		internal IReadOnlyList<string> KeyTexts => this._keys;

		/// <summary>The key waiting in the box (a key that is in no row), kept only by Add or Replace; OK and Esc drop it.</summary>
		internal bool HasPendingKey
		{
			get
			{
				Keys key = this._keyBox.Hotkey;
				return key != Keys.None && !this._keys.Any(item => HotkeyText.Parse(item) == key);
			}
		}

		internal int SelectedIndex => this._list.SelectedIndex;

		/// <summary>The message line's row now shown (Windowless.t.&lt;row&gt;), or null while none shows.</summary>
		internal string LineRow => this.CurrentLine?.Row;

		/// <summary>The drawn view the window shows now ("page/view").</summary>
		internal string ShownView => this.States.Shown.Page + "/" + this.States.Shown.Name;

		/// <summary>Whether the list's row holds a key Windows refused (drawn in the danger colours, D13).</summary>
		internal bool IsRefusedRow(int index)
		{
			return index >= 0 && index < this._keys.Count && this._held.Contains(HotkeyText.Parse(this._keys[index]));
		}

		/// <summary>The keys of the list, the first selected and the box empty (the rule today's editor had); the keys of it Windows refused.</summary>
		internal void Fill(IReadOnlyList<string> keys, IReadOnlyCollection<string> held = null)
		{
			this._keys.Clear();
			this._keys.AddRange(keys ?? Array.Empty<string>());
			this._note = null;
			this.TakeHeld(held);
			this.Quietly(() =>
			{
				this._keyBox.Hotkey = Keys.None;
				this.Rebuild(this._keys.Count > 0 ? 0 : -1);
			});
			this.Refresh();
		}

		/// <summary>The keys Windows refused changed while the window is open (a key another program lets go, or takes).</summary>
		internal void SetHeld(IReadOnlyCollection<string> held)
		{
			this.TakeHeld(held);
			this.Quietly(() => this.Rebuild(this._list.SelectedIndex));
			this.Refresh();
		}

		private void TakeHeld(IReadOnlyCollection<string> held)
		{
			this._held.Clear();
			foreach (string key in held ?? Array.Empty<string>())
			{
				this._held.Add(HotkeyText.Parse(key));
			}
		}

		// The page's rules once its elements are found: the box, the three buttons, the list and Enter
		private void Bound()
		{
			this._keyBox.HotkeyChanged += (sender, e) => this.Raise(this.BoxChanged);
			this._keyBox.Box.MouseButtonRefused += (sender, e) => this.Raise(() => this.NoteLine(KeysLine.Mouse));
			this._addButton.Clicked += (sender, e) => this.Raise(this.AddClicked);
			this._replaceButton.Clicked += (sender, e) => this.Raise(this.ReplaceClicked);
			this._removeButton.Clicked += (sender, e) => this.Raise(this.RemoveClicked);
			this._list.SelectionChanged += (sender, e) => this.Raise(this.RowSelected);
			// Enter adds a key waiting in the box, else it presses OK (D14); Esc and OK leave a waiting key in the box, which nothing saves
			Action accept = this.Canvas.AcceptAction;
			this.Canvas.AcceptAction = () =>
			{
				if (this.HasPendingKey)
				{
					this.AddClicked();
				}
				else
				{
					accept?.Invoke();
				}
			};
		}

		private void Raise(Action action)
		{
			if (!this._quiet)
			{
				action();
			}
		}

		private void Quietly(Action action)
		{
			bool was = this._quiet;
			this._quiet = true;
			try
			{
				action();
			}
			finally
			{
				this._quiet = was;
			}
		}

		// The key in the box changed (a capture, the "×"): its refusal is looked for at once, as it was when the key was typed
		private void BoxChanged()
		{
			this._note = this.RefusalOfBox();
			this.Refresh();
		}

		private KeysLine RefusalOfBox()
		{
			Keys key = this._keyBox.Hotkey;
			if (key == Keys.None)
			{
				return null;
			}

			if (HotkeyText.RefusalReason(key) != null)
			{
				return KeysLine.Mouse;
			}

			HotkeyRefusal refusal = this.RefusalOf?.Invoke(HotkeyText.Format(key));
			return refusal == null ? null : KeysLine.Of(refusal);
		}

		private void NoteLine(KeysLine line)
		{
			this._note = line;
			this.Refresh();
		}

		private void RowSelected()
		{
			int index = this._list.SelectedIndex;
			if (index >= 0 && index < this._keys.Count)
			{
				this.Quietly(() => this._keyBox.Hotkey = HotkeyText.Parse(this._keys[index]));
				this._note = null;
			}

			this.Refresh();
		}

		private void AddClicked()
		{
			if (this._keyBox.Hotkey == Keys.None)
			{
				this.NoteLine(KeysLine.Empty);
				return;
			}

			KeysLine refused = this.RefusalOfBox();
			if (refused != null)
			{
				this.NoteLine(refused);
				return;
			}

			Keys key = this._keyBox.Hotkey;
			if (!HotkeyListEdit.Add(this._keys, HotkeyText.Format(key), other => HotkeyText.Parse(other) == key, out List<string> updated, out HotkeyListEditReason reason))
			{
				this.NoteLine(KeysLine.Of(reason));
				return;
			}

			this.Edited(updated, updated.Count - 1);
		}

		private void ReplaceClicked()
		{
			int index = this._list.SelectedIndex;
			if (index < 0)
			{
				return;
			}

			if (this._keyBox.Hotkey == Keys.None)
			{
				this.NoteLine(KeysLine.Empty);
				return;
			}

			KeysLine refused = this.RefusalOfBox();
			if (refused != null)
			{
				this.NoteLine(refused);
				return;
			}

			Keys key = this._keyBox.Hotkey;
			if (!HotkeyListEdit.Replace(this._keys, index, HotkeyText.Format(key), other => HotkeyText.Parse(other) == key, out List<string> updated, out HotkeyListEditReason reason))
			{
				this.NoteLine(KeysLine.Of(reason));
				return;
			}

			this.Edited(updated, index);
		}

		private void RemoveClicked()
		{
			int index = this._list.SelectedIndex;
			if (index < 0)
			{
				return;
			}

			List<string> updated = HotkeyListEdit.Remove(this._keys, index);
			int next = updated.Count == 0 ? -1 : Math.Min(index, updated.Count - 1);
			// The row now selected fills the box, as any selected row does; the last key gone leaves it empty
			this.Quietly(() => this._keyBox.Hotkey = next < 0 ? Keys.None : HotkeyText.Parse(updated[next]));
			this.Edited(updated, next);
		}

		// The list after a change: shown, the row selected, no refusal left, and the presenter told
		private void Edited(List<string> updated, int selected)
		{
			this._keys.Clear();
			this._keys.AddRange(updated);
			this._note = null;
			this.Quietly(() => this.Rebuild(selected));
			this.Refresh();
			this.Changed?.Invoke(this._keys.ToList());
		}

		// The list's rows made again from the keys (the selection set where the caller says)
		private void Rebuild(int selected)
		{
			this._rows.SetItems(Enumerable.Range(0, this._keys.Count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			this._list.SelectedIndex = selected < this._keys.Count ? selected : -1;
		}

		// A row of the list: its key, in the look its state draws (StyleRows)
		private ListRowElement MakeRow(string key)
		{
			int index = int.Parse(key, System.Globalization.CultureInfo.InvariantCulture);
			TemplateRowElement row = new TemplateRowElement("klist:" + key, this._keys[index], this._template, 0, this.Texts, this._language);
			row.SetText("span", KeysWindow.Shown(this._keys[index]));
			return row;
		}

		// A stored key as the drawn list shows it (HotkeyDisplay); text that is no key stays as written
		private static string Shown(string stored)
		{
			Keys key = HotkeyText.Parse(stored);
			return key == Keys.None ? stored : HotkeyDisplay.Format(key);
		}

		// The template's variant that draws a selected or a plain row (klist-row.sel, klist-row.alt)
		private int VariantOf(bool selected)
		{
			string wanted = selected ? "klist-row.sel" : "klist-row.alt";
			for (int i = 0; i < this._template.Variants.Count; i++)
			{
				if (this._template.Variants[i].Name == wanted)
				{
					return i;
				}
			}

			throw new InvalidOperationException("the list's record draws no " + wanted);
		}

		// A row's span is as wide as the record draws it for the row's variant (the union of the variants gives it the first one's width, and each
		// layout pass gives it back); a key of the player's that the box cuts gets the row's inside (the row's 10 px padding), so it is cut only
		// where the row ends. This follows every layout pass (Canvas.LayoutDone)
		private void WidenKeys()
		{
			foreach (TemplateRowElement row in this._list.Rows.OfType<TemplateRowElement>())
			{
				if (!(row.Part("span") is LabelElement text))
				{
					continue;
				}

				float drawn = this._template.Variants[row.Variant].Descendants().First(d => d.Kind == nameof(ElementKind.Label)).Box.Width;
				float width = Math.Max(drawn, text.Bounds.Width);
				text.Bounds = new RectangleF(text.Bounds.X, text.Bounds.Y, width, text.Bounds.Height);
				float inside = row.Bounds.Right - KeysWindow.RowPadding - text.Bounds.X;
				if (text.IsCut && inside > text.Bounds.Width)
				{
					text.Bounds = new RectangleF(text.Bounds.X, text.Bounds.Y, inside, text.Bounds.Height);
				}
			}
		}

		// Each row as the record draws it: the selected row's bold name, a key Windows refused in the danger colours (D13)
		private void StyleRows()
		{
			for (int i = 0; i < this._list.Rows.Count; i++)
			{
				TemplateRowElement row = (TemplateRowElement)this._list.Rows[i];
				bool selected = i == this._list.SelectedIndex;
				bool refused = this.IsRefusedRow(i);
				// The record draws the selected row (bar, bold name) and the plain one as two variants of the one row
				row.Variant = this.VariantOf(selected);
				if (row.Part("span") is LabelElement text)
				{
					text.Font = selected ? FontRole.BodyBold : FontRole.Body;
					text.Color = refused ? Token.DangerText : selected ? Token.PopupCurrentText : Token.RowName;
				}

				row.Recorded = refused ? new RowRecordLook { Selected = selected, Fill = Token.DangerBack, Line = Token.RowLine } : null;
			}
		}

		/// <summary>The text of the message line now shown, or null when none is.</summary>
		internal string LineText => this.CurrentLine?.Text(this._language);

		// The line the message shows now: what the last action noted, else that a key waits (state 1), else none
		private KeysLine CurrentLine => this._note ?? (this.HasPendingKey ? KeysLine.Info : null);

		// The drawn view of the keys, the box and the line (D10, D11, D13): the line's state, with the list's refused-key line put on it
		private void Refresh()
		{
			KeysLine line = this.CurrentLine;
			List<string> refused = this._keys.Where((key, i) => this.IsRefusedRow(i)).ToList();
			if (line != null && line.HasArguments)
			{
				this.Canvas.SetNodeText(line.Node, line.Text(this._language));
			}

			if (refused.Count > 0)
			{
				this.Canvas.SetNodeText(KeysWindow.HeldLineId, ProfilesPage.Row(KeysWindow.HeldRow, this._language, refused[0]));
			}

			this._replaceButton.Enabled = this._list.SelectedIndex >= 0 && this._keyBox.Hotkey != Keys.None;
			this._removeButton.Enabled = this._list.SelectedIndex >= 0;
			string rest = KeysWindow.RestDataName + "/" + KeysWindow.RestName;
			// The list's two drawn states differ in the selected row only: the refused key's row selected, or another
			string held = KeysWindow.HeldDataName + "/" + (this.IsRefusedRow(this._list.SelectedIndex) ? KeysWindow.HeldSelectedViewName : KeysWindow.HeldViewName);
			if (line == null)
			{
				this.States.ShowView(refused.Count > 0 ? held : rest);
			}
			else
			{
				string view = KeysWindow.DataName + "/" + KeysWindow.ViewOfLine(line.Element);
				this.States.ShowView(view, refused.Count > 0 ? new[] { new ViewBlock(held, rest) } : Array.Empty<ViewBlock>());
			}

			this.StyleRows();
			this.WidenKeys();
		}

		/// <summary>One line of the message and what says it: the drawn element, the row of its text and that row's arguments.</summary>
		internal sealed class KeysLine
		{
			internal const string InfoElement = "kmsg.info:f4ba53a8b0";
			internal const string SingleElement = "kmsg.err:c220764313";
			internal const string LongElement = "kmsg.err:3cfc45fa57";

			internal static readonly KeysLine Info = new KeysLine(KeysLine.InfoElement, KeysWindow.InfoRow);
			internal static readonly KeysLine Empty = new KeysLine("kmsg.err:fbac0a8a8b", KeysWindow.EmptyRow);
			internal static readonly KeysLine Duplicate = new KeysLine("kmsg.err:ce32081cdd", KeysWindow.DuplicateRow);
			internal static readonly KeysLine Mouse = new KeysLine("kmsg.err:fedf310e14", KeysWindow.MouseRow);

			private readonly string[] _arguments;
			private readonly string _holderRow;

			private KeysLine(string element, string row, string[] arguments = null, string holderRow = null)
			{
				this.Element = element;
				this.Row = row;
				this._arguments = arguments ?? Array.Empty<string>();
				this._holderRow = holderRow;
			}

			internal string Element { get; }

			internal bool HasArguments => this._arguments.Length > 0;

			internal string Row { get; }

			/// <summary>The element's node in the drawn views (ElementData.Name), where the line sets its text.</summary>
			internal string Node => this.Element;

			internal static KeysLine Of(HotkeyListEditReason reason)
			{
				return reason == HotkeyListEditReason.Empty ? KeysLine.Empty : KeysLine.Duplicate;
			}

			// What holds the key, by the row the presenter names: a cycle group's keys the long form (4b), every other the single line (4a); a
			// profile's switch key its own (5)
			internal static KeysLine Of(HotkeyRefusal refusal)
			{
				string[] arguments = new[] { refusal.Key, refusal.Holder };
				if (refusal.Row == "d8f2b70aac")
				{
					return new KeysLine("kmsg.err:d8f2b70aac", refusal.Row, arguments);
				}

				string element = refusal.Row == "3cfc45fa57" || refusal.Row == "8af90a4179" ? KeysLine.LongElement : KeysLine.SingleElement;
				return new KeysLine(element, refusal.Row, arguments, refusal.HolderRow);
			}

			internal string Text(string language)
			{
				if (this._arguments.Length == 0)
				{
					return ProfilesPage.Row(this.Row, language);
				}

				string holder = this._holderRow != null ? ProfilesPage.Row(this._holderRow, language) : this._arguments[1];
				return ProfilesPage.Row(this.Row, language, this._arguments[0], holder);
			}
		}
	}
}
