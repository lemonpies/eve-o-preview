using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation
{
	// The real request to CCP's public ESI (POST /latest/universe/names/?datasource=tranquility): a JSON array of character ids,
	// Content-Type application/json, a User-Agent that names EVE-O Preview heavy and its version, a 10 s timeout. It sends
	// nothing else: no account id, no token, no name, no log text, no cookie. Async on the thread pool (HttpClient), the answer
	// handed to the caller's callback; every failure ends in a result with Status 0 and the kind of exception, never the text.
	// Linked into LauncherIdentity.Tests for handler and buffer cap verification (tests never use the network).
	public sealed class EsiCharacterNameLookup : ICharacterNameLookup
	{
		private static readonly HttpClient Client = EsiCharacterNameLookup.CreateClient();

		internal static HttpClientHandler CreateHandler()
		{
			return new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false };
		}

		// handler: the tests' stub, which answers without the network; null is the real one (CreateHandler)
		internal static HttpClient CreateClient(HttpMessageHandler handler = null)
		{
			HttpClient client = new HttpClient(handler ?? EsiCharacterNameLookup.CreateHandler())
			{
				Timeout = EsiNames.Timeout,
				MaxResponseContentBufferSize = 1024 * 1024
			};
			client.DefaultRequestHeaders.UserAgent.ParseAdd(EsiCharacterNameLookup.UserAgent());
			client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
			return client;
		}

		// "EVE-O-Preview-heavy/8.0.2.70 (+https://github.com/lemonpies/eve-o-preview)"
		public static string UserAgent()
		{
			Version version = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
			return "EVE-O-Preview-heavy/" + version + " (+https://github.com/lemonpies/eve-o-preview)";
		}

		public void Request(IReadOnlyList<long> ids, Action<CharacterNameLookupResult> done)
		{
			EsiCharacterNameLookup.Request(EsiCharacterNameLookup.Client, ids, done);
		}

		// The request through the given client: the tests pass one made by CreateClient with a stub handler, to see what is sent
		// and how the answer is read
		internal static void Request(HttpClient client, IReadOnlyList<long> ids, Action<CharacterNameLookupResult> done)
		{
			string body = EsiNames.BuildBody(ids);
			Task.Run(async () =>
			{
				CharacterNameLookupResult result = new CharacterNameLookupResult();
				try
				{
					using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, EsiNames.Url))
					{
						request.Content = new StringContent(body, new UTF8Encoding(false), "application/json");
						using (HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(false))
						{
							result.Status = (int)response.StatusCode;
							result.ErrorLimitRemain = EsiCharacterNameLookup.Header(response, "X-ESI-Error-Limit-Remain");
							result.ErrorLimitReset = EsiCharacterNameLookup.Header(response, "X-ESI-Error-Limit-Reset");
							result.RateLimitRemaining = EsiCharacterNameLookup.Header(response, "X-Ratelimit-Remaining");
							result.RetryAfterSeconds = response.Headers.RetryAfter?.Delta.HasValue == true
								? (int?)Math.Max(0, (int)Math.Ceiling(response.Headers.RetryAfter.Delta.Value.TotalSeconds))
								: EsiCharacterNameLookup.Header(response, "Retry-After");
							if (result.Status == 200)
							{
								result.Body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
							}
						}
					}
				}
				catch (Exception ex)
				{
					// Timeouts, no network, TLS: only the kind of exception is kept
					result = new CharacterNameLookupResult { Status = 0, Error = (ex is TaskCanceledException) ? "timeout" : ex.GetType().Name };
				}

				try
				{
					done(result);
				}
				// Isolate callback failures: a throwing completion handler must not crash the async worker
				catch (Exception)
				{
				}
			});
		}

		private static int? Header(HttpResponseMessage response, string name)
		{
			return response.Headers.TryGetValues(name, out IEnumerable<string> values) ? EsiNames.ReadInt(string.Join("", values)) : null;
		}
	}
}
