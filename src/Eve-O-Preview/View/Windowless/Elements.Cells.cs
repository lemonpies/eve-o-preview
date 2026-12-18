namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A control in a table cell (step 6, grouped A3; controls.tsv's .cell-cb, .hk-cell and .clbl-field): a check box, a key box or a text box
	/// drawn as its page draws it in a grid, by its row. 03's look (01's .p03-card cells are 03's): 03-characters-redesign.html .cell-cb
	/// 218-227, .clbl-field 336-345, .hk-cell 348-361, their radius 799-800 and 822-823; a selected row (tr.sel) and an off row (tr.off) change
	/// them. 07's own look (07-setup-redesign.html 442-455 and 476-486) has no row rules. Hover and pressed are 00's (Palette.States.cs,
	/// "Cell", "Cell.Selected", "Cell07", "CellClear"); 07's check box is the .ck .g box (its rest and ticked colours are), so it takes that
	/// box's hover and pressed. A ticked greyed cell box, drawn nowhere, takes the ticked greyed box of its look
	/// (all-pages-ticked-greyed-check-box.html; my 05:30Z proposal)
	/// </summary>
	public sealed class GridCell
	{
		/// <summary>The check box's radius (03's --rad-cb, 03:800 and 823; 07:443).</summary>
		public const float CheckRadius = 3f;

		/// <summary>The key box's and the text box's radius (--rad-cell, 03:799 and 822; 07:33).</summary>
		public const float BoxRadius = 4f;

		/// <summary>
		/// 07's "×" of a set key cell: 11 px (07:482), the key box's 12 px cross scaled to it. 03's 11 px glyph (03:358) inks the cross's full 6 x 5
		/// px, as the key box's does
		/// </summary>
		public const float ClearScale = 11f / 12f;

		public GridCell(bool page07)
		{
			this.Is07 = page07;
		}

		/// <summary>07's cells (its own rules); else 03's.</summary>
		public bool Is07 { get; }

		/// <summary>The cell's row is selected (tr.sel): 03's cells take the selected looks; 07's draw the row only (07:433).</summary>
		public bool SelectedRow { get; set; }

		/// <summary>The cell's row is off (tr.off): 03's text box draws its text greyed (03:343).</summary>
		public bool OffRow { get; set; }

		private bool Selected => this.SelectedRow && !this.Is07;

		/// <summary>03's cell box's border (1px solid, 03:337 and 350), its padding inside it.</summary>
		public const float Border = 1f;

		/// <summary>The key box's text and "×" from its edge: 03's border and padding 0 4 (03:349-350); 07's 5, as before.</summary>
		public float KeyPadding => this.Is07 ? 5f : Border + 4f;

		/// <summary>The text box's text from its edge: 03's border and padding 0 5 (03:336-337); 07's 6, as before.</summary>
		public float FieldPadding => this.Is07 ? 6f : Border + 5f;

		/// <summary>The tick: 03's 9 px bold (03:221, 223), 07's 9.5 px (07:445).</summary>
		public float TickSize => this.Is07 ? CheckBoxElement.GlyphTickSize : CheckBoxElement.FilledTickSize;

		public bool TickBold => !this.Is07;

		/// <summary>An empty 07 text box draws its words in italic (07:455).</summary>
		public bool EmptyItalic => this.Is07;

		/// <summary>The check box's back, border and tick.</summary>
		public (Token Back, Token Border, Token Tick) Check(bool on, bool disabled)
		{
			if (this.Is07)
			{
				if (disabled)
				{
					return on ? (Token.CheckDisabledOnBack, Token.CheckDisabledOnBorder, Token.CheckDisabledOnTick) : (Token.Cell07CheckDisabledBack, Token.Cell07CheckDisabledBorder, Token.CheckTick);
				}

				return on ? (Token.CheckOnBack, Token.CheckOnBorder, Token.CheckTick) : (Token.CheckBack, Token.CheckBorder, Token.CheckTick);
			}

			if (disabled)
			{
				return on ? (Token.FilledCheckDisabledOnBack, Token.FilledCheckDisabledOnBorder, Token.FilledCheckTick)
					: this.Selected ? (Token.CellCheckSelectedDisabledBack, Token.CellCheckSelectedDisabledBorder, Token.FilledCheckTick)
					: (Token.CellCheckDisabledBack, Token.CellCheckDisabledBorder, Token.FilledCheckTick);
			}

			return on ? (Token.FilledCheckOn, Token.FilledCheckOn, Token.FilledCheckTick) : (Token.CheckBack, Token.CellCheckBorder, Token.FilledCheckTick);
		}

		/// <summary>The check box's hover and pressed looks (Palette.States.cs).</summary>
		public string CheckVariant(bool on)
		{
			return this.Is07 ? (on ? "Glyph.On" : "Glyph") : "Cell" + (this.Selected ? ".Selected" : string.Empty) + (on ? ".On" : string.Empty);
		}

		/// <summary>The key box's back, border and text, set or unset.</summary>
		public (Token Back, Token Border, Token Text) Key(bool set)
		{
			if (this.Is07)
			{
				return set ? (Token.Cell07Back, Token.Cell07Border, Token.InputText) : (Token.Cell07KeyUnsetBack, Token.CellFieldEmptyBorder, Token.Cell07KeyUnsetText);
			}

			if (this.Selected)
			{
				return set ? (Token.CellSelectedBack, Token.Accent, Token.InputText) : (Token.CellSelectedEmptyBack, Token.Accent, Token.CellSelectedMark);
			}

			return set ? (Token.CellBack, Token.CellKeyBorder, Token.InputText) : (Token.CellKeyUnsetBack, Token.CellKeyUnsetBorder, Token.CellKeyUnsetText);
		}

		/// <summary>A set key box's "×".</summary>
		public Token KeyClear => this.Is07 ? Token.Cell07KeyClear : this.Selected ? Token.CellSelectedMark : Token.CellKeyClear;

		/// <summary>The text box's back, border and text, empty (its placeholder) or not.</summary>
		public (Token Back, Token Border, Token Text) Field(bool empty)
		{
			if (this.Is07)
			{
				return empty ? (Token.CellFieldEmptyBack, Token.CellFieldEmptyBorder, Token.Cell07FieldEmptyText) : (Token.Cell07Back, Token.Cell07Border, Token.Cell07FieldText);
			}

			if (this.Selected)
			{
				return empty ? (Token.CellSelectedEmptyBack, Token.CellSelectedFieldBorder, Token.CellSelectedEmptyText) : (Token.CellSelectedBack, Token.CellSelectedFieldBorder, Token.InputText);
			}

			// An off row greys the text, an empty box's words too (tr.off .clbl-field outranks .clbl-field.empty, 03:342-343)
			Token text = this.OffRow ? Token.CellFieldOffText : empty ? Token.CellFieldEmptyText : Token.InputText;
			return empty ? (Token.CellFieldEmptyBack, Token.CellFieldEmptyBorder, text) : (Token.CellBack, Token.CellFieldBorder, text);
		}

		/// <summary>The key box's and the text box's hover and pressed looks (Palette.States.cs).</summary>
		public string BoxVariant => (this.Is07 ? "Cell07" : "Cell") + (this.SelectedRow ? ".Selected" : string.Empty);
	}
}
