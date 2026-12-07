using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// One element of a view in the layout pass (README section 3). English is the floor: every box keeps the size the browser gave it in the
	/// mock-up, and a box grows only where its text needs more room than English left it. A container gives growth room from its own free
	/// space first (a spacer, a gap the CSS spreads, the room left after the last item), then grows; extra room it is given goes where the
	/// browser put it in the importer's wider and taller probes (flex:1 parts, spacers). So in English every element stands exactly where the
	/// mock-up draws it, at 930 x 560 and at any larger size the browser was probed at. The pass runs in four steps: widths up, places across,
	/// heights up (texts wrap in the widths they got), places down
	/// </summary>
	public abstract class LayoutNode
	{
		protected LayoutNode(ElementData data)
		{
			this.Data = data;
		}

		public ElementData Data { get; }

		public LayoutNode Parent { get; private set; }

		public List<LayoutNode> Children { get; } = new List<LayoutNode>();

		/// <summary>The English box (the floor).</summary>
		public RectangleF Floor => this.Data.Box;

		/// <summary>The border-box width the element needs (at least its English width).</summary>
		public float NeedW { get; protected set; }

		/// <summary>The border-box height the element needs at its arranged width (at least its English height).</summary>
		public float NeedH { get; protected set; }

		/// <summary>
		/// The least width its content needs, which may be below its English width: a flex-grow box's English size came from free space the
		/// browser gave it, so it may give that back (the stand-in's page host beside a wider side menu); every other box keeps its English size
		/// </summary>
		public float MinW { get; protected set; }

		public float MinH { get; protected set; }

		/// <summary>The arranged bounds, in the view's logical px.</summary>
		public RectangleF Bounds;

		public string Name => this.Data.Name;

		protected IEnumerable<LayoutNode> Flow => this.Children.Where(c => !c.Data.IsAbsolute);

		private bool? _holdsScrollBody;

		/// <summary>Whether it is, or holds, a body that scrolls past the ceiling: only such a box gives up height in a capped window.</summary>
		internal bool HoldsScrollBody => this._holdsScrollBody ??= this is ScrollBodyNode || this.Children.Any(c => c.HoldsScrollBody);

		public IEnumerable<LayoutNode> Descendants()
		{
			yield return this;
			foreach (LayoutNode child in this.Children)
			{
				foreach (LayoutNode below in child.Descendants())
				{
					yield return below;
				}
			}
		}

		/// <summary>The node kind of an element and the nodes of everything under it.</summary>
		public static LayoutNode Create(ElementData data)
		{
			LayoutNode node;
			switch (data.Layout)
			{
				case "text":
					node = data.Growth == "D1" ? new LabelColumnNode(data) : new TextNode(data);
					break;
				case "column" when data.ScrollPastCeiling:
					node = new ScrollBodyNode(data);
					break;
				case "row" when data.Scroll:
				case "column" when data.Scroll:
					node = new ScrollAreaNode(data);
					break;
				case "row":
					node = data.Descendants().Any(c => c.Growth == "D2" && c.Group == data.Name) ? new EqualSharesNode(data) : new RowNode(data);
					break;
				case "cell" when data.Children.Any(c => c.Inline):
					// A table cell holding inline-level boxes (a drop-down beside a spinner) flows them on lines, as a block does its inline boxes
					node = new WrapNode(data);
					break;
				case "column":
				case "cell":
					node = data.Tokens.TryGetValue("fill", out string fill) && fill == "CardBack" ? new CardNode(data) : new ColumnNode(data);
					break;
				case "wrap":
				case "inline":
					node = new WrapNode(data);
					break;
				case "grid":
					node = new GridNode(data);
					break;
				case "table":
					node = new TableNode(data);
					break;
				default:
					// leaf, icon, and the table's row groups, rows and cells: the table places them
					node = new FixedBoxNode(data);
					break;
			}

			foreach (ElementData child in data.Children)
			{
				LayoutNode below = LayoutNode.Create(child);
				below.Parent = node;
				node.Children.Add(below);
			}

			return node;
		}

		// ------------------------------------------------------------------ the four steps

		internal virtual void MeasureWidth(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureWidth(pass);
			}

			this.NeedW = this.Floor.Width;
			this.MinW = this.NeedW;
		}

		internal virtual void ArrangeX(LayoutPass pass, float x, float width)
		{
			this.Bounds.X = x;
			this.Bounds.Width = width;
			this.ArrangeChildrenX(pass);
		}

		internal virtual void MeasureHeight(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureHeight(pass);
			}

			this.NeedH = this.Floor.Height;
			this.MinH = this.NeedH;
		}

		internal virtual void ArrangeY(LayoutPass pass, float y, float height)
		{
			this.Bounds.Y = y;
			this.Bounds.Height = height;
			this.ArrangeChildrenY(pass);
		}

		/// <summary>A box that doesn't lay its children out in a flow keeps them at their English offsets (an absolute child by its anchor).</summary>
		protected virtual void ArrangeChildrenX(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.ArrangeX(pass, this.AnchoredX(child), child.NeedW);
			}
		}

		protected virtual void ArrangeChildrenY(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.ArrangeY(pass, this.AnchoredY(child), child.NeedH);
			}
		}

		/// <summary>An absolute child's left: from the side it is anchored to (a right anchor follows the parent's right edge and grows left).</summary>
		protected float AnchoredX(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			bool right = inset != null && inset[1] != "auto" && inset[3] == "auto";
			if (right)
			{
				return this.Bounds.Right - (this.Floor.Right - child.Floor.Right) - child.NeedW;
			}

			return this.Bounds.X + (child.Floor.X - this.Floor.X);
		}

		protected float AnchoredY(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			bool bottom = inset != null && inset[2] != "auto" && inset[0] == "auto";
			if (bottom)
			{
				return this.Bounds.Bottom - (this.Floor.Bottom - child.Floor.Bottom) - child.NeedH;
			}

			return this.Bounds.Y + (child.Floor.Y - this.Floor.Y);
		}

		// ------------------------------------------------------------------ box edges

		protected float InsetStart(bool horizontal) => horizontal
			? this.Data.PadAt(3) + this.Data.BorderAt(3)
			: this.Data.PadAt(0) + this.Data.BorderAt(0);

		protected float InsetEnd(bool horizontal) => horizontal
			? this.Data.PadAt(1) + this.Data.BorderAt(1)
			: this.Data.PadAt(2) + this.Data.BorderAt(2);

		/// <summary>The English content box's start and size along an axis.</summary>
		protected (float Start, float Size) FloorContent(bool horizontal)
		{
			RectangleF f = this.Floor;
			float start = horizontal ? f.X : f.Y;
			float size = horizontal ? f.Width : f.Height;
			return (start + this.InsetStart(horizontal), size - this.InsetStart(horizontal) - this.InsetEnd(horizontal));
		}

		protected (float Start, float Size) Content(bool horizontal)
		{
			float start = horizontal ? this.Bounds.X : this.Bounds.Y;
			float size = horizontal ? this.Bounds.Width : this.Bounds.Height;
			return (start + this.InsetStart(horizontal), size - this.InsetStart(horizontal) - this.InsetEnd(horizontal));
		}

		internal static float Start(RectangleF r, bool horizontal) => horizontal ? r.X : r.Y;

		internal static float Size(RectangleF r, bool horizontal) => horizontal ? r.Width : r.Height;

		internal float Need(bool horizontal) => horizontal ? this.NeedW : this.NeedH;

		internal float Min(bool horizontal) => horizontal ? this.MinW : this.MinH;

		/// <summary>Raises the width need (a share of equal shares, a label of a label column).</summary>
		internal void Widen(float width)
		{
			this.NeedW = Math.Max(this.NeedW, width);
			this.MinW = Math.Max(this.MinW, width);
		}

		internal float FloorSize(bool horizontal) => horizontal ? this.Floor.Width : this.Floor.Height;

		/// <summary>How the box grew in the probe along an axis (the browser's answer to "where does extra room go").</summary>
		internal float ProbeGrowth(bool horizontal, bool probeWide) => (probeWide ? this.Data.ProbeW : this.Data.ProbeH)?[horizontal ? 2 : 3] ?? 0f;

		internal float ProbeMove(bool horizontal, bool probeWide) => (probeWide ? this.Data.ProbeW : this.Data.ProbeH)?[horizontal ? 0 : 1] ?? 0f;

		/// <summary>The CSS max size along an axis in px (a stretched box stops there, as the browser stops it), or null.</summary>
		internal float? MaxSize(bool horizontal) => ElementData.Px(horizontal ? this.Data.MaxW : this.Data.MaxH);

		/// <summary>A fixed size along an axis (CSS width or height in px), or null.</summary>
		internal float? FixedSize(bool horizontal) => ElementData.Px(horizontal ? this.Data.SpecW : this.Data.SpecH);

		/// <summary>Whether the element sits in its parent's cross axis stretched (CSS align stretch with no size of its own).</summary>
		internal bool Stretches(bool horizontal, string parentAlign)
		{
			string align = this.Data.AlignSelf ?? parentAlign ?? "normal";
			return !this.Data.Inline && (align == "normal" || align == "stretch") && this.FixedSize(horizontal) == null && !(this is TextNode text && !text.Data.Text.Reflows && horizontal && text.ContentSized);
		}

		public override string ToString()
		{
			return $"{this.GetType().Name} {this.Name} {this.Bounds}";
		}
	}

	/// <summary>A box of fixed size: a leaf (a swatch, a bar, a spacer), an icon, a glyph. It keeps its English size.</summary>
	public sealed class FixedBoxNode : LayoutNode
	{
		public FixedBoxNode(ElementData data) : base(data)
		{
		}
	}
}
