using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.UpdateCheck
{
	// The real request for update.json: one GET, shaped as the ESI name lookup's request (EsiCharacterNameLookup): no cookies, a capped
	// response buffer, the same User-Agent that names EVE-O Preview heavy and its version, nothing else sent (no id, no counter, no
	// profile, no character). 4 s for the whole of it, inside the start's 5 s window: an answer later than that would be dropped anyway.
	// Redirects are not followed by the handler; Fetch follows one itself, only to an allowed host (UpdateSources). Every failure ends in a
	// result with the status and the kind of failure, never an exception's text. Linked into LauncherIdentity.Tests, which give it a stub
	// handler (tests never use the network)
	public sealed class HttpUpdateSource : IUpdateSource
	{
		public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);
		public const int BodyCap = 64 * 1024;

		private static readonly Lazy<HttpClient> SharedClient = new Lazy<HttpClient>(() => HttpUpdateSource.CreateClient(HttpUpdateSource.CreateHandler()));

		private readonly HttpMessageInvoker _client;

		public HttpUpdateSource(string url)
			: this(url, HttpUpdateSource.SharedClient.Value)
		{
		}

		// The tests pass a client on a stub handler, made by CreateClient so it has EVE-O's own timeout, cap and headers
		internal HttpUpdateSource(string url, HttpMessageInvoker client)
		{
			this.Url = url;
			this._client = client;
		}

		public string Url { get; }

		// EVE-O's sources: one per address, on the one shared client
		public static IReadOnlyList<IUpdateSource> For(IEnumerable<string> addresses)
		{
			return addresses.Select(address => (IUpdateSource)new HttpUpdateSource(address)).ToList();
		}

		internal static HttpClientHandler CreateHandler()
		{
			return new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false };
		}

		internal static HttpClient CreateClient(HttpMessageHandler handler)
		{
			HttpClient client = new HttpClient(handler)
			{
				Timeout = HttpUpdateSource.Timeout,
				MaxResponseContentBufferSize = HttpUpdateSource.BodyCap
			};
			client.DefaultRequestHeaders.UserAgent.ParseAdd(EsiCharacterNameLookup.UserAgent());
			return client;
		}

		public async Task<UpdateFetchResult> Fetch()
		{
			UpdateFetchResult result = new UpdateFetchResult();
			try
			{
				using (CancellationTokenSource timeout = new CancellationTokenSource(HttpUpdateSource.Timeout))
				{
					Uri address = new Uri(this.Url);
					for (int hop = 0; hop < 2; hop++)
					{
						using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, address))
						using (HttpResponseMessage response = await this.SendAsync(request, timeout.Token).ConfigureAwait(false))
						{
							result.Status = (int)response.StatusCode;
							Uri next = HttpUpdateSource.RedirectTarget(response, address);
							if (next == null)
							{
								if (response.StatusCode == HttpStatusCode.OK)
								{
									result.Body = await HttpUpdateSource.ReadCapped(response, timeout.Token).ConfigureAwait(false);
								}

								return result;
							}

							// One redirect, to an allowed host; a second one, or one elsewhere, ends the check for this source
							if ((hop > 0) || !UpdateSources.IsAllowed(next))
							{
								result.Error = "redirect";
								return result;
							}

							address = next;
						}
					}
				}
			}
			// Timeouts, no network, TLS, a body over the cap: only the kind is kept, and the check stays silent about it
			catch (Exception ex)
			{
				return new UpdateFetchResult { Status = 0, Error = (ex is OperationCanceledException) ? "timeout" : ex.GetType().Name };
			}

			return result;
		}

		private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
		{
			// HttpClient's own SendAsync reads the whole answer into its capped buffer; a bare invoker (none in EVE-O) sends as it is
			return (this._client is HttpClient client)
				? client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token)
				: this._client.SendAsync(request, token);
		}

		// The address a 301, 302, 303, 307 or 308 points to (relative to the one asked); null for any other answer
		private static Uri RedirectTarget(HttpResponseMessage response, Uri asked)
		{
			int status = (int)response.StatusCode;
			bool redirect = (status == 301) || (status == 302) || (status == 303) || (status == 307) || (status == 308);
			Uri location = response.Headers.Location;
			if (!redirect || (location == null))
			{
				return null;
			}

			return location.IsAbsoluteUri ? location : new Uri(asked, location);
		}

		// The body, refused past the cap even when the content was not buffered by the client (a stub invoker)
		private static async Task<string> ReadCapped(HttpResponseMessage response, CancellationToken token)
		{
			if ((response.Content.Headers.ContentLength ?? 0) > HttpUpdateSource.BodyCap)
			{
				throw new HttpRequestException("over the cap");
			}

			string body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
			if (body.Length > HttpUpdateSource.BodyCap)
			{
				throw new HttpRequestException("over the cap");
			}

			return body;
		}
	}
}
