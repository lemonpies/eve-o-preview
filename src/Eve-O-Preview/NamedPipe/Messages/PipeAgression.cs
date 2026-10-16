using EveOPreview.UI.Hotkeys;

namespace EveOPreview.NamedPipe.Messages
{
	public class PipeAgression
	{
		public const string MessageType = "ClientAgression";
		public const int MaxFieldLength = 100;

		private string _client;

		public string Client
		{
			get => this._client;
			set => this._client = CsvLog.Cut(value, MaxFieldLength);
		}

		public bool Agression { get; set; }
	}
}
