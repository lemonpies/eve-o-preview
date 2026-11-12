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

		// Each direction's pipe buffer: an answer is written into it without waiting for the client to read, so a client that
		// writes its next request before it reads the answer is served instead of waiting on the server for ever
		private const int PipeBufferBytes = 4096;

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
					options,
					PipeBufferBytes,
					PipeBufferBytes);

				isFirst = false;
				return stream;
			};
		}

		// Test seam: used by PipeServerTests to simulate creation or connection failures
		internal Func<NamedPipeServerStream> CreatePipe { get; set; }

		// Test seam: the clock of the repeated rows, in milliseconds (ReviewP12PipeServerTests sets the time)
		internal Func<long> NowMs { get; set; } = () => Environment.TickCount64;

		// How long one answer may wait for the client to read: a client that never reads is cut off then, not waited on for
		// ever once the pipe buffer is full. A seam: Review2P12PipeServerTests sets a short one
		internal int AnswerTimeoutMs { get; set; } = 5000;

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

				// When this pass had its pipe, or -1 before that
				long pipeSinceMs = -1;

				try
				{
					pipe = CreatePipe();
					pipeSinceMs = NowMs();

					// After a run of errors (one alone was its own row, and the listener retried at once), one row says so
					if (runErrors > 1 && !listeningAgainLogged)
					{
						listeningAgainLogged = true;
						LogError($"listener listening again, {runErrors} error(s) over {(pipeSinceMs - runStartMs) / 1000} s");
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

					// An error after its pipe listened for a while starts a new run: the listener was healthy in between, so two
					// errors hours apart are two rows of their own, not one long outage
					if (pipeSinceMs >= 0 && now - pipeSinceMs >= RepeatRowIntervalMs)
					{
						runErrors = 0;
					}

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
				catch (OperationCanceledException) when (!token.IsCancellationRequested)
				{
					// An answer the client did not read within AnswerTimeoutMs (WriteAnswerAsync): this connection ends, the
					// listener goes on. A cancel at shutdown is not caught here and stays quiet
					LogClientRow("answer not read", $"an answer was not read within {this.AnswerTimeoutMs} ms, connection closed");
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
					await TryAnswerBadLineAsync(writer, line, token);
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

				await WriteAnswerAsync(writer, response, token);
			}
		}

		// A bad line is answered when it has a request id to answer to, and skipped when it has none (or one that is not a
		// string: TryGetGuid throws on any other kind of value)
		private async Task TryAnswerBadLineAsync(StreamWriter writer, string line, CancellationToken token)
		{
			Guid requestId;

			try
			{
				using var document = JsonDocument.Parse(line);

				if (document.RootElement.ValueKind != JsonValueKind.Object ||
					!document.RootElement.TryGetProperty(nameof(PipeEnvelope.RequestId), out var id) ||
					id.ValueKind != JsonValueKind.String ||
					!id.TryGetGuid(out requestId))
					return;
			}
			// Malformed JSON when extracting RequestId: skip reply
			catch (JsonException)
			{
				return;
			}

			await WriteAnswerAsync(writer, new PipeResponseEnvelope(requestId, false, "Invalid message"), token);
		}

		// One answer line, waiting at most AnswerTimeoutMs for room in the pipe (the client reads too slowly or not at all), or
		// until shutdown. Either throws OperationCanceledException, which ends the connection
		private async Task WriteAnswerAsync(StreamWriter writer, PipeResponseEnvelope response, CancellationToken token)
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(this.AnswerTimeoutMs);

			await writer.WriteLineAsync(JsonSerializer.Serialize(response).AsMemory(), timeout.Token);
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
