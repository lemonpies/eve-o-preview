using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The game log question (00 section 10.7), the drawn dialog every door asks with (Q2, B): built from its record's one view, its texts
	/// the locale's rows, its window sized by its window-sizes row. "Opt in and proceed" answers OK; "Don't proceed", the close button and
	/// Esc answer Cancel
	/// </summary>
	internal static class GameLogQuestion
	{
		internal const string DataName = "00-shared-states-and-pickers-game-log";

		private static LayoutData _data;

		internal static LayoutData Data => GameLogQuestion._data ??= LayoutData.Load(GameLogQuestion.DataName);

		/// <summary>The dialog in a language, its close button named for a screen reader (row bbfa773e5a).</summary>
		internal static DialogFromData Dialog(string language)
		{
			DialogFromData made = DialogFromData.Question(GameLogQuestion.Data.View(SharedStatesAndPickersGameLogNames.Views.PartGameLog), language,
				window: GameLogQuestion.DataName + "/" + SharedStatesAndPickersGameLogNames.Windows.PartGameLog);
			made.Dialog.CloseScreenReaderName = TextAlternates.Text(new TextAlternate { Key = "bbfa773e5a", Locale = "Windowless.t.bbfa773e5a" },
				language, DialogWindow.EnglishCloseName);
			return made;
		}
	}
}
