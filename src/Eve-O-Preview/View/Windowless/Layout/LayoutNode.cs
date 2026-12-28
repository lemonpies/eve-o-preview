using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// One element of a view in the layout pass (README section 3). English is the floor: every box keeps the size the browser gave it in the
	/// mock-up, and a box grows only where its text needs more room than English left it. A container gives growth room from its own free
	/// space first (a spacer, a gap the CSS spreads, the room left after the last item), then grows; extra room it is given goes where the
	/// browser put it in the importer's wider and taller probes (flex:1 parts, spacers). So in English every element stands exactly where the
	/// mock-up draws it at its drawn size; at a larger size extra room goes where the probes put it, a match with the browser only as far as
	/// the probes reach. The pass runs in four steps: widths up, places across, heights up (texts wrap in the widths they got), places down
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

		private bool? _givesWayAtCeiling;

		/// <summary>
		/// Whether it is, or holds, a box that gives up height in a capped window: a body that scrolls past the ceiling, or 02's Dummy canvas,
		/// which scales its picture down keeping its ratio (ScalingCanvasNode). Only such a box gives up height there
		/// </summary>
		internal bool GivesWayAtCeiling => this._givesWayAtCeiling ??= this is ScrollBodyNode || this is ScalingCanvasNode || this.Children.Any(c => c.GivesWayAtCeiling);

		/// <summary>A list that grew with its rows past its drawn height (ScrollAreaNode with a row count): it gives that height up where there is no room.</summary>
		internal virtual bool GrowsWithRows => false;

		/// <summary>Whether the node, or one inside it, can give up height in a column that has too little: a scrolling body, a list grown with its rows.</summary>
		internal bool Shrinks => this.GivesWayAtCeiling || this.GrowsWithRows || this.Children.Any(c => c.Shrinks);

		/// <summary>
		/// The height the node can give up below its least where the window is arranged at a fixed height below the height it needs
		/// (LayoutPass.Yielding: the 1280 x 800 stand-in, a window held below its need; E8, as decision (3) has it): a flex: 1 list down to one
		/// row and its insets (ScrollAreaNode), and what the boxes holding such lists can pass on (FlexNode). Read only while arranging such a
		/// window: the needs, the least sizes, the spare room and the window sizes the solver takes are not changed by it
		/// </summary>
		internal virtual float YieldH => 0f;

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
					// a round badge of a fixed size keeps it: its label column's growth never widens the circle (07's step numbers)
					node = data.Growth == "D1" && !LayoutNode.FixedBadge(data) ? new LabelColumnNode(data) : new TextNode(data);
					break;
				case "column" when data.ScrollPastCeiling:
					node = new ScrollBodyNode(data);
					break;
				case "column" when data.Classes != null && data.Classes.Split(' ').Contains(NineCellElement.CanvasClass):
					node = new ScalingCanvasNode(data);
					break;
				case "row" when data.Scroll:
				case "column" when data.Scroll:
				// a frame whose table body scrolls beside the bar it draws as boxes (07's wizard .igrid.has-sb) keeps its drawn viewport too
				case "row" when data.Children.Any(PageFromData.ScrollsBesideBoxBar):
					node = new ScrollAreaNode(data);
					break;
				case "row" when data.Growth == "D1" && data.Group != null:
					node = new SharedWidthRowNode(data);
					break;
				case "row" when KeyBoxNode.Is(data):
					node = new KeyBoxNode(data);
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

			this.NeedW = pass.Blended(this, this.Floor.Width);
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
				child.ArrangeX(pass, this.AnchoredX(child), this.AnchoredWidth(child));
			}
		}

		protected virtual void ArrangeChildrenY(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.ArrangeY(pass, this.AnchoredY(child), this.AnchoredHeight(child));
			}
		}

		/// <summary>
		/// An absolute child's left: from the side it is anchored to (a right anchor follows the parent's right edge and grows left), at its
		/// recorded offset (which holds a transform's move too); an inset given in % of the parent (calc(50% + 1px): 07's
		/// .wstep.cur.half-l:before) moves by its share of what the parent grew (POINT 1 note). A text in the flow placed at its recorded
		/// offset keeps the edge its record names (text.anchor): its right edge or its centre, as far from the parent's as drawn, growing away
		/// from it (decision (c), E-r9-3; a flex row places its own by its justify-content)
		/// </summary>
		protected float AnchoredX(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			float grown = this.Bounds.Width - this.Floor.Width;
			string anchor = inset == null ? child.Data.Text?.Anchor : null;
			if (anchor == "right")
			{
				return this.Bounds.Right - (this.Floor.Right - child.Floor.Right) - this.AnchoredWidth(child);
			}

			if (anchor == "centre")
			{
				float middle = this.Bounds.X + (this.Bounds.Width / 2f) + ((child.Floor.X + (child.Floor.Width / 2f)) - (this.Floor.X + (this.Floor.Width / 2f)));
				return middle - (this.AnchoredWidth(child) / 2f);
			}

			bool right = inset != null && inset[1] != "auto" && inset[3] == "auto";
			if (right)
			{
				return this.Bounds.Right - (this.Floor.Right - child.Floor.Right) - (LayoutNode.Share(inset[1]) * grown) - this.AnchoredWidth(child);
			}

			return this.Bounds.X + (child.Floor.X - this.Floor.X) + (inset == null ? 0f : LayoutNode.Share(inset[3]) * grown);
		}

		protected float AnchoredY(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			float grown = this.Bounds.Height - this.Floor.Height;
			bool bottom = inset != null && inset[2] != "auto" && inset[0] == "auto";
			if (bottom)
			{
				return this.Bounds.Bottom - (this.Floor.Bottom - child.Floor.Bottom) - (LayoutNode.Share(inset[2]) * grown) - this.AnchoredHeight(child);
			}

			return this.Bounds.Y + (child.Floor.Y - this.Floor.Y) + (inset == null ? 0f : LayoutNode.Share(inset[0]) * grown);
		}

		/// <summary>
		/// An absolute child's width: given in % of the parent (02's Dummy canvas guides, .dprev-gh1 width 100%), its recorded width and its
		/// share of what the parent grew or gave up (a canvas scaled down at the ceiling, ScalingCanvasNode; 09:44Z); set on both sides with
		/// no width of its own (left and right, width auto: 07's .half-l:before, left calc(50% + 1px), right 4px), it stretches between
		/// them: its recorded width and what the parent grew, less the insets' shares of it; else its own need
		/// </summary>
		protected float AnchoredWidth(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			if (inset != null && LayoutNode.IsPercent(child.Data.SpecW))
			{
				return Math.Max(0f, child.Floor.Width + (LayoutNode.Share(child.Data.SpecW) * (this.Bounds.Width - this.Floor.Width)));
			}

			if (inset != null && inset[1] != "auto" && inset[3] != "auto" && (child.Data.SpecW == null || child.Data.SpecW == "auto"))
			{
				float grown = this.Bounds.Width - this.Floor.Width;
				return Math.Max(0f, child.Floor.Width + (grown * (1f - LayoutNode.Share(inset[1]) - LayoutNode.Share(inset[3]))));
			}

			return child.NeedW;
		}

		/// <summary>An absolute child's height, as its width (AnchoredWidth): in % of the parent (.dprev-gv1 height 100%), set on both sides, or its need.</summary>
		protected float AnchoredHeight(LayoutNode child)
		{
			string[] inset = child.Data.Abs;
			if (inset != null && LayoutNode.IsPercent(child.Data.SpecH))
			{
				return Math.Max(0f, child.Floor.Height + (LayoutNode.Share(child.Data.SpecH) * (this.Bounds.Height - this.Floor.Height)));
			}

			if (inset != null && inset[0] != "auto" && inset[2] != "auto" && (child.Data.SpecH == null || child.Data.SpecH == "auto"))
			{
				float grown = this.Bounds.Height - this.Floor.Height;
				return Math.Max(0f, child.Floor.Height + (grown * (1f - LayoutNode.Share(inset[0]) - LayoutNode.Share(inset[2]))));
			}

			return child.NeedH;
		}

		// Whether a recorded size is given in % of the parent ("100%", "calc(100% - 2px)")
		private static bool IsPercent(string value) => value != null && value.Contains('%');

		/// <summary>The share of the parent's size a CSS inset takes: "50%" and "calc(50% + 1px)" 0.5; "4px", "auto" and any other form 0.</summary>
		internal static float Share(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return 0f;
			}

			System.Text.RegularExpressions.Match percent = System.Text.RegularExpressions.Regex.Match(value, @"(-?\d+(?:\.\d+)?)%");
			return percent.Success && float.TryParse(percent.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float share) ? share / 100f : 0f;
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

		/// <summary>
		/// Whether a text is a round badge of a fixed size: as wide as high in px (specW, specH), its corners at radius 50 or more, filled or
		/// bordered (07's step number in its 15 px circle)
		/// </summary>
		internal static bool FixedBadge(ElementData data)
		{
			return ElementData.Px(data.SpecW) is float width && width > 0f && ElementData.Px(data.SpecH) == width
				&& data.Radius != null && data.Radius.All(r => r >= 50f) && (data.Tokens.ContainsKey("fill") || data.Tokens.ContainsKey("border"));
		}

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
