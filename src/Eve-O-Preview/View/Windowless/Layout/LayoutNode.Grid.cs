using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A row that wraps (CSS flex-wrap) or a line of inline boxes: items keep their English lines and places, and move right by the growth of
	/// the items before them on their line; an item that no longer fits starts a new line, which makes the box taller (it grows down)
	/// </summary>
	public sealed class WrapNode : LayoutNode
	{
		private readonly Dictionary<LayoutNode, int> _line = new Dictionary<LayoutNode, int>();
		private int _lines;

		public WrapNode(ElementData data) : base(data)
		{
		}

		// The English lines: items whose tops stand within a px of each other
		private List<List<LayoutNode>> EnglishLines()
		{
			List<List<LayoutNode>> lines = new List<List<LayoutNode>>();
			foreach (LayoutNode child in this.Flow)
			{
				List<LayoutNode> line = lines.Count > 0 ? lines[lines.Count - 1] : null;
				if (line == null || Math.Abs(line[0].Floor.Y - child.Floor.Y) > 1f && child.Floor.X <= line[line.Count - 1].Floor.X)
				{
					lines.Add(new List<LayoutNode> { child });
				}
				else
				{
					line.Add(child);
				}
			}

			return lines;
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureWidth(pass);
			}

			// An item may grow into the room right of it on its English line (an item the mock-up lets overflow needs nothing more); past that
			// the box needs the rest, since one item never wraps
			float right = this.Floor.Right - this.InsetEnd(true);
			float growth = this.Flow.Select(c => (c.NeedW - c.Floor.Width) - Math.Max(0f, right - c.Floor.Right - c.Data.MarginAt(1))).DefaultIfEmpty(0f).Max();
			this.NeedW = this.Floor.Width + Math.Max(0f, growth);
			this.MinW = this.NeedW;
		}

		protected override void ArrangeChildrenX(LayoutPass pass)
		{
			(float start, float size) = this.Content(true);
			(float floorStart, float _) = this.FloorContent(true);
			this._line.Clear();
			int line = -1;
			foreach (List<LayoutNode> english in this.EnglishLines())
			{
				line++;
				float grown = 0f;
				bool lineStart = true;
				foreach (LayoutNode child in english)
				{
					float x = start + (child.Floor.X - floorStart) + grown;
					if (!lineStart && x + child.NeedW > start + size + 0.01f)
					{
						line++;
						float wrapped = start + (english[0].Floor.X - floorStart);
						grown = wrapped - (start + (child.Floor.X - floorStart));
						x = wrapped;
					}

					child.ArrangeX(pass, x, child.NeedW);
					this._line[child] = line;
					grown += child.NeedW - child.Floor.Width;
					lineStart = false;
				}
			}

			this._lines = line + 1;
			foreach (LayoutNode child in this.Children.Where(c => c.Data.IsAbsolute))
			{
				child.ArrangeX(pass, this.AnchoredX(child), this.AnchoredWidth(child));
			}
		}

		internal override void MeasureHeight(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureHeight(pass);
			}

			float rowGap = this.Data.Gap?[0] ?? 0f;
			List<List<LayoutNode>> english = this.EnglishLines();
			float englishHeight = english.Sum(l => l.Max(c => c.Floor.Height)) + (rowGap * Math.Max(0, english.Count - 1));
			float height = Enumerable.Range(0, this._lines)
				.Select(k => this._line.Where(p => p.Value == k).Select(p => p.Key.NeedH).DefaultIfEmpty(0f).Max())
				.Sum() + (rowGap * Math.Max(0, this._lines - 1));
			this.NeedH = Math.Max(this.Floor.Height, this.Floor.Height + height - englishHeight);
			this.MinH = this.NeedH;
		}

		protected override void ArrangeChildrenY(LayoutPass pass)
		{
			float rowGap = this.Data.Gap?[0] ?? 0f;
			List<List<LayoutNode>> english = this.EnglishLines();
			float shift = this.Bounds.Y - this.Floor.Y;
			float top = 0f;
			for (int k = 0; k < this._lines; k++)
			{
				List<LayoutNode> items = this._line.Where(p => p.Value == k).Select(p => p.Key).ToList();
				if (items.Count == 0)
				{
					continue;
				}

				float lineTopEnglish = items.Min(c => c.Floor.Y);
				float lineHeight = items.Max(c => c.NeedH);
				if (k == 0)
				{
					top = lineTopEnglish + shift;
				}

				foreach (LayoutNode child in items)
				{
					child.ArrangeY(pass, top + (child.Floor.Y - lineTopEnglish), child.NeedH);
				}

				top += lineHeight + rowGap;
			}

			foreach (LayoutNode child in this.Children.Where(c => c.Data.IsAbsolute))
			{
				child.ArrangeY(pass, this.AnchoredY(child), this.AnchoredHeight(child));
			}
		}
	}

	/// <summary>
	/// A grid or a table: its cells in tracks by their English places. A cell that needs more widens its whole column and moves the columns after it (a fixed-layout table widens:
	/// D3, approved unless a mock-up draws otherwise; its user-data column keeps at least its English width); a taller cell makes its whole row taller
	/// </summary>
	public class GridNode : LayoutNode
	{
		public GridNode(ElementData data) : base(data)
		{
		}

		/// <summary>The grid's cells: its flow children (a table's: the cells of its rows).</summary>
		protected virtual IEnumerable<LayoutNode> Cells => this.Flow;

		private static List<float> Tracks(IEnumerable<float> starts)
		{
			List<float> tracks = new List<float>();
			foreach (float s in starts.OrderBy(v => v))
			{
				if (tracks.Count == 0 || s - tracks[tracks.Count - 1] > 0.5f)
				{
					tracks.Add(s);
				}
			}

			return tracks;
		}

		private static int TrackOf(List<float> tracks, float start)
		{
			int best = 0;
			for (int i = 0; i < tracks.Count; i++)
			{
				if (tracks[i] <= start + 0.5f)
				{
					best = i;
				}
			}

			return best;
		}

		private float[] Growth(bool horizontal, out List<float> tracks)
		{
			List<LayoutNode> cells = this.Cells.ToList();
			tracks = GridNode.Tracks(cells.Select(c => LayoutNode.Start(c.Floor, horizontal)));
			float[] growth = new float[tracks.Count];
			foreach (LayoutNode cell in cells)
			{
				int t = GridNode.TrackOf(tracks, LayoutNode.Start(cell.Floor, horizontal));
				growth[t] = Math.Max(growth[t], cell.Need(horizontal) - LayoutNode.Size(cell.Floor, horizontal));
			}

			return growth;
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureWidth(pass);
			}

			this.NeedW = this.Floor.Width + this.Growth(true, out _).Sum();
			this.MinW = this.NeedW;
			if (this.Data.Layout == "table")
			{
				pass.UseReading("D3", this);
			}
		}

		internal override void MeasureHeight(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureHeight(pass);
			}

			this.NeedH = this.Floor.Height + this.Growth(false, out _).Sum();
			this.MinH = this.NeedH;
		}

		protected override void ArrangeChildrenX(LayoutPass pass)
		{
			this.ArrangeTracks(pass, true);
		}

		protected override void ArrangeChildrenY(LayoutPass pass)
		{
			this.ArrangeTracks(pass, false);
		}

		private void ArrangeTracks(LayoutPass pass, bool horizontal)
		{
			float[] growth = this.Growth(horizontal, out List<float> tracks);
			this.ShareExtra(growth, tracks, horizontal);
			float shift = horizontal ? this.Bounds.X - this.Floor.X : this.Bounds.Y - this.Floor.Y;
			foreach (LayoutNode cell in this.Cells)
			{
				int t = GridNode.TrackOf(tracks, LayoutNode.Start(cell.Floor, horizontal));
				float before = growth.Take(t).Sum();
				float pos = LayoutNode.Start(cell.Floor, horizontal) + shift + before;
				float length = LayoutNode.Size(cell.Floor, horizontal) + growth[t];
				if (horizontal)
				{
					cell.ArrangeX(pass, pos, length);
				}
				else
				{
					cell.ArrangeY(pass, pos, length);
				}
			}

			this.PlaceOthers(pass, horizontal);
		}

		// Room beyond what the cells need (a 100 % table or a 1fr grid in a wider window) goes to the tracks the browser widened in the
		// importer's probe, by how much it widened them (the rows ended short of their list); with no probe growth it stays after the last
		// track, as before
		private void ShareExtra(float[] growth, List<float> tracks, bool horizontal)
		{
			float extra = LayoutNode.Size(this.Bounds, horizontal) - LayoutNode.Size(this.Floor, horizontal) - growth.Sum();
			if (extra <= 0.01f)
			{
				return;
			}

			float[] weights = new float[tracks.Count];
			foreach (LayoutNode cell in this.Cells)
			{
				int t = GridNode.TrackOf(tracks, LayoutNode.Start(cell.Floor, horizontal));
				weights[t] = Math.Max(weights[t], cell.ProbeGrowth(horizontal, horizontal));
			}

			float total = weights.Sum();
			for (int t = 0; total > 0.01f && t < growth.Length; t++)
			{
				growth[t] += extra * weights[t] / total;
			}
		}

		/// <summary>What isn't a cell: a table's rows and row groups take the union of their cells; an absolute child its anchor.</summary>
		protected virtual void PlaceOthers(LayoutPass pass, bool horizontal)
		{
			foreach (LayoutNode child in this.Children.Where(c => c.Data.IsAbsolute))
			{
				if (horizontal)
				{
					child.ArrangeX(pass, this.AnchoredX(child), this.AnchoredWidth(child));
				}
				else
				{
					child.ArrangeY(pass, this.AnchoredY(child), this.AnchoredHeight(child));
				}
			}
		}
	}

	/// <summary>A table (D3 where its layout is fixed): its cells are the cells of its rows; a row takes the union of its cells.</summary>
	public sealed class TableNode : GridNode
	{
		public TableNode(ElementData data) : base(data)
		{
		}

		protected override IEnumerable<LayoutNode> Cells => this.Descendants().Where(d => d.Parent != null && d.Parent.Data.Layout == "trow");

		protected override void PlaceOthers(LayoutPass pass, bool horizontal)
		{
			base.PlaceOthers(pass, horizontal);
			foreach (LayoutNode row in this.Descendants().Where(d => d.Data.Layout == "trow" || d.Data.Layout == "rowgroup").Reverse())
			{
				List<LayoutNode> cells = row.Descendants().Where(d => d.Parent != null && d.Parent.Data.Layout == "trow").ToList();
				if (cells.Count == 0)
				{
					this.PlaceEmpty(row, horizontal);
					continue;
				}

				if (horizontal)
				{
					float left = cells.Min(c => c.Bounds.X);
					row.Bounds.X = left;
					row.Bounds.Width = cells.Max(c => c.Bounds.Right) - left;
				}
				else
				{
					float top = cells.Min(c => c.Bounds.Y);
					row.Bounds.Y = top;
					row.Bounds.Height = cells.Max(c => c.Bounds.Bottom) - top;
				}
			}
		}

		// A row group or row with no cells (an empty list's tbody, drawn 431 x 0 at its table's bottom edge; 08:04Z) stands where it is
		// drawn inside its table: across, from the table's start, as wide as drawn plus what the table grew; down, as far from the table's
		// bottom as drawn when every cell is drawn above it, else as far from its top
		private void PlaceEmpty(LayoutNode row, bool horizontal)
		{
			if (horizontal)
			{
				row.Bounds.X = this.Bounds.X + (row.Floor.X - this.Floor.X);
				row.Bounds.Width = Math.Max(0f, row.Floor.Width + (this.Bounds.Width - this.Floor.Width));
				return;
			}

			bool last = this.Cells.All(c => c.Floor.Bottom < row.Floor.Top + 0.5f);
			row.Bounds.Y = last ? this.Bounds.Bottom - (this.Floor.Bottom - row.Floor.Y) : this.Bounds.Y + (row.Floor.Y - this.Floor.Y);
			row.Bounds.Height = row.Floor.Height;
		}
	}
}
