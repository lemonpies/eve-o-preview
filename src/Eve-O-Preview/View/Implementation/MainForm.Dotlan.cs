using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	// the Dotlan button as the settings window shows it. The Intel page's card "Dotlan button", under the intel button's, holds the on/off
	// box, the page box, the two action boxes and the two key boxes, a line that says what a press opens and what it needs, and a button
	// that puts the window back where a button never placed goes. The button's window is a second IntelButtonForm with its own face, made
	// the first time it is shown and kept until EVE-O closes; the presenter shows it only once EVE-O's message loop runs
	// (MainFormPresenter.Dotlan.cs)
	public partial class MainForm
	{
		// The English name of each page, in the order of the box (DotlanTargets.Pages); the key is DotlanPageCombo.<the page's name>
		private static readonly Dictionary<DotlanPage, string> DotlanPageWords = new Dictionary<DotlanPage, string>
		{
			[DotlanPage.System] = "System page",
			[DotlanPage.RegionMap] = "Region map",
			[DotlanPage.Jumps] = "Map: jumps",
			[DotlanPage.ShipKills] = "Map: ship kills",
			[DotlanPage.PodKills] = "Map: pod kills",
			[DotlanPage.NpcKills] = "Map: NPC kills",
			[DotlanPage.NpcDelta] = "Map: NPC kill delta"
		};

		// The English name of each action, in the order of both action boxes; the key is DotlanActionCombo.<the action's name>
		private static readonly Dictionary<DotlanAction, string> DotlanActionWords = new Dictionary<DotlanAction, string>
		{
			[DotlanAction.FrontSystem] = "Current system",
			[DotlanAction.Clipboard] = "Clipboard system"
		};

		private bool _dotlanButtonEnabled;
		private bool _dotlanButtonHidden;
		private DotlanPage _dotlanButtonPage;
		private DotlanAction _dotlanMainAction;
		private DotlanAction _dotlanSideAction = DotlanAction.Clipboard;
		private Keys _dotlanSystemHotkey;
		private Keys _dotlanClipboardHotkey;
		private IntelButtonForm _dotlanButtonWindow;
		private FlowLayoutPanel _dotlanPageRow;
		// The rows under the page's, each a label and a box, fitted with it (FitDotlanPageRow)
		private readonly List<FlowLayoutPanel> _dotlanActionRows = new List<FlowLayoutPanel>();

		public GroupBox DotlanGroupBox { get; private set; }
		public CheckBox DotlanButtonCheckBox { get; private set; }
		public CheckBox DotlanButtonHideCheckBox { get; private set; }
		public Label DotlanPageLabel { get; private set; }
		public ComboBox DotlanPageCombo { get; private set; }
		public Label DotlanMainActionLabel { get; private set; }
		public ComboBox DotlanMainActionCombo { get; private set; }
		public Label DotlanSideActionLabel { get; private set; }
		public ComboBox DotlanSideActionCombo { get; private set; }
		public Label DotlanSystemHotkeyLabel { get; private set; }
		public HotkeyInputControl DotlanSystemHotkeyControl { get; private set; }
		public Label DotlanClipboardHotkeyLabel { get; private set; }
		public HotkeyInputControl DotlanClipboardHotkeyControl { get; private set; }
		public Label DotlanButtonHintLabel { get; private set; }
		public Button DotlanButtonResetButton { get; private set; }

		public Action<bool> DotlanButtonEnabledChanged { get; set; }
		public Action<bool> DotlanButtonHiddenChanged { get; set; }
		public Action<DotlanPage> DotlanButtonPageChanged { get; set; }
		public Action DotlanButtonPositionResetRequested { get; set; }
		public Action DotlanButtonPressed { get; set; }
		public Action<Point> DotlanButtonMoved { get; set; }
		public Action<DotlanAction> DotlanMainActionChanged { get; set; }
		public Action<DotlanAction> DotlanSideActionChanged { get; set; }
		public Action<Keys> DotlanSystemHotkeyChanged { get; set; }
		public Action<Keys> DotlanClipboardHotkeyChanged { get; set; }

		// The button's window, or null while it was never shown
		internal IntelButtonForm DotlanButtonWindow => this._dotlanButtonWindow;

		// A choice of the page box: the page, shown as the locale's words for it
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

		// A choice of an action box: the action, shown as the locale's words for it
		internal sealed class DotlanActionChoice
		{
			public DotlanActionChoice(DotlanAction action, string text)
			{
				this.Action = action;
				this.Text = text;
			}

			public DotlanAction Action { get; }

			public string Text { get; }

			public override string ToString() => this.Text;
		}

		public DotlanAction DotlanMainAction
		{
			get => this._dotlanMainAction;
			set
			{
				this._dotlanMainAction = value;
				this.SelectDotlanActionChoice(this.DotlanMainActionCombo, value);
			}
		}

		public DotlanAction DotlanSideAction
		{
			get => this._dotlanSideAction;
			set
			{
				this._dotlanSideAction = value;
				this.SelectDotlanActionChoice(this.DotlanSideActionCombo, value);
			}
		}

		public Keys DotlanSystemHotkey
		{
			get => this._dotlanSystemHotkey;
			set
			{
				this._dotlanSystemHotkey = value;
				this.DotlanSystemHotkeyControl?.SetHotkeySilently(value);
			}
		}

		public Keys DotlanClipboardHotkey
		{
			get => this._dotlanClipboardHotkey;
			set
			{
				this._dotlanClipboardHotkey = value;
				this.DotlanClipboardHotkeyControl?.SetHotkeySilently(value);
			}
		}

		// An action box was changed, or its reset menu put the default back: kept, shown and reported (the presenter saves it and swaps the
		// other box)
		internal void DotlanMainActionEdited(DotlanAction action)
		{
			this.DotlanMainAction = action;
			this.DotlanMainActionChanged?.Invoke(action);
		}

		internal void DotlanSideActionEdited(DotlanAction action)
		{
			this.DotlanSideAction = action;
			this.DotlanSideActionChanged?.Invoke(action);
		}

		// A key box took a key (or was cleared), or its reset menu cleared it: kept, shown and reported (the presenter refuses a key another
		// hotkey has, and pushes the old one back)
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

		// The words of an action in the window's language: both action boxes' choices, and the default the Reset menu names
		internal static string DotlanActionText(DotlanAction action)
		{
			string english = MainForm.DotlanActionWords.TryGetValue(action, out string word) ? word : action.ToString();
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.DotlanActionCombo.{action}", english);
		}

		public bool DotlanButtonEnabled
		{
			get => this._dotlanButtonEnabled;
			set
			{
				this._dotlanButtonEnabled = value;
				if ((this.DotlanButtonCheckBox == null) || (this.DotlanButtonCheckBox.Checked == value))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.DotlanButtonCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public DotlanPage DotlanButtonPage
		{
			get => this._dotlanButtonPage;
			set
			{
				this._dotlanButtonPage = value;
				this.SelectDotlanPageChoice();
			}
		}

		// The card's box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void DotlanButtonEnabledEdited(bool value)
		{
			this.DotlanButtonEnabled = value;
			this.DotlanButtonEnabledChanged?.Invoke(value);
		}

		// The hide box, pushed without an event
		public bool DotlanButtonHidden
		{
			get => this._dotlanButtonHidden;
			set
			{
				this._dotlanButtonHidden = value;
				if ((this.DotlanButtonHideCheckBox == null) || (this.DotlanButtonHideCheckBox.Checked == value))
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.DotlanButtonHideCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// The hide box was ticked, or its reset menu put the default back: kept, shown and reported (the presenter saves it)
		internal void DotlanButtonHiddenEdited(bool value)
		{
			this.DotlanButtonHidden = value;
			this.DotlanButtonHiddenChanged?.Invoke(value);
		}

		// The page box was changed, or its reset menu put the default back
		internal void DotlanButtonPageEdited(DotlanPage page)
		{
			this.DotlanButtonPage = page;
			this.DotlanButtonPageChanged?.Invoke(page);
		}

		// The words of a page in the window's language: the page box's choice, and the default the Reset menu and the tooltip name
		internal static string DotlanPageText(DotlanPage page)
		{
			string english = MainForm.DotlanPageWords.TryGetValue(page, out string word) ? word : page.ToString();
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.{MainForm.IntelPage}.DotlanPageCombo.{page}", english);
		}

		internal static string DotlanButtonText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.DotlanButton.{key}", fallback);
		}

		// The card, built with the Intel page under the intel button's
		private GroupBox BuildDotlanButtonCard()
		{
			this.DotlanGroupBox = new GroupBox
			{
				Name = "DotlanGroupBox",
				Text = MainForm.IntelCardText("DotlanGroupBox", "Dotlan button"),
				Width = Ui.Px(this, 260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.DotlanButtonCheckBox = new CheckBox
			{
				Name = "DotlanButtonCheckBox",
				Text = MainForm.IntelCardText("DotlanButtonCheckBox", "Show the button that opens Dotlan for your system"),
				Checked = this._dotlanButtonEnabled,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.DotlanButtonCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.DotlanButtonEnabledEdited(this.DotlanButtonCheckBox.Checked);
				}
			};

			// the hide box under the on/off box, never greyed out
			this.DotlanButtonHideCheckBox = new CheckBox
			{
				Name = "DotlanButtonHideCheckBox",
				Text = MainForm.IntelCardText("DotlanButtonHideCheckBox", "Hide the button (its hotkeys still work)"),
				Checked = this._dotlanButtonHidden,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.DotlanButtonHideCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.DotlanButtonHiddenEdited(this.DotlanButtonHideCheckBox.Checked);
				}
			};

			// The page: its label and its box on one row, the box under the label where the card's line has no room for both (FitDotlanPageRow)
			FlowLayoutPanel pageRow = new FlowLayoutPanel
			{
				Name = "DotlanPageRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0, 1, 0, 1)
			};
			this.DotlanPageLabel = new Label
			{
				Name = "DotlanPageLabel",
				Text = MainForm.IntelCardText("DotlanPageLabel", "Page:"),
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				Margin = new Padding(2, 5, 4, 1)
			};
			this.DotlanPageCombo = new ComboBox
			{
				Name = "DotlanPageCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Margin = new Padding(0, 1, 2, 1)
			};
			this.FillDotlanPageChoices();
			this.DotlanPageCombo.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressEvents && (this.DotlanPageCombo.SelectedItem is DotlanPageChoice choice))
				{
					this.DotlanButtonPageEdited(choice.Page);
				}
			};
			pageRow.Controls.Add(this.DotlanPageLabel);
			pageRow.Controls.Add(this.DotlanPageCombo);
			this._dotlanPageRow = pageRow;

			// The two actions: a click's and its hotkey's only, each box the other's opposite (the presenter swaps), then the key of each
			// action, in rows like the page's
			this.DotlanMainActionLabel = MainForm.DotlanRowLabel("DotlanMainActionLabel", "Main action (a click):");
			this.DotlanMainActionCombo = this.DotlanActionBox("DotlanMainActionCombo", this.DotlanMainActionEdited);
			this.DotlanSideActionLabel = MainForm.DotlanRowLabel("DotlanSideActionLabel", "Side action (hotkey only):");
			this.DotlanSideActionCombo = this.DotlanActionBox("DotlanSideActionCombo", this.DotlanSideActionEdited);
			this.DotlanSystemHotkeyLabel = MainForm.DotlanRowLabel("DotlanSystemHotkeyLabel", "Current system hotkey:");
			this.DotlanSystemHotkeyControl = this.DotlanKeyBox("DotlanSystemHotkeyControl", this._dotlanSystemHotkey, this.DotlanSystemHotkeyEdited);
			this.DotlanClipboardHotkeyLabel = MainForm.DotlanRowLabel("DotlanClipboardHotkeyLabel", "Copied name hotkey:");
			this.DotlanClipboardHotkeyControl = this.DotlanKeyBox("DotlanClipboardHotkeyControl", this._dotlanClipboardHotkey, this.DotlanClipboardHotkeyEdited);
			this._dotlanActionRows.Clear();
			this._dotlanActionRows.Add(MainForm.DotlanRow("DotlanMainActionRow", this.DotlanMainActionLabel, this.DotlanMainActionCombo));
			this._dotlanActionRows.Add(MainForm.DotlanRow("DotlanSideActionRow", this.DotlanSideActionLabel, this.DotlanSideActionCombo));
			this._dotlanActionRows.Add(MainForm.DotlanRow("DotlanSystemHotkeyRow", this.DotlanSystemHotkeyLabel, this.DotlanSystemHotkeyControl));
			this._dotlanActionRows.Add(MainForm.DotlanRow("DotlanClipboardHotkeyRow", this.DotlanClipboardHotkeyLabel, this.DotlanClipboardHotkeyControl));
			this.FillDotlanActionChoices();

			this.DotlanButtonHintLabel = new Label
			{
				Name = "DotlanButtonHintLabel",
				Text = MainForm.IntelCardText("DotlanButtonHintLabel",
					"A click runs the main action; each action also has a hotkey. Current system: opens Dotlan (evemaps.dotlan.net) in your browser for the system of the client last in front; it needs the game log's System name on for that character. Copied system name: reads the clipboard once, at the press, and opens that system's page only when the name is in EVE-O's own list of systems. A map page finds the system's region in that list; nothing is sent."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 2)
			};

			this.DotlanButtonResetButton = new Button
			{
				Name = "DotlanButtonResetButton",
				Text = MainForm.IntelCardText("DotlanButtonResetButton", "Reset its position"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = Ui.Px(this, 26),
				MinimumSize = new Size(0, Ui.Px(this, 26)),
				MaximumSize = new Size(0, Ui.Px(this, 26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			this.DotlanButtonResetButton.Click += (s, e) => this.DotlanButtonPositionResetRequested?.Invoke();

			flow.Controls.Add(this.DotlanButtonCheckBox);
			flow.Controls.Add(this.DotlanButtonHideCheckBox);
			flow.Controls.Add(pageRow);
			foreach (FlowLayoutPanel row in this._dotlanActionRows)
			{
				flow.Controls.Add(row);
			}

			flow.Controls.Add(this.DotlanButtonHintLabel);
			flow.Controls.Add(this.DotlanButtonResetButton);
			this.DotlanGroupBox.Controls.Add(flow);
			return this.DotlanGroupBox;
		}

		// A row of the card like the page's: its label and its box, the box under the label where the card's line has no room for both
		private static FlowLayoutPanel DotlanRow(string name, Label label, Control box)
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0, 1, 0, 1)
			};
			row.Controls.Add(label);
			row.Controls.Add(box);
			return row;
		}

		private static Label DotlanRowLabel(string name, string english)
		{
			return new Label
			{
				Name = name,
				Text = MainForm.IntelCardText(name, english),
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				Margin = new Padding(2, 5, 4, 1)
			};
		}

		// An action box: its choices are filled with the page box's (FillDotlanActionChoices); a change is the player's unless pushed
		private ComboBox DotlanActionBox(string name, Action<DotlanAction> edited)
		{
			ComboBox box = new ComboBox
			{
				Name = name,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Margin = new Padding(0, 1, 2, 1)
			};
			box.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressEvents && (box.SelectedItem is DotlanActionChoice choice))
				{
					edited(choice.Action);
				}
			};
			return box;
		}

		// A key box, as the Hotkeys card's are: a click captures the next key or button; a key pushed by the presenter raises nothing
		private HotkeyInputControl DotlanKeyBox(string name, Keys hotkey, Action<Keys> edited)
		{
			HotkeyInputControl box = new HotkeyInputControl { Name = name, Margin = new Padding(0, 1, 2, 1) };
			box.SetHotkeySilently(hotkey);
			box.HotkeyChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					edited(box.Hotkey);
				}
			};
			return box;
		}

		// Both action boxes' choices in the window's language, the profile's actions selected, and no change event (nothing changed)
		private void FillDotlanActionChoices()
		{
			if ((this.DotlanMainActionCombo == null) || (this.DotlanSideActionCombo == null))
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				foreach (ComboBox box in new[] { this.DotlanMainActionCombo, this.DotlanSideActionCombo })
				{
					box.Items.Clear();
					foreach (DotlanAction action in new[] { DotlanAction.FrontSystem, DotlanAction.Clipboard })
					{
						box.Items.Add(new DotlanActionChoice(action, MainForm.DotlanActionText(action)));
					}
				}

				this.FitDotlanActionRows();
				this.SelectDotlanActionChoice(this.DotlanMainActionCombo, this._dotlanMainAction);
				this.SelectDotlanActionChoice(this.DotlanSideActionCombo, this._dotlanSideAction);
				this.DotlanSystemHotkeyControl?.RefreshText();
				this.DotlanClipboardHotkeyControl?.RefreshText();
				// The intel card's key box follows the language with these
				this.IntelClipboardHotkeyControl?.RefreshText();
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		private void SelectDotlanActionChoice(ComboBox box, DotlanAction action)
		{
			if (box == null)
			{
				return;
			}

			int index = box.Items.Cast<DotlanActionChoice>().ToList().FindIndex(choice => choice.Action == action);
			if (box.SelectedIndex == index)
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				box.SelectedIndex = index;
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The action boxes as wide as their words need, the key boxes as the Hotkeys card's are (HotkeyInputControl.DialogBoxWidth), and
		// none wider than its row may be
		private void FitDotlanActionRows()
		{
			foreach (FlowLayoutPanel row in this._dotlanActionRows)
			{
				if (row.Controls[1] is ComboBox box)
				{
					this.FitDotlanCombo(box, row);
				}
				else if (row.Controls[1] is HotkeyInputControl key)
				{
					int room = row.MaximumSize.Width;
					int wanted = Ui.Px(this, HotkeyInputControl.DialogBoxWidth);
					int width = room > 0 ? Math.Min(wanted, Math.Max(1, room - key.Margin.Horizontal)) : wanted;
					if (key.Width != width)
					{
						key.Width = width;
					}
				}
			}
		}

		// The page box's choices in the window's language, in DotlanTargets.Pages' order, the profile's page selected, and no change event
		// (the page did not change)
		private void FillDotlanPageChoices()
		{
			ComboBox box = this.DotlanPageCombo;
			if (box == null)
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				box.Items.Clear();
				foreach (DotlanPage page in DotlanTargets.Pages)
				{
					box.Items.Add(new DotlanPageChoice(page, MainForm.DotlanPageText(page)));
				}

				this.FitDotlanCombo(box, this._dotlanPageRow);
				this.SelectDotlanPageChoice();
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		// The page row, and the action and key rows with it, no wider than the card's line (UpdateIntelLayout): each wraps its box under
		// its label, and the box is never wider than the line. A long language at 150 % left the row and the box past the card's right
		// edge (WindowWalkerTests, sv-SE and nl-NL)
		private void FitDotlanPageRow(int width)
		{
			Size max = new Size(width, 0);
			if (this._dotlanPageRow.MaximumSize != max)
			{
				this._dotlanPageRow.MaximumSize = max;
			}

			foreach (FlowLayoutPanel row in this._dotlanActionRows)
			{
				if (row.MaximumSize != max)
				{
					row.MaximumSize = max;
				}
			}

			this.FitDotlanCombo(this.DotlanPageCombo, this._dotlanPageRow);
			this.FitDotlanActionRows();
		}

		// A box as wide as its longest words need (at least 160), with room for the drop-down arrow, as the icon box is, and no wider than
		// its row may be; its list keeps the whole words
		private void FitDotlanCombo(ComboBox box, FlowLayoutPanel row)
		{
			if ((box == null) || (box.Items.Count == 0))
			{
				return;
			}

			int widest = box.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), box.Font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
			int wanted = Math.Max(Ui.Px(this, 160), widest + Ui.Px(this, 30));
			int room = row?.MaximumSize.Width ?? 0;
			int width = room > 0 ? Math.Min(wanted, Math.Max(1, room - box.Margin.Horizontal)) : wanted;
			// (I3): the box stands beside its label, narrower than it wants, while its longest choice still shows whole (the text, the drop-down
			// arrow and the box's frame); only a line with less room puts it under its label. A German label ("Hauptaktion (ein Klick):") put it
			// under itself in a half-page card for 8 px
			if (room > 0 && row.Controls.Count > 1 && row.Controls[0] is Label label)
			{
				int beside = room - label.PreferredSize.Width - label.Margin.Horizontal - box.Margin.Horizontal;
				if (beside < width && beside >= widest + Ui.Px(this, 24))
				{
					width = beside;
				}
			}

			if (box.Width != width)
			{
				box.Width = width;
			}

			if (box.DropDownWidth != wanted)
			{
				box.DropDownWidth = wanted;
			}
		}

		private void SelectDotlanPageChoice()
		{
			ComboBox box = this.DotlanPageCombo;
			if (box == null)
			{
				return;
			}

			int index = box.Items.Cast<DotlanPageChoice>().ToList().FindIndex(choice => choice.Page == this._dotlanButtonPage);
			if (box.SelectedIndex == index)
			{
				return;
			}

			bool suppress = this._suppressEvents;
			this._suppressEvents = true;
			try
			{
				box.SelectedIndex = index;
			}
			finally
			{
				this._suppressEvents = suppress;
			}
		}

		private void InitDotlanButtonToolTips(ToolTip toolTip)
		{
			toolTip.SetToolTip(this.DotlanButtonCheckBox, MainForm.IntelCardText("DotlanButtonCheckBox.ToolTip",
				"A second small button, always on top, that you drag where you like. Click it to open Dotlan in your browser for the system your character in front is in. Default: Off"));
			toolTip.SetToolTip(this.DotlanButtonHideCheckBox, MainForm.IntelCardText("DotlanButtonHideCheckBox.ToolTip",
				"The button is not drawn, and Dotlan stays on: its two hotkeys still open Dotlan. Turning the Dotlan button off turns its hotkeys off too. Default: Off"));
			toolTip.SetToolTip(this.DotlanPageCombo, MainForm.IntelCardText("DotlanPageCombo.ToolTip",
				"Which Dotlan page a click opens: the system's own page, or its region's map with the system marked, plain or with one of the map's overlays. Default: System page"));
			toolTip.SetToolTip(this.DotlanButtonResetButton, MainForm.IntelCardText("DotlanButtonResetButton.ToolTip",
				"Moves the button back to the top of the main monitor, for when it ends up off screen. Default: none"));
			toolTip.SetToolTip(this.DotlanMainActionCombo, MainForm.IntelCardText("DotlanMainActionCombo.ToolTip",
				"What a click on the button looks up, and the main action's hotkey with it. Current system: the system of the client in front, from the game log. Clipboard system: the system name you copied. Picking one makes the other the side action. Default: Current system"));
			toolTip.SetToolTip(this.DotlanSideActionCombo, MainForm.IntelCardText("DotlanSideActionCombo.ToolTip",
				"The other lookup, run only by its hotkey, never by a click. Current system: the system of the client in front, from the game log. Clipboard system: the system name you copied. Picking one makes the other the main action. Default: Clipboard system"));
			// A key box's tooltip is its own (HotkeyInputControl): these words go after its input instruction, so the default word comes last
			this.DotlanSystemHotkeyControl.HintSuffix = MainForm.IntelCardText("DotlanSystemHotkeyControl.ToolTip",
				"A hotkey that opens Dotlan for the system of the client in front, as a click does while that is the main action. Default: none");
			this.DotlanClipboardHotkeyControl.HintSuffix = MainForm.IntelCardText("DotlanClipboardHotkeyControl.ToolTip",
				"A hotkey that opens Dotlan for the system name you copied: EVE-O reads the clipboard once, at the press, and opens nothing for a name it does not know. Default: none");
		}

		// Drawn: made the first time, placed where the profile has it (moved onto the nearest monitor when it is on none; never placed, just
		// right of where the intel button starts), and shown without taking the foreground. Not drawn, the feature off or the button hidden:
		// hidden, and kept for the next time
		public void SetDotlanButton(bool enabled, bool hidden, Point location)
		{
			if (!enabled || hidden)
			{
				this._dotlanButtonWindow?.Hide();
				return;
			}

			if (this._dotlanButtonWindow == null)
			{
				this._dotlanButtonWindow = new IntelButtonForm
				{
					DrawFace = MarkerIcon.DrawDotlanButton,
					Pressed = () => this.DotlanButtonPressed?.Invoke(),
					Moved = place => this.DotlanButtonMoved?.Invoke(place)
				};
				this.Disposed += (s, e) => this._dotlanButtonWindow?.Dispose();
			}

			// The hint names what a click does: the main action's lookup
			this._dotlanButtonWindow.SetHint((this._dotlanMainAction == DotlanAction.Clipboard)
				? MainForm.DotlanButtonText("HintClipboard", "Dotlan: click to open the system name you copied. Drag to move.")
				: MainForm.DotlanButtonText("Hint", "Dotlan: click to open the system of the client in front. Drag to move."));
			List<Rectangle> workAreas = Screen.AllScreens.Select(screen => screen.WorkingArea).ToList();
			Rectangle primary = Screen.PrimaryScreen?.WorkingArea ?? workAreas.FirstOrDefault();
			this._dotlanButtonWindow.Location = IntelButtonPlacement.Place(location, this._dotlanButtonWindow.Size, workAreas, primary, slot: 1);
			this._dotlanButtonWindow.Invalidate();
			if (!this._dotlanButtonWindow.Visible)
			{
				this._dotlanButtonWindow.Show();
			}
		}

		// The line under the button, only while the button is drawn: a hotkey's press while it is hidden shows nothing
		public void ShowDotlanMessage(DotlanOutcome outcome)
		{
			string text = MainForm.DotlanMessage(outcome);
			if ((text != null) && (this._dotlanButtonWindow?.Visible == true))
			{
				this._dotlanButtonWindow.ShowMessage(text);
			}
		}

		public void GlowDotlanButton(ButtonGlow glow)
		{
			this._dotlanButtonWindow?.Glow(glow);
		}

		// The one line a press that opened nothing shows, in the settings window's language; null for a press that needs none
		internal static string DotlanMessage(DotlanOutcome outcome)
		{
			switch (outcome.Kind)
			{
				case DotlanOutcomeKind.NoSystem:
					return MainForm.DotlanRefusalMessage(outcome.Refusal);
				case DotlanOutcomeKind.UnknownSystem:
					return MainForm.DotlanButtonText("UnknownSystem", "This system is not in EVE-O's list of systems; nothing was opened.");
				case DotlanOutcomeKind.NoLink:
					return MainForm.DotlanButtonText("NoLink", "That page is not on Dotlan; nothing was opened.");
				case DotlanOutcomeKind.Unavailable:
					return MainForm.DotlanButtonText("Unavailable", "This build for the test suite opens nothing.");
				default:
					return null;
			}
		}

		private static string DotlanRefusalMessage(DotlanRefusal refusal)
		{
			switch (refusal)
			{
				case DotlanRefusal.NoClient:
					return MainForm.DotlanButtonText("NoClient", "No EVE client has been in front yet, so there is no system to open.");
				case DotlanRefusal.FeatureOff:
					return MainForm.DotlanButtonText("FeatureOff", "No system: turn on the game log's System name for this character.");
				case DotlanRefusal.NotASystem:
					return MainForm.DotlanButtonText("NotASystem", "What you copied is not a system name EVE-O knows; nothing was opened.");
				default:
					return MainForm.DotlanButtonText("NoName", "EVE-O knows no system for the client in front yet (it needs the game log's System name).");
			}
		}
	}
}
