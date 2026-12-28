using System;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A key box of a drawn width outside a table (the mock-up's .keybox with a width in px; a cell's .hk-cell shows only its keycap): it has
	/// no key until the player sets one, whichever way the mock-up draws it, so each needs the room of its unset words on one line, beside
	/// its keycap, in the window's language. So boxes under each other stay one size, drawn set or unset. English keeps its drawn box, which
	/// holds the words. A box that stretches with its row (04's and the wizard's Step 3's Forward and Backward, flex: 1) is laid out as any
	/// row: with this need the settings window would pass its 1024 px in Finnish
	/// </summary>
	public sealed class KeyBoxNode : RowNode
	{
		public const string BoxClass = "keybox";

		// The unset words as a text of the view, so the pass asks for them where it asks for every other text
		private static readonly ElementData Words = new ElementData
		{
			Name = "keybox.words",
			Kind = nameof(ElementKind.Label),
			Layout = "text",
			Text = new TextData
			{
				Key = KeyBoxElement.UnsetWordsRow,
				Locale = "Windowless.t." + KeyBoxElement.UnsetWordsRow,
				Source = "Click to capture",
				English = "Click to capture",
				Role = nameof(FontRole.Body),
			},
		};

		public KeyBoxNode(ElementData data) : base(data)
		{
		}

		internal static bool Is(ElementData data)
		{
			return data.Kind == nameof(ElementKind.KeyBox) && data.Classes != null && data.Classes.Split(' ').Contains(BoxClass) && ElementData.Px(data.SpecW) != null;
		}

		protected override void AdjustNeeds(LayoutPass pass, bool horizontal)
		{
			if (horizontal && !pass.IsEnglish)
			{
				// In whole px: a box drawn unset, whose own words need the same to a hundredth, comes out as wide
				float words = new TextRuns(Words, pass.Texts(Words, pass.Language), pass.Language, 1f, name => null).OneLine;
				this.Widen((float)Math.Ceiling((2f * KeyBoxElement.Inset) + KeyBoxElement.KeycapSize + KeyBoxElement.KeycapGap + words));
			}
		}
	}
}
