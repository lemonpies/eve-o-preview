using EveOPreview.UI.Hotkeys;

namespace EveOPreview.NamedPipe.Messages
{
	public class PipeAlertClient
	{
		public const string MessageType = "AlertClient";
		public const int MaxFieldLength = 100;

		private string _client;
		private string _systemName;
		private string _alertText;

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

		public int AlertType { get; set; }

		public const int AlertTypeIntel = 0;
		public const int AlertTypeKill = 1;
		public const int AlertTypeDecloak = 2;
		public const int AlertTypeFaction = 3;
		public const int AlertTypeMiningOver = 4;

		public int AlertJumps { get; set; }

		public string AlertText
		{
			get => this._alertText;
			set => this._alertText = CsvLog.Cut(value, MaxFieldLength);
		}
	}
}
