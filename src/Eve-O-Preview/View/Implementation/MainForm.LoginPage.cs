using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Login screens" page, part 2: the page itself (its intro line, the groups in two columns) and its layout. The group
	// "Place of login screen previews" is Advanced.
	public partial class MainForm
	{
		private const string LoginKeyPrefix = ".ContentTabControl.LoginScreensTabPage.";

		private UserControl _loginScreensPage;
		private Panel _loginScreensPanel;
		private FlowLayoutPanel _loginScreensTopPanel;
		private TableLayoutPanel _loginScreensColumnsPanel;
		private bool _updatingLoginScreensLayout;

		public UserControl LoginScreensTabPage => this._loginScreensPage;
		public Label LoginScreensIntroLabel { get; private set; }
		public GroupBox LoginPreviewsGroupBox { get; private set; }
		public GroupBox LoginLauncherGroupBox { get; private set; }
		public GroupBox LoginNamesGroupBox { get; private set; }
		public GroupBox LoginLocationGroupBox { get; private set; }

		private string LoginText(string keySuffix, string fallback)
		{
			return LocalizationExtensions.GetString($"{this.Name}{LoginKeyPrefix}{keySuffix}", fallback);
		}

		private GroupBox CreateLoginGroupBox(string name, string defaultTitle, Padding margin)
		{
			return new GroupBox
			{
				Name = name,
				Text = this.LoginText(name, defaultTitle),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = margin
			};
		}

		private void InitLoginScreensPage()
		{
			this._loginScreensPage = new UserControl
			{
				Name = "LoginScreensTabPage",
				Text = "Login screens",
				AutoScaleMode = AutoScaleMode.Dpi,
				AutoScaleDimensions = new SizeF(96F, 96F),
				AutoScroll = false,
				Margin = new Padding(0),
				Padding = new Padding(4),
				MinimumSize = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345)),
				Size = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345))
			};

			this._loginScreensPanel = new Panel
			{
				Name = "LoginScreensSettingsPanel",
				Dock = DockStyle.Fill,
				BorderStyle = BorderStyle.None,
				AutoScroll = false
			};
			this._loginScreensPage.Controls.Add(this._loginScreensPanel);
			this._loginScreensPanel.SuspendLayout();

			// --- Top panel: the intro line under the page title ---
			this._loginScreensTopPanel = new FlowLayoutPanel
			{
				Name = "LoginScreensTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};
			this.LoginScreensIntroLabel = new Label
			{
				Name = "IntroLabel",
				Text = this.LoginText("IntroLabel", "How a client at the login screen is named, and how EVE-O tells login screens apart."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._loginScreensTopPanel.Controls.Add(this.LoginScreensIntroLabel);

			// --- Columns panel (left and right) ---
			this._loginScreensColumnsPanel = new TableLayoutPanel
			{
				Name = "LoginScreensColumnsPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._loginScreensColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._loginScreensColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._loginScreensColumnsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			FlowLayoutPanel leftFlow = this.CreateColumnFlow("LoginScreensLeftFlowPanel");
			FlowLayoutPanel rightFlow = this.CreateColumnFlow("LoginScreensRightFlowPanel");

			// Group "Login screen previews" (visible): the setting moved from Overlay and the new one
			this.LoginPreviewsGroupBox = this.CreateLoginGroupBox("LoginPreviewsGroupBox", "Login screen previews", new Padding(2, 0, 2, 2));
			FlowLayoutPanel previewsFlow = this.CreateGroupFlow();
			previewsFlow.Padding = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4));

			// Excluding login screens together keeps its Designer control and its save path (the settings changed event), only
			// the place and the locale keys are new
			this.ExcludeLoginScreensTogetherCheckBox.AutoSize = true;
			this.ExcludeLoginScreensTogetherCheckBox.Margin = new Padding(2, 1, 2, 1);

			this.HideLoginClientThumbnailCheckBox = new CheckBox
			{
				Name = "HideLoginClientThumbnailCheckBox",
				Text = this.LoginText("HideLoginClientThumbnailCheckBox", "No preview for a client at the login screen"),
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.HideLoginClientThumbnailCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				this.HideLoginClientThumbnailChanged?.Invoke(this.HideLoginClientThumbnailCheckBox.Checked);
			};

			previewsFlow.Controls.Add(this.ExcludeLoginScreensTogetherCheckBox);
			previewsFlow.Controls.Add(this.HideLoginClientThumbnailCheckBox);
			this.LoginPreviewsGroupBox.Controls.Add(previewsFlow);
			leftFlow.Controls.Add(this.LoginPreviewsGroupBox);

			// Advanced group "Place of login screen previews": a point, so two boxes
			this.LoginLocationGroupBox = this.CreateLoginGroupBox("LoginLocationGroupBox", "Place of login screen previews", new Padding(2, 0, 2, 2));
			FlowLayoutPanel locationFlow = this.CreateGroupFlow();
			locationFlow.Padding = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4));
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();

			this.LoginThumbnailLocationXLabel = new Label
			{
				Name = "LoginThumbnailLocationXLabel",
				Text = this.LoginText("LoginThumbnailLocationXLabel", "X:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.LoginThumbnailLocationXNumericEdit = this.CreateLoginLocationEdit(
				"LoginThumbnailLocationXNumericEdit",
				defaults.LoginThumbnailLocation.X,
				horizontal: true);
			this.LoginThumbnailLocationYLabel = new Label
			{
				Name = "LoginThumbnailLocationYLabel",
				Text = this.LoginText("LoginThumbnailLocationYLabel", "Y:"),
				AutoSize = true,
				Margin = new Padding(8, 3, 4, 0)
			};
			this.LoginThumbnailLocationYNumericEdit = this.CreateLoginLocationEdit(
				"LoginThumbnailLocationYNumericEdit",
				defaults.LoginThumbnailLocation.Y,
				horizontal: false);

			FlowLayoutPanel locationRow = this.CreateRow();
			locationRow.Controls.Add(this.LoginThumbnailLocationXLabel);
			locationRow.Controls.Add(this.LoginThumbnailLocationXNumericEdit);
			locationRow.Controls.Add(this.LoginThumbnailLocationYLabel);
			locationRow.Controls.Add(this.LoginThumbnailLocationYNumericEdit);
			locationFlow.Controls.Add(locationRow);
			this.LoginLocationGroupBox.Controls.Add(locationFlow);
			leftFlow.Controls.Add(this.LoginLocationGroupBox);

			// Group "Characters and the launcher": keep character, the launcher-log setting, the Login screens button. They keep
			// their Designer controls, handlers and save path; the greyed-out chain is in MainForm.Login.cs
			this.LoginLauncherGroupBox = this.CreateLoginGroupBox("LoginLauncherGroupBox", "Characters and the launcher", new Padding(2, 0, 2, 2));
			FlowLayoutPanel launcherFlow = this.CreateGroupFlow();
			launcherFlow.Padding = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4));

			this.KeepCharacterAfterLogOffCheckBox.AutoSize = true;
			this.KeepCharacterAfterLogOffCheckBox.Margin = new Padding(2, 1, 2, 1);
			this.TellLoginScreensApartCheckBox.AutoSize = true;
			this.TellLoginScreensApartCheckBox.Margin = new Padding(2, 1, 2, 1);
			this.TellLoginScreensApartHintLabel.AutoSize = true;
			this.TellLoginScreensApartHintLabel.Margin = new Padding(16, 0, 2, 0);
			this.LoginScreensButton.AutoSize = true;
			this.LoginScreensButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.LoginScreensButton.Margin = new Padding(2, 3, 2, 1);

			launcherFlow.Controls.Add(this.KeepCharacterAfterLogOffCheckBox);
			launcherFlow.Controls.Add(this.TellLoginScreensApartCheckBox);
			launcherFlow.Controls.Add(this.TellLoginScreensApartHintLabel);
			launcherFlow.Controls.Add(this.LoginScreensButton);
			this.LoginLauncherGroupBox.Controls.Add(launcherFlow);
			rightFlow.Controls.Add(this.LoginLauncherGroupBox);

			// Group "Character names": the app-wide name lookup, out of the chain above (its own rule: always usable)
			this.LoginNamesGroupBox = this.CreateLoginGroupBox("LoginNamesGroupBox", "Character names", new Padding(2, 0, 2, 2));
			FlowLayoutPanel namesFlow = this.CreateGroupFlow();
			namesFlow.Padding = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4));

			this.LookUpCharacterNamesCheckBox.AutoSize = true;
			this.LookUpCharacterNamesCheckBox.Margin = new Padding(2, 1, 2, 1);
			this.LookUpCharacterNamesHintLabel.AutoSize = true;
			this.LookUpCharacterNamesHintLabel.Margin = new Padding(16, 0, 2, 0);

			namesFlow.Controls.Add(this.LookUpCharacterNamesCheckBox);
			namesFlow.Controls.Add(this.LookUpCharacterNamesHintLabel);
			this.LoginNamesGroupBox.Controls.Add(namesFlow);
			rightFlow.Controls.Add(this.LoginNamesGroupBox);

			this._loginScreensColumnsPanel.Controls.Add(leftFlow, 0, 0);
			this._loginScreensColumnsPanel.Controls.Add(rightFlow, 1, 0);

			this._loginScreensPanel.Controls.Add(this._loginScreensColumnsPanel);
			this._loginScreensPanel.Controls.Add(this._loginScreensTopPanel);
			// Both panels dock to the top; the one at the back of the z-order docks first, so the intro line goes there
			this._loginScreensTopPanel.SendToBack();

			this.InitLoginScreensToolTips();
			this.LoginLocationGroupBox.Visible = false;

			this._loginScreensPage.Resize += (s, e) => this.UpdateLoginScreensLayout();
			this._loginScreensPanel.Resize += (s, e) => this.UpdateLoginScreensLayout();
			this._loginScreensPanel.Layout += (s, e) =>
			{
				this.UpdateLoginScreensLayout();
				if (this.CurrentPage == this._loginScreensPage)
				{
					this.UpdatePageHostLayout();
				}
			};

			this._loginScreensPanel.ResumeLayout(true);
		}

		private NumericUpDown CreateLoginLocationEdit(string name, int value, bool horizontal)
		{
			NumericUpDown edit = new NumericUpDown
			{
				Name = name,
				Minimum = LoginLocationMinimum,
				Maximum = LoginLocationMaximum,
				Increment = 5,
				Value = value,
				Width = this.LogicalToDeviceUnits(64),
				Margin = new Padding(0, 0, 2, 0)
			};
			edit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				this.EditLoginThumbnailCoordinate(horizontal, (int)edit.Value);
			};
			return edit;
		}

		private void RegisterLoginScreensPage()
		{
			this._loginScreensPage ??= new UserControl { Name = "LoginScreensTabPage" };
			this.RegisterPage(this._loginScreensPage, "LoginScreensTabPage", "Login screens");
		}

		public void UpdateLoginScreensAdvancedOptions()
		{
			if (!this.IsPageBuilt("LoginScreensTabPage"))
			{
				return;
			}

			if (this.LoginLocationGroupBox != null)
			{
				this.LoginLocationGroupBox.Visible = this.ShowAdvancedOptions;
			}

			this.UpdateLoginScreensLayout();
		}

		public void UpdateLoginScreensLayout()
		{
			if (this._updatingLoginScreensLayout || !this.IsPageBuilt("LoginScreensTabPage") || this._loginScreensPage == null || this._loginScreensColumnsPanel == null)
			{
				return;
			}

			this._updatingLoginScreensLayout = true;
			try
			{
				int totalW = Math.Max(this.LogicalToDeviceUnits(495), this._loginScreensPanel.ClientSize.Width);
				int colGap = this.LogicalToDeviceUnits(4);
				int colW = Math.Max(this.LogicalToDeviceUnits(240), (totalW - colGap) / 2);
				int groupW = colW - this.LogicalToDeviceUnits(4);

				this.LoginLocationGroupBox.Visible = this.ShowAdvancedOptions;
				foreach (GroupBox group in new[] { this.LoginPreviewsGroupBox, this.LoginLauncherGroupBox, this.LoginNamesGroupBox, this.LoginLocationGroupBox })
				{
					group.Width = groupW;
				}

				// Check boxes and hints wrap inside the group instead of widening it: the group's border and padding, and the margins
				// of the boxes, come on top of their width, so the boxes give up that room (else a group grows past its column's width)
				int contentW = groupW - this.LogicalToDeviceUnits(24);
				this.UpdateMultilineCheckBox(this.ExcludeLoginScreensTogetherCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.HideLoginClientThumbnailCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.KeepCharacterAfterLogOffCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.TellLoginScreensApartCheckBox, contentW);
				this.UpdateMultilineCheckBox(this.LookUpCharacterNamesCheckBox, contentW);
				int hintW = contentW - this.LogicalToDeviceUnits(16);
				this.UpdateHintLabel(this.TellLoginScreensApartHintLabel, hintW);
				this.UpdateHintLabel(this.LookUpCharacterNamesHintLabel, hintW);

				PerformRecursiveLayout(this._loginScreensColumnsPanel);
				this._loginScreensPanel.PerformLayout();

				int borderHeight = Math.Max(2, this._loginScreensPanel.Height - this._loginScreensPanel.ClientSize.Height);
				int frameAndPaddingH = this._loginScreensPage.Padding.Vertical + borderHeight;
				int innerPad = this.LogicalToDeviceUnits(16);
				int requiredPageHeight = this._loginScreensColumnsPanel.Bottom + innerPad + frameAndPaddingH;

				Size newMinSize = new Size(
					this.LogicalToDeviceUnits(495),
					Math.Max(this.LogicalToDeviceUnits(345), requiredPageHeight));
				if (this._loginScreensPage.MinimumSize != newMinSize)
				{
					this._loginScreensPage.MinimumSize = newMinSize;
				}
			}
			finally
			{
				this._updatingLoginScreensLayout = false;
			}
		}
	}
}
