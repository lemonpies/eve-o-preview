using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Done screen's "Where next?" list: one choice per page, each with a line on what is set up there. A click closes the wizard as
	// Finish does and opens that page; the one marked as recommended is where Finish goes. The lines are worded from what the pages
	// hold; a line that differs while advanced options are shown names the cards only they show
	public sealed partial class WizardForm
	{
		private sealed class WhereNextPage
		{
			public WhereNextPage(string key, string title, string lineKey, string line, string advancedLineKey, string advancedLine)
			{
				this.Key = key;
				this.Title = title;
				this.LineKey = lineKey;
				this.Line = line;
				this.AdvancedLineKey = advancedLineKey;
				this.AdvancedLine = advancedLine;
			}

			// The page's key, as ShowPage takes it, and its name when the locale has none
			public string Key { get; }
			public string Title { get; }
			public string LineKey { get; }
			public string Line { get; }
			// The line while advanced options are shown (null: the same line)
			public string AdvancedLineKey { get; }
			public string AdvancedLine { get; }
		}

		private sealed class WhereNextChoice
		{
			public WhereNextPage Page { get; set; }
			public Button Button { get; set; }
			public Label Line { get; set; }
		}

		// In the order of the pages in the window
		private static readonly WhereNextPage[] WhereNextPages =
		{
			new WhereNextPage("CharactersTabPage", "Characters",
				"WhereNextCharacters", "Your characters in one table: their keys, cycle groups, preview places and sizes.", null, null),
			new WhereNextPage("ThumbnailTabPage", "Previews",
				"WhereNextPreviews", "Preview size, opacity, grid snapping, zoom on hover and the mouse actions.",
				"WhereNextPreviewsAdvanced", "Preview size, opacity, grid and edge snapping, zoom on hover and the mouse actions."),
			new WhereNextPage("OverlayTabPage", "Overlay",
				"WhereNextOverlay", "What shows on a preview: the character's name and custom label, and the highlight of the client in front.",
				"WhereNextOverlayAdvanced", "What shows on a preview: name and custom label, the highlight of the client in front, the system name, alerts, status events and status effects."),
			new WhereNextPage("ProfileGeneralTabPage", "General",
				"WhereNextGeneral", "How switching between clients works, how EVE windows are handled, performance and global hotkeys.",
				"WhereNextGeneralAdvanced", "How switching between clients works, how EVE windows are handled, performance, global hotkeys, compatibility and timing.")
		};

		private readonly List<WhereNextChoice> _whereNext = new List<WhereNextChoice>();
		private Label _whereNextHeadingLabel;

		// The Done screen's one line on window mode and keeping EVE-O running (with the tray setting off, it adds what closing the window does)
		public Label StartNoteLabel { get; private set; }
		// The list's rows
		public TableLayoutPanel WhereNextList { get; private set; }

		// The choices, in order, and the choice of a page (null: the page is not in the list)
		public IReadOnlyList<Button> WhereNextButtons => this._whereNext.Select(choice => choice.Button).ToList();

		public Button WhereNextButtonOf(string pageKey)
		{
			return this._whereNext.FirstOrDefault(choice => choice.Page.Key == pageKey)?.Button;
		}

		// The line under a choice, as shown
		public Label WhereNextLineOf(string pageKey)
		{
			return this._whereNext.FirstOrDefault(choice => choice.Page.Key == pageKey)?.Line;
		}

		private bool IsWhereNextChoice(Button button)
		{
			return this._whereNext.Any(choice => ReferenceEquals(choice.Button, button));
		}

		private void BuildWhereNext()
		{
			this._whereNextHeadingLabel = new Label { Name = "WhereNextHeadingLabel", AutoSize = true, Font = this._boldFont, Margin = new Padding(0, 4, 0, 2) };
			this.WhereNextList = new TableLayoutPanel
			{
				Name = "WhereNextList",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				Margin = new Padding(0, 0, 0, 4)
			};
			this.WhereNextList.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			this.WhereNextList.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			foreach (WhereNextPage page in WizardForm.WhereNextPages)
			{
				Button button = new Button
				{
					Name = "WhereNext" + page.Key,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					MinimumSize = new Size(this.LogicalToDeviceUnits(110), this.LogicalToDeviceUnits(26)),
					MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
					Anchor = AnchorStyles.Left,
					Margin = new Padding(0, 2, 12, 2),
					// Closes the wizard as Finish does
					DialogResult = DialogResult.OK
				};
				Label line = new Label { Name = "WhereNext" + page.Key + "Line", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 2, 0, 2) };
				button.Click += (sender, e) =>
				{
					this.FlushStagedNames();
					this.MarkFinished();
					this.OpenPageRequested?.Invoke(page.Key);
				};

				this.WhereNextList.RowStyles.Add(new RowStyle(SizeType.AutoSize));
				this.WhereNextList.RowCount = this.WhereNextList.RowStyles.Count;
				this.WhereNextList.Controls.Add(button, 0, this.WhereNextList.RowCount - 1);
				this.WhereNextList.Controls.Add(line, 1, this.WhereNextList.RowCount - 1);
				this._whereNext.Add(new WhereNextChoice { Page = page, Button = button, Line = line });
			}

			this.StartNoteLabel = this.NewWrappingLabel("StartNoteLabel");
		}

		// The list follows Hide advanced options (the lines name the advanced cards only while they are shown) and the language; the
		// recommended choice is read again whenever the screen is shown
		private void RefreshWhereNextTexts()
		{
			if (this._whereNextHeadingLabel == null)
			{
				return;
			}

			bool advanced = (this.ShowAdvancedCheckBox == null) || !this.ShowAdvancedCheckBox.Checked;
			string recommended = this.RecommendedPageRequested?.Invoke();
			this._whereNextHeadingLabel.Text = WizardForm.WizardText("WhereNextHeading", "Where next?");
			foreach (WhereNextChoice choice in this._whereNext)
			{
				WhereNextPage page = choice.Page;
				string title = LocalizationExtensions.GetString("MainForm.ContentTabControl." + page.Key, page.Title);
				string line = (advanced && (page.AdvancedLineKey != null))
					? WizardForm.WizardText(page.AdvancedLineKey, page.AdvancedLine)
					: WizardForm.WizardText(page.LineKey, page.Line);
				if (string.Equals(recommended, page.Key, StringComparison.Ordinal))
				{
					const string template = "Recommended: {0}";
					line = LocalizationExtensions.Format(WizardForm.WizardText("WhereNextRecommended", template), template, line);
				}

				choice.Button.Text = title;
				choice.Line.Text = line;
				choice.Button.AccessibleName = title;
				choice.Button.AccessibleDescription = line;
			}

			this.StartNoteLabel.Text = this._state.MinimizeToTray
				? WizardForm.WizardText("StartNote", "Start your EVE clients in window mode, not fullscreen, and keep EVE-O running.")
				: WizardForm.WizardText("StartNoteNoTray", "Start your EVE clients in window mode, not fullscreen, and keep EVE-O running. Closing this window ends EVE-O.");
		}

		// The lines wrap to the width the choices leave them
		private void ApplyWhereNextWidths(int width)
		{
			if (this._whereNext.Count == 0)
			{
				return;
			}

			int column = this._whereNext.Max(choice => Math.Max(choice.Button.PreferredSize.Width, choice.Button.MinimumSize.Width) + choice.Button.Margin.Horizontal);
			int lineWidth = Math.Max(this.LogicalToDeviceUnits(120), width - column);
			foreach (WhereNextChoice choice in this._whereNext)
			{
				choice.Line.MaximumSize = new Size(lineWidth, 0);
			}
		}
	}
}
