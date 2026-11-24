using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Implementation;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// The one place a preview size is chosen: a Shape list, a slider limited to the shape's sizes, Width and Height boxes, the ratio
	/// lock, and an example box (the main monitor drawn to scale, with a plain rectangle for each character's preview). It holds no
	/// setting: the host hands it a state (SetState) and hears of a choice by Chosen, then reads PreviewSize and RatioLocked. The example
	/// box is plain rectangles drawn in a Paint handler: nothing of a client, never a capture of the screen
	/// </summary>
	public sealed class PreviewSizeEditor : UserControl
	{
		public const string KeyPrefix = "MainForm.PreviewSize.";

		private readonly TableLayoutPanel _layout;
		private readonly Label _shapeLabel;
		private readonly Label _sizeLabel;
		private readonly Label _timesLabel;
		private readonly TickStrip _ticks;
		private readonly ExampleBox _example;
		private readonly FlowLayoutPanel _boxes;
		private readonly FlowLayoutPanel _track;
		private bool _compact;

		private Size _size = new Size(384, 216);
		private Size _minimum = new Size(192, 108);
		private Size _maximum = new Size(960, 540);
		private Size? _clientArea;
		private Size? _monitor;
		// The Monitor shapes the list offers, the main monitor first (none while the host gave no monitor size)
		private IReadOnlyList<PreviewShape> _monitorShapes = Array.Empty<PreviewShape>();
		private int _previews = 1;
		private PreviewShape _shape = PreviewShapes.Default;
		private string _chosenMonitor = "";
		// The ratio the slider keeps while it is dragged: the shape's, or the size's own when the shape has none. It is set when the size or the
		// shape is, never by the slider itself, so a drag does not drift by the rounding of each step
		private double _sliderRatio = PreviewShapes.Default.Ratio;
		private bool _dragging;
		private bool _suppress;

		public PreviewSizeEditor()
		{
			this.Name = "PreviewSizeEditor";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Margin = new Padding(0, 0, 0, 6);

			this._shapeLabel = new Label { Name = "PreviewShapeLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this._sizeLabel = new Label { Name = "PreviewSizeLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this._timesLabel = new Label { Name = "PreviewTimesLabel", AutoSize = true, Margin = new Padding(6, 6, 6, 0), Text = "×" };

			this.ShapeComboBox = new ComboBox
			{
				Name = "PreviewShapeComboBox",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(280),
				Margin = new Padding(0, 1, 0, 1)
			};
			this.ShapeComboBox.SelectedIndexChanged += (sender, e) => this.ShapePicked();

			this.SizeTrackBar = new TrackBar
			{
				Name = "PreviewSizeTrackBar",
				AutoSize = false,
				Width = this.LogicalToDeviceUnits(200),
				Height = this.LogicalToDeviceUnits(24),
				Margin = new Padding(0),
				TickStyle = TickStyle.None,
				TabStop = true,
				AccessibleRole = AccessibleRole.Slider,
				SmallChange = 4,
				LargeChange = 48
			};
			this.SizeTrackBar.MouseDown += (sender, e) => this._dragging = true;
			this.SizeTrackBar.MouseUp += (sender, e) =>
			{
				this._dragging = false;
				if (!this._suppress)
				{
					this.RaiseChosen();
				}
			};
			this.SizeTrackBar.ValueChanged += (sender, e) => this.SliderMoved();
			this._ticks = new TickStrip { Name = "PreviewSizeTicks", Width = this.SizeTrackBar.Width, Height = this.LogicalToDeviceUnits(7), Margin = new Padding(0) };

			this.WidthBox = this.NewBox("PreviewWidthBox");
			this.HeightBox = this.NewBox("PreviewHeightBox");
			this.WidthBox.ValueChanged += (sender, e) => this.BoxTyped(width: true);
			this.HeightBox.ValueChanged += (sender, e) => this.BoxTyped(width: false);

			this.LockToggle = new RatioLockToggle
			{
				Name = "PreviewRatioLockToggle",
				Size = new Size(this.LogicalToDeviceUnits(26), this.LogicalToDeviceUnits(26)),
				Margin = new Padding(8, 0, 0, 0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.ContentTabControl.ThumbnailTabPage.ThumbnailSizeRatioLockToggle.AccessibleName", "Lock aspect ratio")
			};
			this.LockToggle.CheckedChanged += (sender, e) => this.LockToggled();

			this._boxes = new FlowLayoutPanel
			{
				Name = "PreviewSizeBoxes",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0)
			};
			this._boxes.Controls.Add(this.WidthBox);
			this._boxes.Controls.Add(this._timesLabel);
			this._boxes.Controls.Add(this.HeightBox);
			this._boxes.Controls.Add(this.LockToggle);

			this._track = new FlowLayoutPanel
			{
				Name = "PreviewSizeSlider",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0)
			};
			this._track.Controls.Add(this.SizeTrackBar);
			this._track.Controls.Add(this._ticks);

			this.ClientHintLabel = new Label { Name = "PreviewClientHintLabel", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 2, 0, 0) };
			this._example = new ExampleBox
			{
				Name = "PreviewExampleBox",
				Size = new Size(this.LogicalToDeviceUnits(200), this.LogicalToDeviceUnits(80)),
				Margin = new Padding(16, 1, 0, 1)
			};
			// "Hint" in the name is what the Previews page's restyle (MainForm.StyleV6.cs) takes as the sign of a muted label: the grey text
			// colour alone is only read on the first pass, so after one theme change the label would turn to body text
			this.CoverageLabel = new Label { Name = "PreviewCoverageHintLabel",AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 4, 0, 0) };
			this.CoverageLabel.MaximumSize = new Size(this.LogicalToDeviceUnits(680), 0);

			this._layout = new TableLayoutPanel
			{
				Name = "PreviewSizeLayout",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0)
			};
			this.Arrange();
			this.Controls.Add(this._layout);

			this.ApplyTexts();
			this.ShowState();
		}

		// The narrow form the Previews page uses: the shape, the slider and the boxes one under the other, in a column about as wide as the
		// page's other cards, then the example box and the coverage line under them, and no note on the clients' shape. Set once, before the
		// editor is shown
		public bool Compact
		{
			get => this._compact;
			set
			{
				if (this._compact == value)
				{
					return;
				}

				this._compact = value;
				this.Arrange();
				this.ShowState();
			}
		}

		// Report every step of a slider drag, not only the button-up: the Previews page's live previews follow the drag, and the presenter
		// coalesces the save. Off in the wizard
		public bool LiveDrag { get; set; }

		// The cells of the layout, for the wide form or the compact one
		private void Arrange()
		{
			this._layout.SuspendLayout();
			this._layout.Controls.Clear();
			this._layout.ColumnStyles.Clear();
			this._layout.RowStyles.Clear();
			this._layout.ColumnCount = this._compact ? 2 : 4;
			this._layout.RowCount = this._compact ? 5 : 4;
			for (int column = 0; column < this._layout.ColumnCount; column++)
			{
				this._layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			}

			for (int row = 0; row < this._layout.RowCount; row++)
			{
				this._layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			}

			// Left: the shape, then the slider with the two boxes and the lock; right: the example box, as high as those rows; under both: what
			// the example says (the previews' share of the monitor, and the note the host adds)
			this._layout.Controls.Add(this._shapeLabel, 0, 0);
			this._layout.Controls.Add(this.ShapeComboBox, 1, 0);
			this._layout.Controls.Add(this._sizeLabel, 0, 1);
			this._layout.Controls.Add(this._track, 1, 1);
			if (this._compact)
			{
				this._layout.SetColumnSpan(this.ShapeComboBox, 1);
				this._layout.Controls.Add(this._boxes, 1, 2);
				// The example under the boxes, as wide as the two columns, and what it says under it, wrapped to the same width
				this._layout.Controls.Add(this._example, 0, 3);
				this._layout.SetColumnSpan(this._example, 2);
				this._layout.SetRowSpan(this._example, 1);
				this._example.Margin = new Padding(0, 4, 0, 1);
				this._layout.Controls.Add(this.CoverageLabel, 0, 4);
				this._layout.SetColumnSpan(this.CoverageLabel, 2);
				this.CoverageLabel.MaximumSize = new Size(this.LogicalToDeviceUnits(215), 0);
			}
			else
			{
				this._layout.SetColumnSpan(this.ShapeComboBox, 2);
				this._layout.Controls.Add(this._boxes, 2, 1);
				this._layout.Controls.Add(this.ClientHintLabel, 0, 2);
				this._layout.SetColumnSpan(this.ClientHintLabel, 3);
				this._layout.Controls.Add(this._example, 3, 0);
				this._layout.SetColumnSpan(this._example, 1);
				this._layout.SetRowSpan(this._example, 3);
				this._example.Margin = new Padding(16, 1, 0, 1);
				this._layout.Controls.Add(this.CoverageLabel, 0, 3);
				this._layout.SetColumnSpan(this.CoverageLabel, 4);
				this.CoverageLabel.MaximumSize = new Size(this.LogicalToDeviceUnits(680), 0);
			}

			this.SizeTrackBar.Width = this.LogicalToDeviceUnits(this._compact ? 140 : 200);
			this._ticks.Width = this.SizeTrackBar.Width;
			this._layout.ResumeLayout(true);
		}

		public ComboBox ShapeComboBox { get; }
		public TrackBar SizeTrackBar { get; }
		public NumericUpDown WidthBox { get; }
		public NumericUpDown HeightBox { get; }
		public RatioLockToggle LockToggle { get; }
		public Label CoverageLabel { get; }
		// A sentence the host adds after what the example says (the wizard's "Each character can have its own size later."); set before
		// ApplyTexts
		public string Note { get; set; }
		// "Start your EVE clients to match their window shape.": shown while no client's shape is known
		public Label ClientHintLabel { get; }

		// The size the editor shows now, and whether the ratio is locked (read after Chosen)
		public Size PreviewSize => this._size;
		public bool RatioLocked => this.LockToggle.Checked;
		public PreviewShape Shape => this._shape;
		// The device name of the monitor the player picked (or the host handed in), empty when none: not the shape the size happens to match.
		// This is what is saved, so a profile that never named a monitor stays without one
		public string ChosenMonitor => this._chosenMonitor;
		// The size and the lock changed because the player did something. Never raised by SetState
		public event EventHandler Chosen;

		// The preview rectangles the example box draws now (in the box's own coordinates) and the monitor's: what a test checks
		public IReadOnlyList<Rectangle> ExamplePreviews => this._example.PreviewRectangles;
		public Rectangle ExampleMonitor => this._example.MonitorRectangle;

		// The shapes the list offers, in its order: the client's, the monitors' (the main one first), a saved monitor that is not there, the
		// presets, Free, and the Custom one of a size that matches none of them
		public IReadOnlyList<PreviewShape> ShapeEntries
		{
			get
			{
				return this.ShapeComboBox.Items.Cast<ShapeItem>().Select(item => item.Shape).ToList();
			}
		}

		// Where the list takes its monitors: Windows' list of the displays, as the session header and the state snapshot read it. A test sets its
		// own, or none, so it never reads the PC's screens. Read when an editor is made
		internal static Func<IReadOnlyList<PreviewMonitor>> DefaultMonitorSource { get; set; } = PreviewSizeEditor.ReadScreens;

		// The monitors the list offers one entry each for. Used only while the host gives a monitor size (the main monitor's); empty or null:
		// the one entry for that size, as before
		public Func<IReadOnlyList<PreviewMonitor>> MonitorSource { get; set; } = PreviewSizeEditor.DefaultMonitorSource;

		private static IReadOnlyList<PreviewMonitor> ReadScreens()
		{
			return Screen.AllScreens.Select(screen => new PreviewMonitor(screen.DeviceName, screen.Bounds.Size, screen.Primary)).ToList();
		}

		// savedMonitor: the device name of the monitor the size was chosen for (Shape.MonitorName when it was chosen); empty for a profile
		// that has none. A name no monitor has now gives the main monitor's size under that name (see PreviewShapes.ShapeOf). null: the host
		// does not say, so the monitor this editor showed last stays the choice while it is there and the size still has its shape
		public void SetState(Size size, bool locked, Size minimum, Size maximum, Size? clientArea, Size? monitor, int previews, string savedMonitor = null)
		{
			bool before = this._suppress;
			this._suppress = true;
			try
			{
				if (savedMonitor != null)
				{
					this._chosenMonitor = savedMonitor;
				}
				else if (this.ChosenMonitorIsThere())
				{
					savedMonitor = this._chosenMonitor;
				}

				this._minimum = minimum;
				this._maximum = maximum;
				this._clientArea = PreviewSizeEditor.Usable(clientArea);
				this._monitor = PreviewSizeEditor.Usable(monitor);
				this._monitorShapes = this._monitor.HasValue
					? PreviewShapes.MonitorShapes(this.MonitorSource?.Invoke(), this._monitor)
					: Array.Empty<PreviewShape>();
				this._previews = Math.Max(1, previews);
				this._size = (size.Width > 0) && (size.Height > 0) ? size : PreviewShapes.SuggestedSize(PreviewShapes.Default, minimum, maximum);
				this._shape = PreviewShapes.ShapeOf(this._size, this.Candidates(), this._monitorShapes, savedMonitor);
				this.LockToggle.Checked = locked;
				this.ShowState();
			}
			finally
			{
				this._suppress = before;
			}
		}

		// The number of previews the example draws (at least one): what the host expects to be on screen. It feeds only the picture and the
		// coverage line, never the size, the limits or anything that is saved. The Previews page gives the clients running now; the wizard
		// the characters it knows, as it cannot tell which would run
		public void SetPreviewCount(int previews)
		{
			this._previews = Math.Max(1, previews);
			this.RefreshExample();
		}

		// The texts, in the language now set. The list's entries carry sizes, so they are made again
		public void ApplyTexts()
		{
			this._shapeLabel.Text = this.Phrase("ShapeLabel", "Shape:");
			this._sizeLabel.Text = this.Phrase("SizeLabel", "Size:");
			this.WidthBox.AccessibleName = this.Phrase("WidthLabel", "Width:");
			this.HeightBox.AccessibleName = this.Phrase("HeightLabel", "Height:");
			this.ClientHintLabel.Text = this.Phrase("ClientHint", "Start your EVE clients to match their window shape.");
			this.SizeTrackBar.AccessibleName = LocalizationExtensions.GetString("MainForm.ContentTabControl.ThumbnailTabPage.ThumbnailScaleTrackBar.AccessibleName", "Preview scale");
			this.LockToggle.AccessibleName = LocalizationExtensions.GetString("MainForm.ContentTabControl.ThumbnailTabPage.ThumbnailSizeRatioLockToggle.AccessibleName", "Lock aspect ratio");
			bool before = this._suppress;
			this._suppress = true;
			try
			{
				this.RefreshShapeList();
				this.RefreshCoverage();
			}
			finally
			{
				this._suppress = before;
			}
		}

		private string Phrase(string key, string english)
		{
			return LocalizationExtensions.GetString(PreviewSizeEditor.KeyPrefix + key, english);
		}

		private string Phrase(string key, string english, params object[] arguments)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString(PreviewSizeEditor.KeyPrefix + key, english), english, arguments);
		}

		private static Size? Usable(Size? size)
		{
			return (size.HasValue && (size.Value.Width > 0) && (size.Value.Height > 0)) ? size : null;
		}

		private NumericUpDown NewBox(string name)
		{
			NumericUpDown box = new NumericUpDown
			{
				Name = name,
				Minimum = 1,
				Maximum = 99999,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 1, 0, 1),
				TextAlign = HorizontalAlignment.Right
			};
			PreviewSizeEditor.RemoveSpinButtons(box);
			return box;
		}

		// A typed box has no up and down buttons (as on the Previews page)
		private static void RemoveSpinButtons(NumericUpDown numeric)
		{
			void Adjust()
			{
				if (numeric.Controls.Count > 0)
				{
					numeric.Controls[0].Visible = false;
					numeric.Controls[0].Enabled = false;
					if (numeric.Controls.Count > 1)
					{
						numeric.Controls[1].Width = numeric.ClientSize.Width - numeric.Controls[1].Left;
					}
				}
			}

			Adjust();
			numeric.HandleCreated += (sender, e) => Adjust();
			numeric.Resize += (sender, e) => Adjust();
			numeric.Layout += (sender, e) => Adjust();
		}

		// The entries that stand for the player's own EVE window and monitors, then the presets: the order a size is matched in
		// A saved or picked monitor name that the list still offers (an empty name is none, so not there)
		private bool ChosenMonitorIsThere()
		{
			return (this._chosenMonitor.Length > 0)
				&& this._monitorShapes.Any(known => string.Equals(known.MonitorName, this._chosenMonitor, StringComparison.OrdinalIgnoreCase));
		}

		private IEnumerable<PreviewShape> Candidates()
		{
			if (this._clientArea.HasValue)
			{
				yield return new PreviewShape(PreviewShapeKind.EveWindow, this._clientArea.Value.Width, this._clientArea.Value.Height);
			}

			foreach (PreviewShape monitor in this._monitorShapes)
			{
				yield return monitor;
			}

			foreach (PreviewShape preset in PreviewShapes.Presets)
			{
				yield return preset;
			}
		}

		private string TextOf(PreviewShape shape)
		{
			switch (shape.Kind)
			{
				case PreviewShapeKind.EveWindow:
					return this.Phrase("ShapeEveWindow", "Like my EVE window ({0} × {1})", shape.Width, shape.Height);
				case PreviewShapeKind.Monitor:
					return this.MonitorText(shape);
				case PreviewShapeKind.Free:
					return this.Phrase("ShapeFree", "Free");
				case PreviewShapeKind.Custom:
					return this.Phrase("ShapeCustom", "Custom ({0})", PreviewShapes.RatioText(shape.Width, shape.Height));
				default:
					return shape.Width + ":" + shape.Height;
			}
		}

		// A monitor's entry. With one monitor it is "Like my main monitor"; with several each is named by its device name, the main one as
		// such. A saved monitor that is not there says so, and which size it stands for now
		private string MonitorText(PreviewShape shape)
		{
			if (PreviewShapes.IsGoneMonitor(shape, this._monitorShapes))
			{
				return this.Phrase("ShapeMonitorGone", "Like {0}, not connected (my main monitor's {1} × {2} for now)", PreviewShapes.DisplayName(shape.MonitorName), shape.Width, shape.Height);
			}

			if ((shape.MonitorName == null) || (this._monitorShapes.Count < 2))
			{
				return this.Phrase("ShapeMonitor", "Like my main monitor ({0} × {1})", shape.Width, shape.Height);
			}

			string name = PreviewShapes.DisplayName(shape.MonitorName);
			return shape.Equals(this._monitorShapes[0])
				? this.Phrase("ShapeMonitorMain", "Like {0}, my main monitor ({1} × {2})", name, shape.Width, shape.Height)
				: this.Phrase("ShapeMonitorNamed", "Like {0} ({1} × {2})", name, shape.Width, shape.Height);
		}

		// The monitor the example box draws and the coverage is of: the one the shape is for, else the main one
		private Size ExampleMonitorSize()
		{
			if (this._shape.Kind == PreviewShapeKind.Monitor)
			{
				return new Size(this._shape.Width, this._shape.Height);
			}

			return this._monitor ?? new Size(1920, 1080);
		}

		// Every change of the state ends here: the list, the slider, the boxes, the example and what it says, all from the size and the shape
		private void ShowState()
		{
			bool before = this._suppress;
			this._suppress = true;
			try
			{
				this._sliderRatio = this._shape.HasRatio ? this._shape.Ratio : (double)this._size.Width / this._size.Height;
				this.RefreshShapeList();
				this.RefreshSlider();
				this.RefreshBoxes();
				this.RefreshExample();
				this.ClientHintLabel.Visible = !this._clientArea.HasValue;
			}
			finally
			{
				this._suppress = before;
			}
		}

		private void RefreshShapeList()
		{
			List<PreviewShape> entries = new List<PreviewShape>();
			if (this._clientArea.HasValue)
			{
				entries.Add(new PreviewShape(PreviewShapeKind.EveWindow, this._clientArea.Value.Width, this._clientArea.Value.Height));
			}

			entries.AddRange(this._monitorShapes);
			if (PreviewShapes.IsGoneMonitor(this._shape, this._monitorShapes))
			{
				// The saved choice of a monitor that is not there: shown, and selected, while it is the choice
				entries.Add(this._shape);
			}

			entries.AddRange(PreviewShapes.Presets);
			entries.Add(PreviewShapes.Free);
			if (this._shape.Kind == PreviewShapeKind.Custom)
			{
				entries.Add(this._shape);
			}

			this.ShapeComboBox.BeginUpdate();
			try
			{
				this.ShapeComboBox.Items.Clear();
				int selected = -1;
				for (int index = 0; index < entries.Count; index++)
				{
					this.ShapeComboBox.Items.Add(new ShapeItem(entries[index], this.TextOf(entries[index])));
					if (entries[index].Equals(this._shape))
					{
						selected = index;
					}
				}

				this.ShapeComboBox.SelectedIndex = selected;
			}
			finally
			{
				this.ShapeComboBox.EndUpdate();
			}

			int widest = 0;
			foreach (object item in this.ShapeComboBox.Items)
			{
				widest = Math.Max(widest, TextRenderer.MeasureText(item.ToString(), this.ShapeComboBox.Font).Width);
			}

			// The box is as wide as its longest entry (a language's words for "Like my main monitor (2560 x 1440)" differ a lot), the arrow included
			// (the compact form keeps it narrow: the drop-down list is as wide as the longest entry anyway)
			int wanted = Math.Max(this.LogicalToDeviceUnits(240), widest + this.LogicalToDeviceUnits(40));
			this.ShapeComboBox.Width = this._compact ? this.LogicalToDeviceUnits(170) : wanted;
			this.ShapeComboBox.DropDownWidth = Math.Max(this.ShapeComboBox.Width, widest + SystemInformation.VerticalScrollBarWidth + 8);
		}

		private void RefreshSlider()
		{
			(int low, int high) = PreviewShapes.WidthRange(this._sliderRatio, this._minimum, this._maximum);
			this.SizeTrackBar.Minimum = low;
			this.SizeTrackBar.Maximum = Math.Max(low, high);
			this.SizeTrackBar.Value = Math.Min(Math.Max(this._size.Width, this.SizeTrackBar.Minimum), this.SizeTrackBar.Maximum);
			this._ticks.Set(this.SizeTrackBar.Minimum, this.SizeTrackBar.Maximum, PreviewShapes.TickWidths);
		}

		private void RefreshBoxes()
		{
			this.WidthBox.Minimum = Math.Max(1, this._minimum.Width);
			this.WidthBox.Maximum = Math.Max(this.WidthBox.Minimum, this._maximum.Width);
			this.HeightBox.Minimum = Math.Max(1, this._minimum.Height);
			this.HeightBox.Maximum = Math.Max(this.HeightBox.Minimum, this._maximum.Height);
			this.WidthBox.Value = Math.Min(Math.Max(this._size.Width, this.WidthBox.Minimum), this.WidthBox.Maximum);
			this.HeightBox.Value = Math.Min(Math.Max(this._size.Height, this.HeightBox.Minimum), this.HeightBox.Maximum);
		}

		private void RefreshExample()
		{
			this._example.Set(this.ExampleMonitorSize(), this._size, this._previews);
			this.RefreshCoverage();
		}

		private void RefreshCoverage()
		{
			Size monitor = this.ExampleMonitorSize();
			int percent = PreviewShapes.CoveragePercent(this._previews, this._size, monitor);
			string coverage = this.Phrase("Coverage", "Your previews would cover about {0}% of this monitor.", percent);
			this.CoverageLabel.Text = string.IsNullOrEmpty(this.Note) ? coverage : coverage + " " + this.Note;
		}

		private void RaiseChosen()
		{
			this.Chosen?.Invoke(this, EventArgs.Empty);
		}

		// A shape picked from the list: its sizes only from now on, the width kept (both scaled to fit the limits when the shape needs it),
		// and the lock on. Free: the lock off, the size as it is
		private void ShapePicked()
		{
			if (this._suppress || !(this.ShapeComboBox.SelectedItem is ShapeItem item))
			{
				return;
			}

			PreviewShape shape = item.Shape;
			string chosen = shape.MonitorName ?? "";
			if (shape.Equals(this._shape))
			{
				// The shape the size already matched, now picked on purpose: a monitor entry becomes the saved choice
				if (!string.Equals(chosen, this._chosenMonitor, StringComparison.Ordinal))
				{
					this._chosenMonitor = chosen;
					this.RaiseChosen();
				}

				return;
			}

			this._shape = shape;
			this._chosenMonitor = chosen;
			bool before = this._suppress;
			this._suppress = true;
			try
			{
				if (shape.HasRatio)
				{
					this._size = PreviewShapes.ClampKeepingRatio(new Size(this._size.Width, PreviewShapes.HeightFor(shape.Ratio, this._size.Width)), shape.Ratio, this._minimum, this._maximum);
					this.LockToggle.Checked = true;
				}
				else
				{
					this.LockToggle.Checked = false;
				}

				this.ShowState();
			}
			finally
			{
				this._suppress = before;
			}

			this.RaiseChosen();
		}

		// The slider moved: the width is its value and the height follows in the ratio it keeps; the shape stays. A drag reports once, when
		// the button is let go (a save for every step of it would be a save per pixel); the keys report at once
		private void SliderMoved()
		{
			if (this._suppress)
			{
				return;
			}

			int width = this.SizeTrackBar.Value;
			Size size = PreviewShapes.ClampKeepingRatio(new Size(width, PreviewShapes.HeightFor(this._sliderRatio, width)), this._sliderRatio, this._minimum, this._maximum);
			bool before = this._suppress;
			this._suppress = true;
			try
			{
				this._size = size;
				this.RefreshBoxes();
				this.RefreshExample();
			}
			finally
			{
				this._suppress = before;
			}

			// A drag whose button-up the slider never saw (the window lost the mouse) must not hold the report back for good
			if (this._dragging && (Control.MouseButtons == MouseButtons.None))
			{
				this._dragging = false;
			}

			if (!this._dragging || this.LiveDrag)
			{
				this.RaiseChosen();
			}
		}

		// A value typed into a box. With the lock on the other box follows from the shape (and both scale to fit the limits); with it off only
		// that box changes and the shape is looked for again
		private void BoxTyped(bool width)
		{
			if (this._suppress)
			{
				return;
			}

			int typedWidth = (int)this.WidthBox.Value;
			int typedHeight = (int)this.HeightBox.Value;
			Size size;
			if (this.LockToggle.Checked)
			{
				double ratio = this._shape.HasRatio ? this._shape.Ratio : (double)this._size.Width / this._size.Height;
				size = width
					? new Size(typedWidth, PreviewShapes.HeightFor(ratio, typedWidth))
					: new Size((int)Math.Round(typedHeight * ratio), typedHeight);
				size = PreviewShapes.ClampKeepingRatio(size, ratio, this._minimum, this._maximum);
			}
			else
			{
				size = PreviewShapes.ClampEach(new Size(width ? typedWidth : this._size.Width, width ? this._size.Height : typedHeight), this._minimum, this._maximum);
			}

			bool before = this._suppress;
			this._suppress = true;
			try
			{
				this._size = size;
				if (!this.LockToggle.Checked)
				{
					// A monitor still there stays the choice while the size keeps its ratio; a gone one is a choice the typing replaces
					string monitor = this.ChosenMonitorIsThere() ? this._chosenMonitor : null;
					this._shape = PreviewShapes.ShapeOf(size, this.Candidates(), this._monitorShapes, monitor);
					if (!string.Equals(this._shape.MonitorName ?? "", this._chosenMonitor, StringComparison.OrdinalIgnoreCase))
					{
						this._chosenMonitor = "";
					}
				}

				this.ShowState();
			}
			finally
			{
				this._suppress = before;
			}

			this.RaiseChosen();
		}

		// The lock: on, it locks the shape the size has now (a Free or Custom size is looked up among the shapes again)
		private void LockToggled()
		{
			if (this._suppress)
			{
				return;
			}

			bool before = this._suppress;
			this._suppress = true;
			try
			{
				if (this.LockToggle.Checked && (this._shape.Kind == PreviewShapeKind.Free))
				{
					this._shape = PreviewShapes.ShapeOf(this._size, this.Candidates());
				}

				this.ShowState();
			}
			finally
			{
				this._suppress = before;
			}

			this.RaiseChosen();
		}

		// An entry of the Shape list: the shape and the words that name it
		private sealed class ShapeItem
		{
			public ShapeItem(PreviewShape shape, string text)
			{
				this.Shape = shape;
				this.Text = text;
			}

			public PreviewShape Shape { get; }
			private string Text { get; }

			public override string ToString()
			{
				return this.Text;
			}
		}

		// The small marks under the slider at the old Small, Medium and Large widths (question 3): the slider's own ticks sit at even steps
		// only, so these are drawn here, as far from the ends as the slider's thumb travels
		private sealed class TickStrip : Control
		{
			private int _minimum;
			private int _maximum;
			private int[] _widths = Array.Empty<int>();

			public TickStrip()
			{
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
				this.TabStop = false;
				this.BackColor = Color.Transparent;
			}

			public void Set(int minimum, int maximum, int[] widths)
			{
				this._minimum = minimum;
				this._maximum = maximum;
				this._widths = widths;
				this.Invalidate();
			}

			// Where a width's mark is, in this control's coordinates; -1 when the slider's range doesn't hold it
			public int XOf(int width)
			{
				if ((this._maximum <= this._minimum) || (width < this._minimum) || (width > this._maximum))
				{
					return -1;
				}

				int pad = this.LogicalToDeviceUnits(7);
				double share = (double)(width - this._minimum) / (this._maximum - this._minimum);
				return pad + (int)Math.Round(share * (this.Width - (2 * pad)));
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				UiPalette palette = Ui.CurrentPalette;
				using (Pen pen = new Pen(palette.MutedText, 1f))
				{
					foreach (int width in this._widths)
					{
						int x = this.XOf(width);
						if (x >= 0)
						{
							e.Graphics.DrawLine(pen, x, 0, x, this.Height - 2);
						}
					}
				}
			}
		}

		// The example: the main monitor to scale, and a plain rectangle for each character's preview in a row from its top left
		private sealed class ExampleBox : Control
		{
			private Size _monitor = new Size(1920, 1080);
			private Size _preview = new Size(384, 216);
			private int _count = 1;

			public ExampleBox()
			{
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
				this.TabStop = false;
			}

			public IReadOnlyList<Rectangle> PreviewRectangles => this.PlaceExample().Previews;
			public Rectangle MonitorRectangle => this.PlaceExample().Monitor;

			// The monitor and the previews inside the box, less the one pixel its outline takes at the right and the bottom
			private (Rectangle Monitor, IReadOnlyList<Rectangle> Previews) PlaceExample()
			{
				return PreviewShapes.ExampleLayout(this._monitor, this._preview, this._count, new Size(this.ClientSize.Width - 1, this.ClientSize.Height - 1));
			}

			public void Set(Size monitor, Size preview, int count)
			{
				this._monitor = monitor;
				this._preview = preview;
				this._count = count;
				this.Invalidate();
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				UiPalette palette = Ui.CurrentPalette;
				(Rectangle screen, IReadOnlyList<Rectangle> previews) = this.PlaceExample();
				using (SolidBrush screenBrush = new SolidBrush(palette.InputBack))
				using (Pen screenPen = new Pen(palette.ButtonBorder, 1f))
				using (SolidBrush previewBrush = new SolidBrush(Color.FromArgb(160, palette.Accent)))
				using (Pen previewPen = new Pen(palette.Accent, 1f))
				{
					e.Graphics.FillRectangle(screenBrush, screen);
					foreach (Rectangle preview in previews)
					{
						e.Graphics.FillRectangle(previewBrush, preview);
						e.Graphics.DrawRectangle(previewPen, preview.X, preview.Y, Math.Max(0, preview.Width - 1), Math.Max(0, preview.Height - 1));
					}

					e.Graphics.DrawRectangle(screenPen, screen.X, screen.Y, Math.Max(0, screen.Width - 1), Math.Max(0, screen.Height - 1));
				}
			}
		}
	}
}
