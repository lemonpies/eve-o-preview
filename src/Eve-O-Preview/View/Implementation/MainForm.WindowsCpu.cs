using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Windows and CPU" page, part 1: the Windows group (caption bar and window animation, moved from Start)
	// and the Advanced group "Compatibility and timing"
	public partial class MainForm
	{
		private const string WindowsCpuKeyPrefix = ".ContentTabControl.WindowsCpuTabPage.";

		private UserControl _windowsCpuPage;
		private Panel _windowsCpuPanel;
		private FlowLayoutPanel _windowsCpuTopPanel;
		private TableLayoutPanel _windowsCpuColumnsPanel;
		private ToolTip _windowsCpuToolTip;
		private bool _updatingWindowsCpuLayout;

		private readonly RadioButton[] _captionBarRadios = new RadioButton[3];
		private readonly RadioButton[] _animationStyleRadios = new RadioButton[3];

		public UserControl WindowsCpuTabPage => this._windowsCpuPage;
		public Label WindowsCpuIntroLabel { get; private set; }
		public GroupBox WindowsStyleGroupBox { get; private set; }
		public GroupBox CompatibilityGroupBox { get; private set; }

		public Label CaptionBarStyleLabel { get; private set; }
		public FlowLayoutPanel CaptionBarStylePanel { get; private set; }
		public Label AnimationStyleLabel { get; private set; }
		public FlowLayoutPanel AnimationStylePanel { get; private set; }

		public Label ThumbnailRefreshPeriodLabel { get; private set; }
		public NumericUpDown ThumbnailRefreshPeriodNumericEdit { get; private set; }
		public Label ThumbnailResizeTimeoutPeriodLabel { get; private set; }
		public NumericUpDown ThumbnailResizeTimeoutPeriodNumericEdit { get; private set; }
		public CheckBox EnableWineCompatibilityModeCheckBox { get; private set; }
		public Label CompatibilityRestartHintLabel { get; private set; }

		public Action<int> ThumbnailRefreshPeriodChanged { get; set; }
		public Action<int> ThumbnailResizeTimeoutPeriodChanged { get; set; }
		public Action<bool> EnableWineCompatibilityModeChanged { get; set; }

		public ViewCaptionBarStyle CaptionOnClientsStyle
		{
			get => MainForm.GetCheckedStyle(this._captionBarRadios, ViewCaptionBarStyle.DoNothing);
			set => MainForm.SetCheckedStyle(this._captionBarRadios, (int)value);
		}

		public ViewAnimationStyle WindowsAnimationStyle
		{
			get => MainForm.GetCheckedStyle(this._animationStyleRadios, ViewAnimationStyle.OriginalAnimation);
			set
			{
				// Also set by the presenter while saving (the default style can switch itself), so no change event
				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				MainForm.SetCheckedStyle(this._animationStyleRadios, (int)value);
				this._suppressEvents = suppress;
			}
		}

		public int ThumbnailRefreshPeriod
		{
			get => (int)this.ThumbnailRefreshPeriodNumericEdit.Value;
			set => this.ThumbnailRefreshPeriodNumericEdit.Value = Math.Clamp(value, (int)this.ThumbnailRefreshPeriodNumericEdit.Minimum, (int)this.ThumbnailRefreshPeriodNumericEdit.Maximum);
		}

		public int ThumbnailResizeTimeoutPeriod
		{
			get => (int)this.ThumbnailResizeTimeoutPeriodNumericEdit.Value;
			set => this.ThumbnailResizeTimeoutPeriodNumericEdit.Value = Math.Clamp(value, (int)this.ThumbnailResizeTimeoutPeriodNumericEdit.Minimum, (int)this.ThumbnailResizeTimeoutPeriodNumericEdit.Maximum);
		}

		public bool EnableWineCompatibilityMode
		{
			get => this.EnableWineCompatibilityModeCheckBox.Checked;
			set => this.EnableWineCompatibilityModeCheckBox.Checked = value;
		}

		private static T GetCheckedStyle<T>(RadioButton[] radios, T fallback) where T : struct, Enum
		{
			for (int i = 0; i < radios.Length; i++)
			{
				if (radios[i] != null && radios[i].Checked)
				{
					return (T)Enum.ToObject(typeof(T), i);
				}
			}

			return fallback;
		}

		private static void SetCheckedStyle(RadioButton[] radios, int index)
		{
			if (index >= 0 && index < radios.Length && radios[index] != null)
			{
				radios[index].Checked = true;
			}
		}

		private string WindowsCpuText(string keySuffix, string fallback)
		{
			return LocalizationExtensions.GetString($"{this.Name}{WindowsCpuKeyPrefix}{keySuffix}", fallback);
		}

		private FlowLayoutPanel CreateRow()
		{
			return new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
		}

		private FlowLayoutPanel CreateRadioGroup(string panelName, RadioButton[] radios, string[] radioNames, string[] radioKeys, string[] radioTexts)
		{
			FlowLayoutPanel panel = new FlowLayoutPanel
			{
				Name = panelName,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};

			for (int i = 0; i < radios.Length; i++)
			{
				SegmentPosition pos = (radios.Length == 1) ? SegmentPosition.Single
					: (i == 0) ? SegmentPosition.First
					: (i == radios.Length - 1) ? SegmentPosition.Last
					: SegmentPosition.Middle;

				SegmentedButton radio = new SegmentedButton
				{
					Name = radioNames[i],
					Text = this.WindowsCpuText(radioKeys[i], radioTexts[i]),
					Position = pos,
					Margin = new Padding(0)
				};
				radio.AdjustSize();
				radio.CheckedChanged += (s, e) =>
				{
					// Choosing one option unchecks the previous one too: only the newly checked radio is an edit
					if (((RadioButton)s).Checked)
					{
						this.OptionChanged_Handler(s, e);
					}
				};
				radios[i] = radio;
				panel.Controls.Add(radio);
			}

			return panel;
		}

		private NumericUpDown CreateNumericEdit(string name, int minimum, int maximum, int value, Action<int> raiseChanged)
		{
			NumericUpDown edit = new NumericUpDown
			{
				Name = name,
				Minimum = minimum,
				Maximum = maximum,
				Increment = 10,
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
				raiseChanged((int)edit.Value);
			};
			return edit;
		}

		private void InitWindowsCpuPage()
		{
			this._windowsCpuPage = new UserControl
			{
				Name = "WindowsCpuTabPage",
				Text = "Windows and CPU",
				AutoScaleMode = AutoScaleMode.Dpi,
				AutoScaleDimensions = new SizeF(96F, 96F),
				AutoScroll = false,
				Margin = new Padding(0),
				Padding = new Padding(4),
				MinimumSize = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345)),
				Size = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345))
			};

			this._windowsCpuPanel = new Panel
			{
				Name = "WindowsCpuSettingsPanel",
				Dock = DockStyle.Fill,
				BorderStyle = BorderStyle.None,
				AutoScroll = false
			};
			this._windowsCpuPage.Controls.Add(this._windowsCpuPanel);
			this._windowsCpuPanel.SuspendLayout();

			// --- Top panel: the intro line under the page title ---
			this._windowsCpuTopPanel = new FlowLayoutPanel
			{
				Name = "WindowsCpuTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};
			this.WindowsCpuIntroLabel = new Label
			{
				Name = "WindowsCpuIntroLabel",
				Text = this.WindowsCpuText("IntroLabel", "Configure how EVE windows are handled: caption bars, minimize animation, compatibility and timing."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._windowsCpuTopPanel.Controls.Add(this.WindowsCpuIntroLabel);

			// --- Columns panel (left and right) ---
			this._windowsCpuColumnsPanel = new TableLayoutPanel
			{
				Name = "WindowsCpuColumnsPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._windowsCpuColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._windowsCpuColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._windowsCpuColumnsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			FlowLayoutPanel leftFlow = this.CreateColumnFlow("WindowsCpuLeftFlowPanel");
			FlowLayoutPanel rightFlow = this.CreateColumnFlow("WindowsCpuRightFlowPanel");

			// Group "Windows" (visible): both settings have three choices, in one rule 11 grid spanning the full width
			this.WindowsStyleGroupBox = new GroupBox
			{
				Name = "WindowsStyleGroupBox",
				Text = this.WindowsCpuText("WindowsStyleGroupBox", "Windows"),
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};
			FlowLayoutPanel windowsFlow = this.CreateGroupFlow();

			this.CaptionBarStyleLabel = new Label
			{
				Name = "captionBarStyleLabel",
				Text = this.WindowsCpuText("captionBarStyleLabel", "Captionbar Style"),
				AutoSize = true,
				Margin = new Padding(0, 5, 6, 2)
			};
			this.CaptionBarStylePanel = this.CreateRadioGroup(
				"CaptionBarStylePanel",
				this._captionBarRadios,
				new[] { "CaptionBarDoNothingRadioButton", "CaptionBarForceCaptionRadioButton", "CaptionBarForceNoCaptionRadioButton" },
				new[] { "CaptionBarDoNothingRadioButton", "CaptionBarForceCaptionRadioButton", "CaptionBarForceNoCaptionRadioButton" },
				new[] { "Do nothing", "Force caption bar", "Force no caption bar" });
			this._captionBarRadios[(int)ViewCaptionBarStyle.DoNothing].Checked = true;

			this.AnimationStyleLabel = new Label
			{
				Name = "animationStyleLabel",
				Text = this.WindowsCpuText("animationStyleLabel", "Animation Style"),
				AutoSize = true,
				Margin = new Padding(0, 5, 6, 2)
			};
			this.AnimationStylePanel = this.CreateRadioGroup(
				"AnimationStylePanel",
				this._animationStyleRadios,
				new[] { "AnimationOriginalRadioButton", "AnimationNoGlobalRadioButton", "AnimationNoEveRadioButton" },
				new[] { "AnimationOriginalRadioButton", "AnimationNoGlobalRadioButton", "AnimationNoEveRadioButton" },
				new[] { "Original animation", "No animation (system-wide)", "No animation (client windows only)" });
			this._animationStyleRadios[(int)ViewAnimationStyle.NoAnimationGlobal].Checked = true;

			TableLayoutPanel windowsGrid = SegmentedChoiceControl.BuildRule11Grid(new System.Collections.Generic.List<(Label, FlowLayoutPanel, RadioButton[])>
			{
				(this.CaptionBarStyleLabel, this.CaptionBarStylePanel, this._captionBarRadios),
				(this.AnimationStyleLabel, this.AnimationStylePanel, this._animationStyleRadios)
			}, this.LogicalToDeviceUnits(Ui.RowGap));

			windowsFlow.Controls.Add(windowsGrid);
			this.WindowsStyleGroupBox.Controls.Add(windowsFlow);

			// Advanced group "Compatibility and timing"
			this.CompatibilityGroupBox = this.CreateGroupBox("CompatibilityGroupBox", "CompatibilityGroupBox", "Compatibility and timing", new Padding(2, 0, 2, 0));
			FlowLayoutPanel compatFlow = this.CreateGroupFlow();

			this.ThumbnailRefreshPeriodLabel = new Label
			{
				Name = "ThumbnailRefreshPeriodLabel",
				Text = this.WindowsCpuText("ThumbnailRefreshPeriodLabel", "Refresh period (ms):"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.ThumbnailRefreshPeriodNumericEdit = this.CreateNumericEdit(
				"ThumbnailRefreshPeriodNumericEdit",
				ThumbnailLimits.RefreshPeriodMin,
				ThumbnailLimits.RefreshPeriodMax,
				ThumbnailLimits.RefreshPeriodDefault,
				value => this.ThumbnailRefreshPeriodChanged?.Invoke(value));
			FlowLayoutPanel refreshRow = this.CreateRow();
			refreshRow.Controls.Add(this.ThumbnailRefreshPeriodLabel);
			refreshRow.Controls.Add(this.ThumbnailRefreshPeriodNumericEdit);

			this.ThumbnailResizeTimeoutPeriodLabel = new Label
			{
				Name = "ThumbnailResizeTimeoutPeriodLabel",
				Text = this.WindowsCpuText("ThumbnailResizeTimeoutPeriodLabel", "Resize timeout (ms):"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.ThumbnailResizeTimeoutPeriodNumericEdit = this.CreateNumericEdit(
				"ThumbnailResizeTimeoutPeriodNumericEdit",
				ThumbnailLimits.ResizeTimeoutPeriodMin,
				ThumbnailLimits.ResizeTimeoutPeriodMax,
				ThumbnailLimits.ResizeTimeoutPeriodDefault,
				value => this.ThumbnailResizeTimeoutPeriodChanged?.Invoke(value));
			FlowLayoutPanel resizeRow = this.CreateRow();
			resizeRow.Controls.Add(this.ThumbnailResizeTimeoutPeriodLabel);
			resizeRow.Controls.Add(this.ThumbnailResizeTimeoutPeriodNumericEdit);

			this.EnableWineCompatibilityModeCheckBox = new CheckBox
			{
				Name = "EnableWineCompatibilityModeCheckBox",
				Text = this.WindowsCpuText("EnableWineCompatibilityModeCheckBox", "Wine compatibility mode"),
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.EnableWineCompatibilityModeCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				this.EnableWineCompatibilityModeChanged?.Invoke(this.EnableWineCompatibilityModeCheckBox.Checked);
			};

			this.CompatibilityRestartHintLabel = new Label
			{
				Name = "CompatibilityRestartHintLabel",
				Text = this.WindowsCpuText("CompatibilityRestartHintLabel", "Restart EVE-O after changing the refresh period or the Wine compatibility mode."),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 4, 2, 1)
			};

			compatFlow.Controls.Add(refreshRow);
			compatFlow.Controls.Add(resizeRow);
			compatFlow.Controls.Add(this.EnableWineCompatibilityModeCheckBox);
			compatFlow.Controls.Add(this.CompatibilityRestartHintLabel);
			this.CompatibilityGroupBox.Controls.Add(compatFlow);
			leftFlow.Controls.Add(this.CompatibilityGroupBox);
			this.BuildPriorityCpuGroup(rightFlow);

			this._windowsCpuColumnsPanel.Controls.Add(leftFlow, 0, 0);
			this._windowsCpuColumnsPanel.Controls.Add(rightFlow, 1, 0);
			this._windowsCpuColumnsPanel.Padding = new Padding(0, this.LogicalToDeviceUnits(Ui.GroupGap), 0, 0);

			this._windowsCpuPanel.Controls.Add(this._windowsCpuColumnsPanel);
			this._windowsCpuPanel.Controls.Add(this.WindowsStyleGroupBox);
			this._windowsCpuPanel.Controls.Add(this._windowsCpuTopPanel);
			// Top panel docks first (SendToBack), then full-width Windows group, then columns panel below it
			this._windowsCpuTopPanel.SendToBack();
			this.WindowsStyleGroupBox.BringToFront();
			this._windowsCpuColumnsPanel.BringToFront();

			this.InitWindowsCpuToolTips();
			this.CompatibilityGroupBox.Visible = false;

			this._windowsCpuPage.Resize += (s, e) => this.UpdateWindowsCpuLayout();
			this._windowsCpuPanel.Resize += (s, e) => this.UpdateWindowsCpuLayout();
			this._windowsCpuPanel.Layout += (s, e) =>
			{
				this.UpdateWindowsCpuLayout();
				if (this.CurrentPage == this._windowsCpuPage)
				{
					this.UpdatePageHostLayout();
				}
			};

			this._windowsCpuPanel.ResumeLayout(true);
		}

		private FlowLayoutPanel CreateColumnFlow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		private FlowLayoutPanel CreateGroupFlow()
		{
			return new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		private GroupBox CreateGroupBox(string name, string keySuffix, string defaultTitle, Padding margin)
		{
			return new GroupBox
			{
				Name = name,
				Text = this.WindowsCpuText(keySuffix, defaultTitle),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = margin
			};
		}

		private void InitWindowsCpuToolTips()
		{
			// Also called when the language changes; nothing to do before the page is built
			if (this.CaptionBarStylePanel == null)
			{
				return;
			}

			this._windowsCpuToolTip ??= new ToolTip();

			this._windowsCpuToolTip.SetToolTip(this.CaptionBarStylePanel, this.WindowsCpuText(
				"CaptionBarStylePanel.ToolTip",
				"What EVE-O does with the title bar of the EVE client windows. Default: Do nothing"));
			this._windowsCpuToolTip.SetToolTip(this.AnimationStylePanel, this.WindowsCpuText(
				"AnimationStylePanel.ToolTip",
				"Minimize and restore animation of the client windows. Default: No animation (system-wide)"));
			this._windowsCpuToolTip.SetToolTip(this.ThumbnailRefreshPeriodNumericEdit, this.WindowsCpuText(
				"ThumbnailRefreshPeriodNumericEdit.ToolTip",
				"How often the previews are refreshed, in milliseconds. Default: 500"));
			this._windowsCpuToolTip.SetToolTip(this.ThumbnailResizeTimeoutPeriodNumericEdit, this.WindowsCpuText(
				"ThumbnailResizeTimeoutPeriodNumericEdit.ToolTip",
				"Resize events are ignored for this many milliseconds after a size change. Default: 500"));
			this._windowsCpuToolTip.SetToolTip(this.EnableWineCompatibilityModeCheckBox, this.WindowsCpuText(
				"EnableWineCompatibilityModeCheckBox.ToolTip",
				"Draw the previews from copies of the client pictures instead of live thumbnails. Default: Off (On in the Linux build)"));
			this.SetPriorityCpuToolTips();
		}

		private void RegisterWindowsCpuPage()
		{
			this._windowsCpuPage ??= new UserControl { Name = "WindowsCpuTabPage" };
			this.RegisterPage(this._windowsCpuPage, "WindowsCpuTabPage", "Windows and CPU");
		}

		public void UpdateWindowsCpuAdvancedOptions()
		{
			if (!this.IsPageBuilt("WindowsCpuTabPage"))
			{
				return;
			}

			if (this.CompatibilityGroupBox != null)
			{
				this.CompatibilityGroupBox.Visible = this.ShowAdvancedOptions;
			}

			this.UpdateWindowsCpuLayout();
		}

		public void UpdateWindowsCpuLayout()
		{
			if (this._updatingWindowsCpuLayout || !this.IsPageBuilt("WindowsCpuTabPage") || this._windowsCpuPage == null || this._windowsCpuColumnsPanel == null)
			{
				return;
			}

			this._updatingWindowsCpuLayout = true;
			try
			{
				int totalW = Math.Max(this.LogicalToDeviceUnits(495), this._windowsCpuPanel.ClientSize.Width);
				int colGap = this.LogicalToDeviceUnits(4);
				int colW = Math.Max(this.LogicalToDeviceUnits(240), (totalW - colGap) / 2);
				int groupW = colW - this.LogicalToDeviceUnits(4);

				this.CompatibilityGroupBox.Width = groupW;
				this.UpdatePriorityCpuLayout(groupW);
				this.CompatibilityGroupBox.Visible = this.ShowAdvancedOptions;

				// The hint wraps inside the group instead of widening it
				this.CompatibilityRestartHintLabel.MaximumSize = new Size(Math.Max(1, groupW - this.LogicalToDeviceUnits(24)), 0);

				PerformRecursiveLayout(this._windowsCpuColumnsPanel);
				this._windowsCpuPanel.PerformLayout();

				int borderHeight = Math.Max(2, this._windowsCpuPanel.Height - this._windowsCpuPanel.ClientSize.Height);
				int frameAndPaddingH = this._windowsCpuPage.Padding.Vertical + borderHeight;
				int innerPad = this.LogicalToDeviceUnits(Ui.PagePadding);
				int requiredPageHeight = !this.ShowAdvancedOptions
					? this.LogicalToDeviceUnits(345)
					: (this._windowsCpuColumnsPanel.Bottom + innerPad + frameAndPaddingH);

				Size newMinSize = new Size(
					this.LogicalToDeviceUnits(495),
					Math.Max(this.LogicalToDeviceUnits(345), requiredPageHeight));
				if (this._windowsCpuPage.MinimumSize != newMinSize)
				{
					this._windowsCpuPage.MinimumSize = newMinSize;
				}
			}
			finally
			{
				this._updatingWindowsCpuLayout = false;
			}
		}
	}
}
