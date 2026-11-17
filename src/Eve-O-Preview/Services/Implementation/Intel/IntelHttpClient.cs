using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.Intel
{
	// The intel button's requests, shaped as the ESI name lookup's (EsiCharacterNameLookup) and the update check's (HttpUpdateSource):
	// one POST per press, no cookies, no redirect followed (a Location is read as the link a site answers), a capped body, a bounded
	// timeout, the User-Agent that names EVE-O Preview heavy and its version. What it sends is the clipboard text the player pressed the
	// button for, and to ESI the one name it is; nothing else (no character list, no window title, no profile). The Dotlan button asks
	// public ESI, through the same client, for the region of the system its client's label shows: the POST of that one name and three
	// GETs, only for a map page and only the first time that system is asked for. Every failure ends in an answer with the status and
	// the kind of failure, never an exception's text, and never the paste. Linked into LauncherIdentity.Tests, which give it a stub
	// handler (tests never use the network)
	public sealed class IntelHttpClient
	{
		public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
		public const int BodyCap = 64 * 1024;

		// Public ESI, the one place the intel code names CCP's host: the ids POST and the Dotlan button's universe GETs build their
		// addresses from it. Not a page host (IntelTargets.IsAllowed never passes it), and no profile or setting changes it. It sits in this
		// file, whose row in the EULA allowlist covers the ESI requests
		internal const string EsiUniverseBase = "https://esi.evetech.net/latest/universe/";
		internal const string EsiQuery = "?datasource=tranquility&language=en";

		// Public ESI, names to ids: the mirror of the name lookup's /universe/names/ (EsiNames)
		internal static readonly Uri EsiIds = new Uri(IntelHttpClient.EsiUniverseBase + "ids/" + IntelHttpClient.EsiQuery);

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

		// POST /universe/ids/ with the one name: the answer's body holds the character's id when ESI knows the name
		public Task<IntelAnswer> ResolveCharacterId(string name)
		{
			return this.PostIds(name);
		}

		// The Dotlan button: the same POST with the system name the client's label shows; its answer's systems bucket holds the id.
		// Then the three public GETs that lead from the system to its region's name, for a map page
		public Task<IntelAnswer> ResolveSystemId(string name)
		{
			return this.PostIds(name);
		}

		public Task<IntelAnswer> GetSystem(long id)
		{
			return this.Send(HttpMethod.Get, IntelHttpClient.EsiUniverse("systems", id), null);
		}

		public Task<IntelAnswer> GetConstellation(long id)
		{
			return this.Send(HttpMethod.Get, IntelHttpClient.EsiUniverse("constellations", id), null);
		}

		public Task<IntelAnswer> GetRegion(long id)
		{
			return this.Send(HttpMethod.Get, IntelHttpClient.EsiUniverse("regions", id), null);
		}

		// /universe/<kind>/<id>/ at public ESI, the names in English as Dotlan writes them
		internal static Uri EsiUniverse(string kind, long id)
		{
			return new Uri(FormattableString.Invariant($"{IntelHttpClient.EsiUniverseBase}{kind}/{id}/{IntelHttpClient.EsiQuery}"));
		}

		// localthreat's api reads the raw body as the paste (Report.parse): the text itself, not JSON
		public Task<IntelAnswer> PostLocalThreat(string text)
		{
			return this.Send(HttpMethod.Post, IntelTargets.LocalThreatReports, new StringContent(text, new UTF8Encoding(false), "text/plain"));
		}

		public Task<IntelAnswer> PostDscan(string text)
		{
			return this.Send(HttpMethod.Post, IntelTargets.DscanPaste, new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>(IntelTargets.DscanField, text) }));
		}

		private Task<IntelAnswer> PostIds(string name)
		{
			return this.Send(HttpMethod.Post, IntelHttpClient.EsiIds, new StringContent(IntelSites.EsiIdsBody(name), new UTF8Encoding(false), "application/json"));
		}

		private async Task<IntelAnswer> Send(HttpMethod method, Uri address, HttpContent content)
		{
			IntelAnswer answer = new IntelAnswer();
			try
			{
				using (CancellationTokenSource timeout = new CancellationTokenSource(IntelHttpClient.Timeout))
				using (HttpRequestMessage request = new HttpRequestMessage(method, address) { Content = content })
				{
					request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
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

		// Retry-After as seconds (a date is counted from now), or with ESI's 420 its X-ESI-Error-Limit-Reset; null when neither is there.
		// ESI sends that header with every answer, so it is read only on a 420: a 400, a 500 or a 503 in downtime is no wait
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

			return ((int)response.StatusCode == 420) && response.Headers.TryGetValues("X-ESI-Error-Limit-Reset", out IEnumerable<string> values)
				? EsiNames.ReadInt(values.FirstOrDefault())
				: null;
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
