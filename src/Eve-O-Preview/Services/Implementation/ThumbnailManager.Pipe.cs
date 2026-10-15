using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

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

		public void ProcessPipeMessage(string type, JsonElement payload)
		{
			string clientName;
			switch (type)
			{
				case PipeAlertClient.MessageType:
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
					}
					else
					{
						this.LogUnknownPipeClient(type, clientName);
					}
					break;
				case PipeAgression.MessageType:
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
