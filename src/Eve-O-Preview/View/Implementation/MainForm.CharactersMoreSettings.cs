using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The gear's More settings window of a row (M1-M14): the drawn window's whole body (CharactersMoreSettingsWindowWindow.FullView), its
	// sections closed as it opens, the row's values as the presenter pushes them. Each edit goes to the presenter as one entry of the row's
	// own; the window shows the rows of the next push. A row whose places or state change the body's shape (Online and Offline, its saved
	// places) is hosted again in the same window, its open sections kept
	public partial class MainForm
	{
		private DialogWindow _moreSettingsDialog;
		private CharactersMoreSettingsWindowWindow _moreSettings;
		private string _moreSettingsTitle;
		private (bool Online, bool Application, int Cores, int Places) _moreSettingsShape;

		// Whether Copy settings was pressed in any row's window since EVE-O started: Paste settings is greyed until then
		private bool _characterSettingsCopied;

		/// <summary>The More settings window open now, or null (test seam: a test reads it from inside the modal run).</summary>
		internal CharactersMoreSettingsWindowWindow OpenMoreSettings => this._moreSettings;

		/// <summary>The title whose More settings window is open, or null.</summary>
		internal string OpenMoreSettingsTitle => this._moreSettings == null ? null : this._moreSettingsTitle;

		public Action<string, CharacterPreviewMode> CharacterPreviewModeChanged { get; set; }
		public Action<string, Color?> CharacterPlainColorChanged { get; set; }
		public Action<string, Color?> CharacterHighlightColorChanged { get; set; }
		public Action<string, Size?> CharacterPreviewSizeChanged { get; set; }
		public Action<string, ViewZoomAnchor?> CharacterZoomAnchorChanged { get; set; }
		public Action<string, string> CharacterCoreMaskChanged { get; set; }
		public Action<string, CharacterLayoutKind> CharacterLayoutResetRequested { get; set; }
		public Action<string, string> CharacterSavedPlaceRemoveRequested { get; set; }
		public Action<string, string, bool> CharacterMarkerRefusedChanged { get; set; }
		public Action<string, bool> CharacterHideSystemNameChanged { get; set; }
		public Action<string, int?> CharacterOpacityChanged { get; set; }
		public Action<string, int?> CharacterZoomFactorChanged { get; set; }
		public Action<string, bool> CharacterHideLabelChanged { get; set; }
		public Action<string, bool> CharacterHideHighlightChanged { get; set; }
		public Action<string, bool> CharacterHideDamageMeterChanged { get; set; }
		public Action<string, bool> CharacterHideWormholeClassChanged { get; set; }
		public Action<string, bool> CharacterHideStatusMarkersChanged { get; set; }
		public Action<string, string, bool> CharacterBleedRefusedChanged { get; set; }
		public Action<string, CharacterResetScope> CharacterResetRequested { get; set; }
		public Action<string> CharacterCoresAppliedToAll { get; set; }
		public Action<string> CharacterSettingsCopied { get; set; }
		public Action<string> CharacterSettingsPasted { get; set; }
		public Action<string> ApplicationEntryRemoveRequested { get; set; }

		// The gear of a row: its More settings window, modal over the settings window, its sections closed. A search hit opens it with the hit's
		// section open (section) and its element focused (focus: an element id of the window, else the section's box takes the focus)
		private void ShowCharacterMoreSettings(string title, int section = -1, string focus = null)
		{
			CharacterRow row = this._characterRows.FirstOrDefault(r => r.Title == title);
			if (row == null || this._moreSettingsDialog != null)
			{
				return;
			}

			this._moreSettingsTitle = title;
			using (DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, Windowless.IconName.Gear))
			{
				dialog.DialogCanvas.Language = LocalizationExtensions.CurrentLanguage;
				// At the top of the window it opens over, not in its middle: its sections grow it down
				dialog.TopWithOwner = true;
				this._moreSettingsDialog = dialog;
				try
				{
					this.HostMoreSettings(row, null);
					this._moreSettings.CloseAllSections();
					if (section >= 0 && this._moreSettings.Section(section) is AccordionElement box)
					{
						box.Open = true;
						// The hit's element where it is live (an application's greyed sections hold none), else the section's box; the focus
						// scrolls it into view (laid out first, the section open) and shows its mark, as the keyboard's does
						Element target = this._moreSettings.SearchTarget(section, focus);
						if (target == null || !target.IsLive)
						{
							target = box;
						}

						this._moreSettings.Canvas.FlushLayout();
						this._moreSettings.Canvas.KeyboardUsed();
						this._moreSettings.Canvas.FocusElement(target);
					}

					// Over the modal window up, never over itself (ModalWindowToOpenOver knows it as open now)
					dialog.ShowOver(this.ModalWindowToOpenOver(dialog) ?? this);
				}
				finally
				{
					this._moreSettingsDialog = null;
					this._moreSettings = null;
				}
			}
		}

		// The window's body for a row in the window, its values shown; the sections open before stay open
		private void HostMoreSettings(CharacterRow row, ISet<int> open)
		{
			CharacterMoreSettings settings = this.MoreSettingsOf(row);
			this._moreSettingsShape = (settings.Online, settings.Application, settings.CoreCount, settings.Places.Count);
			ViewData view = CharactersMoreSettingsWindowWindow.FullView(settings.Online, settings.Application, settings.CoreCount, settings.Places.Count);
			CharactersMoreSettingsWindowWindow window = CharactersMoreSettingsWindowWindow.Host(this._moreSettingsDialog, view);
			this._moreSettings = window;
			this._moreSettingsDialog.Text = window.Row("3661eecd27", settings.Name);
			this.BindMoreSettings(window);
			window.Show(settings);
			window.PasteSettingsEnabled = this._characterSettingsCopied;
			if (open != null)
			{
				window.CloseAllSections();
				foreach (int section in open)
				{
					AccordionElement box = window.Section(section);
					if (box != null)
					{
						box.Open = true;
					}
				}
			}
		}

		// The rows pushed while the window is open: its row's values shown, its body made again where its shape changed; a row gone closes it
		private void ShowRowsInMoreSettings()
		{
			if (this._moreSettings == null)
			{
				return;
			}

			CharacterRow row = this._characterRows.FirstOrDefault(r => r.Title == this._moreSettingsTitle);
			if (row == null)
			{
				this._moreSettingsDialog?.Close();
				return;
			}

			CharacterMoreSettings settings = this.MoreSettingsOf(row);
			if ((settings.Online, settings.Application, settings.CoreCount, settings.Places.Count) != this._moreSettingsShape)
			{
				HashSet<int> open = new HashSet<int>(Enumerable.Range(0, CharactersMoreSettingsWindowWindow.SectionRows.Length).Where(i => this._moreSettings.Section(i)?.Open == true));
				float scrolled = this._moreSettings.Body?.ScrollOffset ?? 0f;
				(string Name, int Section, string Typed) focused = this.TakeMoreSettingsFocus();
				this.HostMoreSettings(row, open);
				// the keyboard stays on its control, and the new body where the player had scrolled it
				this._moreSettings.Canvas.FlushLayout();
				this.GiveMoreSettingsFocus(focused);
				this._moreSettings.Body?.ScrollTo(scrolled);
				return;
			}

			this._moreSettings.Show(settings);
		}

		// The window's focused control before its body is made again: its name, the section it stands in (-1: none) and a number half typed
		// in it, which its box gives back here so that leaving the old body takes nothing
		private (string Name, int Section, string Typed) TakeMoreSettingsFocus()
		{
			Element focused = this._moreSettings.Canvas.FocusedElement;
			int section = -1;
			for (Element walk = focused; walk != null && section < 0; walk = walk.Parent)
			{
				section = Enumerable.Range(0, CharactersMoreSettingsWindowWindow.SectionRows.Length)
					.Where(i => ReferenceEquals(this._moreSettings.Section(i), walk)).DefaultIfEmpty(-1).First();
			}

			string typed = null;
			if (focused is NumberBoxElement box && box.TextValue != box.Value)
			{
				typed = box.TextValue;
				box.TextValue = box.Value;
			}

			return (focused?.Name, section, typed);
		}

		// The same control of the new body takes the keyboard again, with what was typed in it; one that is gone or greyed leaves it to
		// its section
		private void GiveMoreSettingsFocus((string Name, int Section, string Typed) was)
		{
			if (was.Name == null)
			{
				return;
			}

			Canvas canvas = this._moreSettings.Canvas;
			Element again = canvas.Find(was.Name);
			if (again == null || !again.Focusable || !again.IsLive)
			{
				again = was.Section < 0 ? null : this._moreSettings.Section(was.Section);
			}

			canvas.FocusElement(again);
			if (was.Typed != null && again is NumberBoxElement box && box.Name == was.Name)
			{
				box.TextValue = was.Typed;
			}
		}

		public void CloseCharacterOther(string title)
		{
			if (this._moreSettings != null && this._moreSettingsTitle == title)
			{
				this._moreSettingsDialog?.Close();
			}
		}

		// The window's acts as the presenter's edits of the row
		private void BindMoreSettings(CharactersMoreSettingsWindowWindow window)
		{
			window.CloseClicked = () => this._moreSettingsDialog?.Close();
			window.CloseXClicked = () => this._moreSettingsDialog?.Close();
			window.ResetAllClicked = () => this.CharacterResetRequested?.Invoke(this._moreSettingsTitle, CharacterResetScope.All);
			window.CopySettingsClicked = () =>
			{
				this.CharacterSettingsCopied?.Invoke(this._moreSettingsTitle);
				this._characterSettingsCopied = true;
				this._moreSettings.PasteSettingsEnabled = true;
			};
			window.PasteSettingsClicked = () => this.CharacterSettingsPasted?.Invoke(this._moreSettingsTitle);
			window.PreviewChoiceChanged = choice => this.CharacterPreviewModeChanged?.Invoke(this._moreSettingsTitle, MainForm.ModeOf(choice));
			window.ImageColorClicked = () => this.PickColor(window.Shown?.ImageColor ?? Color.Purple, color => this.CharacterPlainColorChanged?.Invoke(this._moreSettingsTitle, color));
			window.ChooseFileClicked = () =>
			{
				string picked = this.AskPreventPreviewImage(this._moreSettingsDialog, window.Shown?.ImageFile);
				if (picked != null)
				{
					this.CharacterPreventPreviewImageChanged?.Invoke(this._moreSettingsTitle, picked);
				}
			};
			window.ClearFileClicked = () => this.CharacterPreventPreviewImageChanged?.Invoke(this._moreSettingsTitle, string.Empty);
			window.SizeChanged = size => this.CharacterPreviewSizeChanged?.Invoke(this._moreSettingsTitle, size);
			window.RatioLockClicked = () =>
			{
				this.PreviewsEdited(() => this._lockThumbnailSizeRatio = !this._lockThumbnailSizeRatio);
				// the lock is the Previews page's: its icon here shows it at once
				this.ShowRowsInMoreSettings();
			};
			window.OpacityChanged = opacity => this.CharacterOpacityChanged?.Invoke(this._moreSettingsTitle, opacity);
			window.ZoomChanged = (factor, anchor) =>
			{
				this.CharacterZoomFactorChanged?.Invoke(this._moreSettingsTitle, factor);
				this.CharacterZoomAnchorChanged?.Invoke(this._moreSettingsTitle, anchor.HasValue ? (ViewZoomAnchor?)(ViewZoomAnchor)anchor.Value : null);
			};
			window.BorderColorChanged = color => this.CharacterHighlightColorChanged?.Invoke(this._moreSettingsTitle, color);
			window.BorderColorClicked = () => this.PickColor(window.Shown?.BorderColour ?? window.Shown?.GlobalBorderColour ?? Color.GreenYellow,
				color => this.CharacterHighlightColorChanged?.Invoke(this._moreSettingsTitle, color));
			window.ResetSectionClicked = () => this.CharacterResetRequested?.Invoke(this._moreSettingsTitle, CharacterResetScope.CustomPreview);
			window.CoresChanged = cores => this.CharacterCoreMaskChanged?.Invoke(this._moreSettingsTitle, cores == null ? null : string.Concat(cores.Select(c => c ? '1' : '0')));
			window.ApplyToAllClicked = () => this.CharacterCoresAppliedToAll?.Invoke(this._moreSettingsTitle);
			window.ClearPlacesClicked = () => this.CharacterLayoutResetRequested?.Invoke(this._moreSettingsTitle, CharacterLayoutKind.PreviewPosition);
			window.RemovePlaceClicked = this.RemoveSavedPlace;
			window.MarkerTickChanged = (tick, hidden) =>
			{
				switch (tick)
				{
					case 0:
						this.CharacterShowNameChanged?.Invoke(this._moreSettingsTitle, !hidden);
						break;
					case 1:
						this.CharacterHideSystemNameChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
					case 2:
						this.CharacterHideWormholeClassChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
					case 3:
						this.CharacterHideLabelChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
					case 4:
						this.CharacterHideHighlightChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
					case 5:
						this.CharacterHideStatusMarkersChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
					default:
						this.CharacterHideDamageMeterChanged?.Invoke(this._moreSettingsTitle, hidden);
						break;
				}
			};
			window.StatusChanged = (status, bleed, hidden) =>
			{
				if (bleed)
				{
					this.CharacterBleedRefusedChanged?.Invoke(this._moreSettingsTitle, status, hidden);
				}
				else
				{
					this.CharacterMarkerRefusedChanged?.Invoke(this._moreSettingsTitle, status, hidden);
				}
			};
			window.ResetMarkersClicked = () => this.CharacterResetRequested?.Invoke(this._moreSettingsTitle, CharacterResetScope.Markers);
		}

		// A place's "×". The list is made again without it: the focus goes to the "×" now in its place (the last one past the end), or to
		// the section once no place is left
		private void RemoveSavedPlace(int index)
		{
			CharactersMoreSettingsWindowWindow was = this._moreSettings;
			this.CharacterSavedPlaceRemoveRequested?.Invoke(this._moreSettingsTitle, was.Shown.Places[index].ActiveClientTitle);
			CharactersMoreSettingsWindowWindow now = this._moreSettings;
			if (now == null || ReferenceEquals(now, was))
			{
				return;
			}

			int left = now.Shown.Places.Count;
			now.Canvas.FocusElement(left > 0 ? now.PlaceRemoveButton(Math.Min(index, left - 1)) : (Element)now.Section(CharactersMoreSettingsWindowWindow.PlacesSection));
		}

		private static CharacterPreviewMode ModeOf(CharacterPreviewChoice choice)
		{
			return choice == CharacterPreviewChoice.FollowGlobal ? CharacterPreviewMode.Global
				: choice == CharacterPreviewChoice.OverrideGlobal ? CharacterPreviewMode.Live : CharacterPreviewMode.PlainColor;
		}

		// A pushed row as the More settings window shows it: each value the row's own, else the one in use without it. The values in use
		// without one are the Previews page's as the window holds them now (a push of the rows can be older than the page's last edit), the
		// ratio lock with them
		internal CharacterMoreSettings MoreSettingsOf(CharacterRow row)
		{
			CharacterDetails d = row.Details;
			bool application = row.Kind == KnownCharacterKind.OtherProgram;
			int cores = Math.Max(1, Environment.ProcessorCount);
			return new CharacterMoreSettings(row.Title, application ? row.Label : MainForm.NameOf(row.Title), application, row.IsOpen)
			{
				Label = row.ClientLabel ?? string.Empty,
				Hotkey = row.Hotkey,
				PreviewChoice = d.PreviewMode == CharacterPreviewMode.Global ? CharacterPreviewChoice.FollowGlobal
					: d.PreviewMode == CharacterPreviewMode.Live ? CharacterPreviewChoice.OverrideGlobal : CharacterPreviewChoice.OverwriteWithImage,
				ImageColor = d.PlainColor ?? this._preventPreviewColor,
				ImageFile = d.PreventPreviewImage ?? this._preventPreviewImage ?? string.Empty,
				Size = d.PreviewSize,
				GlobalSize = this.ThumbnailSize,
				RatioLocked = this.LockThumbnailSizeRatio,
				MinimumSize = ThumbnailLimits.ThumbnailMinimumSizeDefault,
				MaximumSize = ThumbnailLimits.ThumbnailMaximumSizeDefault,
				Opacity = d.Opacity,
				GlobalOpacity = ThumbnailLimits.OpacityPercentOf(this._thumbnailOpacity),
				ZoomFactor = d.ZoomFactor,
				ZoomAnchor = d.ZoomAnchor.HasValue ? (int?)(int)d.ZoomAnchor.Value : null,
				GlobalZoomFactor = this._thumbnailZoomFactor,
				GlobalZoomAnchor = (int)this._thumbnailZoomAnchor,
				BorderColour = d.HighlightColor,
				GlobalBorderColour = this._activeClientHighlightColor,
				CoreCount = cores,
				Cores = string.IsNullOrEmpty(d.CoreMask) ? null : Enumerable.Range(0, cores).Select(i => i < d.CoreMask.Length && d.CoreMask[i] == '1').ToList(),
				Places = d.SavedPlaces.Select(p => new SavedPlace(p.Key, p.Key == null ? null : MainForm.NameOf(p.Key), p.Value)).ToList(),
				HideName = !row.ShowName,
				HideSystemName = d.HideSystemName,
				HideLabel = d.HideLabel,
				HideHighlight = d.HideHighlight,
				HideDamageMeter = d.HideDamageMeter,
				HideWormholeClass = d.HideWormholeClass,
				HideStatusMarkers = d.HideStatusMarkers,
				RefusedSymbols = d.RefusedMarkers,
				RefusedBleeds = d.RefusedBleeds,
			};
		}
	}
}
