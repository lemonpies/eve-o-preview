using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	public enum SegmentPosition
	{
		First,
		Middle,
		Last,
		Single
	}

	/// <summary>
	/// A button-style RadioButton drawn whole as a segment in a segmented choice bar.
	/// Fully supports Tab, arrow key navigation, focus cues, and accessible roles.
	/// </summary>
	public class SegmentedButton : RadioButton
	{
		private SegmentPosition _position = SegmentPosition.Middle;

		public SegmentedButton()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.SupportsTransparentBackColor,
				true);

			this.DoubleBuffered = true;
			this.Appearance = Appearance.Button;
			this.FlatStyle = FlatStyle.Flat;
			this.FlatAppearance.BorderSize = 0;
			this.UseVisualStyleBackColor = false;
			this.TextAlign = ContentAlignment.MiddleCenter;
			this.AutoSize = false;
			this.TabStop = true;
		}

		public SegmentPosition Position
		{
			get => this._position;
			set
			{
				if (this._position != value)
				{
					this._position = value;
					this.Invalidate();
				}
			}
		}

		public override Size GetPreferredSize(Size proposedSize)
		{
			if (this.MinimumSize.Width > 0)
			{
				return this.MinimumSize;
			}
			Size text = TextRenderer.MeasureText(this.Text, this.Font);
			return new Size(text.Width + this.LogicalToDeviceUnits(14), this.LogicalToDeviceUnits(24));
		}

		public void AdjustSize()
		{
			this.Size = this.GetPreferredSize(Size.Empty);
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this.Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this.Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			Rectangle r = this.ClientRectangle;
			if (r.Width <= 1 || r.Height <= 1)
			{
				return;
			}

			UiPalette pal = Ui.CurrentPalette;
			Color parentBack = this.Parent?.BackColor ?? pal.CardBack;
			using (SolidBrush back = new SolidBrush(parentBack))
			{
				g.FillRectangle(back, r);
			}

			int radius = Math.Max(2, this.LogicalToDeviceUnits(5));
			Rectangle shape = new Rectangle(0, 0, r.Width - 1, r.Height - 1);
			if (this._position == SegmentPosition.First)
			{
				shape.Width += radius * 2;
			}
			else if (this._position == SegmentPosition.Last)
			{
				shape.X -= radius * 2;
				shape.Width += radius * 2;
			}

			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.SetClip(new Rectangle(0, 0, r.Width, r.Height));

			using (GraphicsPath path = (this._position == SegmentPosition.Middle)
				? CreateRectanglePath(shape)
				: CardControl.CreateRoundedRectanglePath(shape, radius))
			using (SolidBrush fill = new SolidBrush(this.Checked ? pal.AccentSoft : pal.InputBack))
			using (Pen edge = new Pen(this.Checked ? pal.Accent : pal.InputBorder, 1f))
			{
				g.FillPath(fill, path);
				g.DrawPath(edge, path);

				// The edges shared with a neighbour are straight and whole pixels: the end segments' rounded shape is wider than the
				// button and clipped there, so its inner edge is not drawn by the path, and an antialiased path edge is only half a pixel
				// in a middle one. A selected segment shows its accent outline on that side too, an unselected one the normal border
				g.SmoothingMode = SmoothingMode.None;
				if (this._position == SegmentPosition.First || this._position == SegmentPosition.Middle)
				{
					g.DrawLine(edge, r.Width - 1, 0, r.Width - 1, r.Height - 1);
				}

				if (this._position == SegmentPosition.Last || this._position == SegmentPosition.Middle)
				{
					g.DrawLine(edge, 0, 0, 0, r.Height - 1);
				}
			}

			if (this.Focused && this.ShowFocusCues)
			{
				Rectangle focusRect = new Rectangle(2, 2, r.Width - 5, r.Height - 5);
				ControlPaint.DrawFocusRectangle(g, focusRect);
			}

			g.ResetClip();
			g.SmoothingMode = previous;

			Color textColor = !this.Enabled
				? pal.MutedText
				: (this.Checked ? pal.NavSelectedText : pal.BodyText);

			TextRenderer.DrawText(
				g,
				this.Text,
				this.Font,
				r,
				textColor,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
		}

		private static GraphicsPath CreateRectanglePath(Rectangle r)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddRectangle(r);
			return path;
		}
	}

	/// <summary>
	/// A round option button painted whole: surface, circle, dot, and text.
	/// Leaves no native glyph or stripe beside the painted circle.
	/// </summary>
	public class WholeRadioButton : RadioButton
	{
		public const int RoundDiameterLogical = 13;
		public const int RoundLeftLogical = 2;

		public WholeRadioButton()
		{
			this.SetStyle(
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.SupportsTransparentBackColor,
				true);

			this.DoubleBuffered = true;
			this.Appearance = Appearance.Normal;
			this.FlatStyle = FlatStyle.Flat;
			this.FlatAppearance.BorderSize = 0;
			this.UseVisualStyleBackColor = false;
			this.AutoSize = false;
			this.TabStop = true;
		}

		public override Size GetPreferredSize(Size proposedSize)
		{
			Size text = TextRenderer.MeasureText(this.Text, this.Font);
			int d = this.LogicalToDeviceUnits(RoundDiameterLogical);
			int left = this.LogicalToDeviceUnits(RoundLeftLogical);
			int w = left + d + this.LogicalToDeviceUnits(5) + text.Width + this.LogicalToDeviceUnits(3);
			int h = Math.Max(this.LogicalToDeviceUnits(22), d + this.LogicalToDeviceUnits(6));
			return new Size(w, h);
		}

		public void AdjustSize()
		{
			this.Size = this.GetPreferredSize(Size.Empty);
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this.Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this.Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			Rectangle r = this.ClientRectangle;
			if (r.Width <= 1 || r.Height <= 1)
			{
				return;
			}

			UiPalette pal = Ui.CurrentPalette;
			Color backColor = this.BackColor != Color.Transparent ? this.BackColor : (this.Parent?.BackColor ?? pal.CardBack);
			using (SolidBrush back = new SolidBrush(backColor))
			{
				g.FillRectangle(back, r);
			}

			int d = this.LogicalToDeviceUnits(RoundDiameterLogical);
			int x = this.LogicalToDeviceUnits(RoundLeftLogical);
			int y = (r.Height - d) / 2;

			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			using (SolidBrush fill = new SolidBrush(pal.InputBack))
			using (Pen ring = new Pen(this.Checked ? pal.Accent : pal.InputBorder, 1.5f))
			{
				g.FillEllipse(fill, x, y, d, d);
				g.DrawEllipse(ring, x, y, d, d);
			}

			if (this.Checked)
			{
				int dot = Math.Max(4, d - this.LogicalToDeviceUnits(6));
				using (SolidBrush accent = new SolidBrush(pal.Accent))
				{
					g.FillEllipse(accent, x + (d - dot) / 2, y + (d - dot) / 2, dot, dot);
				}
			}

			g.SmoothingMode = previous;

			int textX = x + d + this.LogicalToDeviceUnits(5);
			Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, r.Width - textX), r.Height);
			Color textColor = !this.Enabled
				? pal.MutedText
				: (this.Checked ? pal.HeadingText : pal.BodyText);

			TextRenderer.DrawText(
				g,
				this.Text,
				this.Font,
				textRect,
				textColor,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

			if (this.Focused && this.ShowFocusCues)
			{
				Rectangle focusRect = new Rectangle(textX - 1, (r.Height - textRect.Height) / 2 + 1, textRect.Width, textRect.Height - 2);
				ControlPaint.DrawFocusRectangle(g, focusRect);
			}
		}
	}

	/// <summary>
	/// Composite control managing segmented choices and providing rule 11 grid alignment.
	/// </summary>
	public class SegmentedChoiceControl : FlowLayoutPanel
	{
		private readonly List<SegmentedButton> _buttons = new List<SegmentedButton>();
		private bool _suppressEvents;

		public event EventHandler SelectedIndexChanged;

		public SegmentedChoiceControl()
		{
			this.FlowDirection = FlowDirection.LeftToRight;
			this.WrapContents = false;
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Margin = new Padding(0);
			this.Padding = new Padding(0);
		}

		public SegmentedChoiceControl(string[] options) : this()
		{
			this.SetOptions(options);
		}

		public IReadOnlyList<SegmentedButton> Buttons => this._buttons;

		public int SelectedIndex
		{
			get
			{
				for (int i = 0; i < this._buttons.Count; i++)
				{
					if (this._buttons[i].Checked)
					{
						return i;
					}
				}
				return -1;
			}
			set
			{
				if (value >= 0 && value < this._buttons.Count)
				{
					this._buttons[value].Checked = true;
				}
			}
		}

		public string SelectedItem => (this.SelectedIndex >= 0) ? this._buttons[this.SelectedIndex].Text : null;

		public void SetOptions(string[] options)
		{
			this.SuspendLayout();
			this.Controls.Clear();
			this._buttons.Clear();

			for (int i = 0; i < options.Length; i++)
			{
				SegmentPosition pos = (options.Length == 1) ? SegmentPosition.Single
					: (i == 0) ? SegmentPosition.First
					: (i == options.Length - 1) ? SegmentPosition.Last
					: SegmentPosition.Middle;

				SegmentedButton button = new SegmentedButton
				{
					Name = $"SegmentOption_{i}",
					Text = options[i],
					Position = pos,
					Margin = new Padding(0)
				};
				button.AdjustSize();

				int index = i;
				button.CheckedChanged += (s, e) =>
				{
					if (!this._suppressEvents && button.Checked)
					{
						this.SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
					}
				};

				this._buttons.Add(button);
				this.Controls.Add(button);
			}

			this._suppressEvents = true;
			try
			{
				if (this._buttons.Count > 0)
				{
					this._buttons[0].Checked = true;
				}
			}
			finally
			{
				this._suppressEvents = false;
			}

			this.ResumeLayout(true);
		}

		/// <summary>
		/// Rule 11: the choice at one place is as wide in every row as the widest text there. A width an option had (a text of another
		/// language) is let go first, so the call also fits the options again after their texts changed.
		/// </summary>
		public static void FitRule11Options(IEnumerable<RadioButton[]> rows)
		{
			List<RadioButton[]> all = rows.ToList();
			foreach (RadioButton radio in all.SelectMany(options => options))
			{
				radio.MinimumSize = Size.Empty;
				radio.MaximumSize = Size.Empty;
			}

			int maxOptions = all.Max(options => options.Length);
			for (int i = 0; i < maxOptions; i++)
			{
				int maxW = all.Where(options => i < options.Length).Max(options => options[i].GetPreferredSize(Size.Empty).Width);
				foreach (RadioButton[] options in all.Where(options => i < options.Length))
				{
					RadioButton radio = options[i];
					radio.MinimumSize = new Size(maxW, radio.Height);
					radio.MaximumSize = new Size(maxW, radio.Height);
					radio.Size = new Size(maxW, radio.Height);
				}
			}
		}

		/// <summary>
		/// A rule 11 grid in the width it has: each label beside its choices when the label column and the choices fit, else each label
		/// above its choices (the choices then take the whole width). Called again whenever the width or the texts change.
		/// </summary>
		public static void FitRule11Grid(TableLayoutPanel grid, int availableWidth)
		{
			List<(Label Label, FlowLayoutPanel Panel)> rows = new List<(Label, FlowLayoutPanel)>();
			for (int i = 0; i + 1 < grid.Controls.Count; i += 2)
			{
				rows.Add(((Label)grid.Controls[i], (FlowLayoutPanel)grid.Controls[i + 1]));
			}

			if (rows.Count == 0)
			{
				return;
			}

			int labelColumn = rows.Max(row => row.Label.GetPreferredSize(Size.Empty).Width + row.Label.Margin.Horizontal);
			int choiceColumn = rows.Max(row => row.Panel.GetPreferredSize(Size.Empty).Width + row.Panel.Margin.Horizontal);
			bool stacked = labelColumn + choiceColumn > availableWidth;
			if (stacked == (grid.GetColumnSpan(rows[0].Label) == 2))
			{
				return;
			}

			int gap = grid.Margin.Top;
			grid.SuspendLayout();
			grid.Controls.Clear();
			grid.RowStyles.Clear();
			grid.RowCount = stacked ? rows.Count * 2 : rows.Count;
			for (int i = 0; i < grid.RowCount; i++)
			{
				grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			}

			for (int r = 0; r < rows.Count; r++)
			{
				Label label = rows[r].Label;
				FlowLayoutPanel panel = rows[r].Panel;
				if (stacked)
				{
					label.Margin = new Padding(0, gap, label.Margin.Right, 0);
					grid.Controls.Add(label, 0, r * 2);
					grid.SetColumnSpan(label, 2);
					grid.Controls.Add(panel, 0, (r * 2) + 1);
					grid.SetColumnSpan(panel, 2);
				}
				else
				{
					label.Margin = new Padding(0, gap + 5, label.Margin.Right, gap);
					grid.Controls.Add(label, 0, r);
					grid.SetColumnSpan(label, 1);
					grid.Controls.Add(panel, 1, r);
					grid.SetColumnSpan(panel, 1);
				}
			}

			grid.ResumeLayout(true);
		}

		/// <summary>
		/// Rule 11: one grid per group, the label column as wide as its longest label, choices aligned across rows.
		/// </summary>
		public static TableLayoutPanel BuildRule11Grid(List<(Label Label, FlowLayoutPanel Panel, RadioButton[] Options)> rows, int rowGap = 2)
		{
			TableLayoutPanel grid = new TableLayoutPanel
			{
				Name = "Rule11ChoiceGrid",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = rows.Count,
				Margin = new Padding(0, rowGap, 0, rowGap),
				Padding = new Padding(0),
				BackColor = Color.Transparent
			};

			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			for (int r = 0; r < rows.Count; r++)
			{
				grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			}

			SegmentedChoiceControl.FitRule11Options(rows.Select(row => row.Options));

			for (int r = 0; r < rows.Count; r++)
			{
				Label label = rows[r].Label;
				label.Parent?.Controls.Remove(label);
				label.AutoSize = true;
				label.Margin = new Padding(0, rowGap + 5, 6, rowGap);
				label.Anchor = AnchorStyles.Left | AnchorStyles.Top;
				grid.Controls.Add(label, 0, r);

				FlowLayoutPanel panel = rows[r].Panel;
				panel.Parent?.Controls.Remove(panel);
				panel.FlowDirection = FlowDirection.LeftToRight;
				panel.WrapContents = false;
				panel.AutoSize = true;
				panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
				panel.Margin = new Padding(0, rowGap, 0, rowGap);
				panel.Padding = new Padding(0);

				RadioButton[] options = rows[r].Options;
				for (int i = 0; i < options.Length; i++)
				{
					RadioButton radio = options[i];
					radio.Margin = new Padding(0);
					if (!panel.Controls.Contains(radio))
					{
						panel.Controls.Add(radio);
					}
				}

				grid.Controls.Add(panel, 1, r);
			}

			return grid;
		}
	}
}
