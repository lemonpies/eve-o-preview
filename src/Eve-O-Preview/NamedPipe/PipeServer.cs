using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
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

		// A row that repeats (a listener that keeps failing, a client that keeps sending bad lines) is written at once the
		// first time, then at most once per this interval, with how many were not written in between
		private const long RepeatRowIntervalMs = 60_000;

		private readonly CancellationTokenSource _cts = new();

		// The client rows of each kind: when one was last written and how many since were not. Clients are served on
		// tasks of their own, so this is shared under its lock
		private readonly object _clientRowsLock = new();
		private readonly Dictionary<string, (long WrittenMs, int Unwritten)> _clientRows = new();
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

		// Test seam: the clock of the repeated rows, in milliseconds (ReviewP12PipeServerTests sets the time)
		internal Func<long> NowMs { get; set; } = () => Environment.TickCount64;

		public event EventHandler<PipeEnvelope> MessageReceived;

		public void Start()
		{
			_serverTask = Task.Run(() => RunAsync(_cts.Token));
		}

		private async Task RunAsync(CancellationToken token)
		{
			// The run of errors since the last client that connected: how many, since when, when its last row was written, and
			// whether a pipe was had again since that row
			int runErrors = 0;
			long runStartMs = 0;
			long runRowMs = 0;
			bool listeningAgainLogged = false;

			while (!token.IsCancellationRequested)
			{
				NamedPipeServerStream pipe = null;

				try
				{
					pipe = CreatePipe();

					// After a run of errors (one alone was its own row, and the listener retried at once), one row says so
					if (runErrors > 1 && !listeningAgainLogged)
					{
						listeningAgainLogged = true;
						LogError($"listener listening again, {runErrors} error(s) over {(NowMs() - runStartMs) / 1000} s");
					}

					await pipe.WaitForConnectionAsync(token);

					var connected = pipe;
					pipe = null;
					runErrors = 0;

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
					// The first error listens again at once; a repeated one waits first. The first of a run is logged, then one row a
					// minute while the run lasts, and one when a pipe is had again after more than one
					pipe?.Dispose();

					long now = NowMs();
					runErrors++;
					if (runErrors == 1)
					{
						runStartMs = now;
						runRowMs = now;
						listeningAgainLogged = false;
						LogError($"listener error: {ex.Message}");
					}
					else if (now - runRowMs >= RepeatRowIntervalMs)
					{
						runRowMs = now;
						listeningAgainLogged = false;
						LogError($"listener error: {ex.Message}, {runErrors} error(s) over {(now - runStartMs) / 1000} s");
					}

					if (runErrors == 1)
					{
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
					LogClientRow("connection error", $"connection error, connection closed: {ex.Message}");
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
					LogClientRow("line too long", $"line longer than {MaxLineLength} characters, connection closed");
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
					LogClientRow("not a message", "a line that is not a message");
					await TryAnswerBadLineAsync(writer, line);
					continue;
				}

				if (message == null)
				{
					LogClientRow("no message", "an empty line or no message");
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

		// A client row of one kind: the first at once, then at most one per RepeatRowIntervalMs, which counts the rows of its kind
		// not written since the last (a client that sends a bad line on every tick would otherwise fill the cycle log, and its
		// rotation would drop the earlier file)
		private void LogClientRow(string kind, string message)
		{
			int unwritten;
			lock (this._clientRowsLock)
			{
				long now = NowMs();
				if (this._clientRows.TryGetValue(kind, out var row) && now - row.WrittenMs < RepeatRowIntervalMs)
				{
					this._clientRows[kind] = (row.WrittenMs, row.Unwritten + 1);
					return;
				}

				unwritten = row.Unwritten;
				this._clientRows[kind] = (now, 0);
			}

			LogError(unwritten > 0 ? $"{message}, {unwritten} more like it since its last row" : message);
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
