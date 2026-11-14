using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.UpdateCheck
{
	// One check: every source asked at once on the thread pool, and two ways to read what came back. Decide is the start's notice ("It
	// should pop up in first five seconds of opening Eve-O and otherwise try again next time"): it ends when every source has answered or
	// the deadline passed, whichever is first, and takes only the files in hand then; one that comes later shows nothing this session.
	// WhenAllAnswered has no deadline: the About page's row and the stored source field follow it
	public sealed class UpdateCheckRun
	{
		// The start's window, from the moment EVE-O starts the check (MainFormPresenter.OnRunStarting)
		public static readonly TimeSpan Window = TimeSpan.FromSeconds(5);

		private readonly List<Task<UpdateFetchResult>> _fetches;

		private UpdateCheckRun(List<Task<UpdateFetchResult>> fetches)
		{
			this._fetches = fetches;
		}

		public int Asked => this._fetches.Count;

		// The sources that have answered so far (an answer, a failure or a throw)
		public int AnsweredSoFar => this._fetches.Count(fetch => fetch.IsCompleted);

		public static UpdateCheckRun Start(IEnumerable<IUpdateSource> sources)
		{
			return new UpdateCheckRun((sources ?? Enumerable.Empty<IUpdateSource>()).Select(source => Task.Run(() => UpdateCheckRun.Ask(source))).ToList());
		}

		// What had arrived when the deadline passed, or when the last source answered if that was first
		public async Task<UpdateCheckResult> Decide(Task deadline)
		{
			await Task.WhenAny(Task.WhenAll(this._fetches), deadline).ConfigureAwait(false);
			return this.Collect();
		}

		public async Task<UpdateCheckResult> WhenAllAnswered()
		{
			await Task.WhenAll(this._fetches).ConfigureAwait(false);
			return this.Collect();
		}

		private UpdateCheckResult Collect()
		{
			List<UpdateFetchResult> answers = this._fetches.Where(fetch => fetch.IsCompletedSuccessfully).Select(fetch => fetch.Result).ToList();
			List<UpdateFile> files = answers.Select(answer => UpdateFile.Parse(answer.Body)).Where(file => file != null).ToList();
			return new UpdateCheckResult(this.Asked, answers.Count, files);
		}

		private static async Task<UpdateFetchResult> Ask(IUpdateSource source)
		{
			try
			{
				return (await source.Fetch().ConfigureAwait(false)) ?? new UpdateFetchResult { Error = "no result" };
			}
			// A source is to end every failure in a result (HttpUpdateSource does); one that throws anyway counts as no answer, so a
			// fault in one source can't take the other's answer with it
			catch (Exception ex)
			{
				return new UpdateFetchResult { Error = ex.GetType().Name };
			}
		}
	}

	// The valid files in hand at the time a check was read, of how many sources asked and answered
	public sealed class UpdateCheckResult
	{
		public UpdateCheckResult(int asked, int answered, IReadOnlyList<UpdateFile> files)
		{
			this.Asked = asked;
			this.Answered = answered;
			this.Files = files;
		}

		public int Asked { get; }

		public int Answered { get; }

		public IReadOnlyList<UpdateFile> Files { get; }

		// The highest version of the valid files, whichever answered first; null when none was valid
		public UpdateFile Newest => this.Files.OrderByDescending(file => file.Version).FirstOrDefault();

		// The notice to show: the newest file when it is newer than this build and than the version the player skipped; null otherwise
		public UpdateFile Offer(Version current, string skippedVersion)
		{
			UpdateFile newest = this.Newest;
			Version skipped = UpdateFile.ParseVersion(skippedVersion);
			if ((newest == null) || (newest.Version <= UpdateFile.Normalize(current)) || ((skipped != null) && (newest.Version <= skipped)))
			{
				return null;
			}

			return newest;
		}

		// The source field to store after this check: the one of the highest file that names one (an empty string when it names a built-in
		// address, which clears the stored one), or the stored one unchanged when no file names any
		public string SourceToStore(string stored)
		{
			UpdateFile named = this.Files.OrderByDescending(file => file.Version).FirstOrDefault(file => (file.Source != null) || file.SourceIsBuiltIn);
			if (named == null)
			{
				return stored;
			}

			return named.SourceIsBuiltIn ? string.Empty : named.Source;
		}
	}
}
