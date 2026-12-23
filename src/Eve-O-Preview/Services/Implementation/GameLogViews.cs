using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// The thumbnail manager's side of the game log wiring, kept out of the manager so that it is tested without it (design 6): which
	// previews are clients, and the calls that put a system name, markers or the ISK text on one.
	//
	// A window in its vanish grace (ThumbnailManager.VanishGrace) stays a client and keeps its preview: dropping it for those seconds
	// would end its state in the hub, and a long quiet stay in one system would then have no name until the next jump. The manager's
	// two lists change at every refresh, so they are asked at each call.
	public sealed class GameLogViews
	{
		private readonly Func<IEnumerable<IGameLogPreview>> _shown;
		private readonly Func<IEnumerable<IGameLogPreview>> _vanished;
		private readonly Func<IGameLogPreview, bool> _isOtherProgram;
		private readonly Func<string, string> _characterOfTitle;

		public GameLogViews(Func<IEnumerable<IGameLogPreview>> shown, Func<IEnumerable<IGameLogPreview>> vanished, Func<IGameLogPreview, bool> isOtherProgram,
			Func<string, string> characterOfTitle)
		{
			this._shown = shown;
			this._vanished = vanished;
			this._isOtherProgram = isOtherProgram;
			this._characterOfTitle = characterOfTitle;
		}

		// The windows as they are now; GameLogRunner picks the clients
		public IReadOnlyCollection<GameLogWindow> Windows()
		{
			return this.All()
				.Select(preview => new GameLogWindow(preview.Id, preview.ProcessId, this._characterOfTitle(preview.WindowTitle), this._isOtherProgram(preview)))
				.ToList();
		}

		// A system name for the window's preview, on the UI thread. False when the window has no preview any more (it went since the
		// read began): nothing was shown
		public bool ShowSystem(IntPtr window, string systemName)
		{
			IGameLogPreview preview = this.PreviewOf(window);
			if (preview == null)
			{
				return false;
			}

			preview.ShowSystem(systemName);
			return true;
		}

		// The window's markers, on the UI thread; nothing when it has no preview any more
		public void ShowMarkers(IntPtr window, IReadOnlyList<GameLogMarker> markers)
		{
			this.PreviewOf(window)?.ShowMarkers(markers);
		}

		// The window's ISK counter text, on the UI thread; nothing when it has no preview any more
		public void ShowIsk(IntPtr window, string text)
		{
			this.PreviewOf(window)?.ShowIsk(text);
		}

		// The window's damage texts, on the UI thread; nothing when it has no preview any more
		public void ShowDamage(IntPtr window, string incoming, string outgoing)
		{
			this.PreviewOf(window)?.ShowDamage(incoming, outgoing);
		}

		private IGameLogPreview PreviewOf(IntPtr window)
		{
			return this.All().FirstOrDefault(preview => preview.Id == window);
		}

		private IEnumerable<IGameLogPreview> All()
		{
			return this._shown().Concat(this._vanished());
		}
	}
}
