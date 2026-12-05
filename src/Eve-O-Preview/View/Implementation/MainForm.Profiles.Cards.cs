using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// the Profiles page's cards as the mock-up draws them (05-profiles.md): the card itself, its text lines, the icon box and the key box, and
	// what the "Profile settings" and "Backup & reset" cards show for the selected and the active profile
	public partial class MainForm
	{
		// The profile the settings card shows: the list's selection, or null (nothing selected: the card is drawn disabled and empty)
		private string _cardProfile;
		private IReadOnlyList<string> _profileNames = Array.Empty<string>();
		private readonly Dictionary<string, Keys> _profileHotkeys = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
		// Whether the settings card shows its Active pill (the pill's Visible reads false in a window not shown)
		private bool _settingsPillShown;

		private bool CardShowsOtherProfile => (this._cardProfile != null) && !string.Equals(this._cardProfile, this._activeProfileName, StringComparison.OrdinalIgnoreCase);

		/// <summary>The profile the list has selected, or null.</summary>
		public string SelectedProfileName => this._profilesList?.SelectedItem as string;

		// The icon a profile names, as the presenter sent it or as its file was read: it picks the profile's colour square
		private readonly Dictionary<string, string> _profileIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		// The icon of a profile as the page shows it: the live icon for the active profile, the one the presenter sent for another, and when it
		// sent none, the one the profile's file names (kept, so the file is read once)
		private string ProfileIconOf(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return AppIcon.DEFAULT_NAME;
			}

			if (string.Equals(profileName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return string.IsNullOrEmpty(this._appIcon.Name) ? AppIcon.DEFAULT_NAME : this._appIcon.Name;
			}

			if (this._profileIcons.TryGetValue(profileName, out string icon) && !string.IsNullOrEmpty(icon))
			{
				return icon;
			}

			if (!string.IsNullOrEmpty(this._profilesDirectory))
			{
				try
				{
					string filePath = Path.Combine(this._profilesDirectory, profileName + ".json");
					if (File.Exists(filePath))
					{
						// A file too big, or without a string IconName, gets the default icon once: it is not read again at every fill of the list
						string normalized = MainForm.ProfileIconOfFile(filePath);
						this._profileIcons[profileName] = normalized;
						return normalized;
					}
				}
				// Moved with the top bar's profile row, as it was: a profile file locked or unreadable for a moment gives the default square now,
				// and the file is read again at the next fill
				catch (Exception)
				{
				}
			}

			return AppIcon.DEFAULT_NAME;
		}

		// The icon a profile file names, with the profile reads' size limit (a file planted in the Profiles folder is not read
		// whole): the default icon when the file is too big or names none. A file that can't be read throws, as File.ReadAllText
		internal static string ProfileIconOfFile(string filePath)
		{
			if (ConfigurationStorage.TryReadProfileText(filePath, out string content))
			{
				Match match = Regex.Match(content, @"""IconName""\s*:\s*""([^""]*)""");
				if (match.Success && !string.IsNullOrEmpty(match.Groups[1].Value))
				{
					return match.Groups[1].Value;
				}
			}

			return AppIcon.DEFAULT_NAME;
		}

		public void SetProfileIcon(string profileName, string iconName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return;
			}

			this._profileIcons[profileName] = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
		}

		// The icons the presenter sent with the profile names (SetProfiles); null sends none
		private void StoreProfileIcons(IReadOnlyDictionary<string, string> icons)
		{
			if (icons == null)
			{
				return;
			}

			foreach (KeyValuePair<string, string> pair in icons)
			{
				this.SetProfileIcon(pair.Key, pair.Value);
			}
		}

		public void SetProfileDetails(IReadOnlyDictionary<string, string> icons, IReadOnlyDictionary<string, Keys> hotkeys)
		{
			this.StoreProfileIcons(icons);

			this._profileHotkeys.Clear();
			if (hotkeys != null)
			{
				foreach (KeyValuePair<string, Keys> pair in hotkeys)
				{
					this._profileHotkeys[pair.Key] = pair.Value;
				}
			}

			this.FillProfilesList();
			this.ShowCardProfile();
		}

		// The list's rows from the names, the active profile, the icons and the hotkeys the page has
		private void FillProfilesList()
		{
			if (this._profilesList == null)
			{
				return;
			}

			string noHotkey = this.TabText(ProfilesPage, "NoHotkey", "No hotkey set");
			this._profilesList.PillText = this.TabText(ProfilesPage, "ActivePill", "Active");
			this._profilesList.SetRows(this._profileNames.Select(name => new ProfileListRow(
				name,
				UiTokens.IconSwatch(this.ProfileIconOf(name)),
				this._profileHotkeys.TryGetValue(name, out Keys key) && key != Keys.None ? HotkeyText.Format(key) : noHotkey,
				string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase))));
			this.UpdateProfilesLayout();
		}

		// The settings card follows the list's selection: its title names the profile, the icon box shows its icon (the live IconName for the
		// active profile) and the key box its key. With nothing selected the boxes are drawn disabled and empty
		private void ShowCardProfile()
		{
			if (this._profilesList == null)
			{
				return;
			}

			string name = this.SelectedProfileName;
			this._cardProfile = name;
			bool shown = name != null;
			((IconComboBox)this.IconCombo).DrawnDisabled = !shown;
			this._profileHotkeyFrame.DrawnDisabled = !shown;

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				this.IconCombo.SelectedItem = shown ? this.ProfileIconOf(name) : (this._appIcon.Name ?? AppIcon.DEFAULT_NAME);
			}
			finally
			{
				this._suppressEvents = suppress;
			}

			this._profileHotkeyControl.SetHotkeySilently(shown && this._profileHotkeys.TryGetValue(name, out Keys key) ? key : Keys.None);
			this._profileHotkeyFrame.UpdateCover();
			this.RefreshProfilesCardTexts();
		}

		// The texts of the cards that name a profile, in the window's language: the settings card's title and its Active pill, the Backup &
		// reset card's "Active: <name>" and its two lines
		private void RefreshProfilesCardTexts()
		{
			if (this._profileSettingsCard == null)
			{
				return;
			}

			string active = this._activeProfileName ?? string.Empty;
			this._profileSettingsTitle.Text = this._cardProfile == null
				? this.TabText(ProfilesPage, "SettingsTitleNone", "Profile settings")
				: LocalizationExtensions.Format(this.TabText(ProfilesPage, "SettingsTitle", "Profile settings — {0}"), "Profile settings — {0}", this._cardProfile);
			this._profileSettingsPill.Text = this.TabText(ProfilesPage, "ActivePill", "Active");
			this._settingsPillShown = (this._cardProfile != null) && !this.CardShowsOtherProfile;
			this._profileSettingsPill.Visible = this._settingsPillShown;
			this._profilesCardTitle.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.{ProfilesPage}.ProfilesGroupBox", "Profiles");
			this._profileBackupTitle.Text = this.TabText(ProfilesPage, "BackupTitle", "Backup & reset");
			this._profileBackupActive.Text = LocalizationExtensions.Format(this.TabText(ProfilesPage, "BackupActive", "Active: {0}"), "Active: {0}", active);
			this._profileExportTitle.Text = this.TabText(ProfilesPage, "ExportActiveTitle", "Export active profile");
			this._profileExportText.Text = LocalizationExtensions.Format(
				this.TabText(ProfilesPage, "ExportActiveText", "Save “{0}” to a file to back it up or share it."), "Save “{0}” to a file to back it up or share it.", active);
			this._profileResetTitle.Text = this.TabText(ProfilesPage, "ResetActiveTitle", "Reset active to defaults");
			this._profileResetText.Text = LocalizationExtensions.Format(
				this.TabText(ProfilesPage, "ResetActiveText", "Restore “{0}” to default settings. Cannot be undone."), "Restore “{0}” to default settings. Cannot be undone.", active);
			this._profileHotkeyFrame.UnsetText = this.TabText(ProfilesPage, "ClickToCapture", "Click to capture");
			this.UpdateProfilesLayout();
		}

		// A box of the card that gets the focus while nothing is selected (the settings search puts it there) shows the active profile's setting:
		// the active profile is selected
		private void SelectActiveProfileForCard()
		{
			if (this._profilesList != null && this._cardProfile == null && !string.IsNullOrEmpty(this._activeProfileName))
			{
				this._profilesList.SelectedItem = this._activeProfileName;
			}
		}

		// The Reset menu's "IconName": the live setting, the active profile's icon, as registered (SettingControls). The icon box shows it while
		// the card shows the active profile or none
		private void ResetLiveIconName(string iconName)
		{
			this.IconName = iconName;
			this.OptionChanged_Handler(this, EventArgs.Empty);
		}

		/// <summary>
		/// The card of a page built from a mock-up: the rounded frame and the card colours of the tokens. Its title is a label of its own. It draws
		/// the 1 px line between two of its action rows itself (Separator: a control for it was one window more on the page)
		/// </summary>
		internal sealed class MockupCard : CardControl
		{
			private Rectangle _separator;

			public MockupCard()
			{
				this.Margin = new Padding(0);
				this.Padding = new Padding(0);
			}

			/// <summary>Where the card draws its separator line, in its own px (empty: none).</summary>
			public Rectangle Separator
			{
				get => this._separator;
				set
				{
					if (this._separator != value)
					{
						this._separator = value;
						this.Invalidate();
					}
				}
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				MockupColors colors = UiTokens.Colors;
				Graphics g = e.Graphics;
				using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.WindowBack))
				{
					g.FillRectangle(outside, this.ClientRectangle);
				}

				Rectangle frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
				if (frame.Width <= 2 || frame.Height <= 2)
				{
					return;
				}

				SmoothingMode smoothing = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.CardRadius)))
				using (SolidBrush back = new SolidBrush(colors.CardBack))
				using (Pen border = new Pen(colors.CardBorder, UiTokens.Hairline))
				{
					g.FillPath(back, path);
					g.DrawPath(border, path);
				}

				g.SmoothingMode = smoothing;
				if (!this._separator.IsEmpty)
				{
					using (SolidBrush line = new SolidBrush(colors.Separator))
					{
						g.FillRectangle(line, this._separator);
					}
				}
			}
		}

		internal enum TokenTextRole
		{
			Intro,
			CardTitle,
			FormLabel,
			ActionTitle,
			ActionDescription,
			HeaderMeta
		}

		/// <summary>A text line of the mock-up, in its token colour: one line with an ellipsis, or (the intro and an action's description) wrapped.</summary>
		internal sealed class TokenLabel : Label
		{
			public TokenLabel(TokenTextRole role)
			{
				this.Role = role;
				this.AutoSize = false;
				this.Margin = new Padding(0);
				this.Padding = new Padding(0);
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			}

			public TokenTextRole Role { get; }

			public bool Wraps => this.Role == TokenTextRole.Intro || this.Role == TokenTextRole.ActionDescription;

			private Color TextColor(MockupColors colors)
			{
				switch (this.Role)
				{
					case TokenTextRole.Intro:
						return colors.Muted;
					case TokenTextRole.CardTitle:
						return colors.CardTitle;
					case TokenTextRole.FormLabel:
						return colors.FormLabel;
					case TokenTextRole.ActionTitle:
						return colors.ActionTitle;
					case TokenTextRole.ActionDescription:
						return colors.ActionDescription;
					default:
						return colors.HeaderMeta;
				}
			}

			// The intro's text stands 2 px in from its box's top and left (the mock-up's padding)
			public int TextInset => this.Role == TokenTextRole.Intro ? UiTokens.Scaled(this, UiTokens.IntroPaddingTop) : 0;

			/// <summary>The lines the text takes at a width (1 for a line that doesn't wrap).</summary>
			public int LinesAt(int width)
			{
				if (!this.Wraps || string.IsNullOrEmpty(this.Text))
				{
					return 1;
				}

				int textWidth = Math.Max(1, width - (2 * this.TextInset));
				if (this.Role == TokenTextRole.Intro)
				{
					using (Bitmap scratch = new Bitmap(1, 1))
					using (Graphics g = Graphics.FromImage(scratch))
					using (StringFormat format = IntroFormat())
					{
						g.PageUnit = GraphicsUnit.Pixel;
						ApplyIntroHint(g);
						float lineHeight = this.Font.GetHeight(g);
						SizeF measured = g.MeasureString(this.Text, this.Font, new SizeF(textWidth, 100000f), format);
						return Math.Max(1, (int)Math.Round(measured.Height / lineHeight, MidpointRounding.AwayFromZero));
					}
				}

				Size size = TextRenderer.MeasureText(this.Text, this.Font, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
				return Math.Max(1, (int)Math.Round(size.Height / (double)Math.Max(1, this.Font.Height), MidpointRounding.AwayFromZero));
			}

			// The text rendering the intro is measured and drawn with, so the width LinesAt measures is the width OnPaint draws
			internal const System.Drawing.Text.TextRenderingHint IntroTextHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

			internal static void ApplyIntroHint(Graphics g)
			{
				g.TextRenderingHint = IntroTextHint;
			}

			// Wrapping at the font's pixel advances (the typographic format); a line that doesn't fit is cut at a word boundary, with no ellipsis
			private static StringFormat IntroFormat()
			{
				StringFormat format = new StringFormat(StringFormat.GenericTypographic);
				format.FormatFlags &= ~StringFormatFlags.NoWrap;
				format.Trimming = StringTrimming.Word;
				return format;
			}

			protected override void OnPaintBackground(PaintEventArgs pevent)
			{
				using (SolidBrush back = new SolidBrush(this.Parent?.BackColor ?? UiTokens.Colors.CardBack))
				{
					pevent.Graphics.FillRectangle(back, this.ClientRectangle);
				}
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				int inset = this.TextInset;
				Rectangle area = new Rectangle(inset, inset, Math.Max(1, this.Width - (2 * inset)), Math.Max(1, this.Height - inset));
				if (this.Role == TokenTextRole.Intro)
				{
					// The intro is drawn by GDI+ at the font's exact size (8.75 pt = 11.67 px, as the browser drew it): GDI rounds that to a 12 px
					// font, whose text is 3 % wider and takes a second line at 1280 x 800
					ApplyIntroHint(e.Graphics);
					using (SolidBrush brush = new SolidBrush(this.TextColor(UiTokens.Colors)))
					using (StringFormat format = IntroFormat())
					{
						e.Graphics.DrawString(this.Text, this.Font, brush, area, format);
					}

					return;
				}

				TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left
					| (this.Wraps ? TextFormatFlags.WordBreak | TextFormatFlags.Top : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
				TextRenderer.DrawText(e.Graphics, this.Text, this.Font, area, this.TextColor(UiTokens.Colors), flags);
			}
		}

		/// <summary>
		/// The icon box: 164 x 22, rounded, the icon's swatch before its name and the arrow at the right, painted over the system's combo box. Drawn as
		/// disabled (nothing selected) it is empty in the disabled colours, takes no click, key or wheel, and is out of the Tab order; the focus
		/// coming to it anyway (the settings search) raises FocusedWhileDrawnDisabled
		/// </summary>
		internal sealed class IconComboBox : ComboBox
		{
			private const int WM_PAINT = 0x000F;
			private const int WM_KEYDOWN = 0x0100;
			private const int WM_SYSKEYDOWN = 0x0104;
			private const int WM_CHAR = 0x0102;
			private const int WM_LBUTTONDOWN = 0x0201;
			private const int WM_LBUTTONDBLCLK = 0x0203;
			private const int WM_MOUSEWHEEL = 0x020A;

			private bool _drawnDisabled;

			public IconComboBox()
			{
				this.DropDownStyle = ComboBoxStyle.DropDownList;
				this.DrawMode = DrawMode.OwnerDrawFixed;
				this.FlatStyle = FlatStyle.Flat;
				this.Margin = new Padding(0);
			}

			public Action FocusedWhileDrawnDisabled { get; set; }

			public bool DrawnDisabled
			{
				get => this._drawnDisabled;
				set
				{
					if (this._drawnDisabled == value)
					{
						return;
					}

					this._drawnDisabled = value;
					this.TabStop = !value;
					this.Invalidate();
				}
			}

			/// <summary>The box at the token height: its height follows its item height, which is set until the box is that high.</summary>
			public void FitHeight(int height)
			{
				for (int tries = 0; tries < 3 && this.Height != height; tries++)
				{
					this.ItemHeight = Math.Max(1, this.ItemHeight + (height - this.Height));
				}
			}

			/// <summary>The swatch before the icon's name, in the box's own px.</summary>
			public Rectangle SwatchBounds()
			{
				float left = UiTokens.ScaledF(this, UiTokens.LayoutHairline) + UiTokens.ScaledF(this, UiTokens.InputPaddingLeft);
				float size = UiTokens.ScaledF(this, UiTokens.SmallSwatchSize);
				float top = (this.Height - size) / 2;
				return Rectangle.FromLTRB(Round(left), Round(top), Round(left + size), Round(top + size));
			}

			private static int Round(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

			protected override void WndProc(ref Message m)
			{
				if (this._drawnDisabled && (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK || m.Msg == WM_MOUSEWHEEL
					|| m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN || m.Msg == WM_CHAR))
				{
					return;
				}

				base.WndProc(ref m);
				if (m.Msg == WM_PAINT && this.IsHandleCreated)
				{
					using (Graphics g = Graphics.FromHwnd(this.Handle))
					{
						this.PaintFace(g);
					}
				}
			}

			protected override void OnEnter(EventArgs e)
			{
				base.OnEnter(e);
				if (this._drawnDisabled)
				{
					this.FocusedWhileDrawnDisabled?.Invoke();
				}
			}

			protected override void OnSelectedIndexChanged(EventArgs e)
			{
				base.OnSelectedIndexChanged(e);
				this.Invalidate();
			}

			protected override void OnGotFocus(EventArgs e)
			{
				base.OnGotFocus(e);
				this.Invalidate();
			}

			protected override void OnLostFocus(EventArgs e)
			{
				base.OnLostFocus(e);
				this.Invalidate();
			}

			private void PaintFace(Graphics g)
			{
				MockupColors colors = UiTokens.Colors;
				bool disabled = this._drawnDisabled || !this.Enabled;
				using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.CardBack))
				{
					g.FillRectangle(outside, this.ClientRectangle);
				}

				Rectangle frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
				SmoothingMode smoothing = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(frame, UiTokens.Scaled(this, UiTokens.InputRadius)))
				using (SolidBrush back = new SolidBrush(disabled ? colors.DisabledBack : colors.InputBack))
				using (Pen border = new Pen(disabled ? colors.DisabledBorder : colors.InputBorder, UiTokens.Hairline))
				{
					g.FillPath(back, path);
					g.DrawPath(border, path);
				}

				float arrow = UiTokens.ScaledF(this, UiTokens.ComboArrowSize);
				float arrowLeft = this.Width - UiTokens.ScaledF(this, UiTokens.LayoutHairline) - UiTokens.ScaledF(this, UiTokens.InputPaddingRight) - arrow;
				MockupGlyphs.DrawArrow(g, new RectangleF(arrowLeft, (this.Height - arrow) / 2, arrow, arrow), disabled ? colors.DisabledText : colors.InputArrow);
				g.SmoothingMode = smoothing;

				if (disabled || !(this.SelectedItem is IconChoiceItem item))
				{
					return;
				}

				Rectangle swatch = this.SwatchBounds();
				this.PaintSwatch(g, swatch, item.Id, colors);
				int textLeft = swatch.Right + UiTokens.Scaled(this, UiTokens.InputIconGap);
				Rectangle text = new Rectangle(textLeft, 0, Math.Max(1, Round(arrowLeft) - UiTokens.Scaled(this, UiTokens.InputIconGap) - textLeft), this.Height);
				TextRenderer.DrawText(g, item.DisplayName, this.Font, text, colors.Text,
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
				if (this.Focused && !this.DroppedDown && this.ShowFocusCues)
				{
					int inset = UiTokens.Scaled(this, 2);
					ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(this.ClientRectangle, -inset, -inset));
				}
			}

			private void PaintSwatch(Graphics g, Rectangle swatch, string iconId, MockupColors colors)
			{
				SmoothingMode smoothing = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(new Rectangle(swatch.X, swatch.Y, swatch.Width - 1, swatch.Height - 1), UiTokens.Scaled(this, UiTokens.SmallSwatchRadius)))
				using (SolidBrush fill = new SolidBrush(UiTokens.IconSwatch(iconId)))
				using (Pen border = new Pen(colors.SwatchBorder, UiTokens.Hairline))
				{
					g.FillPath(fill, path);
					g.DrawPath(border, path);
				}

				g.SmoothingMode = smoothing;
			}

			// The drop-down list's rows: the swatch and the name, the row under the pointer in the selection colour
			protected override void OnDrawItem(DrawItemEventArgs e)
			{
				if (e.Index < 0 || e.Index >= this.Items.Count || !(this.Items[e.Index] is IconChoiceItem item))
				{
					return;
				}

				MockupColors colors = UiTokens.Colors;
				bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
				using (SolidBrush back = new SolidBrush(selected ? colors.RowSelectedBack : colors.InputBack))
				{
					e.Graphics.FillRectangle(back, e.Bounds);
				}

				int size = UiTokens.Scaled(this, UiTokens.SmallSwatchSize);
				Rectangle swatch = new Rectangle(e.Bounds.X + UiTokens.Scaled(this, UiTokens.InputPaddingLeft), e.Bounds.Y + ((e.Bounds.Height - size) / 2), size, size);
				this.PaintSwatch(e.Graphics, swatch, item.Id, colors);
				int textLeft = swatch.Right + UiTokens.Scaled(this, UiTokens.InputIconGap);
				TextRenderer.DrawText(e.Graphics, item.DisplayName, this.Font, new Rectangle(textLeft, e.Bounds.Y, Math.Max(1, e.Bounds.Right - textLeft), e.Bounds.Height), colors.Text,
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
			}
		}

		/// <summary>
		/// The key box: the page's HotkeyInputControl, restyled in a 164 x 22 rounded frame without its own border. With no key set and no capture
		/// going on, a cover over it shows the keycap and "Click to capture"; a click on the cover starts a capture as a click on the box does.
		/// Drawn as disabled (nothing selected) the frame is empty in the disabled colours, the box is out of the Tab order and the cover takes
		/// no click; the focus coming to the box anyway (the settings search) raises FocusedWhileDrawnDisabled
		/// </summary>
		internal sealed class KeyBoxFrame : Control
		{
			private readonly HotkeyInputControl _box;
			private readonly KeyBoxCover _cover;
			private bool _drawnDisabled;
			private string _unsetText = string.Empty;

			public KeyBoxFrame(HotkeyInputControl box)
			{
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
				this.SetStyle(ControlStyles.Selectable, false);
				this.TabStop = false;
				this.Margin = new Padding(0);
				this._box = box;
				this._box.BorderStyle = BorderStyle.None;
				// The frame sets the box's height (OnLayout), which an auto-sized text box would not take
				this._box.AutoSize = false;
				// The page's styling leaves this box without a border of its own (StyleV6Control): the frame is its border
				this._box.GotFocus += (sender, e) => this.UpdateCover();
				this._box.LostFocus += (sender, e) => this.UpdateCover();
				this._box.HotkeyChanged += (sender, e) => this.UpdateCover();
				this._box.Enter += (sender, e) =>
				{
					if (this._drawnDisabled)
					{
						this.FocusedWhileDrawnDisabled?.Invoke();
					}
				};
				this._cover = new KeyBoxCover(this) { Name = "ProfileHotkeyCover" };
				this._cover.Click += (sender, e) =>
				{
					if (!this._drawnDisabled && this._box.Enabled)
					{
						this._box.Focus();
						this._box.StartCaptureTimeLimit();
					}
				};
				this.Controls.Add(this._box);
				this.Controls.Add(this._cover);
				this._cover.BringToFront();
			}

			public Action FocusedWhileDrawnDisabled { get; set; }

			public bool DrawnDisabled
			{
				get => this._drawnDisabled;
				set
				{
					if (this._drawnDisabled == value)
					{
						return;
					}

					this._drawnDisabled = value;
					this._box.TabStop = !value;
					this.UpdateCover();
					this.Invalidate();
				}
			}

			/// <summary>The words of an empty box ("Click to capture").</summary>
			public string UnsetText
			{
				get => this._unsetText;
				set
				{
					this._unsetText = value ?? string.Empty;
					this._cover.Invalidate();
				}
			}

			/// <summary>Whether the cover is over the box (its Visible reads false in a window not shown).</summary>
			internal bool CoverShown { get; private set; } = true;

			/// <summary>The cover is over the box while the box is drawn disabled, or holds no key and isn't capturing one.</summary>
			public void UpdateCover()
			{
				bool shown = this._drawnDisabled || (!this._box.Focused && this._box.Hotkey == Keys.None);
				if (this.CoverShown != shown)
				{
					this.CoverShown = shown;
					this._cover.Visible = shown;
				}

				this._cover.Invalidate();
			}

			protected override void OnLayout(LayoutEventArgs levent)
			{
				base.OnLayout(levent);
				float line = UiTokens.ScaledF(this, UiTokens.LayoutHairline);
				int left = (int)Math.Round(line + UiTokens.ScaledF(this, UiTokens.InputPaddingLeft), MidpointRounding.AwayFromZero);
				// As high as Windows draws its line (UiTokens.DrawnLineHeight), which is more than the borderless box asks for
				int boxHeight = Math.Max(this._box.PreferredHeight, UiTokens.DrawnLineHeight(this._box.Font));
				this._box.SetBounds(left, Math.Max(0, (this.Height - boxHeight) / 2), Math.Max(1, this.Width - (2 * left)), boxHeight);
				int radius = UiTokens.Scaled(this, UiTokens.InputRadius);
				this._cover.SetBounds(radius, UiTokens.Hairline, Math.Max(1, this.Width - (2 * radius)), Math.Max(1, this.Height - (2 * UiTokens.Hairline)));
			}

			protected override void OnResize(EventArgs e)
			{
				base.OnResize(e);
				this.PerformLayout();
			}

			internal Color FaceColor => (this._drawnDisabled || !this._box.Enabled) ? UiTokens.Colors.DisabledBack : UiTokens.Colors.InputBack;

			internal bool ShowsUnsetText => !this._drawnDisabled && this._box.Enabled;

			protected override void OnPaintBackground(PaintEventArgs pevent)
			{
				// OnPaint paints the whole frame, the corners outside it too
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				MockupColors colors = UiTokens.Colors;
				Graphics g = e.Graphics;
				using (SolidBrush outside = new SolidBrush(this.Parent?.BackColor ?? colors.CardBack))
				{
					g.FillRectangle(outside, this.ClientRectangle);
				}

				bool disabled = this._drawnDisabled || !this._box.Enabled;
				SmoothingMode smoothing = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(new Rectangle(0, 0, this.Width - 1, this.Height - 1), UiTokens.Scaled(this, UiTokens.InputRadius)))
				using (SolidBrush back = new SolidBrush(this.FaceColor))
				using (Pen border = new Pen(disabled ? colors.DisabledBorder : colors.InputBorder, UiTokens.Hairline))
				{
					g.FillPath(back, path);
					g.DrawPath(border, path);
				}

				g.SmoothingMode = smoothing;
			}
		}

		/// <summary>The Profiles page: Opened is raised each time the page is put on show (the shell shows one page at a time by its Visible).</summary>
		internal sealed class ProfilesPageControl : UserControl
		{
			private bool _shown = true;

			// The factor WinForms scaled the page by (Control.Scale), multiplied up over the page's life
			private float _winFormsScale = 1f;

			public event EventHandler Opened;

			/// <summary>
			/// Device px per logical px for the page's own layout. The running program scales the window, built at 96 DPI, by its DPI's factor (at
			/// the start and on each move to a monitor of another scale) and the page's DPI is that DPI, so the two are the same; a test applies
			/// one of them only (Ui.SetTestDpi, or Control.Scale as the alignment rule's 150 % does). The larger of the two is the scale the page
			/// stands at, and the two are never multiplied
			/// </summary>
			public float LayoutScale => Math.Max(Ui.Dpi(this) / 96f, this._winFormsScale);

			protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
			{
				this._winFormsScale *= factor.Height;
				base.ScaleControl(factor, specified);
			}

			protected override void SetVisibleCore(bool value)
			{
				bool opening = value && !this._shown;
				this._shown = value;
				base.SetVisibleCore(value);
				if (opening)
				{
					this.Opened?.Invoke(this, EventArgs.Empty);
				}
			}
		}

		// The face of an empty key box: the keycap and the words, centred, in the unset text colour (nothing while drawn disabled)
		private sealed class KeyBoxCover : Control
		{
			private readonly KeyBoxFrame _frame;

			public KeyBoxCover(KeyBoxFrame frame)
			{
				this._frame = frame;
				this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
				this.SetStyle(ControlStyles.Selectable, false);
				this.TabStop = false;
				this.Cursor = Cursors.Hand;
				this.AccessibleRole = AccessibleRole.StaticText;
			}

			public override string Text
			{
				get => this._frame.ShowsUnsetText ? this._frame.UnsetText : string.Empty;
				set
				{
				}
			}

			protected override void OnPaintBackground(PaintEventArgs pevent)
			{
				using (SolidBrush back = new SolidBrush(this._frame.FaceColor))
				{
					pevent.Graphics.FillRectangle(back, this.ClientRectangle);
				}
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				if (!this._frame.ShowsUnsetText)
				{
					return;
				}

				Color color = UiTokens.Colors.KeyBoxUnsetText;
				string text = this._frame.UnsetText;
				int keycap = UiTokens.Scaled(this, UiTokens.KeycapSize);
				int gap = UiTokens.Scaled(this, UiTokens.KeycapGap);
				int textWidth = TextRenderer.MeasureText(text, this.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
				int left = Math.Max(0, (this.Width - (keycap + gap + textWidth)) / 2);
				MockupGlyphs.DrawKeycap(e.Graphics, new Rectangle(left, (this.Height - keycap) / 2, keycap, keycap), color);
				int textLeft = left + keycap + gap;
				TextRenderer.DrawText(e.Graphics, text, this.Font, new Rectangle(textLeft, 0, Math.Max(1, this.Width - textLeft), this.Height), color,
					TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
			}
		}
	}
}
