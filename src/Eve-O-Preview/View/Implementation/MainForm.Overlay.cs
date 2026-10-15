using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _overlayLabelMap;
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _cycleGroupIndicatorMap;
        private ViewZoomAnchor _cachedOverlayLabelAnchor;
        private ViewZoomAnchor _cachedCycleGroupIndicatorAnchor;
        public ViewZoomAnchor OverlayLabelAnchor
        {
            get
            {
                if (this._overlayLabelMap[this._cachedOverlayLabelAnchor].Checked)
                {
                    return this._cachedOverlayLabelAnchor;
                }

                foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in this._overlayLabelMap)
                {
                    if (!valuePair.Value.Checked)
                    {
                        continue;
                    }

                    this._cachedOverlayLabelAnchor = valuePair.Key;
                    return this._cachedOverlayLabelAnchor;
                }

                // Default Value
                return ViewZoomAnchor.NW;
            }
            set
            {
                this._cachedOverlayLabelAnchor = value;
                this._overlayLabelMap[this._cachedOverlayLabelAnchor].Checked = true;
            }
        }

        public ViewZoomAnchor CycleGroupIndicatorAnchor
        {
            get
            {
                if (this._cycleGroupIndicatorMap[this._cachedCycleGroupIndicatorAnchor].Checked)
                {
                    return this._cachedCycleGroupIndicatorAnchor;
                }

                foreach (KeyValuePair<ViewZoomAnchor, RadioButton> valuePair in this._cycleGroupIndicatorMap)
                {
                    if (!valuePair.Value.Checked)
                    {
                        continue;
                    }

                    this._cachedCycleGroupIndicatorAnchor = valuePair.Key;
                    return this._cachedCycleGroupIndicatorAnchor;
                }

                // Default Value
                return ViewZoomAnchor.NW;
            }
            set
            {
                this._cachedCycleGroupIndicatorAnchor = value;
                this._cycleGroupIndicatorMap[this._cachedCycleGroupIndicatorAnchor].Checked = true;
            }
        }

        public Color OverlayLabelColor
        {
            get => this._OverlayLabelColor;
            set
            {
                this._OverlayLabelColor = value;
                this.OverlayLabelColorButton.BackColor = value;
            }
        }
        private Color _OverlayLabelColor;

		public Color OverlayLabelOutlineColor
		{
			get => this._OverlayLabelOutlineColor;
			set
			{
				this._OverlayLabelOutlineColor = value;
				this.OverlayLabelOutlineColorButton.BackColor = value;
			}
		}
		private Color _OverlayLabelOutlineColor;
		public int OverlayLabelOutlineSize
		{
			get => (int)this.OverlayLabelOutlineSizeNumericEdit.Value;
			set => this.OverlayLabelOutlineSizeNumericEdit.Value = value;
		}

		public Font OverlayLabelFont
		{
			get => (Font)this._OverlayLabelFont;
			set
			{
				this._OverlayLabelFont = value;
				this.LabelOverlayLabelFont.Font = value;
			}
		}
		private Font _OverlayLabelFont;

        private void OverlayLabelColorButton_Click(object sender, EventArgs e)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = this.OverlayLabelColor;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                this.OverlayLabelColor = dialog.Color;
            }

            this.OptionChanged_Handler(sender, e);
        }

        private void InitOverlayLabelMap()
        {
            this._overlayLabelMap[ViewZoomAnchor.NW] = this.OverlayLabelNWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.N] = this.OverlayLabelNRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.NE] = this.OverlayLabelNERadioButton;
            this._overlayLabelMap[ViewZoomAnchor.W] = this.OverlayLabelWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.C] = this.OverlayLabelCRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.E] = this.OverlayLabelERadioButton;
            this._overlayLabelMap[ViewZoomAnchor.SW] = this.OverlayLabelSWRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.S] = this.OverlayLabelSRadioButton;
            this._overlayLabelMap[ViewZoomAnchor.SE] = this.OverlayLabelSERadioButton;
        }
        private void InitCycleGroupIndicatorMap()
        {
            this._cycleGroupIndicatorMap[ViewZoomAnchor.NW] = this.CycleGroupIndicatorNWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.N] = this.CycleGroupIndicatorNRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.NE] = this.CycleGroupIndicatorNERadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.W] = this.CycleGroupIndicatorWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.C] = this.CycleGroupIndicatorCRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.E] = this.CycleGroupIndicatorERadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.SW] = this.CycleGroupIndicatorSWRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.S] = this.CycleGroupIndicatorSRadioButton;
            this._cycleGroupIndicatorMap[ViewZoomAnchor.SE] = this.CycleGroupIndicatorSERadioButton;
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
			using (ColorDialog dialog = new ColorDialog())
			{
				dialog.Color = this.OverlayLabelOutlineColor;

				if (dialog.ShowDialog() != DialogResult.OK)
				{
					return;
				}
				this.OverlayLabelOutlineColor = dialog.Color;
			}

			this.OptionChanged_Handler(sender, e);

		}
	}
}
