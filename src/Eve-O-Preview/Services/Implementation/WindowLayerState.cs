using System;

namespace EveOPreview.Services
{
	// What one of EVE-O's own windows (a preview) shows of its place in the stack: in the topmost band, shown (visible), and
	// hidden by the shell or an app (cloaked, the raw DWMWA_CLOAKED value: 1 app, 2 shell, 4 inherited) or not. Read only;
	// never used on a window of another program.
	public readonly struct WindowLayerState
	{
		public WindowLayerState(bool topMost, bool visible, int cloakedValue)
		{
			this.TopMost = topMost;
			this.Visible = visible;
			this.CloakedValue = cloakedValue;
		}

		public bool TopMost { get; }
		public bool Visible { get; }
		public int CloakedValue { get; }
	}
}
