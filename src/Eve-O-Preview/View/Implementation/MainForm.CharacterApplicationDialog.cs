using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The combined "+ Add application…" dialog of the Characters page (GUI G7 step 1, design note 2.1).
	// Allows adding an other program / application from an open window (tab 1) or from a running process / executable name (tab 2).
	public partial class MainForm
	{
		// Test seam: runs the dialog in place of ShowModalDialog (null: shown modally). Field seam.
		internal Action<DialogBase> AddApplicationDialogRun = null;

		internal DialogBase BuildAddApplicationDialog(
			IReadOnlyList<OtherProgramWindow> windows,
			IReadOnlyList<string> runningPrograms,
			Func<string, string> suggestName,
			Func<string, string, string> nameProblem,
			out TabControl tabControl,
			out ListBox windowListBox,
			out TextBox windowNameBox,
			out TextBox windowMatchBox,
			out CheckBox windowAppWindowBox,
			out CheckBox windowMoveBox,
			out ListBox progListBox,
			out TextBox progNameBox,
			out TextBox progEntryBox,
			out TextBox progMatchBox)
		{
			DialogBase dialog = this.CreateDialog(this.CharactersText("AddApplicationTitle", "Add Application"), new Size(480, 460));

			TabControl tabs = new TabControl
			{
				Name = "AddApplicationTabControl",
				Location = new Point(12, 12),
				Size = new Size(456, 385)
			};

			// --- Tab 1: Running window ---
			TabPage windowPage = new TabPage
			{
				Name = "RunningWindowTab",
				Text = this.CharactersText("AddApplicationWindowTab", "Running window"),
				UseVisualStyleBackColor = true
			};

			Label windowPrompt = new Label
			{
				Name = "WindowPromptLabel",
				Text = this.CharactersText("AddApplicationWindowPrompt", "Pick an open window:"),
				Location = new Point(10, 10),
				AutoSize = true
			};

			ListBox windowList = new ListBox
			{
				Name = "ApplicationWindowsList",
				Location = new Point(10, 32),
				Size = new Size(430, 140),
				IntegralHeight = false,
				HorizontalScrollbar = true
			};

			foreach (OtherProgramWindow window in windows ?? new List<OtherProgramWindow>())
			{
				string disp = string.IsNullOrEmpty(window.Program)
					? window.Title
					: $"{window.Title} [{window.Program}]";
				windowList.Items.Add(disp);
			}

			Label nameLabel = new Label
			{
				Name = "ApplicationEntryNameLabel",
				Text = this.CharactersText("AddApplicationEntryName", "Entry name:"),
				Location = new Point(10, 182),
				AutoSize = true
			};
			TextBox nameBox = new TextBox
			{
				Name = "ApplicationEntryNameBox",
				Location = new Point(120, 179),
				Size = new Size(320, 23),
				MaxLength = 256
			};

			Label matchLabel = new Label
			{
				Name = "ApplicationMatchLabel",
				Text = this.CharactersText("AddApplicationMatch", "Title contains:"),
				Location = new Point(10, 212),
				AutoSize = true
			};
			TextBox matchBox = new TextBox
			{
				Name = "ApplicationMatchBox",
				Location = new Point(120, 209),
				Size = new Size(320, 23)
			};

			CheckBox appWindowBox = new CheckBox
			{
				Name = "ApplicationAppWindowCheckBox",
				Location = new Point(10, 240),
				Size = new Size(430, 36),
				Enabled = false
			};
			string noAppId = this.CharactersText("AddApplicationNoAppWindow", "Match by app window: this window has no app ID");
			appWindowBox.Text = noAppId;

			CheckBox moveBox = new CheckBox
			{
				Name = "ApplicationMoveSettingsCheckBox",
				Location = new Point(10, 280),
				Size = new Size(430, 48),
				Enabled = false,
				Text = this.CharactersText("AddApplicationMoveSettings", "Move settings saved under this window's title to the new entry (cycle groups, hotkey, hidden preview, places, colours, name, label)")
			};

			windowList.SelectedIndexChanged += (sender, e) =>
			{
				if (windowList.SelectedIndex < 0 || windows == null || windowList.SelectedIndex >= windows.Count)
				{
					return;
				}

				OtherProgramWindow win = windows[windowList.SelectedIndex];
				nameBox.Text = suggestName?.Invoke(win.Title) ?? win.Title;
				matchBox.Text = EveOPreview.Services.WindowIdentity.SuggestMatch(win.Title);
				bool hasAppId = !string.IsNullOrEmpty(win.AppId);
				appWindowBox.Enabled = hasAppId;
				appWindowBox.Checked = false;
				appWindowBox.Text = hasAppId
					? LocalizationExtensions.Format(this.CharactersText("AddApplicationAppWindow", "Match by app window (installed web app): {0}"), "Match by app window (installed web app): {0}", win.AppId)
					: noAppId;
				moveBox.Enabled = win.HasSettings;
				moveBox.Checked = win.HasSettings;
			};

			windowPage.Controls.Add(windowPrompt);
			windowPage.Controls.Add(windowList);
			windowPage.Controls.Add(nameLabel);
			windowPage.Controls.Add(nameBox);
			windowPage.Controls.Add(matchLabel);
			windowPage.Controls.Add(matchBox);
			windowPage.Controls.Add(appWindowBox);
			windowPage.Controls.Add(moveBox);

			// --- Tab 2: Program / Process ---
			TabPage programPage = new TabPage
			{
				Name = "ProgramProcessTab",
				Text = this.CharactersText("AddApplicationProgramTab", "Program / Process"),
				UseVisualStyleBackColor = true
			};

			Label progPrompt = new Label
			{
				Name = "ProgramPromptLabel",
				Text = this.CharactersText("AddApplicationProgramPrompt", "Pick a running program, or type its name (without .exe):"),
				Location = new Point(10, 10),
				AutoSize = true
			};

			ListBox progList = new ListBox
			{
				Name = "ApplicationProgramsList",
				Location = new Point(10, 32),
				Size = new Size(430, 140),
				IntegralHeight = false
			};
			foreach (string prog in runningPrograms ?? new List<string>())
			{
				progList.Items.Add(prog);
			}

			Label progNameLabel = new Label
			{
				Name = "ApplicationProgramNameLabel",
				Text = this.CharactersText("AddApplicationProgramName", "Program name:"),
				Location = new Point(10, 182),
				AutoSize = true
			};
			TextBox progBox = new TextBox
			{
				Name = "ApplicationProgramNameBox",
				Location = new Point(120, 179),
				Size = new Size(320, 23)
			};

			Label progEntryLabel = new Label
			{
				Name = "ApplicationProgEntryNameLabel",
				Text = this.CharactersText("AddApplicationEntryName", "Entry name:"),
				Location = new Point(10, 212),
				AutoSize = true
			};
			TextBox localProgEntryBox = new TextBox
			{
				Name = "ApplicationProgEntryNameBox",
				Location = new Point(120, 209),
				Size = new Size(320, 23),
				MaxLength = 256
			};

			Label progMatchLabel = new Label
			{
				Name = "ApplicationProgMatchLabel",
				Text = this.CharactersText("AddApplicationMatch", "Title contains:"),
				Location = new Point(10, 242),
				AutoSize = true
			};
			TextBox localProgMatchBox = new TextBox
			{
				Name = "ApplicationProgMatchBox",
				Location = new Point(120, 239),
				Size = new Size(320, 23),
				Text = "*"
			};

			progList.SelectedIndexChanged += (sender, e) =>
			{
				string selected = progList.SelectedItem?.ToString() ?? string.Empty;
				progBox.Text = selected;
				if (string.IsNullOrEmpty(localProgEntryBox.Text) || localProgEntryBox.Text == progBox.Text)
				{
					localProgEntryBox.Text = selected;
				}
			};

			programPage.Controls.Add(progPrompt);
			programPage.Controls.Add(progList);
			programPage.Controls.Add(progNameLabel);
			programPage.Controls.Add(progBox);
			programPage.Controls.Add(progEntryLabel);
			programPage.Controls.Add(localProgEntryBox);
			programPage.Controls.Add(progMatchLabel);
			programPage.Controls.Add(localProgMatchBox);

			tabs.TabPages.Add(windowPage);
			tabs.TabPages.Add(programPage);
			dialog.Controls.Add(tabs);

			Button ok = dialog.AddDialogButtons(408);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			ok.Click += (sender, e) =>
			{
				if (tabs.SelectedTab == windowPage)
				{
					if (windowList.SelectedIndex < 0 || windows == null || windowList.SelectedIndex >= windows.Count)
					{
						dialog.DialogResult = DialogResult.None;
						DialogBase notice = this.BuildMessageDialog(this.CharactersText("AddApplicationPickWindow", "Pick a window."), dialog.Text);
						this.RunPopup(notice, null, null);
						return;
					}

					OtherProgramWindow chosen = windows[windowList.SelectedIndex];
					string prob = nameProblem?.Invoke(chosen.Program, nameBox.Text.Trim());
					if (prob != null)
					{
						dialog.DialogResult = DialogResult.None;
						DialogBase notice = this.BuildMessageDialog(prob, dialog.Text);
						this.RunPopup(notice, null, null);
						return;
					}
				}
				else
				{
					string prog = progBox.Text.Trim();
					if (string.IsNullOrEmpty(prog))
					{
						dialog.DialogResult = DialogResult.None;
						DialogBase notice = this.BuildMessageDialog(this.CharactersText("AddApplicationEnterProgram", "Enter a program name."), dialog.Text);
						this.RunPopup(notice, null, null);
						return;
					}

					string entry = localProgEntryBox.Text.Trim();
					if (!string.IsNullOrEmpty(entry))
					{
						string prob = nameProblem?.Invoke(prog, entry);
						if (prob != null)
						{
							dialog.DialogResult = DialogResult.None;
							DialogBase notice = this.BuildMessageDialog(prob, dialog.Text);
							this.RunPopup(notice, null, null);
							return;
						}
					}
				}
			};

			if (windowList.Items.Count > 0)
			{
				windowList.SelectedIndex = 0;
			}
			else if (progList.Items.Count > 0)
			{
				tabs.SelectedTab = programPage;
				progList.SelectedIndex = 0;
			}

			tabControl = tabs;
			windowListBox = windowList;
			windowNameBox = nameBox;
			windowMatchBox = matchBox;
			windowAppWindowBox = appWindowBox;
			windowMoveBox = moveBox;
			progListBox = progList;
			progNameBox = progBox;
			progEntryBox = localProgEntryBox;
			progMatchBox = localProgMatchBox;

			return dialog;
		}

		public NewEntryChoice PromptAddApplication(
			IReadOnlyList<OtherProgramWindow> openWindows,
			IReadOnlyList<string> runningPrograms,
			Func<string, string> suggestName,
			Func<string, string, string> nameProblem)
		{
			using (DialogBase dialog = this.BuildAddApplicationDialog(openWindows, runningPrograms, suggestName, nameProblem,
				out TabControl tabs, out ListBox windowList, out TextBox nameBox, out TextBox matchBox, out CheckBox appWindowBox, out CheckBox moveBox,
				out ListBox progList, out TextBox progBox, out TextBox progEntryBox, out TextBox progMatchBox))
			{
				int loads = this._charactersProfileLoads;
				DialogResult result = (this.AddApplicationDialogRun != null)
					? this.RunAddApplicationSeam(dialog)
					: this.ShowModalDialog(dialog);

				if ((result != DialogResult.OK) || (loads != this._charactersProfileLoads))
				{
					return null;
				}

				if (tabs.SelectedIndex == 0)
				{
					if (windowList.SelectedIndex < 0 || openWindows == null || windowList.SelectedIndex >= openWindows.Count)
					{
						return null;
					}

					OtherProgramWindow chosen = openWindows[windowList.SelectedIndex];
					return new NewEntryChoice
					{
						Program = chosen.Program,
						WindowTitle = chosen.Title,
						Name = nameBox.Text.Trim(),
						TitleContains = matchBox.Text,
						AppWindow = appWindowBox.Checked ? chosen.AppId : null,
						MoveSettings = moveBox.Checked
					};
				}
				else
				{
					string prog = progBox.Text.Trim();
					if (string.IsNullOrEmpty(prog))
					{
						return null;
					}

					string entry = progEntryBox.Text.Trim();
					return new NewEntryChoice
					{
						Program = prog,
						WindowTitle = null,
						Name = string.IsNullOrEmpty(entry) ? prog : entry,
						TitleContains = string.IsNullOrEmpty(progMatchBox.Text) ? "*" : progMatchBox.Text,
						AppWindow = null,
						MoveSettings = false
					};
				}
			}
		}

		private DialogResult RunAddApplicationSeam(DialogBase dialog)
		{
			this.AddApplicationDialogRun(dialog);
			return dialog.DialogResult;
		}
	}
}
