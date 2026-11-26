using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The Custom label, each character's own text (the Characters page's Custom label column): by design its switch and its look are
	// settings of their own (off by default, the character name's font, colours and outline until changed), and by design they are the
	// Custom label's row of the Overlay page's components, with its place in the row's Position dropdown
	public partial class MainForm
	{
		private ZoomAnchor _clientLabelAnchor = ThumbnailLimits.ClientLabelAnchorDefault;

		public CheckBox ClientLabelEnabledCheckBox { get; private set; }
		public ColorSwatch ClientLabelColorButton { get; private set; }
		public ColorSwatch ClientLabelOutlineColorButton { get; private set; }
		public NumericUpDown ClientLabelOutlineSizeNumericEdit { get; private set; }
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

		// The Custom label's row of the Overlay page's components: its box, size, font, colours and outline; its place is the row's
		// Position dropdown
		private void BuildClientLabelControls()
		{
			this.ClientLabelEnabledCheckBox = new CheckBox
			{
				Name = "ClientLabelEnabledCheckBox",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelEnabledCheckBox", "Custom label"),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 1)
			};
			this.ClientLabelEnabledCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelEnabledChanged?.Invoke(this.ClientLabelEnabledCheckBox.Checked);
			};

			this.ClientLabelFontButton = new FontButton
			{
				Name = "ClientLabelFontButton",
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.Font", "Font")
			};
			this.ClientLabelFontButton.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelFontChanged?.Invoke(this.ClientLabelFontButton.Value);
			};
			this.ClientLabelSizeSlider = this.BuildFontSizeSlider(this.ClientLabelFontButton, "ClientLabelSizeSlider");

			this.ClientLabelColorButton = this.NewClientLabelSwatch("ClientLabelColorButton", Color.Orange, "MainForm.Accessible.ClientLabelColor", "Custom label color");
			this.ClientLabelColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelColorChanged?.Invoke(this.ClientLabelColorButton.Value);
			};

			this.ClientLabelOutlineColorButton = this.NewClientLabelSwatch("ClientLabelOutlineColorButton", Color.Black, "MainForm.Accessible.ClientLabelOutlineColor", "Custom label outline color");
			this.ClientLabelOutlineColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelOutlineColorChanged?.Invoke(this.ClientLabelOutlineColorButton.Value);
			};

			this.ClientLabelOutlineSizeNumericEdit = new NumericUpDown
			{
				Name = "ClientLabelOutlineSizeNumericEdit",
				Minimum = ThumbnailLimits.ClientLabelOutlineSizeMin,
				Maximum = ThumbnailLimits.ClientLabelOutlineSizeMax,
				Increment = 1,
				Value = 1
			};
			this.ClientLabelOutlineSizeNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ClientLabelOutlineSizeChanged?.Invoke((int)this.ClientLabelOutlineSizeNumericEdit.Value);
			};
		}

		private ColorSwatch NewClientLabelSwatch(string name, Color value, string accessibleKey, string accessibleEnglish)
		{
			ColorSwatch swatch = new ColorSwatch
			{
				Name = name,
				// The Overlay page's own tooltip says what the swatch is for; the swatch's default text (about #000001) is not shown on top
				ToolTipText = null,
				Value = value
			};
			return this.StyleSwatch(swatch, accessibleKey, accessibleEnglish);
		}

		private void InitClientLabelToolTips()
		{
			this._overlayToolTip.SetToolTip(this.ClientLabelEnabledCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelEnabledCheckBox.ToolTip",
				"Draw each character's custom label (the Custom label column on the Characters page) on its preview, in the font and colors of this row. A custom label set while this is off is kept, not drawn. Default: Off"));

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
