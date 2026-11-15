using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services.Diagnostics
{
	// The Profiles page's Write a snapshot, in the Files and logs card under the log rows, and its one line under it: before a
	// snapshot, that it holds character names and titles, so the player knows before sending it; after one, which file it wrote or why
	// none. A class of its own because MainForm.Profiles.cs is near the file size limit; the page places the controls
	sealed class SnapshotControls
	{
		private const string Page = "ProfilesTabPage";
		private const string NoteEnglish = "A snapshot holds character names, window titles and labels. Look at it before you send it.";
		private const string WrittenEnglish = "Snapshot written to the log folder: {0}. It holds character names, window titles and labels.";
		private const string NotWrittenEnglish = "The snapshot could not be written: {0}";
		private const string ToolTipEnglish = "Writes one file to the log folder with what EVE-O believes now: the clients, the previews, the cycle groups, the prewarm, the hotkeys and the monitors. Take it while something looks wrong. It works with debug mode off too, and changes nothing.";

		private readonly MainForm _form;
		// The active profile as the page shows it: the snapshot's name for it while no manager runs
		private readonly Func<string> _profile;

		public SnapshotControls(MainForm form, Func<string> profile)
		{
			this._form = form;
			this._profile = profile;

			this.Button = new Button
			{
				Name = "WriteSnapshotButton",
				Text = form.TabText(SnapshotControls.Page, "WriteSnapshotButton", "Write a snapshot"),
				Width = form.LogicalToDeviceUnits(120),
				Height = form.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 3, 0, 3)
			};
			form.KeepButtonWide(this.Button, form.LogicalToDeviceUnits(120));
			this.Button.Click += (sender, e) => this.Write(CsvLog.Folder, StateSnapshotFile.DisplayList());

			this.Note = new Label
			{
				Name = "SnapshotNoteLabel",
				Text = form.TabText(SnapshotControls.Page, "SnapshotNoteLabel", SnapshotControls.NoteEnglish),
				AutoSize = true,
				MaximumSize = new Size(form.LogicalToDeviceUnits(560), 0),
				Margin = new Padding(0, 0, 0, 3)
			};

			this.ToolTip = form.TabText(SnapshotControls.Page, "WriteSnapshotButton.ToolTip", SnapshotControls.ToolTipEnglish);
		}

		public Button Button { get; }
		public Label Note { get; }
		public string ToolTip { get; }

		// The button's work, into folder with the display list given (a test gives its own): the note says what came of it. The file's
		// path, or null when none was written
		internal string Write(string folder, IEnumerable<SnapshotMonitor> monitors)
		{
			string path = StateSnapshotFile.Write(folder, monitors, this._profile(), out string error);
			this.Note.Text = (path != null)
				? LocalizationExtensions.Format(this._form.TabText(SnapshotControls.Page, "SnapshotWritten", SnapshotControls.WrittenEnglish), SnapshotControls.WrittenEnglish, Path.GetFileName(path))
				: LocalizationExtensions.Format(this._form.TabText(SnapshotControls.Page, "SnapshotNotWritten", SnapshotControls.NotWrittenEnglish), SnapshotControls.NotWrittenEnglish, error);
			return path;
		}
	}
}
