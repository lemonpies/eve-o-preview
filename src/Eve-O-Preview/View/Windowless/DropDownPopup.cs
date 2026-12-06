using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// An open drop-down's list: one drawn popup window (README section 6) with its own canvas, one element per item. It never takes the
	/// activation from the window it belongs to (the keys stay with the drop-down). Its look (rows, the current and the hovered row, how far it
	/// reaches before it scrolls) is the empty slot StateSlot.OpenList (mockup-missing.md 3): until the drawing is in, its items draw nothing,
	/// its rows stand one box height each, and the window is not shown
	/// </summary>
	public sealed class DropDownPopup : Form
	{
		private const int WS_EX_TOOLWINDOW = 0x00000080;
		private const int WS_EX_NOACTIVATE = 0x08000000;

		private readonly DropDownElement _owner;
		private readonly Canvas _canvas;
		private int _highlighted;

		public DropDownPopup(DropDownElement owner)
		{
			this._owner = owner;
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.AutoScaleMode = AutoScaleMode.None;
			this._canvas = new Canvas { Dock = DockStyle.Fill, TabStop = false, Language = owner.Canvas?.Language ?? EngineFonts.CurrentLanguage };
			this.Controls.Add(this._canvas);
			float width = owner.Bounds.Width;
			float height = owner.Bounds.Height;
			for (int i = 0; i < owner.Items.Count; i++)
			{
				PopupItemElement item = new PopupItemElement(this, i, owner.Items[i].Text);
				this._canvas.Root.Add(item);
				item.Bounds = new RectangleF(0f, i * height, width, height);
			}

			float scale = owner.Canvas?.EngineScale ?? 1f;
			this.ClientSize = new Size(PaintContext.ToDevice(width, scale), PaintContext.ToDevice(owner.Items.Count * height, scale));
			this._highlighted = Math.Max(0, owner.SelectedIndex);
		}

		/// <summary>The list's canvas (its items are its elements: the test seam and the accessibility tree read them).</summary>
		public Canvas ListCanvas => this._canvas;

		/// <summary>The item Enter chooses: the current one when the list opens, moved by the arrows and the pointer.</summary>
		public int Highlighted
		{
			get => this._highlighted;
			set
			{
				this._highlighted = Math.Max(0, Math.Min(this._owner.Items.Count - 1, value));
				this._canvas.Invalidate();
			}
		}

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
				return parameters;
			}
		}

		/// <summary>Shows the list below its box, only once the open list has its drawn look.</summary>
		internal void ShowIfDrawn()
		{
			Canvas canvas = this._owner.Canvas;
			if (!Palette.IsDrawn(StateSlot.OpenList) || canvas == null || !canvas.IsHandleCreated)
			{
				return;
			}

			Rectangle box = canvas.RectangleToScreen(canvas.ToDevice(this._owner.Bounds));
			this.Location = new Point(box.Left, box.Bottom);
			this.Show(canvas.FindForm());
		}

		internal void Choose(int index)
		{
			this._owner.Choose(index);
		}

		/// <summary>One item of the open list.</summary>
		private sealed class PopupItemElement : Element
		{
			private readonly DropDownPopup _popup;
			private readonly int _index;

			public PopupItemElement(DropDownPopup popup, int index, string text)
				: base("Item" + index)
			{
				this._popup = popup;
				this._index = index;
				this.Text = text;
			}

			public override ElementKind Kind => ElementKind.ListRow;

			public override bool TakesPointer => true;

			public override AccessibleRole Role => AccessibleRole.ListItem;

			protected override ElementStates OwnStates => this._popup.Highlighted == this._index ? ElementStates.Selected : ElementStates.None;

			public override void Click(PointF point)
			{
				this._popup.Choose(this._index);
			}

			public override void Activate()
			{
				this._popup.Choose(this._index);
			}

			public override void Paint(PaintContext context)
			{
				// The open list's look is the drawing (StateSlot.OpenList): nothing is drawn until it is in
				StateLook look = Palette.Look(ElementKind.ListRow, StateSlot.OpenList);
				if (look?.Fill != null)
				{
					context.FillRect(this.Bounds, look.Fill.Value);
				}

				if (look?.Text != null)
				{
					context.Text(this.Text, FontRole.Body, look.Text.Value, this.Bounds);
				}
			}
		}
	}
}
