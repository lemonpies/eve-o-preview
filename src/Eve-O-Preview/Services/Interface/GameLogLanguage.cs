namespace EveOPreview.Services
{
	// The language an EVE client writes its game log in, as the log's header tells it (GameLogHeader). Unknown: no label of a header said
	// so, and every language's phrases are tried
	public enum GameLogLanguage
	{
		Unknown,
		English,
		German,
		Spanish,
		French,
		Japanese,
		Korean,
		Russian,
		Chinese
	}
}
