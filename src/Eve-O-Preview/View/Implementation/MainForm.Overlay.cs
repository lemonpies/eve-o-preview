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
            get => GetAnchor(this._overlayLabelMap, ref this._cachedOverlayLabelAnchor);
            set => SetAnchor(this._overlayLabelMap, ref this._cachedOverlayLabelAnchor, value);
        }

        public ViewZoomAnchor CycleGroupIndicatorAnchor
        {
            get => GetAnchor(this._cycleGroupIndicatorMap, ref this._cachedCycleGroupIndicatorAnchor);
            set => SetAnchor(this._cycleGroupIndicatorMap, ref this._cachedCycleGroupIndicatorAnchor, value);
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
	}
}
