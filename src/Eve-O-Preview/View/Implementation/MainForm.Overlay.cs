using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private readonly Dictionary<ViewZoomAnchor, RadioButton> _overlayLabelMap;
		private readonly Dictionary<ViewZoomAnchor, RadioButton> _cycleGroupIndicatorMap;
		private ViewZoomAnchor _cachedOverlayLabelAnchor;
		private ViewZoomAnchor _cachedCycleGroupIndicatorAnchor;

		public Label OverlayIntroLabel { get; private set; }
		public GroupBox CharacterLabelGroupBox { get; private set; }
		public GroupBox HighlightGroupBox { get; private set; }
		public GroupBox SystemLabelGroupBox { get; private set; }
		public GroupBox AlertsAndMarkersGroupBox { get; private set; }

		public AnchorPicker OverlayLabelAnchorPicker { get; private set; }
		public AnchorPicker CycleGroupIndicatorAnchorPicker { get; private set; }

		public Control OverlayLabelAnchorPanel => this.OverlayLabelAnchorPicker;
		public Control CycleGroupIndicatorAnchorPanel => this.CycleGroupIndicatorAnchorPicker;

		public Label OverlayLabelOutlineSizeLabel { get; private set; }
		public Label ActiveClientOutlineStyleLabel { get; private set; }
		public ComboBox ActiveClientOutlineStyleComboControl => this.ActiveClientOutlineStyleCombo;

		public Label HighlightThicknessLabel { get; private set; }
		public NumericUpDown ActiveClientHighlightThicknessNumericEdit { get; private set; }

		public Label SystemNameLabelAnchorLabel { get; private set; }
		public AnchorPicker SystemNameLabelAnchorPicker { get; private set; }

		public Label SystemNameLabelColorLabel { get; private set; }
		public ColorSwatch SystemNameLabelColorButton { get; private set; }

		public Label SystemNameLabelOutlineColorLabel { get; private set; }
		public ColorSwatch SystemNameLabelOutlineColorButton { get; private set; }

		public Label SystemNameLabelOutlineSizeLabel { get; private set; }
		public NumericUpDown SystemNameLabelOutlineSizeNumericEdit { get; private set; }

		public Label SystemNameLabelFontLabel { get; private set; }
		public FontButton SystemNameLabelFontButton { get; private set; }

		public Label AlertColorsLabel { get; private set; }
		public Panel AlertColorsPanel { get; private set; }
		public ColorSwatch[] AlertColorSwatches { get; private set; }

		public Label AgressionColorLabel { get; private set; }
		public ColorSwatch AgressionColorButton { get; private set; }

		public Label AgressionAnchorLabel { get; private set; }
		public AnchorPicker AgressionAnchorPicker { get; private set; }

		public Label AlertSecondsLabel { get; private set; }
		public NumericUpDown AlertSecondsNumericEdit { get; private set; }

		public Label AlertThicknessLabel { get; private set; }
		public NumericUpDown AlertThicknessNumericEdit { get; private set; }

		public Label AgressionSecondsLabel { get; private set; }
		public NumericUpDown AgressionSecondsNumericEdit { get; private set; }

		public Label AgressionSizeLabel { get; private set; }
		public NumericUpDown AgressionSizeNumericEdit { get; private set; }

		private ToolTip _overlayToolTip;
		private TableLayoutPanel _overlayColumnsPanel;

		public Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		public Action<ZoomAnchor> SystemNameLabelAnchorChanged { get; set; }
		public Action<Color> SystemNameLabelColorChanged { get; set; }
		public Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		public Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		public Action<Font> SystemNameLabelFontChanged { get; set; }

		public Action<int, Color> AlertColorSlotChanged { get; set; }
		public Action<Color> AgressionColorChanged { get; set; }
		public Action<ZoomAnchor> AgressionAnchorChanged { get; set; }
		public Action<int> AlertSecondsChanged { get; set; }
		public Action<int> AlertThicknessChanged { get; set; }
		public Action<int> AgressionSecondsChanged { get; set; }
		public Action<int> AgressionSizeChanged { get; set; }

		public ViewZoomAnchor OverlayLabelAnchor
		{
			get => this.OverlayLabelAnchorPicker != null
				? ViewZoomAnchorConverter.Convert(this.OverlayLabelAnchorPicker.Value)
				: (this._overlayLabelMap != null ? GetAnchor(this._overlayLabelMap, ref this._cachedOverlayLabelAnchor) : ViewZoomAnchor.NW);
			set
			{
				if (this.OverlayLabelAnchorPicker != null)
				{
					this.OverlayLabelAnchorPicker.Value = ViewZoomAnchorConverter.Convert(value);
				}
				if (this._overlayLabelMap != null)
				{
					SetAnchor(this._overlayLabelMap, ref this._cachedOverlayLabelAnchor, value);
				}
			}
		}

		public ViewZoomAnchor CycleGroupIndicatorAnchor
		{
			get => this.CycleGroupIndicatorAnchorPicker != null
				? ViewZoomAnchorConverter.Convert(this.CycleGroupIndicatorAnchorPicker.Value)
				: (this._cycleGroupIndicatorMap != null ? GetAnchor(this._cycleGroupIndicatorMap, ref this._cachedCycleGroupIndicatorAnchor) : ViewZoomAnchor.NW);
			set
			{
				if (this.CycleGroupIndicatorAnchorPicker != null)
				{
					this.CycleGroupIndicatorAnchorPicker.Value = ViewZoomAnchorConverter.Convert(value);
				}
				if (this._cycleGroupIndicatorMap != null)
				{
					SetAnchor(this._cycleGroupIndicatorMap, ref this._cachedCycleGroupIndicatorAnchor, value);
				}
			}
		}

		private static ViewZoomAnchor GetAnchor(Dictionary<ViewZoomAnchor, RadioButton> map, ref ViewZoomAnchor cached)
		{
			if (map[cached].Checked)
			{
				return cached;
			}

			foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in map)
			{
				if (!valuePair.Value.Checked)
				{
					continue;
				}

				cached = valuePair.Key;
				return cached;
			}

			// Default Value
			return ViewZoomAnchor.NW;
		}

		private static void SetAnchor(Dictionary<ViewZoomAnchor, RadioButton> map, ref ViewZoomAnchor cached, ViewZoomAnchor value)
		{
			cached = value;
			map[cached].Checked = true;
		}

		private static void InitAnchorMap(Dictionary<ViewZoomAnchor, RadioButton> map,
			RadioButton nw, RadioButton n, RadioButton ne,
			RadioButton w, RadioButton c, RadioButton e,
			RadioButton sw, RadioButton s, RadioButton se)
		{
			map[ViewZoomAnchor.NW] = nw;
			map[ViewZoomAnchor.N] = n;
			map[ViewZoomAnchor.NE] = ne;
			map[ViewZoomAnchor.W] = w;
			map[ViewZoomAnchor.C] = c;
			map[ViewZoomAnchor.E] = e;
			map[ViewZoomAnchor.SW] = sw;
			map[ViewZoomAnchor.S] = s;
			map[ViewZoomAnchor.SE] = se;
		}

		public Color OverlayLabelColor
		{
			get => this._OverlayLabelColor;
			set
			{
				this._OverlayLabelColor = value;
				if (this.OverlayLabelColorButton != null)
				{
					this.OverlayLabelColorButton.BackColor = value;
				}
			}
		}
		private Color _OverlayLabelColor;

		public Color OverlayLabelOutlineColor
		{
			get => this._OverlayLabelOutlineColor;
			set
			{
				this._OverlayLabelOutlineColor = value;
				if (this.OverlayLabelOutlineColorButton != null)
				{
					this.OverlayLabelOutlineColorButton.BackColor = value;
				}
			}
		}
		private Color _OverlayLabelOutlineColor;

		public int OverlayLabelOutlineSize
		{
			get => (int)(this.OverlayLabelOutlineSizeNumericEdit?.Value ?? 1);
			set
			{
				if (this.OverlayLabelOutlineSizeNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.OverlayLabelOutlineSizeNumericEdit.Value = Math.Max(this.OverlayLabelOutlineSizeNumericEdit.Minimum, Math.Min(this.OverlayLabelOutlineSizeNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Font OverlayLabelFont
		{
			get => (Font)this._OverlayLabelFont;
			set
			{
				this._OverlayLabelFont = value;
				if (this.LabelOverlayLabelFont != null)
				{
					this.LabelOverlayLabelFont.Font = value;
				}
			}
		}
		private Font _OverlayLabelFont;

		public int ActiveClientHighlightThickness
		{
			get => (int)(this.ActiveClientHighlightThicknessNumericEdit?.Value ?? 4);
			set
			{
				if (this.ActiveClientHighlightThicknessNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.ActiveClientHighlightThicknessNumericEdit.Value = Math.Max(this.ActiveClientHighlightThicknessNumericEdit.Minimum, Math.Min(this.ActiveClientHighlightThicknessNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public ZoomAnchor SystemNameLabelAnchor
		{
			get => this.SystemNameLabelAnchorPicker?.Value ?? ZoomAnchor.NE;
			set
			{
				if (this.SystemNameLabelAnchorPicker == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelAnchorPicker.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Color SystemNameLabelColor
		{
			get => this.SystemNameLabelColorButton?.Value ?? Color.Orange;
			set
			{
				if (this.SystemNameLabelColorButton == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelColorButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Color SystemNameLabelOutlineColor
		{
			get => this.SystemNameLabelOutlineColorButton?.Value ?? Color.Black;
			set
			{
				if (this.SystemNameLabelOutlineColorButton == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelOutlineColorButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int SystemNameLabelOutlineSize
		{
			get => (int)(this.SystemNameLabelOutlineSizeNumericEdit?.Value ?? 1);
			set
			{
				if (this.SystemNameLabelOutlineSizeNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelOutlineSizeNumericEdit.Value = Math.Max(this.SystemNameLabelOutlineSizeNumericEdit.Minimum, Math.Min(this.SystemNameLabelOutlineSizeNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Font SystemNameLabelFont
		{
			get => this.SystemNameLabelFontButton?.Value;
			set
			{
				if (this.SystemNameLabelFontButton == null || value == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelFontButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		private Color[] _alertColors;

		public Color[] AlertColors
		{
			get
			{
				if (this._alertColors == null)
				{
					this._alertColors = ThumbnailLimits.CreateDefaultAlertColors();
				}
				return (Color[])this._alertColors.Clone();
			}
			set
			{
				if (value == null || value.Length != ThumbnailLimits.AlertColorsCount)
				{
					this._alertColors = ThumbnailLimits.CreateDefaultAlertColors();
				}
				else
				{
					this._alertColors = (Color[])value.Clone();
				}

				if (this.AlertColorSwatches != null)
				{
					bool suppress = this._suppressEvents;
					this._suppressEvents = true;
					try
					{
						for (int i = 0; i < 5 && i < this.AlertColorSwatches.Length; i++)
						{
							if (this.AlertColorSwatches[i] != null)
							{
								this.AlertColorSwatches[i].Value = this._alertColors[i];
							}
						}
					}
					finally
					{
						this._suppressEvents = suppress;
					}
				}
			}
		}

		public Color AgressionColor
		{
			get => this.AgressionColorButton?.Value ?? Color.Red;
			set
			{
				if (this.AgressionColorButton == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AgressionColorButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public ZoomAnchor AgressionAnchor
		{
			get => this.AgressionAnchorPicker?.Value ?? ZoomAnchor.E;
			set
			{
				if (this.AgressionAnchorPicker == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AgressionAnchorPicker.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int AlertSeconds
		{
			get => (int)(this.AlertSecondsNumericEdit?.Value ?? 20);
			set
			{
				if (this.AlertSecondsNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AlertSecondsNumericEdit.Value = Math.Max(this.AlertSecondsNumericEdit.Minimum, Math.Min(this.AlertSecondsNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int AlertThickness
		{
			get => (int)(this.AlertThicknessNumericEdit?.Value ?? 2);
			set
			{
				if (this.AlertThicknessNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AlertThicknessNumericEdit.Value = Math.Max(this.AlertThicknessNumericEdit.Minimum, Math.Min(this.AlertThicknessNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int AgressionSeconds
		{
			get => (int)(this.AgressionSecondsNumericEdit?.Value ?? 60);
			set
			{
				if (this.AgressionSecondsNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AgressionSecondsNumericEdit.Value = Math.Max(this.AgressionSecondsNumericEdit.Minimum, Math.Min(this.AgressionSecondsNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int AgressionSize
		{
			get => (int)(this.AgressionSizeNumericEdit?.Value ?? 20);
			set
			{
				if (this.AgressionSizeNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.AgressionSizeNumericEdit.Value = Math.Max(this.AgressionSizeNumericEdit.Minimum, Math.Min(this.AgressionSizeNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		private void OverlayLabelColorButton_Click(object sender, EventArgs e)
		{
			this.EditColorOption(this.OverlayLabelColor, color => this.OverlayLabelColor = color, sender, e);
		}

		private void InitOverlayLabelMap()
		{
			InitAnchorMap(this._overlayLabelMap,
				this.OverlayLabelNWRadioButton, this.OverlayLabelNRadioButton, this.OverlayLabelNERadioButton,
				this.OverlayLabelWRadioButton, this.OverlayLabelCRadioButton, this.OverlayLabelERadioButton,
				this.OverlayLabelSWRadioButton, this.OverlayLabelSRadioButton, this.OverlayLabelSERadioButton);
		}

		private void InitCycleGroupIndicatorMap()
		{
			InitAnchorMap(this._cycleGroupIndicatorMap,
				this.CycleGroupIndicatorNWRadioButton, this.CycleGroupIndicatorNRadioButton, this.CycleGroupIndicatorNERadioButton,
				this.CycleGroupIndicatorWRadioButton, this.CycleGroupIndicatorCRadioButton, this.CycleGroupIndicatorERadioButton,
				this.CycleGroupIndicatorSWRadioButton, this.CycleGroupIndicatorSRadioButton, this.CycleGroupIndicatorSERadioButton);
		}

		private void btnLabelFont_Click(object sender, EventArgs e)
		{
			using (FontDialog fontSelector = new FontDialog())
			{
				fontSelector.Font = OverlayLabelFont;
				fontSelector.ShowColor = false;
				fontSelector.ShowApply = false;
				fontSelector.ShowHelp = false;
				if (fontSelector.ShowDialog() != DialogResult.Cancel)
				{
					OverlayLabelFont = fontSelector.Font;
					LabelOverlayLabelFont.Font = fontSelector.Font;
					this.OptionChanged_Handler(sender, e);
				}
			}
		}

		private void OverlayLabelOutlineColorButton_Click(object sender, EventArgs e)
		{
			this.EditColorOption(this.OverlayLabelOutlineColor, color => this.OverlayLabelOutlineColor = color, sender, e);
		}

		private void ActiveClientOutlineStyleCombo_DrawItem(object sender, DrawItemEventArgs e)
		{
			if (e.Index < 0 || this.ActiveClientOutlineStyleCombo == null)
			{
				return;
			}

			bool isDark = this.Theme == AppTheme.Dark;
			Color backColor = isDark ? Color.FromArgb(51, 51, 55) : SystemColors.Window;
			Color textColor = isDark ? Color.Gainsboro : SystemColors.WindowText;

			if ((e.State & DrawItemState.Selected) == DrawItemState.Selected)
			{
				backColor = isDark ? Color.FromArgb(70, 70, 74) : SystemColors.Highlight;
				textColor = isDark ? Color.White : SystemColors.HighlightText;
			}

			using (SolidBrush backBrush = new SolidBrush(backColor))
			{
				e.Graphics.FillRectangle(backBrush, e.Bounds);
			}

			string text = this.ActiveClientOutlineStyleCombo.Items[e.Index]?.ToString() ?? string.Empty;
			using (SolidBrush textBrush = new SolidBrush(textColor))
			{
				using (StringFormat sf = new StringFormat
				{
					LineAlignment = StringAlignment.Center,
					Alignment = StringAlignment.Near
				})
				{
					Rectangle textBounds = new Rectangle(
						e.Bounds.X + this.LogicalToDeviceUnits(2),
						e.Bounds.Y,
						e.Bounds.Width - this.LogicalToDeviceUnits(4),
						e.Bounds.Height);
					e.Graphics.DrawString(text, e.Font, textBrush, textBounds, sf);
				}
			}

			if ((e.State & DrawItemState.Focus) == DrawItemState.Focus)
			{
				e.DrawFocusRectangle();
			}
		}

		public void UpdateOverlayAdvancedOptions()
		{
			if (this.SystemLabelGroupBox != null)
			{
				this.SystemLabelGroupBox.Visible = this.ShowAdvancedOptions;
			}

			if (this.AlertsAndMarkersGroupBox != null)
			{
				this.AlertsAndMarkersGroupBox.Visible = this.ShowAdvancedOptions;
			}

			this.UpdateOverlayLayout();
		}

		private void InitOverlayToolTips()
		{
			this._overlayToolTip = new ToolTip();

			this._overlayToolTip.SetToolTip(this.ShowThumbnailOverlaysCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ShowThumbnailOverlaysCheckBox.ToolTip",
				"Display character and client names on preview thumbnails. Default: On"));

			this._overlayToolTip.SetToolTip(this.ShowThumbnailFramesCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ShowThumbnailFramesCheckBox.ToolTip",
				"Show standard window title bars and borders on thumbnail previews. Default: Off"));

			this._overlayToolTip.SetToolTip(this.OverlayLabelAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelAnchorPicker.ToolTip",
				"Corner or edge of the preview where the character name label is placed. Default: NW"));

			this._overlayToolTip.SetToolTip(this.OverlayLabelColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelColorButton.ToolTip",
				"Text color for the character name label on thumbnails. Default: Orange"));

			this._overlayToolTip.SetToolTip(this.OverlayLabelOutlineColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelOutlineColorButton.ToolTip",
				"Outline color for the character name label. Default: Black"));

			this._overlayToolTip.SetToolTip(this.OverlayLabelOutlineSizeNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelOutlineSizeNumericEdit.ToolTip",
				"Outline width in pixels for the character name label (0 to 10). Default: 1"));

			this._overlayToolTip.SetToolTip(this.btnLabelFont, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.btnLabelFont.ToolTip",
				"Font used for displaying character and client names on preview overlays. Default: GenericSansSerif, 10pt, Bold"));

			this._overlayToolTip.SetToolTip(this.CycleGroupIndicatorAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.CycleGroupIndicatorAnchorPicker.ToolTip",
				"Position of the indicator mark showing when a client is excluded from cycle groups. Default: NW"));

			this._overlayToolTip.SetToolTip(this.EnableActiveClientHighlightCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.EnableActiveClientHighlightCheckBox.ToolTip",
				"Draw a highlighted border around the thumbnail of the currently focused client. Default: Off"));

			this._overlayToolTip.SetToolTip(this.ActiveClientHighlightColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ActiveClientHighlightColorButton.ToolTip",
				"Border color for the active client thumbnail highlight. Default: GreenYellow"));

			this._overlayToolTip.SetToolTip(this.ActiveClientOutlineStyleCombo, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ActiveClientOutlineStyleCombo.ToolTip",
				"Border line style for the active client thumbnail highlight. Default: DashDotDot"));

			this._overlayToolTip.SetToolTip(this.ExcludeLoginScreensTogetherCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ExcludeLoginScreensTogetherCheckBox.ToolTip",
				"Hold Shift while clicking a login screen thumbnail to toggle excluding all login screens. Default: Off"));

			this._overlayToolTip.SetToolTip(this.ActiveClientHighlightThicknessNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ActiveClientHighlightThicknessNumericEdit.ToolTip",
				"Border thickness in pixels for the active client thumbnail highlight (1 to 6). Default: 4"));

			this._overlayToolTip.SetToolTip(this.SystemNameLabelAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelAnchorPicker.ToolTip",
				"Corner or edge of the preview where the solar system name is displayed. Default: NE"));

			this._overlayToolTip.SetToolTip(this.SystemNameLabelColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelColorButton.ToolTip",
				"Text color for the solar system name label. Default: Orange"));

			this._overlayToolTip.SetToolTip(this.SystemNameLabelOutlineColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelOutlineColorButton.ToolTip",
				"Outline color for the solar system name label. Default: Black"));

			this._overlayToolTip.SetToolTip(this.SystemNameLabelOutlineSizeNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelOutlineSizeNumericEdit.ToolTip",
				"Outline width in pixels for the solar system name label (0 to 10). Default: 1"));

			this._overlayToolTip.SetToolTip(this.SystemNameLabelFontButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelFontButton.ToolTip",
				"Font used for displaying the solar system name on preview overlays. Default: GenericSansSerif, 10pt, Bold"));

			this._overlayToolTip.SetToolTip(this.AlertColorsPanel, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AlertColorsPanel.ToolTip",
				"Border colors for the 5 alert types received from external notifications. Default: Gold, Red, DeepSkyBlue, MediumOrchid, LimeGreen"));

			this._overlayToolTip.SetToolTip(this.AgressionColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AgressionColorButton.ToolTip",
				"Color of the combat aggression indicator mark on thumbnails. Default: Red"));

			this._overlayToolTip.SetToolTip(this.AgressionAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AgressionAnchorPicker.ToolTip",
				"Corner or edge of the preview where the combat aggression indicator is placed. Default: E"));

			this._overlayToolTip.SetToolTip(this.AlertSecondsNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AlertSecondsNumericEdit.ToolTip",
				"Duration in seconds that an alert border remains visible on the thumbnail preview. Default: 20"));

			this._overlayToolTip.SetToolTip(this.AlertThicknessNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AlertThicknessNumericEdit.ToolTip",
				"Border thickness in pixels for thumbnail preview alerts. Default: 2"));

			this._overlayToolTip.SetToolTip(this.AgressionSecondsNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AgressionSecondsNumericEdit.ToolTip",
				"Duration in seconds that the combat aggression mark remains visible. Default: 60"));

			this._overlayToolTip.SetToolTip(this.AgressionSizeNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.AgressionSizeNumericEdit.ToolTip",
				"Size in pixels of the combat aggression mark. Default: 20"));

			if (this.AlertColorSwatches != null)
			{
				string[] defaultColors = new[] { "Gold", "Red", "DeepSkyBlue", "MediumOrchid", "LimeGreen" };
				for (int i = 0; i < this.AlertColorSwatches.Length && i < defaultColors.Length; i++)
				{
					if (this.AlertColorSwatches[i] != null)
					{
						this._overlayToolTip.SetToolTip(this.AlertColorSwatches[i], $"Border color for alert type {i}. Default: {defaultColors[i]}");
					}
				}
			}
		}

		private bool _updatingOverlayLayout;

		public void UpdateOverlayLayout()
		{
			if (this._updatingOverlayLayout || this.OverlayTabPage == null)
			{
				return;
			}

			Panel overlayPanel = this.OverlayTabPage.Controls["OverlaySettingsPanel"] as Panel;
			if (overlayPanel == null || this._overlayColumnsPanel == null)
			{
				return;
			}

			this._updatingOverlayLayout = true;
			try
			{
				int totalW = Math.Max(this.LogicalToDeviceUnits(495), overlayPanel.ClientSize.Width);
				int colGap = this.LogicalToDeviceUnits(4);
				int colW = Math.Max(this.LogicalToDeviceUnits(240), (totalW - colGap) / 2);
				int groupW = colW - this.LogicalToDeviceUnits(4);

				if (this.CharacterLabelGroupBox != null) this.CharacterLabelGroupBox.Width = groupW;
				if (this.HighlightGroupBox != null) this.HighlightGroupBox.Width = groupW;
				if (this.SystemLabelGroupBox != null)
				{
					this.SystemLabelGroupBox.Width = groupW;
					this.SystemLabelGroupBox.Visible = this.ShowAdvancedOptions;
				}
				if (this.AlertsAndMarkersGroupBox != null)
				{
					this.AlertsAndMarkersGroupBox.Width = groupW;
					this.AlertsAndMarkersGroupBox.Visible = this.ShowAdvancedOptions;
				}

				int contentW = groupW - this.LogicalToDeviceUnits(16);

				this.UpdateMultilineCheckBox(this.ShowThumbnailOverlaysCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.ShowThumbnailFramesCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.ExcludeLoginScreensTogetherCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.EnableActiveClientHighlightCheckBox, contentW);

				PerformRecursiveLayout(this._overlayColumnsPanel);
				overlayPanel.PerformLayout();

				bool isAdvancedChild(Control c)
				{
					Control cur = c;
					while (cur != null && cur != overlayPanel)
					{
						if (cur == this.SystemLabelGroupBox || cur == this.AlertsAndMarkersGroupBox)
						{
							return true;
						}
						cur = cur.Parent;
					}
					return false;
				}

				int maxBottom = 0;
				foreach (Control c in GetAllLeafControls(overlayPanel))
				{
					if (!this.ShowAdvancedOptions && isAdvancedChild(c))
					{
						continue;
					}
					Point p = overlayPanel.PointToClient(c.PointToScreen(Point.Empty));
					int b = p.Y + c.Height;
					if (b > maxBottom)
					{
						maxBottom = b;
					}
				}

				GroupBox[] groups = new GroupBox[]
				{
					this.CharacterLabelGroupBox,
					this.HighlightGroupBox,
					this.SystemLabelGroupBox,
					this.AlertsAndMarkersGroupBox
				};

				foreach (GroupBox g in groups)
				{
					if (g != null)
					{
						if (!this.ShowAdvancedOptions && (g == this.SystemLabelGroupBox || g == this.AlertsAndMarkersGroupBox))
						{
							continue;
						}
						Point p = overlayPanel.PointToClient(g.PointToScreen(Point.Empty));
						int b = p.Y + g.Height;
						if (b > maxBottom)
						{
							maxBottom = b;
						}
					}
				}

				int borderHeight = Math.Max(2, overlayPanel.Height - overlayPanel.ClientSize.Height);
				int frameAndPaddingH = this.OverlayTabPage.Padding.Vertical + borderHeight;
				int innerPad = this.LogicalToDeviceUnits(16);
				int requiredPageHeight = maxBottom + innerPad + frameAndPaddingH;

				int baseMinW = this.LogicalToDeviceUnits(495);
				int baseMinH = this.LogicalToDeviceUnits(345);
				int minW = baseMinW;
				int minH = Math.Max(baseMinH, requiredPageHeight);

				Size newMinSize = new Size(minW, minH);
				if (this.OverlayTabPage.MinimumSize != newMinSize)
				{
					this.OverlayTabPage.MinimumSize = newMinSize;
				}
			}
			finally
			{
				this._updatingOverlayLayout = false;
			}
		}
	}
}
