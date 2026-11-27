using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.View;
using MediatR;

namespace EveOPreview.Presenters
{
	// The Dotlan button asks which system the client last in front is in
	sealed class DotlanFrontSystem : IRequest<DotlanFront>
	{
	}

	// The answer comes from what EVE-O already shows: the client EVE-O last saw in front (IThumbnailManager.GetActiveClient), and the name
	// on its preview's system-name label, which the game log's hub put there (GameLogHub.SystemOf) or the pipe did. Used only while the
	// game log's system-name feature is on for that character, as the label is the game log's then: the System name switch alone, which
	// runs the reader by itself by design, and the character not opted out. Nothing new is read of EVE: no file, no window, no process.
	// Sent and answered on the UI thread, as the manager runs there. While the player has refused the game log features
	// (AppSettings.DisableGameLogFeatures) the feature counts as off whatever the profile says, so the refusal is FeatureOff and not
	// NoName: no reader runs then, so no system will ever come
	sealed class DotlanFrontSystemHandler : IRequestHandler<DotlanFrontSystem, DotlanFront>
	{
		private readonly IThumbnailManager _manager;
		private readonly IThumbnailConfiguration _configuration;
		private readonly IConfigurationStorage _storage;

		public DotlanFrontSystemHandler(IThumbnailManager manager, IThumbnailConfiguration configuration, IConfigurationStorage storage)
		{
			this._manager = manager;
			this._configuration = configuration;
			this._storage = storage;
		}

		public Task<DotlanFront> Handle(DotlanFrontSystem request, CancellationToken cancellationToken)
		{
			IThumbnailView front = this._manager.GetActiveClient();
			string character = KnownCharacters.NameOfTitle(front?.Title);
			bool systemNameOn = this._configuration.GameLogSystemName
				&& !(this._storage.AppSettings?.IsGameLogOptedOut(character) ?? false)
				&& !(this._storage.AppSettings?.DisableGameLogFeatures ?? false);
			string shown = (front as IGameLogPreview)?.ShownSystem;
			return Task.FromResult(DotlanFront.Of(character, front?.IsLoggedOff ?? false, systemNameOn, shown));
		}
	}
}
