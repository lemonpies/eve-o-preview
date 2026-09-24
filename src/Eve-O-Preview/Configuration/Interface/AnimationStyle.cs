namespace EveOPreview.Configuration
{
	public enum AnimationStyle
	{
		OriginalAnimation,
		// The system-wide setting "Animate windows when minimizing and maximizing" off around each minimize / restore
		// (upstream's "NoAnimation"; the number stays 1, so profiles keep their choice)
		NoAnimationGlobal,
		// Minimize / restore animation off for the client windows only (per window, see ClientTransitions)
		NoAnimationEve
	}
}