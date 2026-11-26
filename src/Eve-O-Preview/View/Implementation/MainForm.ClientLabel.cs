using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The per-character label (the Characters page's Label column): its place is a setting of the "Where things sit on a preview…" window,
	// and by design its switch and its look are the settings of the Overlay page's card "Custom label" (off by default, the character
	// name's font, colours and outline until changed). The card is built here whole, so it can move to another layout as one piece
	public partial class MainForm
	{
		private ZoomAnchor _clientLabelAnchor = ThumbnailLimits.ClientLabelAnchorDefault;

		public GroupBox ClientLabelGroupBox { get; private set; }
		public CheckBox ClientLabelEnabledCheckBox { get; private set; }
		public Label ClientLabelColorLabel { get; private set; }
		public ColorSwatch ClientLabelColorButton { get; private set; }
		public Label ClientLabelOutlineColorLabel { get; private set; }
		public ColorSwatch ClientLabelOutlineColorButton { get; private set; }
		public Label ClientLabelOutlineSizeLabel { get; private set; }
		public NumericUpDown ClientLabelOutlineSizeNumericEdit { get; private set; }
		public Label ClientLabelFontLabel { get; private set; }
		public FontButton ClientLabelFontButton { get; private set; }

		public Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }
		public Action<bool> ClientLabelEnabledChanged { get; set; }
		public Action<Color> ClientLabelColorChanged { get; set; }
		public Action<Color> ClientLabelOutlineColorChanged { get; set; }
		public Action<int> ClientLabelOutlineSizeChanged { get; set; }
		public Action<Font> ClientLabelFontChanged { get; set; }

		public ZoomAnchor ClientLabelAnchor
		{
			get => this._clientLabelAnchor;
			set
			{
				this._clientLabelAnchor = value;
				this.RefreshPlaceLines();
			}
		}

		public bool ClientLabelEnabled
		{
			get => this.ClientLabelEnabledCheckBox?.Checked ?? false;
			set
			{
				if (this.ClientLabelEnabledCheckBox == null)
				{
					return;
				}

				this.SetWithoutEvents(() => this.ClientLabelEnabledCheckBox.Checked = value);
			}
		}

		public Color ClientLabelColor
		{
			get => this.ClientLabelColorButton?.Value ?? Color.Orange;
			set
			{
				if (this.ClientLabelColorButton == null)
				{
					return;
				}

				this.SetWithoutEvents(() => this.ClientLabelColorButton.Value = value);
			}
		}

		public Color ClientLabelOutlineColor
		{
			get => this.ClientLabelOutlineColorButton?.Value ?? Color.Black;
			set
			{
				if (this.ClientLabelOutlineColorButton == null)
				{
					return;
				}

				this.SetWithoutEvents(() => this.ClientLabelOutlineColorButton.Value = value);
			}
		}

		public int ClientLabelOutlineSize
		{
			get => (int)(this.ClientLabelOutlineSizeNumericEdit?.Value ?? 1);
			set
			{
				if (this.ClientLabelOutlineSizeNumericEdit == null)
				{
					return;
				}

				this.SetWithoutEvents(() => this.ClientLabelOutlineSizeNumericEdit.Value = Math.Max(this.ClientLabelOutlineSizeNumericEdit.Minimum, Math.Min(this.ClientLabelOutlineSizeNumericEdit.Maximum, value)));
			}
		}

		public Font ClientLabelFont
		{
			get => this.ClientLabelFontButton?.Value;
			set
			{
				if (this.ClientLabelFontButton == null || value == null)
				{
					return;
				}

				this.SetWithoutEvents(() => this.ClientLabelFontButton.Value = value);
			}
		}

		// A value pushed from the profile is no edit by the player: the page's controls raise no change for it
		private void SetWithoutEvents(Action set)
		{
			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				set();
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The card "Custom label": the switch, then the font, the colour, the outline colour and the outline size, as the system label's card
		private GroupBox BuildClientLabelCard()
		{
			this.ClientLabelGroupBox = new GroupBox
			{
				Name = "ClientLabelGroupBox",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelGroupBox", "Custom label"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.ClientLabelEnabledCheckBox = new CheckBox
			{
				Name = "ClientLabelEnabledCheckBox",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelEnabledCheckBox", "Show the custom label"),
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.ClientLabelEnabledCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelEnabledChanged?.Invoke(this.ClientLabelEnabledCheckBox.Checked);
			};

			this.ClientLabelFontLabel = this.NewClientLabelCaption("ClientLabelFontLabel", "Font:");
			this.ClientLabelFontButton = new FontButton
			{
				Name = "ClientLabelFontButton",
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 2, 0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.Font", "Font")
			};
			// The font's name and size are its text: as wide as they need
			this.KeepButtonWide(this.ClientLabelFontButton, this.LogicalToDeviceUnits(120));
			this.ClientLabelFontButton.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelFontChanged?.Invoke(this.ClientLabelFontButton.Value);
			};

			this.ClientLabelColorLabel = this.NewClientLabelCaption("ClientLabelColorLabel", "Color:");
			this.ClientLabelColorButton = this.NewClientLabelSwatch("ClientLabelColorButton", Color.Orange, "MainForm.Accessible.ClientLabelColor", "Custom label color");
			this.ClientLabelColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelColorChanged?.Invoke(this.ClientLabelColorButton.Value);
			};

			this.ClientLabelOutlineColorLabel = this.NewClientLabelCaption("ClientLabelOutlineColorLabel", "Outline color:");
			this.ClientLabelOutlineColorButton = this.NewClientLabelSwatch("ClientLabelOutlineColorButton", Color.Black, "MainForm.Accessible.ClientLabelOutlineColor", "Custom label outline color");
			this.ClientLabelOutlineColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelOutlineColorChanged?.Invoke(this.ClientLabelOutlineColorButton.Value);
			};

			this.ClientLabelOutlineSizeLabel = this.NewClientLabelCaption("ClientLabelOutlineSizeLabel", "Outline size:");
			this.ClientLabelOutlineSizeNumericEdit = new NumericUpDown
			{
				Name = "ClientLabelOutlineSizeNumericEdit",
				Minimum = ThumbnailLimits.ClientLabelOutlineSizeMin,
				Maximum = ThumbnailLimits.ClientLabelOutlineSizeMax,
				Increment = 1,
				Value = 1,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.ClientLabelOutlineSizeNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelOutlineSizeChanged?.Invoke((int)this.ClientLabelOutlineSizeNumericEdit.Value);
			};

			flow.Controls.Add(this.ClientLabelEnabledCheckBox);
			flow.Controls.Add(this.NewClientLabelRow(this.ClientLabelFontLabel, this.ClientLabelFontButton));
			flow.Controls.Add(this.NewClientLabelRow(this.ClientLabelColorLabel, this.ClientLabelColorButton));
			flow.Controls.Add(this.NewClientLabelRow(this.ClientLabelOutlineColorLabel, this.ClientLabelOutlineColorButton));
			flow.Controls.Add(this.NewClientLabelRow(this.ClientLabelOutlineSizeLabel, this.ClientLabelOutlineSizeNumericEdit));
			this.ClientLabelGroupBox.Controls.Add(flow);
			return this.ClientLabelGroupBox;
		}

		private Label NewClientLabelCaption(string name, string english)
		{
			return new Label
			{
				Name = name,
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.{name}", english),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
		}

		private ColorSwatch NewClientLabelSwatch(string name, Color value, string accessibleKey, string accessibleEnglish)
		{
			return new ColorSwatch
			{
				Name = name,
				// The Overlay page's own tooltip says what the swatch is for; the swatch's default text (about #000001) is not shown on top
				ToolTipText = null,
				Value = value,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, 1, 2, 0),
				AccessibleName = LocalizationExtensions.GetString(accessibleKey, accessibleEnglish)
			};
		}

		private FlowLayoutPanel NewClientLabelRow(Control caption, Control input)
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			row.Controls.Add(caption);
			row.Controls.Add(input);
			return row;
		}

		private void InitClientLabelToolTips()
		{
			this._overlayToolTip.SetToolTip(this.ClientLabelEnabledCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelEnabledCheckBox.ToolTip",
				"Draw each character's label (the Label column on the Characters page) on its preview, in the font and colours below. A label set while this is off is kept, not drawn. Default: Off"));

			this._overlayToolTip.SetToolTip(this.ClientLabelColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelColorButton.ToolTip",
				"Text color for a character's custom label on previews. Default: Orange"));

			this._overlayToolTip.SetToolTip(this.ClientLabelOutlineColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelOutlineColorButton.ToolTip",
				"Outline color for the custom label. Default: Black"));

			this._overlayToolTip.SetToolTip(this.ClientLabelOutlineSizeNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelOutlineSizeNumericEdit.ToolTip",
				"Outline width in pixels for the custom label (0 to 10). Default: 1"));

			this._overlayToolTip.SetToolTip(this.ClientLabelFontButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelFontButton.ToolTip",
				$"Font used for displaying the custom label on preview overlays. Default: {FontFamily.GenericSansSerif.Name}, 10pt, Bold"));
		}
	}
}
