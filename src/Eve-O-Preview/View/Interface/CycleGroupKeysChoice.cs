using System.Windows.Forms;

namespace EveOPreview.View
{
	// The keys of a new cycle group as the New dialog answers them (NewCycleGroupChoice.Keys): Skip (also Esc and the close box), or
	// OK with the keys of the two boxes (Keys.None: a box left empty). Skip holds no keys and, like two empty boxes, gives the group none, so
	// the answer is only its two keys
	public sealed class CycleGroupKeysChoice
	{
		public static readonly CycleGroupKeysChoice Skip = new CycleGroupKeysChoice(Keys.None, Keys.None);

		public CycleGroupKeysChoice(Keys forward, Keys backward)
		{
			this.Forward = forward;
			this.Backward = backward;
		}

		public Keys Forward { get; }
		public Keys Backward { get; }
	}
}
