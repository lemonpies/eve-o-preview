using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Characters page's settings column (the drawing of 2026-11-24): what it shows of a character beyond the "Other…" window's values, and
	// the edits only it makes. The refusals (the markers a character does not show, its system name and its login screen support), each one
	// way: an entry switches off what the profile has on. And the saved places as values: the preview position and the client window, read
	// from the stores EVE-O writes as the player drags (GetThumbnailLocation, GetClientLayout); their Reset is the "Other…" window's
	// (MainFormPresenter.CharactersLayouts.cs), which takes out every entry of the character
	public partial class MainFormPresenter
	{
		// Asks GetThumbnailLocation for a place it does not hold: no saved position answers this
		private static readonly Point NoSavedPosition = new Point(int.MinValue, int.MinValue);

		private void InitCharacterPanel()
		{
			this.View.CharacterMarkerRefusedChanged = this.UserEdit<string, string, bool>(this.SaveCharacterMarkerRefused);
			this.View.CharacterHideSystemNameChanged = this.UserEdit<string, bool>(this.SaveCharacterHideSystemName);
			this.View.CharacterNoLoginSupportChanged = this.UserEdit<string, bool>(this.SaveCharacterNoLoginSupport);
		}

		// The column's values of a title, beside the "Other…" window's (DetailsOf)
		private void FillCharacterPanelDetails(CharacterDetails details, string title)
		{
			IThumbnailConfiguration profile = this._configuration;
			details.RefusedMarkers = profile.PerClientRefusedMarkers.TryGetValue(title, out List<string> refused) && (refused != null)
				? refused.Where(name => !string.IsNullOrEmpty(name)).ToList()
				: (IReadOnlyList<string>)Array.Empty<string>();
			details.HideSystemName = !profile.IsSystemNameShown(title);
			details.NoLoginSupport = !profile.IsLoginSupportOn(title);

			// With per-client layouts on, a character has a place per client in front: the one shown is where its preview goes while it is
			// in front itself (GetThumbnailLocation falls back to the shared place, as the previews do). The count is what Reset takes out
			details.PerClientLayouts = profile.EnablePerClientThumbnailLayouts;
			Point shown = profile.GetThumbnailLocation(title, title, MainFormPresenter.NoSavedPosition);
			details.PreviewPosition = (shown == MainFormPresenter.NoSavedPosition) ? (Point?)null : shown;
			details.PreviewPositionCount = (profile is ThumbnailConfiguration settings)
				? settings.GetAllClientSettings().Where(setting => MainFormPresenter.PreviewPositionSettings.Contains(setting.Name)).Sum(setting => setting.Remove(title, false))
				: 0;

			ClientLayout window = profile.GetClientLayout(title);
			details.WindowLayout = (window == null) ? (Rectangle?)null : new Rectangle(window.X, window.Y, window.Width, window.Height);
			details.WindowLayoutMaximized = (window != null) && window.IsMaximized;
		}

		// A marker of the character's set, by its box's name (a GameLogFeature member). The set keeps the boxes' order and is taken out whole
		// when it empties, so a character with nothing refused has no entry. The previews ask again at each refresh (ThumbnailView.KeepRefusals)
		private async void SaveCharacterMarkerRefused(string title, string marker, bool refused)
		{
			if (MainFormPresenter.SetRefusedStatus(this._configuration.PerClientRefusedMarkers, title, marker, refused))
			{
				await this.FinishCharacterDetailEdit(false, false);
			}
		}

		// A status of a character's refused set (its markers, its bleeds), by its name (a GameLogFeature member): put in or taken out, the set
		// kept in the statuses' order and taken out whole when it empties. false: no title or no such status, nothing changed
		private static bool SetRefusedStatus(Dictionary<string, List<string>> map, string title, string marker, bool refused)
		{
			if (string.IsNullOrEmpty(title) || !Enum.TryParse(marker, false, out GameLogFeature feature) || !Enum.IsDefined(typeof(GameLogFeature), feature))
			{
				return false;
			}

			HashSet<GameLogFeature> set = new HashSet<GameLogFeature>();
			if (map.TryGetValue(title, out List<string> held) && (held != null))
			{
				foreach (string name in held)
				{
					if (Enum.TryParse(name, true, out GameLogFeature known) && Enum.IsDefined(typeof(GameLogFeature), known))
					{
						set.Add(known);
					}
				}
			}

			if (refused)
			{
				set.Add(feature);
			}
			else
			{
				set.Remove(feature);
			}

			if (set.Count == 0)
			{
				map.Remove(title);
			}
			else
			{
				map[title] = set.OrderBy(known => (int)known).Select(known => known.ToString()).ToList();
			}

			return true;
		}

		// The system name of the character's preview: an entry of true while it is hidden, none while it follows the profile
		private async void SaveCharacterHideSystemName(string title, bool hidden)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientHideSystemName, title, hidden);
			await this.FinishCharacterDetailEdit(false, false);
		}

		// Login screen support for the character: the manager names its windows again at its next refresh (ThumbnailManager.SyncLoginOptOuts)
		private async void SaveCharacterNoLoginSupport(string title, bool leftOut)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			MainFormPresenter.SetFlag(this._configuration.PerClientNoLoginSupport, title, leftOut);
			await this.FinishCharacterDetailEdit(false, false);
		}

		private static void SetFlag(Dictionary<string, bool> map, string title, bool on)
		{
			if (on)
			{
				map[title] = true;
			}
			else
			{
				map.Remove(title);
			}
		}
	}
}
