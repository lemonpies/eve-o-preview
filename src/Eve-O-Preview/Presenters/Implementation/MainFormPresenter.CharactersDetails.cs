using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Characters page's detail panel (settings GUI plan 4.2, rows 7 to 13; Advanced). Each setting is "no entry" (the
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
	// - core mask: read when ApplyCoreAffinity runs (a client appears, a profile switch); like the default mask it is not applied
	//   to the running clients at once
	// - always CPU boost: read by UpdatePriorityBoost, which UpdateThumbnailFrames runs
	public partial class MainFormPresenter
	{
		private void InitCharacterDetails()
		{
			this.View.CharacterOverrideSwitchedOn = this.UserEdit<string, CharacterOverride>(this.SwitchCharacterOverrideOn);
			this.View.CharacterPreviewModeChanged = this.UserEdit<string, CharacterPreviewMode>(this.SaveCharacterPreviewMode);
			this.View.CharacterPlainColorChanged = this.UserEdit<string, Color?>(this.SaveCharacterPlainColor);
			this.View.CharacterHighlightColorChanged = this.UserEdit<string, Color?>(this.SaveCharacterHighlightColor);
			this.View.CharacterPreviewSizeChanged = this.UserEdit<string, Size?>(this.SaveCharacterPreviewSize);
			this.View.CharacterZoomAnchorChanged = this.UserEdit<string, ViewZoomAnchor?>(this.SaveCharacterZoomAnchor);
			this.View.CharacterCoreMaskChanged = this.UserEdit<string, string>(this.SaveCharacterCoreMask);
			this.View.CharacterAlwaysCpuChanged = this.UserEdit<string, bool>(this.SaveCharacterAlwaysCpu);
			this.View.CharacterForgetRequested = this.UserEdit<string>(this.ForgetCharacter);
			this.View.CharacterExamplesForgetRequested = this.UserEdit(this.ForgetExampleCharacters);
		}

		// The detail panel's values of a title, from the profile: the entries, and the global values that apply without one
		private CharacterDetails DetailsOf(string title, bool canForget)
		{
			IThumbnailConfiguration profile = this._configuration;
			CharacterPreviewMode mode = CharacterPreviewMode.Global;
			if ((profile.PerClientPreventPreviews != null) && profile.PerClientPreventPreviews.TryGetValue(title, out bool plain))
			{
				mode = plain ? CharacterPreviewMode.PlainColor : CharacterPreviewMode.Live;
			}

			return new CharacterDetails
			{
				PreviewMode = mode,
				PlainColor = MainFormPresenter.EntryOf(profile.PerClientPreventPreviewColor, title),
				GlobalPlainColor = profile.PreventPreviewColor,
				HighlightColor = MainFormPresenter.EntryOf(profile.PerClientActiveClientHighlightColor, title),
				GlobalHighlightColor = profile.ActiveClientHighlightColor,
				PreviewSize = MainFormPresenter.EntryOf(profile.PerClientThumbnailSize, title),
				GlobalPreviewSize = profile.ThumbnailSize,
				ZoomAnchor = MainFormPresenter.EntryOf(profile.PerClientZoomAnchor, title) is ZoomAnchor anchor ? ViewZoomAnchorConverter.Convert(anchor) : (ViewZoomAnchor?)null,
				GlobalZoomAnchor = ViewZoomAnchorConverter.Convert(profile.ThumbnailZoomAnchor),
				CoreMask = ((profile.PerClientCoreAffinity != null) && profile.PerClientCoreAffinity.TryGetValue(title, out string mask)) ? (mask ?? string.Empty) : null,
				GlobalCoreMask = profile.DefaultCoreAffinity ?? string.Empty,
				AlwaysCpu = (profile.PriorityBoostAlwaysCpu != null) && profile.PriorityBoostAlwaysCpu.Contains(title),
				CanForget = canForget
			};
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

		// An override was switched on: its entry starts as the global value that applies now, read here from the profile (the
		// panel's copy of it is as old as the last push of the rows)
		private void SwitchCharacterOverrideOn(string title, CharacterOverride which)
		{
			IThumbnailConfiguration profile = this._configuration;
			switch (which)
			{
				case CharacterOverride.PlainColor:
					this.SaveCharacterPlainColor(title, profile.PreventPreviewColor);
					break;
				case CharacterOverride.HighlightColor:
					this.SaveCharacterHighlightColor(title, profile.ActiveClientHighlightColor);
					break;
				case CharacterOverride.PreviewSize:
					this.SaveCharacterPreviewSize(title, profile.ThumbnailSize);
					break;
				case CharacterOverride.ZoomAnchor:
					this.SaveCharacterZoomAnchor(title, ViewZoomAnchorConverter.Convert(profile.ThumbnailZoomAnchor));
					break;
				case CharacterOverride.CoreMask:
					this.SaveCharacterCoreMask(title, profile.DefaultCoreAffinity ?? string.Empty);
					break;
			}
		}

		// After an edit of the panel: the difference count of the Advanced hint, the save, what the live previews need, and
		// the rows again (the panel is filled from them)
		private async Task FinishCharacterDetailEdit(bool refreshPreviews, bool applySize)
		{
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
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
			await this.FinishCharacterDetailEdit(false, true);
		}

		private async void SaveCharacterZoomAnchor(string title, ViewZoomAnchor? anchor)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			ZoomAnchor? converted = anchor.HasValue ? ViewZoomAnchorConverter.Convert(anchor.Value) : (ZoomAnchor?)null;
			SetEntry(this._configuration.PerClientZoomAnchor ??= new Dictionary<string, ZoomAnchor>(), title, converted);
			await this.FinishCharacterDetailEdit(false, false);
		}

		// null removes the entry; the empty text is "All cores" (an entry that allows every core whatever the default mask is).
		// A mask with no core in it is not a mask (CoreAffinityMask reads it as every core, and the switching core logs an error
		// for each client), so it is saved as "All cores"
		private async void SaveCharacterCoreMask(string title, string mask)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, string> masks = this._configuration.PerClientCoreAffinity ??= new Dictionary<string, string>();
			if (mask == null)
			{
				masks.Remove(title);
			}
			else
			{
				masks[title] = mask.Contains('1') ? mask : string.Empty;
			}

			await this.FinishCharacterDetailEdit(false, false);
		}

		private async void SaveCharacterAlwaysCpu(string title, bool alwaysCpu)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			List<string> titles = this._configuration.PriorityBoostAlwaysCpu ??= new List<string>();
			titles.RemoveAll(listed => string.Equals(listed, title, StringComparison.Ordinal));
			if (alwaysCpu)
			{
				titles.Add(title);
			}

			await this.FinishCharacterDetailEdit(true, false);
		}
	}
}
