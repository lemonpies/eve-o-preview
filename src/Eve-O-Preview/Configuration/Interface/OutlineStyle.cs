namespace EveOPreview.Configuration
{
	// The active client's border: Solid, or Dash, drawn 3 on, 2 off in the line's thickness (ThumbnailOverlay.BorderPen), or DualComet, a faint
	// line that two comets run round (DualCometBorder), the default, named Flow in the settings window. The profile keeps the number, so a value
	// is never renumbered. 2 to 4 were Dot, DashDot and DashDotDot previously: a profile that holds 3 or 4 loads as Dash
	// (ThumbnailConfiguration.LoadedOutlineStyle), and 2 is DualComet's now
	public enum OutlineStyle
	{
		Solid = 0,
		Dash = 1,
		DualComet = 2
	}
}
