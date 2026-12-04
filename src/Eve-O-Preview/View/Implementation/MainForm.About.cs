using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The About page's layout (moved it here from MainForm.Shell.cs): the name and version, the lines under them and CCP's notice
	public partial class MainForm
	{
		private bool _updatingAboutLayout;

		// One host pass may follow a changed minimum; the pass it starts neither asks for another nor repeats itself, so the two layouts
		// never call each other more than once, even at a width where the wrap flips the minimum each time
		private bool _syncingAboutHost;

		// (A2): the description's bullet lines and the lines after them, each a label of its own under DescriptionLabel, with how far (logical
		// px) its text stands past the description's. A bullet's wrapped lines then start under its own text, not at the page's edge. They
		// stand in a flow of their own, indented by their margins, as a row placed further in on purpose does (the alignment rule)
		private readonly List<(Label Label, int Indent)> _aboutDescriptionParts = new List<(Label, int)>();
		private FlowLayoutPanel _aboutDescriptionPartsPanel;

		// The text the split left in DescriptionLabel: another text there is a new one (the page's localization) and is split again
		private string _aboutDescriptionHead;

		public void UpdateAboutLayout()
		{
			if (this._updatingAboutLayout || this.AboutTabPage == null)
			{
				return;
			}

			Panel aboutPanel = this.AboutTabPage.Controls["AboutPanel"] as Panel;
			if (aboutPanel == null || aboutPanel.ClientSize.Width <= 0)
			{
				return;
			}

			this._updatingAboutLayout = true;
			Size minBeforePass = this.AboutTabPage.MinimumSize;
			try
			{
				this.SplitAboutDescription(aboutPanel);

				// (A1, rule R2): the lines wrap at min(the room, ReadingWidth); the notice too, so no line is longer than a reader takes in
				int padRight = Ui.Px(this, 24);
				int room = Math.Max(Ui.Px(this, 100), aboutPanel.ClientSize.Width - padRight);
				int readingWidth = Ui.Px(this, Ui.ReadingWidth);
				int maxRight = Math.Min(readingWidth, room);
				int gap = Ui.Px(this, 4);

				// the name and the lines under it start where the cards of the other pages do (the name stood 5 px in from the lines)
				int left = Ui.Px(this, Ui.PageContentInset);
				foreach (string leftName in new[] { "NameLabel", "DocumentationLink" })
				{
					Control aligned = aboutPanel.Controls[leftName];
					// The text starts at the control's left plus its padding: the lines under the name carry a 9 px left padding
					if (aligned != null && aligned.Left != left - aligned.Padding.Left)
					{
						aligned.Left = left - aligned.Padding.Left;
					}
				}

				Control nameLabel = aboutPanel.Controls["NameLabel"];
				Control versionLabel = aboutPanel.Controls["VersionLabel"];
				if (nameLabel is Label nl)
				{
					if (!nl.AutoSize) nl.AutoSize = true;
					Size nlMax = new Size(Math.Max(1, maxRight - nl.Left), 0);
					if (nl.MaximumSize != nlMax) nl.MaximumSize = nlMax;
				}
				if (versionLabel is Label vl)
				{
					if (nameLabel != null)
					{
						int minVersionLeft = Ui.Px(this, 155);
						Point vlLoc = new Point(Math.Max(minVersionLeft, nameLabel.Right + Ui.Px(this, 12)), vl.Top);
						if (vl.Location != vlLoc) vl.Location = vlLoc;
					}
					if (!vl.AutoSize) vl.AutoSize = true;
					Size vlMax = new Size(Math.Max(1, maxRight - vl.Left), 0);
					if (vl.MaximumSize != vlMax) vl.MaximumSize = vlMax;
				}

				int y = Ui.Px(this, 34);
				if (nameLabel != null)
				{
					y = Math.Max(y, nameLabel.Bottom + gap);
				}
				if (versionLabel != null)
				{
					y = Math.Max(y, versionLabel.Bottom + gap);
				}

				string[] stackedNames = new string[]
				{
					"DescriptionLabel",
					"CreditMaintLabel",
					"DocumentationLinkLabel",
					"DocumentationLink",
					"RuntimeRequirementLabel",
					CcpNoticeLabelName
				};

				// The labels' own padding (4 above and 4 below) keeps their paragraphs apart: with a gap between them too, the German page asked 548
				// of the 540 the host has at 780x600 once the notice wrapped at the reading width (A1)
				foreach (string controlName in stackedNames)
				{
					if (aboutPanel.Controls[controlName] is Label label)
					{
						y = this.PlaceAboutLabel(label, left, readingWidth, room, y);
						if (controlName == "DescriptionLabel")
						{
							// The description's parts follow it: they are its lines
							y = this.PlaceAboutDescriptionParts(label, left, readingWidth, room, y);
						}
					}
				}

				// The labels the layout just placed, never Visible (an unshown form reports false for every control): the page asks for the
				// lowest label bottom, so the host scrolls instead of clipping the notice that the stack puts last
				int maxBottom = 0;
				foreach (Control placed in aboutPanel.Controls)
				{
					if (placed is Label || placed == this._aboutDescriptionPartsPanel)
					{
						maxBottom = Math.Max(maxBottom, placed.Bottom);
					}
				}

				Control aboutTopPanel = this.AboutTabPage.Controls["AboutTopFlowPanel"];
				int panelChrome = aboutPanel.Height - aboutPanel.ClientSize.Height;
				int requiredPageHeight = (aboutTopPanel?.Height ?? 0) + panelChrome + maxBottom + gap + this.AboutTabPage.Padding.Vertical;
				this.AboutTabPage.MinimumSize = new Size(Ui.Px(this, 515), Math.Max(Ui.Px(this, 345), requiredPageHeight));
			}
			finally
			{
				this._updatingAboutLayout = false;
			}

			// The host sizes the page in front and decides its scroll bar from this minimum: when what the page asks changes without the
			// host being resized (a language change), it is told, so a bar the old minimum asked for goes away with it
			if (!this._syncingAboutHost && minBeforePass != this.AboutTabPage.MinimumSize && this.HostedPage() == this.AboutTabPage)
			{
				this.SyncAboutHost(this.AboutTabPage);
			}
		}

		// Puts a label of the stack at y, its text at the stack's left, wrapping at min(the room, the reading width). The y under it is returned
		private int PlaceAboutLabel(Label label, int left, int readingWidth, int room, int y)
		{
			if (!label.AutoSize) label.AutoSize = true;
			int baseLeft = left - label.Padding.Left;
			Size maxSz = new Size(Math.Max(1, Math.Min(readingWidth, room - baseLeft)), 0);
			if (label.MaximumSize != maxSz) label.MaximumSize = maxSz;
			Point loc = new Point(baseLeft, y);
			if (label.Location != loc) label.Location = loc;
			return label.Bottom;
		}

		// The description's parts under it, in their flow at the description's left and width: each part indented by its margin and wrapping
		// where the description does. The y under them is returned
		private int PlaceAboutDescriptionParts(Label description, int left, int readingWidth, int room, int y)
		{
			FlowLayoutPanel panel = this._aboutDescriptionPartsPanel;
			if (panel == null)
			{
				return y;
			}

			int baseLeft = left - description.Padding.Left;
			int width = Math.Max(1, Math.Min(readingWidth, room - baseLeft));
			// A text with no bullets left no parts: the flow is empty and takes no height
			int height = 0;
			foreach ((Label part, int indent) in this._aboutDescriptionParts)
			{
				int indentPx = Ui.Px(this, indent);
				Padding margin = new Padding(indentPx, 0, 0, 0);
				if (part.Margin != margin) part.Margin = margin;
				Size max = new Size(Math.Max(1, width - indentPx), 0);
				if (part.MaximumSize != max) part.MaximumSize = max;
				height += part.Height;
			}

			Rectangle bounds = new Rectangle(baseLeft, y, width, height);
			if (panel.Bounds != bounds) panel.Bounds = bounds;
			panel.PerformLayout();
			return panel.Bottom;
		}

		// (A2): DescriptionLabel's localized text is lines joined by a line feed. Its lines up to the first bullet stay in it; every bullet
		// line ("• ") and every sub-bullet line ("- ", its leading blanks dropped) becomes a label of its own, a bullet indented HangingIndent
		// past the description and a sub-bullet HangingIndent past the bullet above it; the lines after the bullets are one label at the
		// description's left. The locale key and its text stay as they are
		private void SplitAboutDescription(Panel aboutPanel)
		{
			if (!(aboutPanel.Controls["DescriptionLabel"] is Label description) || description.Text == this._aboutDescriptionHead)
			{
				return;
			}

			foreach ((Label old, _) in this._aboutDescriptionParts)
			{
				old.Parent?.Controls.Remove(old);
				old.Dispose();
			}

			this._aboutDescriptionParts.Clear();

			string text = description.Text.Replace("\r\n", "\n");
			// A text wrapped whole in a pair of quote marks (the test pseudo-locale's «…») keeps them on each part, so each part reads as the
			// whole text does
			string open = string.Empty;
			string close = string.Empty;
			if (text.Length > 2 && MainForm.IsOpeningMark(text[0]) && MainForm.IsClosingMark(text[text.Length - 1]))
			{
				open = text.Substring(0, 1);
				close = text.Substring(text.Length - 1);
				text = text.Substring(1, text.Length - 2);
			}

			string[] lines = text.Split('\n');
			int first = Array.FindIndex(lines, line => MainForm.IsAboutBullet(line) || MainForm.IsAboutSubBullet(line));
			if (first <= 0)
			{
				this._aboutDescriptionHead = description.Text;
				return;
			}

			if (this._aboutDescriptionPartsPanel == null)
			{
				this._aboutDescriptionPartsPanel = new FlowLayoutPanel
				{
					Name = "DescriptionPartsPanel",
					FlowDirection = FlowDirection.TopDown,
					WrapContents = false,
					AutoSize = false,
					BackColor = Color.Transparent,
					Margin = new Padding(0),
					Padding = new Padding(0),
					Size = Size.Empty
				};
				aboutPanel.Controls.Add(this._aboutDescriptionPartsPanel);
			}

			List<string> block = new List<string>();
			bool underBullet = false;
			for (int i = first; i < lines.Length; i++)
			{
				bool bullet = MainForm.IsAboutBullet(lines[i]);
				bool subBullet = MainForm.IsAboutSubBullet(lines[i]);
				if (!bullet && !subBullet)
				{
					block.Add(lines[i]);
					underBullet = false;
					continue;
				}

				this.AddAboutDescriptionPart(description, open, string.Join("\n", block), close, 0);
				block.Clear();
				underBullet |= bullet;
				int depth = subBullet && underBullet ? 2 : 1;
				this.AddAboutDescriptionPart(description, open, lines[i].TrimStart(), close, depth * Ui.HangingIndent);
			}

			this.AddAboutDescriptionPart(description, open, string.Join("\n", block), close, 0);

			// The description and its parts read as one block: the space under it (as much as above it) goes under its last part
			Padding p = description.Padding;
			description.Padding = new Padding(p.Left, p.Top, p.Right, 0);
			Label last = this._aboutDescriptionParts.Last().Label;
			last.Padding = new Padding(last.Padding.Left, 0, last.Padding.Right, p.Top);

			this._aboutDescriptionHead = open + string.Join("\n", lines.Take(first)) + close;
			description.Text = this._aboutDescriptionHead;
		}

		private static bool IsOpeningMark(char c)
		{
			UnicodeCategory category = char.GetUnicodeCategory(c);
			return category == UnicodeCategory.InitialQuotePunctuation || category == UnicodeCategory.OpenPunctuation;
		}

		private static bool IsClosingMark(char c)
		{
			UnicodeCategory category = char.GetUnicodeCategory(c);
			return category == UnicodeCategory.FinalQuotePunctuation || category == UnicodeCategory.ClosePunctuation;
		}

		// A bullet line: its first character past the blanks is the bullet, U+2022
		private static bool IsAboutBullet(string line)
		{
			string trimmed = line.TrimStart();
			return trimmed.Length > 0 && trimmed[0] == (char)0x2022;
		}

		// A sub-bullet line: its first characters past the blanks are "- "
		private static bool IsAboutSubBullet(string line)
		{
			return line.TrimStart().StartsWith("- ", StringComparison.Ordinal);
		}

		// A part in the description's look, in the parts' flow; its margin and width are the layout's (PlaceAboutDescriptionParts)
		private void AddAboutDescriptionPart(Label description, string open, string text, string close, int indent)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}

			Label part = new Label
			{
				Name = $"DescriptionPartLabel{this._aboutDescriptionParts.Count + 1}",
				Text = open + text + close,
				AutoSize = true,
				BackColor = description.BackColor,
				ForeColor = description.ForeColor,
				Font = description.Font,
				Margin = new Padding(0),
				Padding = new Padding(description.Padding.Left, 0, description.Padding.Right, 0)
			};
			this._aboutDescriptionPartsPanel.Controls.Add(part);
			this._aboutDescriptionParts.Add((part, indent));
		}

		private void SyncAboutHost(UserControl page)
		{
			this._syncingAboutHost = true;
			try
			{
				this.LayoutPageInHost(page);
			}
			finally
			{
				this._syncingAboutHost = false;
			}
		}
	}
}
