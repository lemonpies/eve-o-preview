using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// the Dotlan button as the settings window keeps it. The drawn Intel page's Dotlan card shows it (05-intel; MainForm.IntelCanvas.cs): its
	// mode bar, its page, the two actions' key boxes (a click runs the front system's action and a Ctrl+click the clipboard's), Reset
	// position with its spawn slot, and its own Button size (05 D28). The button's window is a second IntelButtonForm with its own icon, made
	// the first time it is shown and kept until EVE-O closes; the presenter shows it only once EVE-O's message loop runs
	// (MainFormPresenter.Dotlan.cs)
	public partial class MainForm
	{
		// The English name of each page, in DotlanTargets.Pages' order; the key is DotlanPageCombo.<the page's name>. The setup wizard's page
		// box shows them (WizardForm.Login.cs)
		private static readonly Dictionary<DotlanPage, string> DotlanPageWords = new Dictionary<DotlanPage, string>
		{
			[DotlanPage.System] = "System page",
			[DotlanPage.Region] = "Region page",
			[DotlanPage.Constellation] = "Constellation page"
		};

		private bool _dotlanButtonEnabled;
		private bool _dotlanButtonHidden;
		private DotlanPage _dotlanButtonPage;
		private Keys _dotlanSystemHotkey;
		private Keys _dotlanClipboardHotkey;
		private int _dotlanButtonScalePercent = ThumbnailLimits.IntelButtonScalePercentDefault;
		private IntelButtonForm _dotlanButtonWindow;
		// The place and size the window was last given, and the centre of the spawn slot the page shows, or null
		private FloatingButtonShown _dotlanButtonShown;
		private Point? _dotlanSlotCentre;

		public Action<bool> DotlanButtonEnabledChanged { get; set; }
		public Action<bool> DotlanButtonHiddenChanged { get; set; }
		public Action<DotlanPage> DotlanButtonPageChanged { get; set; }
		public Action DotlanButtonPositionResetRequested { get; set; }
		public Action<bool> DotlanButtonPressed { get; set; }
		public Action<Point> DotlanButtonMoved { get; set; }
		public Action<Keys> DotlanSystemHotkeyChanged { get; set; }
		public Action<Keys> DotlanClipboardHotkeyChanged { get; set; }
		public Action<int> DotlanButtonScalePercentChanged { get; set; }

		// The button's window, or null while it was never shown
		internal IntelButtonForm DotlanButtonWindow => this._dotlanButtonWindow;

		// A choice of the setup wizard's page box: the page, shown as the locale's words for it
		internal sealed class DotlanPageChoice
		{
			public DotlanPageChoice(DotlanPage page, string text)
			{
				this.Page = page;
				this.Text = text;
			}

			public DotlanPage Page { get; }

			public string Text { get; }

			public override string ToString() => this.Text;
		}

		public Keys DotlanSystemHotkey
		{
			get => this._dotlanSystemHotkey;
			set
			{
				this._dotlanSystemHotkey = value;
				this.ShowDotlanCard();
			}
		}

		public Keys DotlanClipboardHotkey
		{
			get => this._dotlanClipboardHotkey;
			set
			{
				this._dotlanClipboardHotkey = value;
				this.ShowDotlanCard();
			}
		}

		// A key box took a key (or was cleared): kept, shown and reported (the presenter refuses a key another hotkey has, and pushes the old
		// one back)
		internal void DotlanSystemHotkeyEdited(Keys hotkey)
		{
			this.DotlanSystemHotkey = hotkey;
			this.DotlanSystemHotkeyChanged?.Invoke(hotkey);
		}

		internal void DotlanClipboardHotkeyEdited(Keys hotkey)
		{
			this.DotlanClipboardHotkey = hotkey;
			this.DotlanClipboardHotkeyChanged?.Invoke(hotkey);
		}

		// The feature's switch, pushed without an event: the Dotlan card's mode bar shows it with the hide setting (item 28)
		public bool DotlanButtonEnabled
		{
			get => this._dotlanButtonEnabled;
			set
			{
				this._dotlanButtonEnabled = value;
				this.ShowDotlanCard();
			}
		}

		public DotlanPage DotlanButtonPage
		{
			get => this._dotlanButtonPage;
			set
			{
				this._dotlanButtonPage = value;
				this.ShowDotlanCard();
			}
		}

		// The mode bar left Off, or went to it: kept, shown and reported (the presenter saves it, or asks the game-log question first, D33)
		internal void DotlanButtonEnabledEdited(bool value)
		{
			this.DotlanButtonEnabled = value;
			this.DotlanButtonEnabledChanged?.Invoke(value);
		}

		// The hide setting, pushed without an event: Hotkey only on the mode bar while the feature is on
		public bool DotlanButtonHidden
		{
			get => this._dotlanButtonHidden;
			set
			{
				this._dotlanButtonHidden = value;
				this.ShowDotlanCard();
			}
		}

		// The mode bar went to On or to Hotkey only: kept, shown and reported (the presenter saves it)
		internal void DotlanButtonHiddenEdited(bool value)
		{
			this.DotlanButtonHidden = value;
			this.DotlanButtonHiddenChanged?.Invoke(value);
		}

		// The Page list's choice
		internal void DotlanButtonPageEdited(DotlanPage page)
		{
			this.DotlanButtonPage = page;
			this.DotlanButtonPageChanged?.Invoke(page);
		}

		// The Dotlan card's Button size (05 D28), pushed without an event. A value outside 50 to 300 is held at the nearest end
		public int DotlanButtonScalePercent
		{
			get => this._dotlanButtonScalePercent;
			set
			{
				this._dotlanButtonScalePercent = Math.Max(ThumbnailLimits.IntelButtonScalePercentMin, Math.Min(ThumbnailLimits.IntelButtonScalePercentMax, value));
				this.ShowDotlanCard();
			}
		}

		// The slider was moved: a step of 10, kept, shown and reported (the presenter saves it as the Dotlan button's size)
		internal void DotlanButtonScalePercentEdited(int value)
		{
			this.DotlanButtonScalePercent = ThumbnailLimits.SnapIntelButtonScalePercent(value);
			this.DotlanButtonScalePercentChanged?.Invoke(this._dotlanButtonScalePercent);
		}

		// The words of a page in the window's language: the setup wizard's page box's choice
		internal static string DotlanPageText(DotlanPage page)
		{
			string english = MainForm.DotlanPageWords.TryGetValue(page, out string word) ? word : page.ToString();
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.DotlanPageCombo.{page}", english);
		}

		// Drawn: made the first time, sized by its own scale, placed where the profile has it (moved onto the nearest monitor when it is on
		// none; never placed, just right of where the intel button starts; on the spawn slot while it stands there), and shown without taking
		// the foreground. Not drawn, the feature off or the button hidden: hidden, and kept for the next time
		public void SetDotlanButton(bool enabled, bool hidden, Point location, int scalePercent)
		{
			if (!enabled || hidden)
			{
				this._dotlanButtonWindow?.Hide();
				return;
			}

			IntelButtonForm window = this.PrepareDotlanButton(location, scalePercent);
			if (!window.Visible)
			{
				window.Show();
			}
		}

		// The window of SetDotlanButton made, sized and placed, and not shown (see PrepareIntelButton). Internal for the tests
		internal IntelButtonForm PrepareDotlanButton(Point location, int scalePercent)
		{
			this._dotlanButtonShown = new FloatingButtonShown(location, scalePercent);
			this.PlaceFloatingButton(this.DotlanButtonWindowMade(), this._dotlanButtonShown, this._dotlanSlotCentre, 1);
			return this._dotlanButtonWindow;
		}

		private IntelButtonForm DotlanButtonWindowMade()
		{
			if (this._dotlanButtonWindow == null)
			{
				this._dotlanButtonWindow = new IntelButtonForm
				{
					ButtonIcon = Windowless.IconName.DotlanButton,
					Pressed = ctrl => this.DotlanButtonPressed?.Invoke(ctrl),
					Moved = place => this.DotlanButtonMoved?.Invoke(this.DroppedFloatingButton(this._dotlanButtonWindow, this._dotlanButtonShown, place))
				};
				this.Disposed += (s, e) => this._dotlanButtonWindow?.Dispose();
			}

			return this._dotlanButtonWindow;
		}

		// next to Reset position, at a size, as IntelButtonResetPlace, on the Dotlan card's spawn slot (05 D26)
		public Point? DotlanButtonResetPlace(int scalePercent)
		{
			return this.FloatingButtonResetPlace(this._dotlanButtonWindow, scalePercent, this._dotlanSlotCentre);
		}

		// the page that draws the Dotlan card's spawn slot tells where its centre is on the screen, as ShowIntelButtonSlot
		public void ShowDotlanButtonSlot(Point? centre)
		{
			this._dotlanSlotCentre = centre;
			if ((this._dotlanButtonWindow != null) && (this._dotlanButtonShown != null))
			{
				this.PlaceFloatingButton(this._dotlanButtonWindow, this._dotlanButtonShown, centre, 1);
			}
		}
	}
}
