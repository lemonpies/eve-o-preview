using EveOPreview.UI.Hotkeys;
using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.NamedPipe
{
	public sealed class PipeServer : IDisposable
	{
		private const string DefaultPipeName = "EVE-O-Preview-Pipe";

		// A request line is a small JSON envelope; a longer line ends the connection
		private const int MaxLineLength = 1024 * 1024;

		// How long the listener waits after an error before it listens again
		private const int RetryDelayMs = 1000;

		private readonly CancellationTokenSource _cts = new();
		private Task _serverTask;

		public PipeServer() : this(DefaultPipeName)
		{
		}

		internal PipeServer(string pipeName)
		{
			bool isFirst = true;
			CreatePipe = () =>
			{
				var options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
				if (isFirst)
				{
					// Claims the pipe name with FirstPipeInstance so another local account cannot squat it (security pass 2 #8)
					options |= PipeOptions.FirstPipeInstance;
				}

				var stream = new NamedPipeServerStream(
					pipeName,
					PipeDirection.InOut,
					NamedPipeServerStream.MaxAllowedServerInstances,
					PipeTransmissionMode.Byte,
					options);

				isFirst = false;
				return stream;
			};
		}

		// Test seam: used by PipeServerTests to simulate creation or connection failures
		internal Func<NamedPipeServerStream> CreatePipe { get; set; }

		public event EventHandler<PipeEnvelope> MessageReceived;

		public void Start()
		{
			_serverTask = Task.Run(() => RunAsync(_cts.Token));
		}

		private async Task RunAsync(CancellationToken token)
		{
			bool failed = false;

			while (!token.IsCancellationRequested)
			{
				NamedPipeServerStream pipe = null;

				try
				{
					pipe = CreatePipe();

					await pipe.WaitForConnectionAsync(token);

					var connected = pipe;
					pipe = null;
					failed = false;

					_ = Task.Run(
						() => HandleClientAsync(connected, token),
						token);
				}
				// Server shutdown or cancellation requested while waiting for client connection
				catch (OperationCanceledException)
				{
					pipe?.Dispose();
					break;
				}
				catch (Exception ex)
				{
					// A client that connects and drops, or no pipe instance to be had: listen again, so alerts are not lost for the rest of the session.
					// The first error listens again at once; a repeated one waits first, and only the first of a run is logged.
					pipe?.Dispose();

					bool repeated = failed;
					failed = true;

					if (!repeated)
					{
						LogError($"listener error: {ex.Message}");
						continue;
					}

					try
					{
						await Task.Delay(RetryDelayMs, token);
					}
					// Server shutdown or cancellation requested during listener retry delay
					catch (OperationCanceledException)
					{
						break;
					}
				}
			}
		}

		private async Task HandleClientAsync(
			NamedPipeServerStream pipe,
			CancellationToken token)
		{
			await using (pipe)
			{
				try
				{
					await ServeClientAsync(pipe, token);
				}
				catch (IOException ex)
				{
					// The client went away mid-line or before its answer was written (a broken pipe): this connection ends, the
					// listener goes on
					LogError($"connection error, connection closed: {ex.Message}");
				}
			}
		}

		// Reads one request line after another and answers each, until the client hangs up or a line is too long
		private async Task ServeClientAsync(
			NamedPipeServerStream pipe,
			CancellationToken token)
		{
			using var reader = new StreamReader(pipe);
			using var writer = new StreamWriter(pipe)
			{
				AutoFlush = true
			};

			while (!token.IsCancellationRequested &&
				   pipe.IsConnected)
			{
				string line;

				try
				{
					line = await ReadLineAsync(reader, token);
				}
				// Line exceeded maximum allowed size (DoS protection): close client connection
				catch (InvalidDataException)
				{
					LogError($"line longer than {MaxLineLength} characters, connection closed");
					break;
				}

				if (line == null)
					break;

				PipeEnvelope message = null;

				try
				{
					if (!string.IsNullOrWhiteSpace(line))
						message = JsonSerializer.Deserialize<PipeEnvelope>(line);
				}
				// Malformed JSON message: log and attempt to reply with an error envelope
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
			// Malformed JSON when extracting RequestId: skip reply
			catch (JsonException)
			{
				return;
			}

			await writer.WriteLineAsync(
				JsonSerializer.Serialize(
					new PipeResponseEnvelope(requestId, false, "Invalid message")));
		}

		// ReadLineAsync with a cap on the line (a line ends at \n, with a \r before it dropped)
		private static async Task<string> ReadLineAsync(
			StreamReader reader,
			CancellationToken token)
		{
			var line = new StringBuilder();
			var next = new char[1];

			while (true)
			{
				if (await reader.ReadAsync(next.AsMemory(), token) == 0)
					return line.Length == 0 ? null : line.ToString();

				if (next[0] == '\n')
				{
					if (line.Length > 0 && line[line.Length - 1] == '\r')
						line.Length--;

					return line.ToString();
				}

				if (line.Length >= MaxLineLength)
					throw new InvalidDataException();

				line.Append(next[0]);
			}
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
			// Task cancellation or timeout during shutdown wait: best-effort disposal
			catch
			{
			}

			_cts.Dispose();
		}
	}
}
