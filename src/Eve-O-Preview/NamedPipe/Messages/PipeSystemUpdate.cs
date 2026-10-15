namespace EveOPreview.NamedPipe.Messages
{
	public class PipeSystemUpdate
	{
		public const string MessageType = "ClientSystemUpdate";
		public string Client { get; set; }
		public string SystemName { get; set; }
	}
}
