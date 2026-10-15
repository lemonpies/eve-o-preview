using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Implementation
{
	public class BorderLabel : Label
	{
		private int borderSize;
		private Color borderColor;

		#region Constructor
		public BorderLabel()
		{
			this.borderSize = 1;
			this.borderColor = this.ForeColor;
		}
		#endregion

		#region Public Properties
		[Browsable(true)]
		[Category("Appearance")]
		[Description("The border's thickness")]
		[DefaultValue(1)]
		public int BorderSize
		{
			get { return this.borderSize; }
			set
			{
				this.borderSize = value;
			}
		}

		[Browsable(true)]
		[Category("Appearance")]
		[DefaultValue(typeof(Color), "White")]
		[Description("The border color of this component")]
		public Color BorderColor
		{
			get { return this.borderColor; }
			set
			{
				this.borderColor = value;
			}
		}
		#endregion
	}
}
