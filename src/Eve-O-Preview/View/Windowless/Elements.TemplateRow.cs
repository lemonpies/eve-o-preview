using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list row built from the record's row template (the tooling review's P2-2; PageFromData.Built.Templates: a list's first drawn row):
	/// each part the template draws, interactive ones included, as its kind, placed where the template draws it in the row. A part keeps its
	/// left offset; a text part grows with the row (it ends as far from the row's right as drawn), a part on the row's right half that isn't a
	/// text keeps its right offset (a pill, a button). The page sets each part's value by its key (Part, SetText)
	/// </summary>
	public sealed class TemplateRowElement : ListRowElement
	{
		private readonly ElementData _template;
		private readonly List<(Element Part, ElementData Data)> _parts = new List<(Element Part, ElementData Data)>();

		public TemplateRowElement(string name, string accessibleName, ElementData template, LayoutTexts texts, string language)
			: base(name, accessibleName)
		{
			this._template = template ?? throw new ArgumentNullException(nameof(template));
			foreach (ElementData child in template.Children)
			{
				this.AddPart(this, child, texts ?? LayoutPass.LocaleText, language);
			}
		}

		/// <summary>The row's parts, in the template's order.</summary>
		public IReadOnlyList<Element> Parts => this._parts.Select(p => p.Part).ToList();

		/// <summary>
		/// A part by its key: the record's id or name ("pname:808d7dca8a"), or its name without the sample's number ("pico" for "pico#0");
		/// null where the template draws none
		/// </summary>
		public Element Part(string key)
		{
			return this._parts.FirstOrDefault(p => p.Data.Key == key || p.Data.Name == key).Part
				?? this._parts.FirstOrDefault(p => TemplateRowElement.Stem(p.Data.Name) == key).Part;
		}

		/// <summary>Sets a part's text (a value the page gives: user data, cut with its tooltip where it doesn't fit).</summary>
		public void SetText(string key, string text)
		{
			Element part = this.Part(key) ?? throw new KeyNotFoundException(this._template.Name + " draws no part " + key);
			part.Text = text;
			if (part is LabelElement label)
			{
				label.UserData = true;
			}
		}

		protected override void BoundsChanged()
		{
			RectangleF drawn = this._template.Box;
			float grown = this.Bounds.Width - drawn.Width;
			foreach ((Element part, ElementData data) in this._parts)
			{
				RectangleF box = data.Box;
				float left = box.X - drawn.X;
				bool text = data.Text != null && data.Kind != nameof(ElementKind.Button);
				bool right = !text && box.X + (box.Width / 2f) > drawn.X + (drawn.Width / 2f);
				float x = right ? this.Bounds.Right - (drawn.Right - box.X) : this.Bounds.X + left;
				float width = text ? Math.Max(0f, box.Width + grown) : box.Width;
				part.Bounds = new RectangleF(x, this.Bounds.Y + (box.Y - drawn.Y), width, box.Height);
			}
		}

		private void AddPart(Element parent, ElementData data, LayoutTexts texts, string language)
		{
			if (data.Furniture || data.DrawnBy != null)
			{
				return;
			}

			Element part = PageFromData.Create(data, texts, language);
			if (part == null)
			{
				foreach (ElementData child in data.Children)
				{
					this.AddPart(parent, child, texts, language);
				}

				return;
			}

			parent.Add(part);
			this._parts.Add((part, data));
			foreach (ElementData child in data.Children)
			{
				this.AddPart(part, child, texts, language);
			}
		}

		private static string Stem(string name)
		{
			int number = name.LastIndexOf('#');
			return number > 0 ? name.Substring(0, number) : name;
		}
	}

	/// <summary>
	/// A list's rows by key (the tooling review's P2-2): the page sets its items, each made and filled by the page; the selection stays on the
	/// same key across a refill, and the rows are shaded by the page's rule (06: the third row on, every other one)
	/// </summary>
	public sealed class KeyedRows
	{
		private readonly ListBoxElement _list;
		private readonly Func<string, ListRowElement> _make;
		private readonly Func<int, bool> _shaded;
		private readonly List<string> _keys = new List<string>();

		public KeyedRows(ListBoxElement list, Func<string, ListRowElement> make, Func<int, bool> shaded = null)
		{
			this._list = list ?? throw new ArgumentNullException(nameof(list));
			this._make = make ?? throw new ArgumentNullException(nameof(make));
			this._shaded = shaded ?? (index => false);
		}

		public IReadOnlyList<string> Keys => this._keys;

		/// <summary>The selected row's key, or null; setting a key the list doesn't hold selects nothing.</summary>
		public string SelectedKey
		{
			get => this._list.SelectedIndex >= 0 && this._list.SelectedIndex < this._keys.Count ? this._keys[this._list.SelectedIndex] : null;
			set => this._list.SelectedIndex = value == null ? -1 : this._keys.IndexOf(value);
		}

		/// <summary>The row of a key, or null.</summary>
		public ListRowElement RowOf(string key)
		{
			int index = this._keys.IndexOf(key);
			return index < 0 ? null : this._list.Rows[index];
		}

		/// <summary>Sets the items: one row each, made by the page, in this order; the row selected before stays selected where its key is still there.</summary>
		public void SetItems(IEnumerable<string> keys)
		{
			string selected = this.SelectedKey;
			foreach (ListRowElement row in this._list.Rows)
			{
				this._list.Remove(row);
			}

			this._keys.Clear();
			foreach (string key in keys)
			{
				ListRowElement row = this._make(key);
				row.Alternate = this._shaded(this._keys.Count);
				this._keys.Add(key);
				this._list.Add(row);
			}

			this._list.LayoutRows();
			int index = selected == null ? -1 : this._keys.IndexOf(selected);
			if (index != this._list.SelectedIndex)
			{
				this._list.SelectedIndex = index;
			}
		}
	}
}
