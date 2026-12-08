namespace EveOPreview.Configuration
{
	// The active client's highlight line: Solid, or Dash, drawn 3 on, 2 off in the line's thickness (ThumbnailOverlay.BorderPen). The profile
	// keeps the number, so a value is never renumbered. 2 to 4 were Dot, DashDot and DashDotDot previously: a profile that holds one loads as
	// Dash (ThumbnailConfiguration.ApplyRestrictions), so those numbers are never reused
	public enum OutlineStyle
	{
		Solid = 0,
		Dash = 1
	}
}
