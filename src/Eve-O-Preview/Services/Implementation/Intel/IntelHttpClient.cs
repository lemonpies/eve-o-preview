using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.Intel
{
	// The intel button's requests, for a local list and a d-scan only, shaped as the character name lookup's (EsiCharacterNameLookup) and
	// the update check's (HttpUpdateSource): one POST per press, no cookies, no redirect followed (a Location is read as the link a site
	// answers), a capped body, a bounded timeout, the User-Agent that names EVE-BridgeView and its version. What it sends is the clipboard
	// text the player pressed the button for; nothing else (no character list, no window title, no profile). A single line sends nothing
	// through it: the browser opens zkillboard's search page for it (IntelTargets.ZkillSearch). Neither does the Dotlan button, which
	// finds a system's region in EVE-O's own table (DotlanRegions). Every failure ends in an answer with the status and the kind of
	// failure, never an exception's text, and never the paste. Linked into LauncherIdentity.Tests, which give it a stub handler (tests
	// never use the network)
	public sealed class IntelHttpClient
	{
		public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
		public const int BodyCap = 64 * 1024;

		private static readonly Lazy<HttpClient> SharedClient = new Lazy<HttpClient>(() => IntelHttpClient.CreateClient(IntelHttpClient.CreateHandler()));

		// null: EVE-O's one shared client, made at the first press (making the button's logic at a start makes no client)
		private readonly HttpMessageInvoker _client;

		public IntelHttpClient()
			: this(null)
		{
		}

		// The tests pass a client on a stub handler, made by CreateClient so it has EVE-O's own timeout, cap and headers
		internal IntelHttpClient(HttpMessageInvoker client)
		{
			this._client = client;
		}

		internal static HttpClientHandler CreateHandler()
		{
			return new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false };
		}

		internal static HttpClient CreateClient(HttpMessageHandler handler)
		{
			HttpClient client = new HttpClient(handler)
			{
				Timeout = IntelHttpClient.Timeout,
				MaxResponseContentBufferSize = IntelHttpClient.BodyCap
			};
			client.DefaultRequestHeaders.UserAgent.ParseAdd(EsiCharacterNameLookup.UserAgent());
			return client;
		}

		// localthreat's api reads the raw body as the paste (Report.parse): the text itself, not JSON
		public Task<IntelAnswer> PostLocalThreat(string text)
		{
			return this.Send(HttpMethod.Post, IntelTargets.LocalThreatReports, new StringContent(text, new UTF8Encoding(false), "text/plain"));
		}

		// dscan.info's own page posts its form with jQuery, which adds X-Requested-With: sent the same way
		public Task<IntelAnswer> PostDscan(string text)
		{
			return this.Send(HttpMethod.Post, IntelTargets.DscanPaste, new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>(IntelTargets.DscanField, text) }), "XMLHttpRequest");
		}

		// requestedWith: the X-Requested-With header's value; null sends none
		private async Task<IntelAnswer> Send(HttpMethod method, Uri address, HttpContent content, string requestedWith = null)
		{
			IntelAnswer answer = new IntelAnswer();
			try
			{
				using (CancellationTokenSource timeout = new CancellationTokenSource(IntelHttpClient.Timeout))
				using (HttpRequestMessage request = new HttpRequestMessage(method, address) { Content = content })
				{
					request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
					if (requestedWith != null)
					{
						request.Headers.Add("X-Requested-With", requestedWith);
					}

					using (HttpResponseMessage response = await this.SendAsync(request, timeout.Token).ConfigureAwait(false))
					{
						answer.Status = (int)response.StatusCode;
						answer.RetryAfterSeconds = IntelHttpClient.RetryAfter(response);
						Uri location = response.Headers.Location;
						if (location != null)
						{
							answer.Location = location.IsAbsoluteUri ? location : new Uri(address, location);
						}

						if ((answer.Status >= 200) && (answer.Status < 300))
						{
							answer.Body = await IntelHttpClient.ReadCapped(response, timeout.Token).ConfigureAwait(false);
						}
					}
				}
			}
			// Timeouts, no network, TLS, a body over the cap, a Location that is no address: only the kind is kept, and nothing opens
			catch (Exception ex)
			{
				return new IntelAnswer { Status = 0, Error = (ex is OperationCanceledException) ? "timeout" : ex.GetType().Name };
			}

			return answer;
		}

		private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
		{
			// HttpClient's own SendAsync reads the whole answer into its capped buffer; a bare invoker (none in EVE-O) sends as it is
			HttpMessageInvoker invoker = this._client ?? IntelHttpClient.SharedClient.Value;
			return (invoker is HttpClient client)
				? client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token)
				: invoker.SendAsync(request, token);
		}

		// Retry-After as seconds (a date is counted from now); null when the answer has none
		private static int? RetryAfter(HttpResponseMessage response)
		{
			RetryConditionHeaderValue retry = response.Headers.RetryAfter;
			if (retry?.Delta != null)
			{
				return Math.Max(0, (int)Math.Ceiling(retry.Delta.Value.TotalSeconds));
			}

			if (retry?.Date != null)
			{
				return Math.Max(0, (int)Math.Ceiling((retry.Date.Value - DateTimeOffset.UtcNow).TotalSeconds));
			}

			return null;
		}

		// The body, refused past the cap even when the content was not buffered by the client (a stub invoker)
		private static async Task<string> ReadCapped(HttpResponseMessage response, CancellationToken token)
		{
			if ((response.Content.Headers.ContentLength ?? 0) > IntelHttpClient.BodyCap)
			{
				throw new HttpRequestException("over the cap");
			}

			string body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
			if (body.Length > IntelHttpClient.BodyCap)
			{
				throw new HttpRequestException("over the cap");
			}

			return body;
		}
	}
}
