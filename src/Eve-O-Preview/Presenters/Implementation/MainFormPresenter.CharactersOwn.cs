using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The More settings window's edits beyond the older per-client entries: the character's own opacity and zoom factor, its label and
	// highlight hides and refused bleeds (ThumbnailConfiguration.PerClientOwn.cs), a section's Reset and Reset all to defaults, and CPU
	// Affinity's Apply to all characters. Each is saved as the window's other edits are (FinishCharacterDetailEdit) and the rows pushed again
	public partial class MainFormPresenter
	{
		// The settings each Reset takes out of a character. Reset all clears the window's four resettable sections and never its saved places,
		// its label, hotkey, Hide Preview, Login Screen or cycle groups
		private static readonly string[] PreviewModeSettings = { "PerClientPreventPreviews", "PerClientPreventPreviewColor", "PerClientPreventPreviewImage" };
		private static readonly string[] CustomPreviewSettings =
			{ "PerClientThumbnailSize", "PerClientOpacity", "PerClientZoomFactor", "PerClientZoomAnchor", "PerClientActiveClientHighlightColor" };
		private static readonly string[] CoreSettings = { "PerClientCoreAffinity" };
		private static readonly string[] MarkerSettings =
			{ "PerClientHideName", "PerClientHideSystemName", "PerClientHideLabel", "PerClientHideHighlight", "PerClientHideDamageMeter", "PerClientHideWormholeClass",
			  "PerClientHideStatusMarkers", "PerClientRefusedMarkers", "PerClientRefusedBleeds" };

		private void InitCharacterOwn()
		{
			this.View.CharacterOpacityChanged = this.UserEdit<string, int?>(this.SaveCharacterOpacity);
			this.View.CharacterZoomFactorChanged = this.UserEdit<string, int?>(this.SaveCharacterZoomFactor);
			this.View.CharacterHideLabelChanged = this.UserEdit<string, bool>(this.SaveCharacterHideLabel);
			this.View.CharacterHideHighlightChanged = this.UserEdit<string, bool>(this.SaveCharacterHideHighlight);
			this.View.CharacterHideDamageMeterChanged = this.UserEdit<string, bool>(this.SaveCharacterHideDamageMeter);
			this.View.CharacterHideWormholeClassChanged = this.UserEdit<string, bool>(this.SaveCharacterHideWormholeClass);
			this.View.CharacterHideStatusMarkersChanged = this.UserEdit<string, bool>(this.SaveCharacterHideStatusMarkers);
			this.View.CharacterBleedRefusedChanged = this.UserEdit<string, string, bool>(this.SaveCharacterBleedRefused);
			this.View.CharacterResetRequested = this.UserEdit<string, CharacterResetScope>(this.ResetCharacterSettings);
			this.View.CharacterCoresAppliedToAll = this.UserEdit<string>(this.ApplyCoresToAllCharacters);
			this.InitCharacterFile();
			this.InitCharacterCopy();
		}

		// The window's values of a title beyond DetailsOf's: its own entries and the profile's values that apply without one
		private void FillCharacterOwnDetails(CharacterDetails details, string title)
		{
			IThumbnailConfiguration profile = this._configuration;
			details.Opacity = MainFormPresenter.EntryOf(profile.PerClientOpacity, title);
			details.GlobalOpacity = ThumbnailLimits.OpacityPercentOf(profile.ThumbnailOpacity);
			details.ZoomFactor = MainFormPresenter.EntryOf(profile.PerClientZoomFactor, title);
			details.GlobalZoomFactor = profile.ThumbnailZoomFactor;
			details.HideLabel = !profile.IsClientLabelShown(title);
			details.HideHighlight = !profile.IsHighlightShown(title);
			details.HideDamageMeter = !profile.IsDamageMeterShown(title);
			details.HideWormholeClass = !profile.IsWormholeClassShown(title);
			details.HideStatusMarkers = !profile.AreStatusMarkersShown(title);
			details.RefusedBleeds = profile.PerClientRefusedBleeds.TryGetValue(title, out List<string> refused) && (refused != null)
				? refused.Where(name => !string.IsNullOrEmpty(name)).ToList()
				: (IReadOnlyList<string>)Array.Empty<string>();
			details.SavedPlaces = (profile is ThumbnailConfiguration settings)
				? settings.SavedPlacesOf(title)
				: (IReadOnlyList<KeyValuePair<string, System.Drawing.Point>>)Array.Empty<KeyValuePair<string, System.Drawing.Point>>();
		}

		// null removes the entry; a percent outside the slider's range is brought into it
		private void SaveCharacterOpacity(string title, int? percent)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			int? value = percent.HasValue ? Math.Clamp(percent.Value, ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax) : (int?)null;
			SetEntry(this._configuration.PerClientOpacity, title, value);
			// A slider's steps: written once they rest; the previews read the opacity at their next refresh
			this.ScheduleCoalescedConfigurationSave();
			// Keep the cached rows' Opacity in sync so reopening More settings or toggling another option never shows a stale step
			this.PushCharactersToView();
		}

		// null removes the entry; a factor outside the Zoom box's range is brought into it
		private async void SaveCharacterZoomFactor(string title, int? factor)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			int? value = factor.HasValue ? Math.Clamp(factor.Value, ThumbnailLimits.ZoomFactorMin, ThumbnailLimits.ZoomFactorMax) : (int?)null;
			SetEntry(this._configuration.PerClientZoomFactor, title, value);
			await this.FinishCharacterDetailEdit(false, false, true);
		}

		private async void SaveCharacterHideLabel(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideLabel, title, hidden);
			await this.FinishCharacterDetailEdit(true, false);
		}

		private async void SaveCharacterHideHighlight(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideHighlight, title, hidden);
			await this.FinishCharacterDetailEdit(true, false);
		}

		// The previews refresh at once, so the character's DPS meter goes or comes back while the game log hands its texts
		private async void SaveCharacterHideDamageMeter(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideDamageMeter, title, hidden);
			await this.FinishCharacterDetailEdit(true, false);
		}

		// The previews refresh at once, so the character's wormhole class goes or comes back
		private async void SaveCharacterHideWormholeClass(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideWormholeClass, title, hidden);
			await this.FinishCharacterDetailEdit(true, false);
		}

		// The previews refresh at once, so the character's status markers go or come back; its refused markers and bleeds are left as they are
		private async void SaveCharacterHideStatusMarkers(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideStatusMarkers, title, hidden);
			await this.FinishCharacterDetailEdit(true, false);
		}

		// A bleed of the character's set, by its status's name (a GameLogFeature member), kept in the statuses' order and taken out whole when
		// it empties, as the refused markers are (SaveCharacterMarkerRefused)
		private async void SaveCharacterBleedRefused(string title, string marker, bool refused)
		{
			if (MainFormPresenter.SetRefusedStatus(this._configuration.PerClientRefusedBleeds, title, marker, refused))
			{
				await this.FinishCharacterDetailEdit(false, false);
			}
		}

		// Reset all to defaults, a section's Reset section, Custom Marker Settings' reset: the character's entries of those settings go
		private async void ResetCharacterSettings(string title, CharacterResetScope scope)
		{
			if (string.IsNullOrEmpty(title) || !(this._configuration is ThumbnailConfiguration settings))
			{
				return;
			}

			IEnumerable<string> names = scope switch
			{
				CharacterResetScope.CustomPreview => MainFormPresenter.CustomPreviewSettings,
				CharacterResetScope.Markers => MainFormPresenter.MarkerSettings,
				_ => MainFormPresenter.PreviewModeSettings.Concat(MainFormPresenter.CustomPreviewSettings).Concat(MainFormPresenter.CoreSettings)
					.Concat(MainFormPresenter.MarkerSettings)
			};
			HashSet<string> taken = new HashSet<string>(names, StringComparer.Ordinal);
			foreach (ThumbnailConfiguration.ClientSettingEntry setting in settings.GetAllClientSettings().Where(setting => taken.Contains(setting.Name)))
			{
				setting.Remove(title, true);
			}

			await this.FinishCharacterDetailEdit(true, true);
		}

		// Apply to all characters: every character on the page takes this one's core mask, its entry or none (an empty entry counts as none;
		// the windows of other programs keep theirs)
		private async void ApplyCoresToAllCharacters(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, string> masks = this._configuration.PerClientCoreAffinity ??= new Dictionary<string, string>();
			string mask = masks.TryGetValue(title, out string own) && !string.IsNullOrEmpty(own) ? own : null;
			foreach (string other in this.CurrentCharacterTitlesOrder().Where(other => KnownCharacters.KindOf(other) == KnownCharacterKind.Character))
			{
				if (mask == null)
				{
					masks.Remove(other);
				}
				else
				{
					masks[other] = mask;
				}
			}

			await this.FinishCharacterDetailEdit(false, false);
		}
	}
}
