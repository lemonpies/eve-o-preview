using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A flex box (or a block box, which stacks its children like a column): its children along one axis, each at least its English size.
	/// Main axis: growth takes the box's free space first (the room before, between and after the children that the CSS spreads, auto
	/// margins, empty flex spacers), then makes the box need more. Room beyond the children's needs goes back to the free parts at their
	/// English sizes, and what is left over goes where the browser put it in the importer's probe (else by flex-grow, else by
	/// justify-content). Cross axis: a stretched child takes the box's size, any other keeps its English offset from the side it is
	/// aligned to; elements in one row share the row's height (D7)
	/// </summary>
	public abstract class FlexNode : LayoutNode
	{
		protected FlexNode(ElementData data, bool horizontal) : base(data)
		{
			this.Horizontal = horizontal;
		}

		/// <summary>Whether the main axis runs across (a row) or down (a column).</summary>
		public bool Horizontal { get; }

		private sealed class Item
		{
			public LayoutNode Node;
			public float Floor;
			public float MarginLead;
			public float MarginTrail;
			public float FreeBefore;
			public float MinBefore;
			public bool Spacer;
			// The least size the item can take (a flex-grow item: what its content needs; any other: its need) and the room above that a
			// flex-grow item holds from the browser's free space
			public float Least;
			public float Spare;
			// How much the item gives up where its box has too little room: down, a body that scrolls past the ceiling (ScrollBodyNode, only
			// where its window is capped) or a list grown with its rows; across, a text showing user data (TextNode.ShowsUserData)
			public float Shrink;
		}

		private List<Item> Items(bool horizontal)
		{
			(float start, float size) = this.FloorContent(horizontal);
			float gap = horizontal ? (this.Data.Gap?[1] ?? 0f) : (this.Data.Gap?[0] ?? 0f);
			List<Item> items = new List<Item>();
			float cursor = start;
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			foreach (LayoutNode child in this.Flow)
			{
				Item item = new Item { Node = child, Floor = LayoutNode.Size(child.Floor, horizontal) };
				item.MarginLead = child.Data.AutoMargin(lead) ? 0f : child.Data.MarginAt(lead);
				item.MarginTrail = child.Data.AutoMargin(trail) ? 0f : child.Data.MarginAt(trail);
				float before = LayoutNode.Start(child.Floor, horizontal) - item.MarginLead - cursor;
				item.MinBefore = items.Count > 0 ? gap : 0f;
				item.FreeBefore = Math.Max(0f, before - item.MinBefore);
				item.Spacer = child.Data.Grow > 0 && child.Children.Count == 0 && child.Data.Text == null && child.Data.Icon == null;
				// Down, a body that scrolls past the ceiling holds no spare height, drawn with flex: 1 too: its content's height is its need, so a
				// second line in it makes the window taller, and it gives height up only in a window at the ceiling (Shrink)
				bool flexible = !item.Spacer && child.Data.Grow > 0 && (horizontal || !(child is ScrollBodyNode));
				item.Least = item.Spacer ? 0f : (flexible ? Math.Min(child.Need(horizontal), child.Min(horizontal)) : child.Need(horizontal));
				item.Spare = flexible ? Math.Max(0f, item.Floor - item.Least) : 0f;
				item.Shrink = horizontal
					? (child is TextNode text && text.ShowsUserData ? Math.Max(0f, item.Least - child.Min(true)) : 0f)
					: (child.Shrinks ? Math.Max(0f, item.Least - child.Min(false)) : 0f);
				cursor = LayoutNode.Start(child.Floor, horizontal) + item.Floor + item.MarginTrail;
				items.Add(item);
			}

			this._trailing = Math.Max(0f, start + size - cursor);
			return items;
		}

		private float _trailing;

		private float Slack(List<Item> items)
		{
			return items.Sum(i => i.FreeBefore + (i.Spacer ? i.Floor : 0f) + i.Spare) + this._trailing;
		}

		/// <summary>
		/// The size the box needs along its main axis (its English size plus the growth its free space can't take) and the least size its
		/// children need with every free part given up
		/// </summary>
		private (float Need, float Least) MainNeed(LayoutPass pass, bool horizontal)
		{
			List<Item> items = this.Items(horizontal);
			bool hugs = !horizontal && this.HoldsGrownBox(pass);
			float growth = items.Where(i => !i.Spacer).Sum(i => hugs ? i.Node.NeedH - i.Floor : Math.Max(0f, i.Node.Need(horizontal) - i.Floor));
			float floor = this.FloorSize(horizontal);
			float least = this.InsetStart(horizontal) + this.InsetEnd(horizontal) + items.Sum(i => i.Least - i.Shrink + i.MarginLead + i.MarginTrail + i.MinBefore);
			// A box of fixed size along this axis passes a second line's height on whole (README section 3: a second line adds a line height),
			// unless it holds a part that gives way at the ceiling (a scroll body): that part takes the line inside the fixed size
			if (!horizontal && this.FixedSize(false) != null && !this.GivesWayAtCeiling)
			{
				return (floor + growth, floor + growth);
			}

			return (floor + Math.Max(Math.Min(0f, growth), growth - this.Slack(items)), least);
		}

		/// <summary>
		/// Whether a box grown past its drawn size stands in this one (02's Dummy canvas, LayoutPass.GrownSizes): the window round it is as high as
		/// its parts need, so a line the hint or the chips save in the wider window makes it lower, as the mock-up draws it
		/// </summary>
		private bool HoldsGrownBox(LayoutPass pass) => pass.GrownSizes.Count > 0 && this.Descendants().Any(d => d != this && pass.GrownSizes.ContainsKey(d.Name));

		/// <summary>
		/// The least size across: the widest child need with its margins and the box's own padding and border. A stretched child counts with
		/// its own least, not its stretched English size, as in CSS a flex box's minimum is its content's (E20: a list stretched in a grow
		/// row gives up room to a second line above it, as the browser's list does)
		/// </summary>
		private float CrossLeast(bool horizontal)
		{
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			// A box of fixed height keeps it: its stretched children count at their need, as its main axis does (MainNeed; the E17-E20
			// review's F1)
			bool fixedSize = !horizontal && this.FixedSize(false) != null;
			float widest = this.Flow.Select(c => (!fixedSize && c.Stretches(horizontal, this.Data.Align) ? Math.Min(c.Need(horizontal), c.Min(horizontal)) : c.Need(horizontal)) + c.Data.MarginAt(lead) + c.Data.MarginAt(trail)).DefaultIfEmpty(0f).Max();
			return widest + this.InsetStart(horizontal) + this.InsetEnd(horizontal);
		}

		/// <summary>The size the box needs across: each child's growth beyond the room beside it, the largest (elements in one row share it).</summary>
		private float CrossNeed(bool horizontal)
		{
			(float start, float size) = this.FloorContent(horizontal);
			float floor = this.FloorSize(horizontal);
			bool fixedSize = !horizontal && this.FixedSize(false) != null;
			float growth = 0f;
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			foreach (LayoutNode child in this.Flow)
			{
				float need = child.Need(horizontal);
				float childFloor = LayoutNode.Size(child.Floor, horizontal);
				float before = LayoutNode.Start(child.Floor, horizontal) - child.Data.MarginAt(lead) - start;
				float after = start + size - (LayoutNode.Start(child.Floor, horizontal) + childFloor + child.Data.MarginAt(trail));
				float g = need - childFloor;
				if (!fixedSize && child.Stretches(horizontal, this.Data.Align))
				{
					// A stretched box stopped by its max size leaves room after it, which its growth takes first
					g -= child.MaxSize(horizontal) != null ? Math.Max(0f, after) : 0f;
				}
				else if (!fixedSize)
				{
					switch (this.CrossAlign(child))
					{
						case "center":
							g -= 2f * Math.Max(0f, Math.Min(before, after));
							break;
						case "end":
							g -= Math.Max(0f, before);
							break;
						default:
							g -= Math.Max(0f, after);
							break;
					}
				}

				growth = Math.Max(growth, g);
			}

			return floor + Math.Max(0f, growth);
		}

		private string CrossAlign(LayoutNode child)
		{
			string align = child.Data.AlignSelf ?? this.Data.Align ?? "normal";
			switch (align)
			{
				case "center":
					return "center";
				case "flex-end":
				case "end":
				case "self-end":
				case "flow-end":
					return "end";
				case "baseline":
				case "first baseline":
					// 08's .rt-item and the .map-rows (align-items: baseline): the recorded English offsets are where the browser put each
					// item's first baseline, and a text's first line keeps its offset from its box's top in every language (more lines go
					// below it), so the items stay at their offsets, as at the start: their first baselines stay on one line
					return "start";
				default:
					return "start";
			}
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureWidth(pass);
			}

			this.ChildrenMeasured(pass);
			this.Measured(pass, true);
			this.AdjustNeeds(pass, true);
		}

		/// <summary>A kind's own rule on its children's width needs, once they are measured (equal shares stay equal).</summary>
		protected virtual void ChildrenMeasured(LayoutPass pass)
		{
		}

		internal override void MeasureHeight(LayoutPass pass)
		{
			foreach (LayoutNode child in this.Children)
			{
				child.MeasureHeight(pass);
			}

			this.Measured(pass, false);
			this.AdjustNeeds(pass, false);
		}

		private void Measured(LayoutPass pass, bool horizontal)
		{
			float need;
			float least;
			if (this.Horizontal == horizontal)
			{
				(need, least) = this.MainNeed(pass, horizontal);
			}
			else
			{
				need = this.CrossNeed(horizontal);
				least = this.CrossLeast(horizontal);
			}

			need = !horizontal && this.HoldsGrownBox(pass) ? need : Math.Max(this.FloorSize(horizontal), need);
			// A fixed column the blend toward the 1280 form widens (FormBlend, B5)
			need = horizontal ? pass.Blended(this, need) : need;
			least = Math.Min(need, least);
			if (horizontal)
			{
				this.NeedW = need;
				this.MinW = least;
			}
			else
			{
				this.NeedH = need;
				this.MinH = least;
			}
		}

		/// <summary>A kind's own rule on its need (a scroll area keeps its English height).</summary>
		protected virtual void AdjustNeeds(LayoutPass pass, bool horizontal)
		{
		}

		/// <summary>
		/// What a box passes on of its children's YieldH (E8): a column all of theirs; a row the least any child can give, a stretched child its own
		/// and the room it leaves under the row's least height; a box of fixed height none, but for the window's own box (the stand-in's 1280 x 800
		/// frame), which the pass arranges at the window's height
		/// </summary>
		internal override float YieldH
		{
			get
			{
				if (this.FixedSize(false) != null && this.Parent != null)
				{
					return 0f;
				}

				if (!this.Horizontal)
				{
					return this.Flow.Sum(c => c.YieldH);
				}

				float content = this.MinH - this.InsetStart(false) - this.InsetEnd(false);
				return this.Flow.Select(c =>
				{
					bool stretches = c.Stretches(false, this.Data.Align);
					float least = (stretches ? Math.Min(c.NeedH, c.MinH) : c.NeedH) + c.Data.MarginAt(0) + c.Data.MarginAt(2);
					return (stretches ? c.YieldH : 0f) + Math.Max(0f, content - least);
				}).DefaultIfEmpty(0f).Min();
			}
		}

		protected override void ArrangeChildrenX(LayoutPass pass)
		{
			if (this.Horizontal)
			{
				this.ArrangeMain(pass, true);
			}
			else
			{
				this.ArrangeCross(pass, true);
			}
		}

		protected override void ArrangeChildrenY(LayoutPass pass)
		{
			if (this.Horizontal)
			{
				this.ArrangeCross(pass, false);
			}
			else
			{
				this.ArrangeMain(pass, false);
			}
		}

		private void ArrangeMain(LayoutPass pass, bool horizontal)
		{
			List<Item> items = this.Items(horizontal);
			(float start, float size) = this.Content(horizontal);
			float fixedPart = items.Sum(i => i.Least + i.MarginLead + i.MarginTrail + i.MinBefore);
			float free = size - fixedPart;
			// Too little room: the items that can give some up do (a window capped at the ceiling: its scrolling body; a list grown with its
			// rows; a text showing user data, across)
			float shrink = items.Sum(i => i.Shrink);
			float cut = Math.Min(shrink, Math.Max(0f, -free));
			free += cut;
			// Still too little, in a window arranged below its need (LayoutPass.Yielding, E8): the items that hold a flex: 1 list give up height
			// below their least, each by its share of what they can give
			float[] yields = !horizontal && pass.Yielding && free < 0f ? items.Select(i => i.Spacer ? 0f : i.Node.YieldH).ToArray() : null;
			float yieldable = yields?.Sum() ?? 0f;
			float given = Math.Min(yieldable, Math.Max(0f, -free));
			free += given;
			// The mock-up's own overflow (children taller than their box in the browser too) is no finding
			float englishFree = this.FloorContent(horizontal).Size - items.Sum(i => (i.Spacer ? 0f : i.Floor - i.Spare) + i.MarginLead + i.MarginTrail + i.MinBefore);
			float slack = this.Slack(items);
			int n = items.Count;
			// The free parts: before each child, after the last, and each spacer's size
			float[] before = new float[n];
			float[] spacer = new float[n];
			float[] spare = new float[n];
			float[] extra = new float[n];
			float trailing;
			if (free <= slack + 0.001f)
			{
				float k = slack > 0f ? Math.Max(0f, free) / slack : 0f;
				for (int i = 0; i < n; i++)
				{
					before[i] = items[i].FreeBefore * k;
					spacer[i] = items[i].Spacer ? items[i].Floor * k : 0f;
					spare[i] = items[i].Spare * k;
				}

				trailing = this._trailing * k;
				if (free < Math.Min(0f, englishFree) - LayoutPass.RecordedStep)
				{
					pass.Overflow(this, horizontal, Math.Min(0f, englishFree) - free);
				}
			}
			else
			{
				float rest = free - slack;
				float[] wItem = new float[n];
				float[] wBefore = new float[n];
				float wTrail = this.ExtraWeights(items, horizontal, wItem, wBefore);
				for (int i = 0; i < n; i++)
				{
					before[i] = items[i].FreeBefore + (rest * wBefore[i]);
					spacer[i] = items[i].Spacer ? items[i].Floor : 0f;
					spare[i] = items[i].Spare;
					extra[i] = rest * wItem[i];
				}

				trailing = this._trailing + (rest * wTrail);
			}

			// a text whose name run cuts itself (a title) takes what the spacer after it has, up to its name whole (TextNode.NameWants)
			float[] named = new float[n];
			for (int i = 0; i < n; i++)
			{
				float wants = items[i].Node is TextNode title ? title.NameWants(pass) : 0f;
				for (int j = i + 1; j < n && wants > 0f; j++)
				{
					if (items[j].Spacer)
					{
						float taken = Math.Min(wants, spacer[j] + extra[j]);
						named[i] += taken;
						wants -= taken;
						float fromSpacer = Math.Min(taken, spacer[j]);
						spacer[j] -= fromSpacer;
						extra[j] -= taken - fromSpacer;
					}
				}
			}

			float cursor = start;
			for (int i = 0; i < n; i++)
			{
				Item item = items[i];
				cursor += item.MinBefore + before[i] + item.MarginLead;
				float length = (item.Spacer ? spacer[i] + extra[i] : item.Least + spare[i] + extra[i] - (shrink > 0f ? cut * item.Shrink / shrink : 0f)
					- (yieldable > 0f ? given * yields[i] / yieldable : 0f)) + named[i];
				if (horizontal)
				{
					item.Node.ArrangeX(pass, cursor, length);
				}
				else
				{
					item.Node.ArrangeY(pass, cursor, length);
				}

				cursor += length + item.MarginTrail;
			}

			this.PlaceAbsolute(pass, horizontal);
		}

		/// <summary>
		/// Where extra room goes, as weights summing to 1: the browser's own answer from the probe when the box grew there, else flex-grow,
		/// else justify-content. Returns the trailing weight
		/// </summary>
		private float ExtraWeights(List<Item> items, bool horizontal, float[] wItem, float[] wBefore)
		{
			int n = items.Count;
			bool wide = horizontal;
			float total = this.ProbeGrowth(horizontal, wide);
			if (total > 0.5f && n > 0)
			{
				float sum = 0f;
				float contentStart = this.ProbeMove(horizontal, wide);
				for (int i = 0; i < n; i++)
				{
					LayoutNode node = items[i].Node;
					float move = node.ProbeMove(horizontal, wide);
					float grow = node.ProbeGrowth(horizontal, wide);
					float prev = i == 0 ? contentStart : items[i - 1].Node.ProbeMove(horizontal, wide) + items[i - 1].Node.ProbeGrowth(horizontal, wide);
					wBefore[i] = Math.Max(0f, move - prev) / total;
					wItem[i] = Math.Max(0f, grow) / total;
					sum += wBefore[i] + wItem[i];
				}

				if (sum > 1f)
				{
					for (int i = 0; i < n; i++)
					{
						wBefore[i] /= sum;
						wItem[i] /= sum;
					}
				}

				return Math.Max(0f, 1f - sum);
			}

			float grows = items.Sum(i => i.Node.Data.Grow);
			if (grows > 0f)
			{
				for (int i = 0; i < n; i++)
				{
					wItem[i] = items[i].Node.Data.Grow / grows;
				}

				return 0f;
			}

			switch (this.Data.Justify)
			{
				case "flex-end":
				case "end":
				case "right":
				case "flow-end":
					if (n > 0)
					{
						wBefore[0] = 1f;
						return 0f;
					}

					return 1f;
				case "center":
					if (n > 0)
					{
						wBefore[0] = 0.5f;
						return 0.5f;
					}

					return 1f;
				case "space-between":
					if (n > 1)
					{
						for (int i = 1; i < n; i++)
						{
							wBefore[i] = 1f / (n - 1);
						}

						return 0f;
					}

					return 1f;
				case "space-around":
				case "space-evenly":
					for (int i = 0; i < n; i++)
					{
						wBefore[i] = 1f / (n + 1);
					}

					return 1f / (n + 1);
				default:
					return 1f;
			}
		}

		private void ArrangeCross(LayoutPass pass, bool horizontal)
		{
			(float start, float size) = this.Content(horizontal);
			(float floorStart, float floorSize) = this.FloorContent(horizontal);
			int lead = horizontal ? 3 : 0;
			int trail = horizontal ? 1 : 2;
			float grown = size - floorSize;
			float buttonsGrown = this.ButtonsGrown(horizontal);
			// A stretched box its least keeps past the box's size (a table taller in a language than the list it scrolls) takes its stretched
			// siblings along: the stretched boxes of a row share their size in every language, as in English (D7; the tools' row check, 1175
			// 2026-12-08T21:46Z: 01's scroll bar stayed at its English height beside its taller table) In a window arranged below its need a
			// stretched box goes below its least by what it can give (YieldH, E8)
			float Yield(LayoutNode c) => !horizontal && pass.Yielding ? c.YieldH : 0f;
			float past = this.Flow.Where(c => c.Stretches(horizontal, this.Data.Align))
				.Select(c => Math.Min(c.Need(horizontal), c.Min(horizontal)) - Yield(c) - (size - c.Data.MarginAt(lead) - c.Data.MarginAt(trail)))
				.DefaultIfEmpty(0f).Max();
			foreach (LayoutNode child in this.Flow)
			{
				float offset = LayoutNode.Start(child.Floor, horizontal) - floorStart;
				float childFloor = LayoutNode.Size(child.Floor, horizontal);
				float need = child.Need(horizontal);
				float pos;
				float length;
				if (child.Stretches(horizontal, this.Data.Align))
				{
					pos = start + child.Data.MarginAt(lead);
					float stretched = size - child.Data.MarginAt(lead) - child.Data.MarginAt(trail) + Math.Max(0f, past);
					// Stretched to the box's size, down to its own least (CrossLeast), not held at its English size (E20)
					length = Math.Max(Math.Min(need, child.Min(horizontal)) - Yield(child), Math.Min(stretched, pass.MostSize(child, horizontal) ?? float.MaxValue));
				}
				else
				{
					// A button beside a button that takes a second line is as much taller, centred or not (D7)
					length = FlexNode.IsButton(child) ? Math.Max(need, childFloor + buttonsGrown) : need;
					switch (this.CrossAlign(child))
					{
						case "center":
							pos = start + offset + (grown / 2f) - ((length - childFloor) / 2f);
							break;
						case "end":
							pos = start + offset + grown - (length - childFloor);
							break;
						default:
							pos = start + offset;
							break;
					}
				}

				if (horizontal)
				{
					child.ArrangeX(pass, pos, length);
				}
				else
				{
					child.ArrangeY(pass, pos, length);
				}
			}

			this.PlaceAbsolute(pass, horizontal);
		}

		/// <summary>
		/// How much taller than drawn the tallest button of a row is (a second line in a language), or 0: the design rule D7: in a row of
		/// buttons (06's profile actions, a dialog's footer), when one button's text takes a second line its sibling buttons grow to the same
		/// height, also where the row centres them; their content stays centred in them as drawn, nothing else moves. 0 across a column, and in
		/// English, where no button takes a second line
		/// </summary>
		private float ButtonsGrown(bool horizontal)
		{
			if (horizontal)
			{
				return 0f;
			}

			float grown = this.Flow.Where(FlexNode.IsButton).Select(c => c.Need(false) - LayoutNode.Size(c.Floor, false)).DefaultIfEmpty(0f).Max();
			return grown > 0.5f ? grown : 0f;
		}

		private static bool IsButton(LayoutNode node) => node.Data.Kind == nameof(ElementKind.Button);

		private void PlaceAbsolute(LayoutPass pass, bool horizontal)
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

	/// <summary>A flex row: its children across.</summary>
	public class RowNode : FlexNode
	{
		public RowNode(ElementData data) : base(data, true)
		{
		}
	}

	/// <summary>
	/// A row that shares its width with the rows of its group (D1, as a label column's texts share theirs: 02's and 07's .mtail, the parts from the
	/// break line on of the Bleed effects and the Status symbols cards): each needs what the widest needs, so both break lines stand at one x in
	/// every language
	/// </summary>
	public sealed class SharedWidthRowNode : RowNode
	{
		public SharedWidthRowNode(ElementData data) : base(data)
		{
		}

		internal override void MeasureWidth(LayoutPass pass)
		{
			base.MeasureWidth(pass);
			this.Widen(pass.GroupNeed(this.Data.Group));
			pass.UseReading("D1", this);
		}
	}

	/// <summary>A flex column, or a block box whose children stack down.</summary>
	public class ColumnNode : FlexNode
	{
		public ColumnNode(ElementData data) : base(data, false)
		{
		}
	}

	/// <summary>A card (the mock-up's .card: its fill and border drawn round a column of rows).</summary>
	public sealed class CardNode : ColumnNode
	{
		public CardNode(ElementData data) : base(data)
		{
		}
	}

	/// <summary>
	/// A scroll area or a list box: it counts its English drawn height, never its hidden rows (README section 3); extra height reaches it
	/// through flex:1. Its rows keep their row height (D6), so their one-line texts stay on one line (a reflow text in a row, a search
	/// result's, wraps and its row grows)
	/// </summary>
	public sealed class ScrollAreaNode : FlexNode
	{
		public ScrollAreaNode(ElementData data) : base(data, data.Layout == "row")
		{
		}

		/// <summary>The list holds more rows than it draws (LayoutPass.RowCounts): it needs their height, and gives it up again where the window has no room.</summary>
		internal override bool GrowsWithRows => this._grown;

		/// <summary>
		/// A flex: 1 list (04's glist and src-box) gives up height below its English height, down to one row and its insets, in a window arranged
		/// below its need (E8; decision (3): a second line's height in its column is taken by the list, which scrolls it); a list without flex
		/// grow, or without a drawn row, gives none
		/// </summary>
		internal override float YieldH
		{
			get
			{
				ElementData row = this.Data.Descendants().FirstOrDefault(d => d.Kind == "ListRow" || d.Layout == "trow");
				if (this.Data.Grow <= 0f || row == null || row.Box.Height <= 0f)
				{
					return 0f;
				}

				return Math.Max(0f, this.MinH - (row.Box.Height + this.InsetStart(false) + this.InsetEnd(false)));
			}
		}

		private bool _grown;

		protected override void AdjustNeeds(LayoutPass pass, bool horizontal)
		{
			if (!horizontal)
			{
				// A list told its row count (06's B6: the card grows to the page bottom, then the list scrolls): its drawn height and a
				// row's height for each row past the drawn ones; it can still shrink back to its drawn height
				List<ElementData> rows = this.Data.Descendants().Where(d => d.Kind == "ListRow").ToList();
				float rowHeight = rows.Count > 0 ? rows[0].Box.Height : 0f;
				int? count = pass.RowCountOf(this.Name);
				float grown = count.HasValue && rowHeight > 0f ? Math.Max(0f, (count.Value - rows.Count) * rowHeight) : 0f;
				this._grown = grown > 0f;
				this.NeedH = this.Floor.Height + grown;
				this.MinH = this.Floor.Height;
			}
		}
	}

	/// <summary>
	/// A window's body that scrolls past the ceiling (03-characters-more-settings-window.html section 1): the window grows with it up to the
	/// ceiling height (672 px), and past that the rest of the window stays pinned while this body keeps its content at its full height and shows
	/// what fits (the scroll offset 0, its top). It needs its content's height, and can give all of it up but its padding
	/// </summary>
	public sealed class ScrollBodyNode : FlexNode
	{
		public ScrollBodyNode(ElementData data) : base(data, false)
		{
		}

		/// <summary>Whether the last arrangement gave it less height than its content needs: it scrolls.</summary>
		public bool Scrolls { get; private set; }

		// It gives up its height through its least already (MinH): nothing more below it (E8)
		internal override float YieldH => 0f;

		protected override void AdjustNeeds(LayoutPass pass, bool horizontal)
		{
			if (!horizontal)
			{
				this.MinH = this.InsetStart(false) + this.InsetEnd(false);
			}
		}

		internal override void ArrangeY(LayoutPass pass, float y, float height)
		{
			// The content stands at its full height from the top; the body shows the part that fits
			base.ArrangeY(pass, y, Math.Max(height, this.NeedH));
			this.Bounds.Height = height;
			this.Scrolls = height < this.NeedH - 0.01f;
		}
	}

	/// <summary>
	/// 02's Dummy canvas (.dprev-canvas, NineCellElement): past the 1024 x 672 ceiling it scales down keeping its ratio
	/// (02-previews-dummy-preview-and-picked-file-states.html 195: 960 x 540 to 795 x 447 so the dialog fits at 821 x 672). Where a
	/// translation takes more height in a capped window (de-DE and ru-RU: the chips' second line, 12.4 px; 09:11Z, the coordinator's decision
	/// (5)) it gives that height up as a body that scrolls past the ceiling does, and its width follows at its drawn ratio, at the body's left
	/// (a narrower canvas sits at the left, DECIDED v9 C1). It can give up all its height but its border
	/// </summary>
	public sealed class ScalingCanvasNode : FlexNode
	{
		public ScalingCanvasNode(ElementData data) : base(data, false)
		{
		}

		// It gives up its height through its least already (MinH): nothing more below it (E8)
		internal override float YieldH => 0f;

		protected override void AdjustNeeds(LayoutPass pass, bool horizontal)
		{
			bool grown = pass.GrownSizes.TryGetValue(this.Name, out SizeF size);
			if (horizontal && grown)
			{
				this.Widen(size.Width);
			}

			if (!horizontal)
			{
				this.NeedH = grown ? Math.Max(this.NeedH, size.Height) : this.NeedH;
				this.MinH = this.InsetStart(false) + this.InsetEnd(false);
			}
		}

		internal override void ArrangeY(LayoutPass pass, float y, float height)
		{
			// The share of its needed size it is given (1: as drawn)
			float scale = this.NeedH > 0.01f ? Math.Min(1f, height / this.NeedH) : 1f;
			if (scale < 0.9999f)
			{
				this.ArrangeX(pass, this.Bounds.X, this.Bounds.Width * scale);
			}

			base.ArrangeY(pass, y, height);
		}
	}

	/// <summary>
	/// A row of equal flex:1;min-width:0 shares (D2, approved unless a mock-up draws otherwise: the segmented options, the wizard's steps): every share needs what its widest
	/// neighbour needs, so they stay equal
	/// </summary>
	public sealed class EqualSharesNode : FlexNode
	{
		public EqualSharesNode(ElementData data) : base(data, true)
		{
		}

		protected override void ChildrenMeasured(LayoutPass pass)
		{
			List<LayoutNode> shares = this.Flow.ToList();
			float growth = shares.Count == 0 ? 0f : shares.Max(c => c.NeedW - c.Floor.Width);
			foreach (LayoutNode share in shares)
			{
				share.Widen(share.Floor.Width + growth);
			}

			pass.UseReading("D2", this);
		}
	}
}
