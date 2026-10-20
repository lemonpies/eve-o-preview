using System;

namespace EveOPreview.Services
{
	// What one of EVE-O's own windows (a preview, an overlay) shows of its place in the stack: in the topmost band, shown
	// (visible), and hidden by the shell (cloaked) or not. Read only; never used on a window of another program.
	public readonly struct WindowLayerState
	{
		public WindowLayerState(bool topMost, bool visible, bool cloaked)
		{
			this.TopMost = topMost;
			this.Visible = visible;
			this.Cloaked = cloaked;
		}

		public bool TopMost { get; }
		public bool Visible { get; }
		public bool Cloaked { get; }
	}
}
