using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Characters page's "Other…" window (settings GUI plan 4.2, rows 7 to 13; 10.11 P16). Each setting is "no entry" (the
	// global value applies) or an entry, which may equal the global value and is then still an entry: switching an override off
	// removes the entry, switching it on writes one. The view reports one edit at a time; each is saved the way the control
	// of the same setting elsewhere is, and the rows are pushed again.
	//
	// What the previews and the switching core do with the entries (traced in ThumbnailManager / ThumbnailView):
	// - preview mode, plain-preview colour: ThumbnailView.SetPreventPreviews, called for every preview by UpdateThumbnailFrames
	//   (ThumbnailFrameSettingsUpdated)
	// - highlight colour: ThumbnailView.BorderColor reads it whenever the border is drawn; UpdateThumbnailFrames draws the
	//   active client's again
	// - preview size: read at every refresh of the previews (RefreshThumbnails). A removed entry leaves the preview at its last
	//   size until the global size is applied again (ThumbnailConfiguredSizeUpdated, UpdateThumbnailsSize)
	// - zoom anchor: read at every refresh (view.ClientZoomAnchor)
	// - core mask: read when ApplyCoreAffinity runs (a client appears, a profile switch); it is not applied to the running clients
	//   at once
	// - saved places (reset, or one of them removed): the entries are taken out and the profile saved (MainFormPresenter.CharactersLayouts.cs)
	// - an application row's entry, and an entry made for its window: MainFormPresenter.CharactersDetails.Application.cs; its
	//   program's Preview setting, and removing the entry or the program: MainFormPresenter.CharactersDetails.ApplicationProgram.cs
	public partial class MainFormPresenter
	{
		private void InitCharacterDetails()
		{
			this.View.CharacterPreviewModeChanged = this.UserEdit<string, CharacterPreviewMode>(this.SaveCharacterPreviewMode);
			this.View.CharacterPlainColorChanged = this.UserEdit<string, Color?>(this.SaveCharacterPlainColor);
			this.View.CharacterPreventPreviewImageChanged = this.UserEdit<string, string>(this.SaveCharacterPreventPreviewImage);
			this.View.CharacterHighlightColorChanged = this.UserEdit<string, Color?>(this.SaveCharacterHighlightColor);
			this.View.CharacterPreviewSizeChanged = this.UserEdit<string, Size?>(this.SaveCharacterPreviewSize);
			this.View.CharacterZoomAnchorChanged = this.UserEdit<string, ViewZoomAnchor?>(this.SaveCharacterZoomAnchor);
			this.View.CharacterCoreMaskChanged = this.UserEdit<string, string>(this.SaveCharacterCoreMask);
			this.View.CharacterLayoutResetRequested = this.UserEdit<string, CharacterLayoutKind>(this.ResetCharacterLayout);
			this.View.CharacterSavedPlaceRemoveRequested = this.UserEdit<string, string>(this.RemoveCharacterSavedPlace);
			this.View.CharacterForgetRequested = this.UserEdit<string>(this.ForgetCharacter);
			this.InitApplicationProgram();
			this.InitCharacterPanel();
			this.InitCharacterOwn();
		}

		// The "Other…" window's values of a title, from the profile: the entries, and the global values that apply without one
		private CharacterDetails DetailsOf(string title, bool canForget)
		{
			IThumbnailConfiguration profile = this._configuration;
			CharacterPreviewMode mode = CharacterPreviewMode.Global;
			if ((profile.PerClientPreventPreviews != null) && profile.PerClientPreventPreviews.TryGetValue(title, out bool plain))
			{
				mode = plain ? CharacterPreviewMode.PlainColor : CharacterPreviewMode.Live;
			}

			CharacterDetails details = new CharacterDetails
			{
				PreviewMode = mode,
				PlainColor = MainFormPresenter.EntryOf(profile.PerClientPreventPreviewColor, title),
				GlobalPlainColor = profile.PreventPreviewColor,
				PreventPreviewImage = ((profile.PerClientPreventPreviewImage != null) && profile.PerClientPreventPreviewImage.TryGetValue(title, out string image)) ? (image ?? string.Empty) : null,
				GlobalPreventPreviewImage = profile.PreventPreviewImage ?? string.Empty,
				HighlightColor = MainFormPresenter.EntryOf(profile.PerClientActiveClientHighlightColor, title),
				GlobalHighlightColor = profile.ActiveClientHighlightColor,
				PreviewSize = MainFormPresenter.EntryOf(profile.PerClientThumbnailSize, title),
				GlobalPreviewSize = profile.ThumbnailSize,
				ZoomAnchor = MainFormPresenter.EntryOf(profile.PerClientZoomAnchor, title) is ZoomAnchor anchor ? ViewZoomAnchorConverter.Convert(anchor) : (ViewZoomAnchor?)null,
				GlobalZoomAnchor = ViewZoomAnchorConverter.Convert(profile.ThumbnailZoomAnchor),
				CoreMask = ((profile.PerClientCoreAffinity != null) && profile.PerClientCoreAffinity.TryGetValue(title, out string mask)) ? (mask ?? string.Empty) : null,
				HasSavedPreviewPosition = MainFormPresenter.HoldsClientSetting(profile, MainFormPresenter.PreviewPositionSettings, title),
				HasSavedWindowLayout = MainFormPresenter.HoldsClientSetting(profile, MainFormPresenter.WindowLayoutSettings, title),
				CanForget = canForget,
				Application = this.ApplicationDetailsOf(title)
			};
			// What only the settings column shows (MainFormPresenter.CharactersPanel.cs)
			this.FillCharacterPanelDetails(details, title);
			this.FillCharacterOwnDetails(details, title);
			return details;
		}

		// The entry of a title, or null when the setting has none ("no entry" is not "an entry equal to the global value")
		private static T? EntryOf<T>(Dictionary<string, T> map, string title) where T : struct
		{
			return ((map != null) && map.TryGetValue(title, out T value)) ? value : (T?)null;
		}

		// Sets the entry of a title, or removes it for null
		private static void SetEntry<T>(Dictionary<string, T> map, string title, T? value) where T : struct
		{
			if (value.HasValue)
			{
				map[title] = value.Value;
			}
			else
			{
				map.Remove(title);
			}
		}

		// After an edit of the window: the difference count of the Advanced hint, the save, what the live previews need, and
		// the rows again (the window is filled from them). saveAtRest: a number box's steps, written once they rest, as a slider's
		// are; the push still comes at once, as it fills the other size box while the ratio is locked
		private async Task FinishCharacterDetailEdit(bool refreshPreviews, bool applySize, bool saveAtRest = false)
		{
			if (saveAtRest)
			{
				this.ScheduleCoalescedConfigurationSave();
			}
			else
			{
				await this._mediator.Send(new SaveConfiguration());
			}

			if (refreshPreviews)
			{
				await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			}

			if (applySize)
			{
				await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
			}

			this.PushCharactersToView();
		}

		private async void SaveCharacterPreviewMode(string title, CharacterPreviewMode mode)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, bool> modes = this._configuration.PerClientPreventPreviews ??= new Dictionary<string, bool>();
			SetEntry(modes, title, (mode == CharacterPreviewMode.Global) ? (bool?)null : (mode == CharacterPreviewMode.PlainColor));
			if (mode == CharacterPreviewMode.Global)
			{
				// Follow global settings: the colour and the image of an earlier Overwrite go too; the window greys them for this mode,
				// the gear dot and Reset do not count them, and the previews would still paint them while prevention is on globally
				this._configuration.PerClientPreventPreviewColor?.Remove(title);
				this._configuration.PerClientPreventPreviewImage?.Remove(title);
			}

			await this.FinishCharacterDetailEdit(true, false);
		}

		private async void SaveCharacterPlainColor(string title, Color? color)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			SetEntry(this._configuration.PerClientPreventPreviewColor ??= new Dictionary<string, Color>(), title, color);
			await this.FinishCharacterDetailEdit(true, false);
		}

		// null removes the entry; the empty text is an entry of "the colour, no image" whatever the global image is. The previews
		// take it at ThumbnailFrameSettingsUpdated (ThumbnailView.SetPreventPreviews), which reads a new file once
		private async void SaveCharacterPreventPreviewImage(string title, string file)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, string> images = this._configuration.PerClientPreventPreviewImage ??= new Dictionary<string, string>();
			if (file == null)
			{
				images.Remove(title);
			}
			else
			{
				images[title] = file;
			}

			await this.FinishCharacterDetailEdit(true, false);
		}

		private async void SaveCharacterHighlightColor(string title, Color? color)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			SetEntry(this._configuration.PerClientActiveClientHighlightColor ??= new Dictionary<string, Color>(), title, color);
			await this.FinishCharacterDetailEdit(true, false);
		}

		private async void SaveCharacterPreviewSize(string title, Size? size)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			SetEntry(this._configuration.PerClientThumbnailSize ??= new Dictionary<string, Size>(), title, size);
			await this.FinishCharacterDetailEdit(false, true, true);
		}

		private async void SaveCharacterZoomAnchor(string title, ViewZoomAnchor? anchor)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			ZoomAnchor? converted = anchor.HasValue ? ViewZoomAnchorConverter.Convert(anchor.Value) : (ZoomAnchor?)null;
			SetEntry(this._configuration.PerClientZoomAnchor ??= new Dictionary<string, ZoomAnchor>(), title, converted);
			await this.FinishCharacterDetailEdit(false, false, true);
		}

		// null removes the entry. A mask with no core in it is not a mask (CoreAffinityMask reads it as every core, and the switching
		// core logs an error for each client), and the window shows All cores for it: it removes the entry, as Reset does, so the client
		// is not opened to set every core
		private async void SaveCharacterCoreMask(string title, string mask)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, string> masks = this._configuration.PerClientCoreAffinity ??= new Dictionary<string, string>();
			if ((mask == null) || !mask.Contains('1'))
			{
				masks.Remove(title);
			}
			else
			{
				masks[title] = mask;
			}

			await this.FinishCharacterDetailEdit(false, false);
		}
	}
}
