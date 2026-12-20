using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The previews in 02's monitor box (.mon-box), drawn at their size on the main monitor: the monitor scaled into the box's inside (its
	/// ratio kept, centred), and the previews at the same scale, side by side in rows from its top left, as many as asked and as fit. Each is
	/// drawn as the record draws its .mon-p boxes (their fill, border and radius), 3 px from the monitor's edges and 2 px apart (the drawn
	/// boxes' left 3px, 26px, 49px at 21 px wide). It stands over its box's inside, which it takes at every layout; it takes no pointer
	/// </summary>
	public sealed class MonitorPreviewsElement : Element
	{
		/// <summary>The previews' distance from the monitor's edges and from each other (the drawn .mon-p boxes').</summary>
		public const float Inset = 3f;

		public const float Gap = 2f;

		/// <summary>The least a preview is drawn at, so a small one still shows.</summary>
		public const float Least = 2f;

		private readonly Token? _fill;
		private readonly Token? _border;
		private readonly float _radius;
		private readonly float _boxBorder;
		private Size _monitor;
		private Size _preview;
		private int _asked;

		/// <summary>The previews of a monitor box whose border is boxBorder wide, each drawn in a fill, a border and a radius.</summary>
		public MonitorPreviewsElement(string name, Token? fill, Token? border, float radius, float boxBorder)
			: base(name)
		{
			this._fill = fill;
			this._border = border;
			this._radius = radius;
			this._boxBorder = boxBorder;
		}

		public override ElementKind Kind => ElementKind.Box;

		public override AccessibleRole Role => AccessibleRole.Graphic;

		/// <summary>The previews asked for (each fits or not: Boxes holds the ones that fit).</summary>
		public int Asked => this._asked;

		/// <summary>The monitor's place in the box: its ratio kept, as large as the box's inside holds, centred.</summary>
		public RectangleF Face
		{
			get
			{
				RectangleF inside = this.Bounds;
				if (this._monitor.Width <= 0 || this._monitor.Height <= 0 || inside.Width <= 0f || inside.Height <= 0f)
				{
					return inside;
				}

				float scale = this.Scale;
				float width = this._monitor.Width * scale;
				float height = this._monitor.Height * scale;
				return new RectangleF(inside.Left + ((inside.Width - width) / 2f), inside.Top + ((inside.Height - height) / 2f), width, height);
			}
		}

		/// <summary>The size of one preview in the box: the preview's on the monitor at the monitor's scale, at least Least.</summary>
		public SizeF PreviewSize => new SizeF(Math.Max(Least, this._preview.Width * this.Scale), Math.Max(Least, this._preview.Height * this.Scale));

		/// <summary>The previews drawn: in rows from the monitor's top left, as many as asked and as fit (at least one, held to the monitor).</summary>
		public IReadOnlyList<RectangleF> Boxes
		{
			get
			{
				List<RectangleF> boxes = new List<RectangleF>();
				RectangleF face = this.Face;
				if (this._asked <= 0 || face.Width <= 0f || face.Height <= 0f)
				{
					return boxes;
				}

				SizeF size = this.PreviewSize;
				float right = face.Right - Inset;
				float bottom = face.Bottom - Inset;
				float x = face.Left + Inset;
				float y = face.Top + Inset;
				while (boxes.Count < this._asked)
				{
					if (x + size.Width > right + 0.01f && x > face.Left + Inset)
					{
						x = face.Left + Inset;
						y += size.Height + Gap;
					}

					if (boxes.Count > 0 && (y + size.Height > bottom + 0.01f || x + size.Width > right + 0.01f))
					{
						break;
					}

					// the first stands even where it is larger than the monitor: held to the monitor's inside
					boxes.Add(new RectangleF(x, y, Math.Min(size.Width, Math.Max(Least, right - x)), Math.Min(size.Height, Math.Max(Least, bottom - y))));
					x += size.Width + Gap;
				}

				return boxes;
			}
		}

		// The monitor's scale in the box: as large as the box's inside holds it
		private float Scale
		{
			get
			{
				RectangleF inside = this.Bounds;
				return this._monitor.Width <= 0 || this._monitor.Height <= 0 ? 0f : Math.Min(inside.Width / this._monitor.Width, inside.Height / this._monitor.Height);
			}
		}

		/// <summary>Shows previews of a size on a monitor of a size, as many as asked (as fit).</summary>
		public void Show(Size monitor, Size preview, int count)
		{
			this._monitor = monitor;
			this._preview = preview;
			this._asked = Math.Max(0, count);
			this.TakeBox();
			this.Invalidate();
		}

		internal override void LaidOut()
		{
			this.TakeBox();
		}

		public override void Paint(PaintContext context)
		{
			foreach (RectangleF box in this.Boxes)
			{
				context.Box(box, this._radius, this._fill.HasValue ? this._fill.Value : (Ink?)null, this._border.HasValue ? this._border.Value : (Ink?)null);
			}
		}

		// Over the box's inside (inside its border), where the box is laid out now
		private void TakeBox()
		{
			if (this.Parent == null)
			{
				return;
			}

			RectangleF box = this.Parent.Bounds;
			RectangleF inside = new RectangleF(box.Left + this._boxBorder, box.Top + this._boxBorder, Math.Max(0f, box.Width - (2f * this._boxBorder)), Math.Max(0f, box.Height - (2f * this._boxBorder)));
			if (inside != this.Bounds)
			{
				this.Bounds = inside;
			}
		}
	}
}
