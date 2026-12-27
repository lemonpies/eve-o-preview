using System;
using System.Globalization;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Diagnostics
{
	// One row of the page timing log: what one page switch of the settings window, one DPI change or one theme change of it, cost. A part
	// that did not run in that switch (a build or a styling on a later visit) is null and its column is empty
	internal sealed class PageTimingRow
	{
		// The clock time the switch, the DPI change or the theme choice began, as the other logs write it (HH:mm:ss.fff)
		public string Time { get; set; }
		// "switch", "dpi" or "theme"
		public string Event { get; set; }
		// The page's key (its locale key, such as CharactersTabPage); for a "dpi" or "theme" row, the page in front then
		public string Page { get; set; }
		public bool? FirstVisit { get; set; }
		public double? BuildMs { get; set; }
		public double? StyleMs { get; set; }
		public double? SwapMs { get; set; }
		public double? LayoutMs { get; set; }
		public double? AfterMs { get; set; }
		public double? TotalMs { get; set; }
		public double? PaintMs { get; set; }
		public double? IdleMs { get; set; }
		public int? OldDpi { get; set; }
		public int? NewDpi { get; set; }
		public double? DpiHandlerMs { get; set; }
		public double? RecreateMs { get; set; }
		public int? Handles { get; set; }
		public int? LaterPages { get; set; }
	}

	// The page timing log, EVE-O-Preview-page-timing.csv in the logs folder (debug mode only, created at its first line): how long the settings
	// window takes to put a page on screen, so a page that feels slow can be measured and not guessed at. Only EVE-O's own work on its own window is
	// timed with a Stopwatch; nothing is read from the screen or from another program.
	// `time,event,page,first_visit,build_ms,style_ms,swap_ms,layout_ms,after_ms,total_ms,paint_ms,idle_ms,old_dpi,new_dpi,dpi_handler_ms,recreate_ms,
	// handles,later_pages`, times in milliseconds with one decimal:
	// - `switch`: one row per old page put in front (the settings window hosts none now, so it writes none); first_visit is true the first time that page is put in front since the window
	//   was made. build_ms: the page's construction, only when this switch built it, with the theming the build itself does (a page built here
	//   is styled by then). style_ms: the theming of a page that was built and is styled again, only when this switch did it (the first visit
	//   after a theme change). swap_ms: taking the old page out of the page host and putting the page in. layout_ms: the
	//   page host's layout of the page. after_ms: what the page does once shown (the Characters page takes the rows the presenter pushed while it
	//   was hidden; the cycle group page asks for its group's detail). total_ms: from the start of the switch to its end. recreate_ms and
	//   handles: on the first visit after a theme change that found the page built and not in front, the making again of its handles, and how
	//   many were made;
	// - `dpi`: one row per DPI change of the window, page being the page in front; old_dpi and new_dpi; dpi_handler_ms is the window's own
	//   handling of it (the rescale of the window and its controls, which Windows' message starts);
	// - `theme`: one row per recreation of the window for a theme change (RecreateWindow), page being the page in front, the time the theme's
	//   choice. style_ms: the theming of the shell and of the page in front at the choice (Theme); recreate_ms: the recreation, which makes
	//   the handles of the shell and of the page in front again, handles of them; later_pages: the built pages not in front, whose handles are
	//   made again and which are styled on their next visit (their `switch` row). total_ms: from the choice to the end of the recreation,
	//   with the wait for the Preferences and appearance window, the files and logs window or the setup wizard to close when the choice was made in
	//   one (the recreation waits for it).
	// paint_ms and idle_ms are measured from the start of the switch (for `dpi`, of the DPI change; for `theme`, of the choice) and are empty when
	// the window was not shown or another switch came first: paint_ms is the first Paint of the window, the page or one of the page's own
	// controls, and idle_ms is when the window's thread had drained its queue after it (the paint the switch asked for is done)
	static class PageTimingLog
	{
		public const string Header = "time,event,page,first_visit,build_ms,style_ms,swap_ms,layout_ms,after_ms,total_ms,paint_ms,idle_ms,old_dpi,new_dpi,dpi_handler_ms,recreate_ms,handles,later_pages";

		private static readonly Lazy<CsvLog> Log = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.PageTiming, PageTimingLog.Header, "PageTimingLog"));

		// Whether a switch is timed: debug mode is on (CsvLog's gate). With it off nothing is timed or written, a test's sink included
		public static bool IsOn => CsvLog.IsDebugModeOn();

		public static void Write(PageTimingRow row)
		{
			PageTimingLog.Log.Value.Write(PageTimingLog.Format(row));
		}

		public static string Format(PageTimingRow row)
		{
			return string.Join(",",
				row.Time,
				row.Event,
				row.Page,
				(row.FirstVisit == null) ? string.Empty : (row.FirstVisit.Value ? "true" : "false"),
				PageTimingLog.Ms(row.BuildMs),
				PageTimingLog.Ms(row.StyleMs),
				PageTimingLog.Ms(row.SwapMs),
				PageTimingLog.Ms(row.LayoutMs),
				PageTimingLog.Ms(row.AfterMs),
				PageTimingLog.Ms(row.TotalMs),
				PageTimingLog.Ms(row.PaintMs),
				PageTimingLog.Ms(row.IdleMs),
				row.OldDpi?.ToString(CultureInfo.InvariantCulture),
				row.NewDpi?.ToString(CultureInfo.InvariantCulture),
				PageTimingLog.Ms(row.DpiHandlerMs),
				PageTimingLog.Ms(row.RecreateMs),
				row.Handles?.ToString(CultureInfo.InvariantCulture),
				row.LaterPages?.ToString(CultureInfo.InvariantCulture));
		}

		private static string Ms(double? milliseconds)
		{
			return milliseconds?.ToString("0.0", CultureInfo.InvariantCulture) ?? string.Empty;
		}
	}
}
