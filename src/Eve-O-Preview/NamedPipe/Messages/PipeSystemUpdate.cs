using EveOPreview.UI.Hotkeys;

namespace EveOPreview.NamedPipe.Messages
{
	public class PipeSystemUpdate
	{
		public const string MessageType = "ClientSystemUpdate";
		public const int MaxFieldLength = 100;

		private string _client;
		private string _systemName;

		public string Client
		{
			get => this._client;
			set => this._client = CsvLog.Cut(value, MaxFieldLength);
		}

		public string SystemName
		{
			get => this._systemName;
			set => this._systemName = CsvLog.Cut(value, MaxFieldLength);
		}
	}
}
