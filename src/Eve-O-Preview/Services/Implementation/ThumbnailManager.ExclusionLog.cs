using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The exclusion log, EVE-O-Preview-exclusions.csv in the logs folder (debug mode only, created at its first line): every time a preview is
	// left out of the cycle keys or taken back in, and why, so a cycle key that finds nobody can be traced to the clicks
	// that emptied it. `time,event,client,excluded,detail`, with names, never an id:
	// - `start`: EVE-O started; excluded is how many names the profile leaves out, detail lists them;
	// - `toggled`: a Shift+click on the preview; detail says whether it was kept in the profile, and how many of the
	//   previews are left out after it;
	// - `opened`: a new preview that the profile leaves out (a preview that opens in the cycle writes nothing);
	// - `reapplied`: the profile's value changed a preview's state without a click (why: a title change such as a log-in,
	//   a window back from its vanish grace, a settings change or a profile switch).
	sealed partial class ThumbnailManager
	{
		private static readonly Lazy<CsvLog> ExclusionLog = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.Exclusions,"time,event,client,excluded,detail", "ExclusionLog"));

		private void WriteExclusionLog(string eventName, string client, string excluded, string detail)
		{
			ThumbnailManager.ExclusionLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(client), excluded, CsvLog.Quote(detail)));
		}

		// At start: the names the profile leaves out of the cycle keys
		private void WriteExclusionStart()
		{
			List<string> names = (this._configuration.CycleGroupExclusions ?? new Dictionary<string, bool>())
				.Where(x => x.Value).Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
			this.WriteExclusionLog("start", "", names.Count.ToString(), "left out by the profile: " + ((names.Count == 0) ? "none" : string.Join("; ", names)));
		}

		// A Shift+click on a preview; kept: what was written to the profile
		private void WriteExclusionToggled(IThumbnailView view, string kept)
		{
			int leftOut = this._thumbnailViews.Values.Count(x => x.IsExcludedFromCycleGroup);
			this.WriteExclusionLog("toggled", view.Title, view.IsExcludedFromCycleGroup ? "1" : "0", kept + ", previews left out " + leftOut + " of " + this._thumbnailViews.Count);
		}

		// Sets a preview's exclusion from the profile (IsTitleExcluded), and logs it when that changed its state, or when a new
		// preview opens left out
		private void ApplyExclusion(IThumbnailView view, string title, string why, bool opened = false)
		{
			bool was = view.IsExcludedFromCycleGroup;
			view.IsExcludedFromCycleGroup = this.IsTitleExcluded(title);
			if (opened ? view.IsExcludedFromCycleGroup : (view.IsExcludedFromCycleGroup != was))
			{
				this.WriteExclusionLog(opened ? "opened" : "reapplied", title, view.IsExcludedFromCycleGroup ? "1" : "0", why);
			}
		}
	}
}
