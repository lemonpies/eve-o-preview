using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "General" page, part 2: the card "EVE windows" (caption bar style and window animation style, moved from Windows and CPU)
	// and the Advanced card "Compatibility and timing" (refresh period, resize timeout, Wine mode)
	public partial class MainForm
	{
		private readonly RadioButton[] _captionBarRadios = new RadioButton[3];
		private readonly RadioButton[] _animationStyleRadios = new RadioButton[3];

		public GroupBox WindowsStyleGroupBox { get; private set; }
		public GroupBox CompatibilityGroupBox { get; private set; }

		public Label CaptionBarStyleLabel { get; private set; }
		public FlowLayoutPanel CaptionBarStylePanel { get; private set; }
		public Label AnimationStyleLabel { get; private set; }
		public FlowLayoutPanel AnimationStylePanel { get; private set; }
		public Label AnimationStyleAutoSwitchHintLabel { get; private set; }

		private bool _animationStyleAutoSwitchHintVisible;

		public bool AnimationStyleAutoSwitchHintVisible
		{
			get => this._animationStyleAutoSwitchHintVisible;
			set
			{
				this._animationStyleAutoSwitchHintVisible = value;
				if (this.AnimationStyleAutoSwitchHintLabel != null)
				{
					this.AnimationStyleAutoSwitchHintLabel.Visible = value;
				}
			}
		}

		public Label ThumbnailRefreshPeriodLabel { get; private set; }
		public NumericUpDown ThumbnailRefreshPeriodNumericEdit { get; private set; }
		public Label ThumbnailResizeTimeoutPeriodLabel { get; private set; }
		public NumericUpDown ThumbnailResizeTimeoutPeriodNumericEdit { get; private set; }
		public CheckBox EnableWineCompatibilityModeCheckBox { get; private set; }
		public Label CompatibilityRestartHintLabel { get; private set; }
#if !LINUX
		public Label CompatibilityWindowsNoticeLabel { get; private set; }
#endif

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

		private FlowLayoutPanel CreateRadioGroup(string panelName, RadioButton[] radios, string[] radioNames, string[] radioTexts)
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
					Text = this.ProfileGeneralText(radioNames[i], radioTexts[i]),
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

		// The full-width card: both settings have three choices, in one rule 11 grid
		private void BuildEveWindowsCard()
		{
			this.WindowsStyleGroupBox = new GroupBox
			{
				Name = "WindowsStyleGroupBox",
				Text = this.ProfileGeneralText("WindowsStyleGroupBox", "EVE windows"),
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
				Text = this.ProfileGeneralText("captionBarStyleLabel", "Caption bar style:"),
				AutoSize = true,
				Margin = new Padding(0, 5, 6, 2)
			};
			this.CaptionBarStylePanel = this.CreateRadioGroup(
				"CaptionBarStylePanel",
				this._captionBarRadios,
				CaptionBarChoiceNames,
				CaptionBarChoiceEnglish);
			this._captionBarRadios[(int)ViewCaptionBarStyle.DoNothing].Checked = true;

			this.AnimationStyleLabel = new Label
			{
				Name = "animationStyleLabel",
				Text = this.ProfileGeneralText("animationStyleLabel", "Animation style:"),
				AutoSize = true,
				Margin = new Padding(0, 5, 6, 2)
			};
			this.AnimationStylePanel = this.CreateRadioGroup(
				"AnimationStylePanel",
				this._animationStyleRadios,
				AnimationChoiceNames,
				AnimationChoiceEnglish);
			this._animationStyleRadios[(int)ViewAnimationStyle.NoAnimationGlobal].Checked = true;

			this._windowsChoiceGrid = SegmentedChoiceControl.BuildRule11Grid(new List<(Label, FlowLayoutPanel, RadioButton[])>
			{
				(this.CaptionBarStyleLabel, this.CaptionBarStylePanel, this._captionBarRadios),
				(this.AnimationStyleLabel, this.AnimationStylePanel, this._animationStyleRadios)
			}, this.LogicalToDeviceUnits(Ui.RowGap));

			this.AnimationStyleAutoSwitchHintLabel = new Label
			{
				Name = "AnimationStyleAutoSwitchHintLabel",
				Text = this.ProfileGeneralText(
					"AnimationStyleAutoSwitchHintLabel",
					"Chosen for you while Minimize inactive EVE clients is on; pick a style to keep it."),
				Font = MainForm.HintFont,
				ForeColor = Ui.CurrentPalette.MutedText,
				AutoSize = true,
				Visible = false,
				Margin = new Padding(2, 2, 0, 2)
			};
			// the rows of every card start 2 px in from its flow (the margin of its check boxes and buttons); the grid does too
			this._windowsChoiceGrid.Margin = new Padding(2, this._windowsChoiceGrid.Margin.Top, 0, this._windowsChoiceGrid.Margin.Bottom);

			windowsFlow.Controls.Add(this._windowsChoiceGrid);
			windowsFlow.Controls.Add(this.AnimationStyleAutoSwitchHintLabel);
			// "Login screens…": the previews of the EVE login screens, the launcher's log and the names lookup, in a window of their own
			this._loginScreensWindowButton = this.NewGeneralWindowButton("LoginScreensWindowButton", "Login screens…", () => this.ShowLoginScreensWindow());
			windowsFlow.Controls.Add(this._loginScreensWindowButton);
			this.WindowsStyleGroupBox.Controls.Add(windowsFlow);
		}

		// The Advanced card "Compatibility and timing"
		private void BuildCompatibilityCard(FlowLayoutPanel column)
		{
			this.CompatibilityGroupBox = this.CreateGroupBox("CompatibilityGroupBox", "Compatibility and timing", new Padding(2, 0, 2, 0));
			FlowLayoutPanel compatFlow = this.CreateGroupFlow();

			this.ThumbnailRefreshPeriodLabel = new Label
			{
				Name = "ThumbnailRefreshPeriodLabel",
				Text = this.ProfileGeneralText("ThumbnailRefreshPeriodLabel", "Refresh period (ms):"),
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
				Text = this.ProfileGeneralText("ThumbnailResizeTimeoutPeriodLabel", "Resize timeout (ms):"),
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

			this.EnableWineCompatibilityModeCheckBox = this.CreateGeneralCheckBox(
				"EnableWineCompatibilityModeCheckBox",
				"Wine compatibility mode",
				value => this.EnableWineCompatibilityModeChanged?.Invoke(value));
#if !LINUX
			// The Windows build never reads the setting (WindowManager and ThumbnailViewFactory read it under #if LINUX), so the box
			// is shown, with the saved value, but can't be changed: the value stays in the profile for the Linux build
			this.EnableWineCompatibilityModeCheckBox.Enabled = false;
#endif

			this.CompatibilityRestartHintLabel = new Label
			{
				Name = "CompatibilityRestartHintLabel",
				Text = this.ProfileGeneralText("CompatibilityRestartHintLabel", "Restart EVE-O after changing the refresh period or the Wine compatibility mode."),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 4, 2, 1)
			};
#if !LINUX
			// A greyed-out box shows no tooltip, so the reason is a visible line of its own (ApplyLocalization sets a control's text
			// by its name, so the existing hint can't carry a second text)
			this.CompatibilityWindowsNoticeLabel = new Label
			{
				Name = "CompatibilityWindowsNoticeLabel",
				Text = this.ProfileGeneralText("CompatibilityWindowsNoticeLabel", "The Windows build ignores the Wine compatibility mode: it works only in the Linux build under Wine."),
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(210), 0),
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 4, 2, 1)
			};
