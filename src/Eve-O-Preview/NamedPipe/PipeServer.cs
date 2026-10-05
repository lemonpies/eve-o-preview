using EveOPreview.NamedPipe;
using EveOPreview.UI.Hotkeys;
using System;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

public sealed class PipeServer : IDisposable
{
	private const string DefaultPipeName = "EVE-O-Preview-Pipe";

	private readonly string _pipeName;
	private readonly CancellationTokenSource _cts = new();
	private Task? _serverTask;

	public PipeServer() : this(DefaultPipeName)
	{
	}

	internal PipeServer(string pipeName)
	{
		_pipeName = pipeName;
	}

	public event EventHandler<PipeEnvelope>? MessageReceived;

	public void Start()
	{
		_serverTask = Task.Run(() => RunAsync(_cts.Token));
	}

	private async Task RunAsync(CancellationToken token)
	{
		while (!token.IsCancellationRequested)
		{
			var pipe = new NamedPipeServerStream(
				_pipeName,
				PipeDirection.InOut,
				NamedPipeServerStream.MaxAllowedServerInstances,
				PipeTransmissionMode.Byte,
				PipeOptions.Asynchronous);

			try
			{
				await pipe.WaitForConnectionAsync(token);

				_ = Task.Run(
					() => HandleClientAsync(pipe, token),
					token);
			}
			catch (OperationCanceledException)
			{
				pipe.Dispose();
				break;
			}
		}
	}

	private async Task HandleClientAsync(
		NamedPipeServerStream pipe,
		CancellationToken token)
	{
		await using (pipe)
		{
			using var reader = new StreamReader(pipe);
			using var writer = new StreamWriter(pipe)
			{
				AutoFlush = true
			};

			while (!token.IsCancellationRequested &&
				   pipe.IsConnected)
			{
				var line = await reader.ReadLineAsync();

				if (line == null)
					break;

				PipeEnvelope message = null;

				try
				{
					if (!string.IsNullOrWhiteSpace(line))
						message = JsonSerializer.Deserialize<PipeEnvelope>(line);
				}
				catch (JsonException)
				{
					LogError("a line that is not a message");
					await TryAnswerBadLineAsync(writer, line);
					continue;
				}

				if (message == null)
				{
					LogError("an empty line or no message");
					continue;
				}

				MessageReceived?.Invoke(this, message);

				var response = new PipeResponseEnvelope(
					message.RequestId,
					true,
					"OK");

				await writer.WriteLineAsync(
					JsonSerializer.Serialize(response));
			}
		}
	}

	// A bad line is answered when it has a request id to answer to, and skipped when it has none
	private static async Task TryAnswerBadLineAsync(StreamWriter writer, string line)
	{
		Guid requestId;

		try
		{
			using var document = JsonDocument.Parse(line);

			if (document.RootElement.ValueKind != JsonValueKind.Object ||
				!document.RootElement.TryGetProperty(nameof(PipeEnvelope.RequestId), out var id) ||
				!id.TryGetGuid(out requestId))
				return;
		}
		catch (JsonException)
		{
			return;
		}

		await writer.WriteLineAsync(
			JsonSerializer.Serialize(
				new PipeResponseEnvelope(requestId, false, "Invalid message")));
	}

	private static void LogError(string message)
	{
		CycleLog.Write(
			DateTime.Now.ToString("HH:mm:ss.fff") + ",error," +
			CycleLog.Quote("NamedPipe: " + message));
	}

	public void Dispose()
	{
		_cts.Cancel();

		try
		{
			_serverTask?.Wait(TimeSpan.FromSeconds(2));
		}
		catch
		{
		}

		_cts.Dispose();
	}
}