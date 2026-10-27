using System.Windows.Forms;

namespace EveOPreview.View
{
	// The answer of the window that asks a new cycle group's keys (IMainFormView.PromptCycleGroupKeys): Skip (also Esc and the close
	// box), or OK with the keys of the two boxes (Keys.None: a box left empty)
	public sealed class CycleGroupKeysChoice
	{
		public static readonly CycleGroupKeysChoice Skip = new CycleGroupKeysChoice(true, Keys.None, Keys.None);

		public CycleGroupKeysChoice(bool skipped, Keys forward, Keys backward)
		{
			this.Skipped = skipped;
			this.Forward = skipped ? Keys.None : forward;
			this.Backward = skipped ? Keys.None : backward;
		}

		public bool Skipped { get; }
		public Keys Forward { get; }
		public Keys Backward { get; }

		// Skip, or OK with both boxes empty: the group gets the default pair (CycleGroupDefaultKeys)
		public bool TakesDefaultKeys => this.Skipped || ((this.Forward == Keys.None) && (this.Backward == Keys.None));
	}
}
