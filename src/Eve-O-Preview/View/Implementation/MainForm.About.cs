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
		// px) its text stands past the description's. A bullet's wrapped lines then start under its own text, not at the page's edge
		private readonly List<(Label Label, int Indent)> _aboutDescriptionParts = new List<(Label, int)>();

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

				foreach (string controlName in stackedNames)
				{
					if (aboutPanel.Controls[controlName] is Label label)
					{
						y = this.PlaceAboutLabel(label, left, 0, readingWidth, room, y);
						if (controlName == "DescriptionLabel")
						{
							// The description's parts follow it with no gap: they are its lines
							foreach ((Label part, int indent) in this._aboutDescriptionParts)
							{
								y = this.PlaceAboutLabel(part, left, Ui.Px(this, indent), readingWidth, room, y);
							}
						}

						y += gap;
					}
				}

				// The labels the layout just placed, never Visible (an unshown form reports false for every control): the page asks for the
				// lowest label bottom, so the host scrolls instead of clipping the notice that the stack puts last
				int maxBottom = 0;
				foreach (Control placed in aboutPanel.Controls)
				{
					if (placed is Label)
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

		// Puts a label of the stack at y, its text indent px past the others' left, wrapping at min(the room, the reading width) from the
		// others' left, so an indented part ends where the description does. The y under it is returned
		private int PlaceAboutLabel(Label label, int left, int indent, int readingWidth, int room, int y)
		{
			if (!label.AutoSize) label.AutoSize = true;
			int baseLeft = left - label.Padding.Left;
			Size maxSz = new Size(Math.Max(1, Math.Min(readingWidth, room - baseLeft) - indent), 0);
			if (label.MaximumSize != maxSz) label.MaximumSize = maxSz;
			Point loc = new Point(baseLeft + indent, y);
			if (label.Location != loc) label.Location = loc;
			return label.Bottom;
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
				aboutPanel.Controls.Remove(old);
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

				this.AddAboutDescriptionPart(aboutPanel, description, open, string.Join("\n", block), close, 0);
				block.Clear();
				underBullet |= bullet;
				int depth = subBullet && underBullet ? 2 : 1;
				this.AddAboutDescriptionPart(aboutPanel, description, open, lines[i].TrimStart(), close, depth * Ui.HangingIndent);
			}

			this.AddAboutDescriptionPart(aboutPanel, description, open, string.Join("\n", block), close, 0);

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

		private void AddAboutDescriptionPart(Panel aboutPanel, Label description, string open, string text, string close, int indent)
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
				Margin = description.Margin,
				Padding = new Padding(description.Padding.Left, 0, description.Padding.Right, 0)
			};
			aboutPanel.Controls.Add(part);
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
