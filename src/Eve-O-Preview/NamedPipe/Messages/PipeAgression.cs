namespace EveOPreview.NamedPipe.Messages
{
	public class PipeAgression
	{
		public const string MessageType = "ClientAgression";
		public string Client { get; set; }
		public bool Agression { get; set; }
	}
}
