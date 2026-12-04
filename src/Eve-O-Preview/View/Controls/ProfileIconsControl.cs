using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// Top bar profile icons row. Replaces the active profile drop-down with a row of profile icons,
	/// highlighting the active profile with a clear frame and fill in both themes.
	/// Displays a "..." overflow button with a popup menu when profiles exceed available width.
	/// </summary>
	public sealed class ProfileIconsControl : Control
	{
		private const int LogicalButtonWidth = 28;
		private const int LogicalButtonHeight = 24;
		private const int LogicalButtonGap = 3;
		private const int LogicalOverflowWidth = 26;
		private const int IconSize = 16;

		private readonly List<string> _profiles = new List<string>();
		private readonly Dictionary<string, string> _profileIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, Image> _iconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
		private readonly ToolTip _toolTip = new ToolTip { ShowAlways = true, AutoPopDelay = FormToolTips.PopDelay };

		private string _activeProfile;
		private readonly List<string> _visibleProfiles = new List<string>();
		private readonly List<string> _overflowProfiles = new List<string>();
		private Rectangle[] _buttonBounds = Array.Empty<Rectangle>();
		private Rectangle _overflowButtonBounds = Rectangle.Empty;
		private bool _hasOverflow;

		private int _hoverIndex = -1; // -2 = overflow button, -1 = none, >=0 = index in _visibleProfiles
		private int _focusedIndex = -1; // -2 = overflow button, -1 = none, >=0 = index in _visibleProfiles
		private string _lastTooltipText;
		private ContextMenuStrip _overflowMenu;

		public ProfileIconsControl()
		{
			this.SetStyle(
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.UserPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.Selectable,
				true);

			this.Name = "ProfileIconsControl";
			this.TabStop = true;
			this.AccessibleRole = AccessibleRole.ToolBar;
			this.AccessibleName = LocalizationExtensions.GetString("MainForm.ProfileIcons.Title", "Profiles");
			this.Height = LogicalButtonHeight;
		}

		public void RefreshLocalization()
		{
			this.AccessibleName = LocalizationExtensions.GetString("MainForm.ProfileIcons.Title", "Profiles");
		}

		public Action<string> ProfileActivateRequested { get; set; }
		public Func<string, string> IconNameResolver { get; set; }

		public IReadOnlyList<string> Profiles => this._profiles;
		public string ActiveProfile => this._activeProfile;
		public IReadOnlyList<string> VisibleProfiles => this._visibleProfiles;
		public IReadOnlyList<string> OverflowProfiles => this._overflowProfiles;
		public int VisibleButtonCount => this._visibleProfiles.Count;
		public bool HasOverflow => this._hasOverflow;
		public int FocusedIndex => this._focusedIndex;
		public ContextMenuStrip OverflowMenu => this._overflowMenu;

		public bool IsActive(string profileName)
		{
			return !string.IsNullOrEmpty(profileName) &&
				string.Equals(profileName, this._activeProfile, StringComparison.OrdinalIgnoreCase);
		}

		public string GetProfileIcon(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return AppIcon.DEFAULT_NAME;
			}

			if (this.IsActive(profileName) && this.IconNameResolver != null)
			{
				string resolved = this.IconNameResolver(profileName);
				if (!string.IsNullOrEmpty(resolved))
				{
					this._profileIcons[profileName] = resolved;
					return resolved;
				}
			}

			if (this._profileIcons.TryGetValue(profileName, out string icon) && !string.IsNullOrEmpty(icon))
			{
				return icon;
			}

			if (this.IconNameResolver != null)
			{
				string resolved = this.IconNameResolver(profileName);
				if (!string.IsNullOrEmpty(resolved))
				{
					this._profileIcons[profileName] = resolved;
					return resolved;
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

			string normalized = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
			this._profileIcons[profileName] = normalized;
			this.Invalidate();
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName, IReadOnlyDictionary<string, string> icons = null)
		{
			this._profiles.Clear();
			if (names != null)
			{
				this._profiles.AddRange(names);
			}

			this._activeProfile = activeName;

			if (icons != null)
			{
				foreach (KeyValuePair<string, string> pair in icons)
				{
					if (!string.IsNullOrEmpty(pair.Key) && !string.IsNullOrEmpty(pair.Value))
					{
						this._profileIcons[pair.Key] = pair.Value;
					}
				}
			}

			// Ensure focused index remains valid
			if (this._focusedIndex >= this._profiles.Count)
			{
				this._focusedIndex = Math.Max(0, this._profiles.Count - 1);
			}

			this.RecalculateLayout();
			this.Invalidate();
			this.AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
		}

		public void SetActiveProfile(string activeName)
		{
			this._activeProfile = activeName;
			this.RecalculateLayout();
			this.Invalidate();
			this.AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
		}

		public int CalculatePreferredWidth(int maxAvailableWidth)
		{
			if (this._profiles.Count == 0)
			{
				return 0;
			}

			int buttonW = this.ScalePixels(LogicalButtonWidth);
			int gap = this.ScalePixels(LogicalButtonGap);
			int totalW = (this._profiles.Count * buttonW) + Math.Max(0, this._profiles.Count - 1) * gap;

			if (maxAvailableWidth <= 0 || totalW <= maxAvailableWidth)
			{
				return totalW;
			}

			return maxAvailableWidth;
		}

		public void RecalculateLayout()
		{
			this._visibleProfiles.Clear();
			this._overflowProfiles.Clear();

			if (this._profiles.Count == 0)
			{
				this._buttonBounds = Array.Empty<Rectangle>();
				this._overflowButtonBounds = Rectangle.Empty;
				this._hasOverflow = false;
				return;
			}

			int buttonW = this.ScalePixels(LogicalButtonWidth);
			int buttonH = Math.Min(this.Height, this.ScalePixels(LogicalButtonHeight));
			int gap = this.ScalePixels(LogicalButtonGap);
			int overflowW = this.ScalePixels(LogicalOverflowWidth);
			int buttonY = Math.Max(0, (this.Height - buttonH) / 2);

			int availableW = this.Width;
			int totalNeed = (this._profiles.Count * buttonW) + ((this._profiles.Count - 1) * gap);

			if (availableW <= 0 || totalNeed <= availableW)
			{
				// All profiles fit
				this._hasOverflow = false;
				this._overflowButtonBounds = Rectangle.Empty;
				this._visibleProfiles.AddRange(this._profiles);
				this._buttonBounds = new Rectangle[this._visibleProfiles.Count];

				int currentX = 0;
				for (int i = 0; i < this._visibleProfiles.Count; i++)
				{
					this._buttonBounds[i] = new Rectangle(currentX, buttonY, buttonW, buttonH);
					currentX += buttonW + gap;
				}
				return;
			}

			// Overflow needed
			this._hasOverflow = true;
			int remainingW = availableW - overflowW - gap;
			int maxFit = Math.Max(1, remainingW / (buttonW + gap));
			if (maxFit > this._profiles.Count - 1)
			{
				maxFit = this._profiles.Count - 1;
			}

			// Ensure active profile is among the visible buttons if possible
			int activeIdx = this._profiles.FindIndex(p => string.Equals(p, this._activeProfile, StringComparison.OrdinalIgnoreCase));
			List<string> visible = new List<string>();

			if (activeIdx < 0 || activeIdx < maxFit)
			{
				// Active profile is in the first maxFit items
				for (int i = 0; i < maxFit && i < this._profiles.Count; i++)
				{
					visible.Add(this._profiles[i]);
				}
			}
			else
			{
				// Active profile is beyond maxFit: include first (maxFit - 1) items, plus the active profile
				for (int i = 0; i < maxFit - 1 && i < this._profiles.Count; i++)
				{
					visible.Add(this._profiles[i]);
				}
				visible.Add(this._profiles[activeIdx]);
			}

			this._visibleProfiles.AddRange(visible);
			HashSet<string> visibleSet = new HashSet<string>(visible, StringComparer.OrdinalIgnoreCase);

			foreach (string p in this._profiles)
			{
				if (!visibleSet.Contains(p))
				{
					this._overflowProfiles.Add(p);
				}
			}

			this._buttonBounds = new Rectangle[this._visibleProfiles.Count];
			int x = 0;
			for (int i = 0; i < this._visibleProfiles.Count; i++)
			{
				this._buttonBounds[i] = new Rectangle(x, buttonY, buttonW, buttonH);
				x += buttonW + gap;
			}

			this._overflowButtonBounds = new Rectangle(x, buttonY, overflowW, buttonH);
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			this.RecalculateLayout();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			bool isDark = this.IsDarkTheme();

			// Theme colors
			Color activeFill = isDark ? Color.FromArgb(210, 48, 56, 70) : Color.FromArgb(230, 222, 230, 242);
			Color activeBorder = isDark ? Color.FromArgb(255, 120, 175, 245) : Color.FromArgb(255, 45, 105, 195);
			Color activeIndicator = activeBorder;
			Color hoverFill = isDark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(30, 0, 0, 0);
			Color focusBorder = isDark ? Color.FromArgb(180, 200, 230, 255) : Color.FromArgb(180, 30, 80, 160);
			Color overflowText = isDark ? Color.FromArgb(220, 225, 230) : Color.FromArgb(40, 45, 55);

			// Draw visible profile buttons
			for (int i = 0; i < this._visibleProfiles.Count; i++)
			{
				string profile = this._visibleProfiles[i];
				Rectangle bounds = this._buttonBounds[i];
				bool isActive = this.IsActive(profile);
				bool isHovered = (this._hoverIndex == i);
				bool isFocused = (this.Focused && this._focusedIndex == i);

				// Background fill
				if (isActive)
				{
					using var brush = new SolidBrush(activeFill);
					DrawRoundedRectangle(g, brush, null, bounds, 3);
				}
				else if (isHovered)
				{
					using var brush = new SolidBrush(hoverFill);
					DrawRoundedRectangle(g, brush, null, bounds, 3);
				}

				// Frame / Border (active gets distinct 2px frame, not colour alone)
				if (isActive)
				{
					using var pen = new Pen(activeBorder, 2f);
					Rectangle frameRect = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2);
					DrawRoundedRectangle(g, null, pen, frameRect, 3);

					// Bottom indicator bar for clear multi-cue accessibility
					int indicatorWidth = bounds.Width - 8;
					int indicatorX = bounds.X + 4;
					int indicatorY = bounds.Bottom - 3;
					using var indicatorBrush = new SolidBrush(activeIndicator);
					g.FillRectangle(indicatorBrush, indicatorX, indicatorY, indicatorWidth, 2);
				}

				// Focus outline
				if (isFocused)
				{
					using var pen = new Pen(focusBorder, 1f) { DashStyle = DashStyle.Dot };
					Rectangle focusRect = new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
					g.DrawRectangle(pen, focusRect);
				}

				// Draw profile icon: IconSize logical px, at the window's DPI (S3: it stayed 16 device px at 150 %)
				string iconName = this.GetProfileIcon(profile);
				int iconPx = this.ScalePixels(IconSize);
				Image iconImg = this.GetOrCreateIconImage(iconName, iconPx);
				if (iconImg != null)
				{
					int iconX = bounds.X + (bounds.Width - iconPx) / 2;
					int iconY = bounds.Y + (bounds.Height - iconPx) / 2;
					if (isActive)
					{
						// Slightly offset upward to balance bottom indicator bar
						iconY = Math.Max(bounds.Y + 1, iconY - 1);
					}
					g.DrawImage(iconImg, new Rectangle(iconX, iconY, iconPx, iconPx));
				}
			}

			// Draw overflow button ("...")
			if (this._hasOverflow && !this._overflowButtonBounds.IsEmpty)
			{
				Rectangle bounds = this._overflowButtonBounds;
				bool isHovered = (this._hoverIndex == -2);
				bool isFocused = (this.Focused && this._focusedIndex == -2);

				if (isHovered)
				{
					using var brush = new SolidBrush(hoverFill);
					DrawRoundedRectangle(g, brush, null, bounds, 3);
				}

				if (isFocused)
				{
					using var pen = new Pen(focusBorder, 1f) { DashStyle = DashStyle.Dot };
					Rectangle focusRect = new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
					g.DrawRectangle(pen, focusRect);
				}

				using var textBrush = new SolidBrush(overflowText);
				using var sf = new StringFormat
				{
					Alignment = StringAlignment.Center,
					LineAlignment = StringAlignment.Center
				};
				using var font = new Font(this.Font.FontFamily, 9f, FontStyle.Bold);
				g.DrawString("...", font, textBrush, bounds, sf);
			}
		}

		private static void DrawRoundedRectangle(Graphics g, Brush brush, Pen pen, Rectangle rect, int radius)
		{
			using var path = new GraphicsPath();
			int d = radius * 2;
			path.AddArc(rect.X, rect.Y, d, d, 180, 90);
			path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
			path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
			path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
			path.CloseFigure();

			if (brush != null)
			{
				g.FillPath(brush, path);
			}
			if (pen != null)
			{
				g.DrawPath(pen, path);
			}
		}

		// The icon as a bitmap of pixelSize px, made from the icon's own image of that size. Kept per size: a bitmap the overflow menu shows
		// stays valid when the DPI changes
		private Image GetOrCreateIconImage(string iconName, int pixelSize)
		{
			string name = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
			string key = $"{pixelSize}:{name}";
			if (this._iconCache.TryGetValue(key, out Image cached))
			{
				return cached;
			}

			try
			{
				object res = Properties.Resources.ResourceManager.GetObject(name);
				if (res == null && name != AppIcon.DEFAULT_NAME)
				{
					res = Properties.Resources.ResourceManager.GetObject(AppIcon.DEFAULT_NAME);
				}

				if (res is Icon icon)
				{
					using (icon)
					using (Icon small = new Icon(icon, new Size(pixelSize, pixelSize)))
					{
						Bitmap bmp = small.ToBitmap();
						this._iconCache[key] = bmp;
						return bmp;
					}
				}
				else if (res is byte[] bytes)
				{
					using var ms = new MemoryStream(bytes);
					using var iconStream = new Icon(ms, new Size(pixelSize, pixelSize));
					Bitmap bmp = iconStream.ToBitmap();
					this._iconCache[key] = bmp;
					return bmp;
				}
			}
			catch (Exception)
			{
				// Resource loading failure falls back to null
			}

			return null;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			int newHover = this.HitTest(e.Location);
			if (newHover != this._hoverIndex)
			{
				this._hoverIndex = newHover;
				this.UpdateTooltipForIndex(newHover);
				this.Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (this._hoverIndex != -1)
			{
				this._hoverIndex = -1;
				this._toolTip.SetToolTip(this, null);
				this._lastTooltipText = null;
				this.Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				int hit = this.HitTest(e.Location);
				if (hit != -1)
				{
					this._focusedIndex = hit;
					this.Focus();
					this.Invalidate();
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button == MouseButtons.Left)
			{
				int hit = this.HitTest(e.Location);
				if (hit >= 0 && hit < this._visibleProfiles.Count)
				{
					string profile = this._visibleProfiles[hit];
					this.ActivateProfileDirect(profile);
				}
				else if (hit == -2)
				{
					this.OpenOverflowMenu();
				}
			}
		}

		// The arrow keys move the focus along the row: without this a plain control answers "not mine" and the window moves its focus on
		protected override bool IsInputKey(Keys keyData)
		{
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Left:
				case Keys.Right:
				case Keys.Up:
				case Keys.Down:
					return true;
				default:
					return base.IsInputKey(keyData);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);

			int maxIndex = this._visibleProfiles.Count - 1;
			if (this._hasOverflow)
			{
				// -2 represents overflow button, so cycle 0..maxIndex -> -2 -> 0
			}

			switch (e.KeyCode)
			{
				case Keys.Left:
				case Keys.Up:
					this.MoveFocusPrevious();
					e.Handled = true;
					break;

				case Keys.Right:
				case Keys.Down:
					this.MoveFocusNext();
					e.Handled = true;
					break;

				case Keys.Home:
					this._focusedIndex = 0;
					this.FocusedButtonChanged();
					e.Handled = true;
					break;

				case Keys.End:
					this._focusedIndex = this._hasOverflow ? -2 : maxIndex;
					this.FocusedButtonChanged();
					e.Handled = true;
					break;

				case Keys.Enter:
				case Keys.Space:
					if (this._focusedIndex >= 0 && this._focusedIndex < this._visibleProfiles.Count)
					{
						string profile = this._visibleProfiles[this._focusedIndex];
						this.ActivateProfileDirect(profile);
					}
					else if (this._focusedIndex == -2)
					{
						this.OpenOverflowMenu();
					}
					e.Handled = true;
					break;
			}
		}

		private void MoveFocusNext()
		{
			if (this._visibleProfiles.Count == 0)
			{
				return;
			}

			if (this._focusedIndex == -1)
			{
				int activeIdx = this._visibleProfiles.FindIndex(p => string.Equals(p, this._activeProfile, StringComparison.OrdinalIgnoreCase));
				this._focusedIndex = (activeIdx >= 0) ? activeIdx : 0;
			}

			if (this._focusedIndex >= 0 && this._focusedIndex < this._visibleProfiles.Count - 1)
			{
				this._focusedIndex++;
			}
			else if (this._focusedIndex == this._visibleProfiles.Count - 1)
			{
				this._focusedIndex = this._hasOverflow ? -2 : 0;
			}
			else if (this._focusedIndex == -2)
			{
				this._focusedIndex = 0;
			}

			this.FocusedButtonChanged();
		}

		private void MoveFocusPrevious()
		{
			if (this._visibleProfiles.Count == 0)
			{
				return;
			}

			if (this._focusedIndex == -1)
			{
				int activeIdx = this._visibleProfiles.FindIndex(p => string.Equals(p, this._activeProfile, StringComparison.OrdinalIgnoreCase));
				this._focusedIndex = (activeIdx >= 0) ? activeIdx : 0;
			}

			if (this._focusedIndex > 0)
			{
				this._focusedIndex--;
			}
			else if (this._focusedIndex == 0)
			{
				this._focusedIndex = this._hasOverflow ? -2 : this._visibleProfiles.Count - 1;
			}
			else if (this._focusedIndex == -2)
			{
				this._focusedIndex = this._visibleProfiles.Count - 1;
			}

			this.FocusedButtonChanged();
		}

		// Redraws the focus mark and tells a screen reader which button holds the focus now (the overflow button is the child after the profiles)
		private void FocusedButtonChanged()
		{
			this.Invalidate();
			if (this._focusedIndex == -2)
			{
				this.AccessibilityNotifyClients(AccessibleEvents.Focus, this._visibleProfiles.Count);
			}
			else if (this._focusedIndex >= 0 && this._focusedIndex < this._visibleProfiles.Count)
			{
				this.AccessibilityNotifyClients(AccessibleEvents.Focus, this._focusedIndex);
			}
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			if (this._focusedIndex == -1)
			{
				// Focus active profile button by default
				int activeIdx = this._visibleProfiles.FindIndex(p => string.Equals(p, this._activeProfile, StringComparison.OrdinalIgnoreCase));
				this._focusedIndex = (activeIdx >= 0) ? activeIdx : 0;
			}
			this.Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this.Invalidate();
		}

		private int HitTest(Point pt)
		{
			for (int i = 0; i < this._buttonBounds.Length; i++)
			{
				if (this._buttonBounds[i].Contains(pt))
				{
					return i;
				}
			}

			if (this._hasOverflow && this._overflowButtonBounds.Contains(pt))
			{
				return -2;
			}

			return -1;
		}

		private void UpdateTooltipForIndex(int index)
		{
			string text = null;
			if (index >= 0 && index < this._visibleProfiles.Count)
			{
				string profile = this._visibleProfiles[index];
				if (this.IsActive(profile))
				{
					text = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ProfileIcons.ActiveProfile", "{0} (active)"), "{0} (active)", profile);
				}
				else
				{
					text = profile;
				}
			}
			else if (index == -2)
			{
				text = LocalizationExtensions.GetString("MainForm.ProfileIcons.MoreProfiles", "More profiles");
			}

			if (text != this._lastTooltipText)
			{
				this._lastTooltipText = text;
				this._toolTip.SetToolTip(this, text);
			}
		}

		public ContextMenuStrip BuildOverflowMenu()
		{
			this._overflowMenu?.Dispose();
			this._overflowMenu = new ContextMenuStrip
			{
				Name = "ProfileOverflowMenu",
				ShowImageMargin = true
			};

			foreach (string profile in this._overflowProfiles)
			{
				string captured = profile;
				Image iconImg = this.GetOrCreateIconImage(this.GetProfileIcon(captured), this.ScalePixels(IconSize));
				ToolStripMenuItem item = new ToolStripMenuItem(captured, iconImg)
				{
					Checked = this.IsActive(captured)
				};
				item.Click += (s, e) => this.ActivateProfileDirect(captured);
				this._overflowMenu.Items.Add(item);
			}

			return this._overflowMenu;
		}

		public void OpenOverflowMenu()
		{
			if (!this._hasOverflow || this._overflowProfiles.Count == 0)
			{
				return;
			}

			ContextMenuStrip menu = this.BuildOverflowMenu();
			Point menuLoc = new Point(this._overflowButtonBounds.Left, this._overflowButtonBounds.Bottom + 2);
			menu.Show(this, menuLoc);
		}

		public void SimulateClick(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return;
			}

			this.ActivateProfileDirect(profileName);
		}

		public void SimulateKeyDown(Keys key)
		{
			this.OnKeyDown(new KeyEventArgs(key));
		}

		private void ActivateProfileDirect(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return;
			}

			this.ProfileActivateRequested?.Invoke(profileName);
		}

		private bool IsDarkTheme()
		{
			return (this.BackColor.R < 128 && this.BackColor.G < 128 && this.BackColor.B < 128) ||
				(this.Parent != null && this.Parent.BackColor.R < 128 && this.Parent.BackColor.G < 128 && this.Parent.BackColor.B < 128);
		}

		private int ScalePixels(int logicalPx)
		{
			int dpi = Ui.Dpi(this);
			if (dpi <= 0)
			{
				dpi = this.Parent == null ? 0 : Ui.Dpi(this.Parent);
			}

			if (dpi <= 0)
			{
				dpi = 96;
			}

			return (int)Math.Round(logicalPx * (dpi / 96.0));
		}

		// One child per visible profile (its name, the active one checked, a press switches to it), then the overflow button when there is one
		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new ProfileIconsAccessibleObject(this);
		}

		private sealed class ProfileIconsAccessibleObject : Control.ControlAccessibleObject
		{
			private readonly ProfileIconsControl _owner;

			public ProfileIconsAccessibleObject(ProfileIconsControl owner) : base(owner)
			{
				this._owner = owner;
			}

			public override int GetChildCount() => this._owner._visibleProfiles.Count + (this._owner._hasOverflow ? 1 : 0);

			public override AccessibleObject GetChild(int index)
			{
				if (index >= 0 && index < this.GetChildCount())
				{
					return new ProfileButtonAccessibleObject(this._owner, index);
				}

				return null;
			}
		}

		// A profile button (index in the visible profiles), or the overflow button (the index after the last profile)
		private sealed class ProfileButtonAccessibleObject : AccessibleObject
		{
			private readonly ProfileIconsControl _owner;
			private readonly int _index;

			public ProfileButtonAccessibleObject(ProfileIconsControl owner, int index)
			{
				this._owner = owner;
				this._index = index;
			}

			private bool IsOverflow => this._index >= this._owner._visibleProfiles.Count;

			private string Profile => this.IsOverflow ? null : this._owner._visibleProfiles[this._index];

			public override string Name => this.IsOverflow
				? LocalizationExtensions.GetString("MainForm.ProfileIcons.MoreProfiles", "More profiles")
				: this.Profile;

			public override AccessibleRole Role => this.IsOverflow ? AccessibleRole.ButtonMenu : AccessibleRole.PushButton;

			public override AccessibleStates State
			{
				get
				{
					AccessibleStates state = AccessibleStates.Focusable;
					if (!this.IsOverflow && this._owner.IsActive(this.Profile))
					{
						state |= AccessibleStates.Checked;
					}

					int focused = this.IsOverflow ? -2 : this._index;
					if (this._owner.Focused && this._owner._focusedIndex == focused)
					{
						state |= AccessibleStates.Focused;
					}

					return state;
				}
			}

			public override Rectangle Bounds
			{
				get
				{
					Rectangle bounds = this.IsOverflow ? this._owner._overflowButtonBounds : this._owner._buttonBounds[this._index];
					return this._owner.RectangleToScreen(bounds);
				}
			}

			public override AccessibleObject Parent => this._owner.AccessibilityObject;

			public override void DoDefaultAction()
			{
				if (this.IsOverflow)
				{
					this._owner.OpenOverflowMenu();
				}
				else
				{
					this._owner.ActivateProfileDirect(this.Profile);
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip?.Dispose();
				this._overflowMenu?.Dispose();
				foreach (Image img in this._iconCache.Values)
				{
					img?.Dispose();
				}
				this._iconCache.Clear();
			}
			base.Dispose(disposing);
		}
	}
}
