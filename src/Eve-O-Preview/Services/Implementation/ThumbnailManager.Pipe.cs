using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Named pipe messages and client lookups
	sealed partial class ThumbnailManager
	{
		// Raised on a pool thread by the pipe server. The handling looks up views, which the UI thread adds and removes, so it is posted there
		private void PipeMessageReceived(object sender, PipeEnvelope e)
		{
			this._platform.Post(() =>
			{
				try
				{
					this._mediator.Publish(new ThumbnailPipeMessage(e.Type, e.Payload));
				}
				catch (Exception ex)
				{
					// Isolates pipe message dispatch so a handler failure or malformed payload does not crash the UI loop
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"pipe message {e.Type}: {ex.Message}"));
				}
			});
		}

		public IThumbnailView GetClientByTitle(string title)
		{
			return _thumbnailViews.FirstOrDefault(x => x.Value.Title == title).Value;
		}

		public IThumbnailView GetClientByClientName(string clientName)
		{
			// By the window's own title, so a logged-off window that goes by its character gets no alerts meant for it
			return _thumbnailViews.FirstOrDefault(x => this.PipeNameOf(x.Value) == clientName).Value;
		}

		// The name an alert from EVE's pipe finds a window by: an EVE client's own title without "EVE - " (as ClientName is
		// worked out), another program's window's name
		private string PipeNameOf(IThumbnailView view)
		{
			return this.IsOtherProgramWindow(view) ? view.ClientName
				: (view.WindowTitle ?? "").Replace("EVE - ", "").Replace("EVE Frontier - ", "*");
		}

		private const int MaxUnknownPipeClients = 256;
		private readonly HashSet<string> _unknownPipeClients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private bool _unknownPipeClientsCappedLogged;

		private void LogUnknownPipeClient(string type, string clientName)
		{
			clientName = CsvLog.Cut(clientName);
			if (this._unknownPipeClients.Contains(clientName))
			{
				return;
			}

			if (this._unknownPipeClients.Count >= ThumbnailManager.MaxUnknownPipeClients)
			{
				if (!this._unknownPipeClientsCappedLogged)
				{
					this._unknownPipeClientsCappedLogged = true;
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote("pipe messages: unknown client cap (256) reached; further unknown client names will not be logged"));
				}
				return;
			}

			this._unknownPipeClients.Add(clientName);
			CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"pipe message {type}: unknown client '{clientName}'"));
		}

		private bool _overlongPipeFieldLogged;

		private void CheckOverlongField(string type, string fieldName, JsonElement payload)
		{
			if (!this._overlongPipeFieldLogged &&
				payload.TryGetProperty(fieldName, out var property) &&
				property.ValueKind == JsonValueKind.String &&
				(property.GetString()?.Length ?? 0) > CsvLog.MaxNameLength)
			{
				this._overlongPipeFieldLogged = true;
				CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"pipe message {type}: field '{fieldName}' exceeds length cap ({CsvLog.MaxNameLength})"));
			}
		}

		public void ProcessPipeMessage(string type, JsonElement payload)
		{
			string clientName;
			switch (type)
			{
				case PipeAlertClient.MessageType:
					this.CheckOverlongField(type, "Client", payload);
					this.CheckOverlongField(type, "SystemName", payload);
					this.CheckOverlongField(type, "AlertText", payload);
					PipeAlertClient payloadAlertClient = JsonSerializer.Deserialize<PipeAlertClient>(payload);
					clientName = payloadAlertClient?.Client;
					if (string.IsNullOrEmpty(clientName))
					{
						return;
					}
					IThumbnailView viewAlert = this.GetClientByClientName(clientName);
					if (viewAlert != null)
					{
						viewAlert.PipeAlertClient(payloadAlertClient);
					}
					else
					{
						this.LogUnknownPipeClient(type, clientName);
					}
					break;
				case PipeSystemUpdate.MessageType:
					this.CheckOverlongField(type, "Client", payload);
					this.CheckOverlongField(type, "SystemName", payload);
					PipeSystemUpdate payloadSystemUpdate = JsonSerializer.Deserialize<PipeSystemUpdate>(payload);
					clientName = payloadSystemUpdate?.Client;
					if (string.IsNullOrEmpty(clientName))
					{
						return;
					}
					IThumbnailView viewSystem = this.GetClientByClientName(clientName);
					if (viewSystem != null)
					{
						viewSystem.PipeSystemUpdate(payloadSystemUpdate.SystemName);
						// The newest name wins, whichever source gave it (game-log design 5)
						this._gameLog?.PipeSystem(viewSystem.Id, payloadSystemUpdate.SystemName);
					}
					else
					{
						this.LogUnknownPipeClient(type, clientName);
					}
					break;
				case PipeAgression.MessageType:
					this.CheckOverlongField(type, "Client", payload);
					PipeAgression payloadAgression = JsonSerializer.Deserialize<PipeAgression>(payload);
					clientName = payloadAgression?.Client;
					if (string.IsNullOrEmpty(clientName))
					{
						return;
					}
					IThumbnailView viewAgression = this.GetClientByClientName(clientName);
					if (viewAgression != null)
					{
						viewAgression.PipeAgression(payloadAgression.Agression);
					}
					else
					{
						this.LogUnknownPipeClient(type, clientName);
					}
					break;
			}
		}

	}
}
