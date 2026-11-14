using System.Threading.Tasks;

namespace EveOPreview.Services
{
	// One place that may hold update.json: EVE-O's is HttpUpdateSource, one GET to one address; the tests feed a fake from a string
	// (LauncherIdentity.Tests), so no test reaches the network
	public interface IUpdateSource
	{
		// The address asked, as the built-in list or the stored source field names it
		string Url { get; }

		// The answer, never a throw: every failure is a result without a body, with the HTTP status (0: none) and the kind of failure
		Task<UpdateFetchResult> Fetch();
	}

	public sealed class UpdateFetchResult
	{
		// The HTTP status of the last answer (0: no answer: no network, a timeout, TLS, a body over the cap)
		public int Status { get; set; }

		// The kind of failure ("timeout", an exception's type name, "redirect"), never an exception's text; null when the body came
		public string Error { get; set; }

		// The text of a 200 answer; null otherwise
		public string Body { get; set; }
	}
}