#endif

			compatFlow.Controls.Add(refreshRow);
			compatFlow.Controls.Add(resizeRow);
			compatFlow.Controls.Add(this.EnableWineCompatibilityModeCheckBox);
#if !LINUX
			compatFlow.Controls.Add(this.CompatibilityWindowsNoticeLabel);
#endif
			compatFlow.Controls.Add(this.CompatibilityRestartHintLabel);
			this.CompatibilityGroupBox.Controls.Add(compatFlow);
			column.Controls.Add(this.CompatibilityGroupBox);
		}

		private void SetEveWindowsToolTips()
		{
			this._profileGeneralToolTip.SetToolTip(this.CaptionBarStylePanel, this.ProfileGeneralText(
				"CaptionBarStylePanel.ToolTip",
				"What EVE-O does with the title bar of the EVE client windows. Default: Windows default"));
			this._profileGeneralToolTip.SetToolTip(this.AnimationStylePanel, this.ProfileGeneralText(
				"AnimationStylePanel.ToolTip",
				"Minimize and restore animation of the client windows. Default: No animation (all windows)"));
		}

		private void SetCompatibilityToolTips()
		{
			this._profileGeneralToolTip.SetToolTip(this.ThumbnailRefreshPeriodNumericEdit, this.ProfileGeneralText(
				"ThumbnailRefreshPeriodNumericEdit.ToolTip",
				"How often the previews are refreshed, in milliseconds. Default: 500"));
			this._profileGeneralToolTip.SetToolTip(this.ThumbnailResizeTimeoutPeriodNumericEdit, this.ProfileGeneralText(
				"ThumbnailResizeTimeoutPeriodNumericEdit.ToolTip",
				"Resize events are ignored for this many milliseconds after a size change. Default: 500"));
			this._profileGeneralToolTip.SetToolTip(this.EnableWineCompatibilityModeCheckBox, this.ProfileGeneralText(
				"EnableWineCompatibilityModeCheckBox.ToolTip",
				"Linux build only (EVE under Wine): draws the previews from copies of the client pictures instead of live previews. The Windows build ignores this setting, so the box is greyed out there: it has an effect only in the Linux build under Wine. Default: Off (On in the Linux build)"));
		}
	}
}
