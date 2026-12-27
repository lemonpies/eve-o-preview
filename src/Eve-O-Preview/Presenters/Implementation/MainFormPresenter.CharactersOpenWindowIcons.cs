using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Services;
using EveOPreview.View;
using OpenWindowIcon = (System.IntPtr Window, string Program, EveOPreview.View.ProgramIcon Icon);

namespace EveOPreview.Presenters
{
	// The Add application dialog's icons: each listed window's own icon, read once per window each time the dialog opens, off the UI thread,
	// through IProcessMonitor.ReadProgramWindowIcon, which names the window's process afresh before it asks. A window that gave none (a hung
	// program, a window with no icon) is remembered as such, so the dialog's 3 s re-read never asks it again; the dialog draws its App glyph for
	// it. The icons are forgotten when the dialog closes: a read still out then asks no further window, and is dropped when it comes back. Only
	// pixels are kept here (ProgramIcon): no GDI object crosses from the pool thread to the view
	public partial class MainFormPresenter
	{
		// The icons read since the dialog opened, by window and program; null: asked, and none given
		private readonly Dictionary<(IntPtr Window, string Program), ProgramIcon> _openWindowIcons = new Dictionary<(IntPtr Window, string Program), ProgramIcon>();
		// This opening of the dialog, cancelled when it closes; null while no read was asked for since. UI thread only
		private CancellationTokenSource _openWindowsOpening;
		// An icon read is on its way: the next refresh's windows are read when it is back
		private bool _openWindowIconsReading;

		// Test seam (as OpenWindowsRunner): runs the icon read; tests run it at once, or hold it to answer later
		internal Func<Func<List<OpenWindowIcon>>, Task<List<OpenWindowIcon>>> OpenWindowIconsRunner { get; set; } = work => Task.Run(work);

		// Two names of a program are one key when they differ in case or padding only, as IsSameProgram compares them
		private static (IntPtr Window, string Program) OpenWindowIconKey(IntPtr window, string program)
		{
			return (window, (program ?? string.Empty).Trim().ToUpperInvariant());
		}

		// The icon read for this window this opening; null while none is known
		private ProgramIcon IconOfOpenWindow(IntPtr window, string program)
		{
			return this._openWindowIcons.TryGetValue(MainFormPresenter.OpenWindowIconKey(window, program), out ProgramIcon icon) ? icon : null;
		}

		// The token of this opening of the dialog, taken before a read starts. A read out keeps it, never the source: a token still says
		// it was cancelled after its source was disposed
		private CancellationToken OpenWindowsOpening()
		{
			this._openWindowsOpening ??= new CancellationTokenSource();
			return this._openWindowsOpening.Token;
		}

		// The windows the dialog lists that were not asked yet this opening (by process one of each program: no other is asked), read off the
		// UI thread; the rows shown again with their icons when it is back, unless the dialog closed meanwhile. Windows a refresh found while
		// it was out are read right after it
		private async void ReadOpenWindowIcons(CancellationToken opening)
		{
			if (this._openWindowIconsReading || (this._processMonitor == null))
			{
				return;
			}

			List<(IntPtr Window, string Program)> wanted = this.ListedOpenWindows()
				.Where(window => (window.Handle != IntPtr.Zero) && !this._openWindowIcons.ContainsKey(MainFormPresenter.OpenWindowIconKey(window.Handle, window.Program)))
				.Select(window => (window.Handle, window.Program))
				.ToList();
			if (wanted.Count == 0)
			{
				return;
			}

			this._openWindowIconsReading = true;
			IProcessMonitor monitor = this._processMonitor;
			List<OpenWindowIcon> read;
			try
			{
				read = await this.OpenWindowIconsRunner(() => MainFormPresenter.ReadIcons(monitor, wanted, opening));
			}
			finally
			{
				this._openWindowIconsReading = false;
			}

			if (opening.IsCancellationRequested)
			{
				return;
			}

			foreach ((IntPtr window, string program, ProgramIcon icon) in read)
			{
				this._openWindowIcons[MainFormPresenter.OpenWindowIconKey(window, program)] = icon;
			}

			this.PublishOpenWindows();
			this.ReadOpenWindowIcons(opening);
		}

		// On the pool thread: each window's icon copied to pixels, its bitmap disposed at once. Another program's window may be asked only
		// while the dialog is open, so once it closed no further process list is read and no further window asked
		private static List<OpenWindowIcon> ReadIcons(IProcessMonitor monitor, List<(IntPtr Window, string Program)> wanted, CancellationToken opening)
		{
			List<OpenWindowIcon> read = new List<OpenWindowIcon>(wanted.Count);
			foreach ((IntPtr window, string program) in wanted)
			{
				if (opening.IsCancellationRequested)
				{
					break;
				}

				using (Bitmap bitmap = monitor.ReadProgramWindowIcon(window, program))
				{
					read.Add((window, program, ProgramIcon.FromBitmap(bitmap)));
				}
			}

			return read;
		}

		// The dialog closed: the icons go, and a read still out stops before its next window and is dropped when it is back
		private void ForgetOpenWindowIcons()
		{
			this._openWindowsOpening?.Cancel();
			this._openWindowsOpening?.Dispose();
			this._openWindowsOpening = null;
			this._openWindowIcons.Clear();
		}
	}
}
