using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	// The record's look of an open and of a cut drop-down (gaps 4 and 1)
	public partial class DropDownElement
	{
		/// <summary>
		/// The border the box paints while its list is open in its plain look, where one of its records is drawn open (state Open or class
		/// open) with a border token (01's refused-key .cmb.open: the accent), or null: the plain border (PageFromData.OpenBorderOf; 1225 gap 4)
		/// </summary>
		public Token? OpenBorder { get; set; }

		/// <summary>
		/// Whether the closed value is run-time user data (a name): too long for the room before the arrow it is cut with "…" and shows whole on
		/// hover and keyboard focus (README sections 2 and 6). Set from the record's value text (a sample that draws an ellipsis) and by a page
		/// whose value is a name; false: the value is a fixed text, never cut here (PaintedText still reports it; 1225 gap 1)
		/// </summary>
		public bool CutValue { get; set; }

		/// <summary>The gap the record draws between the value's room and the arrow, the arrow's left margin (PageFromData).</summary>
		public float ArrowGap { get; set; }

		/// <summary>Whether the closed value is cut now: a run-time value (CutValue) wider than the room before the arrow, as Paint cuts it.</summary>
		public bool IsCut
		{
			get
			{
				string text = this.CutValue && this._selected >= 0 ? this._items[this._selected].Text : null;
				if (string.IsNullOrEmpty(text) || this.LayoutLines == null || !this.TryPlace("ca", out RectangleF arrow))
				{
					return false;
				}

				LayoutRun run = this.LayoutLines.SelectMany(l => l.Runs).FirstOrDefault(r => r.Text != null);
				if (run == null)
				{
					return false;
				}

				float scale = this.Canvas?.EngineScale ?? 1f;
				string language = this.Canvas?.Language ?? EngineFonts.CurrentLanguage;
				return MockupText.IsCut(text, EngineFonts.Get(run.Role, scale, language), (arrow.Left - this.ArrowGap - run.TextLeft) * scale);
			}
		}
	}
}
