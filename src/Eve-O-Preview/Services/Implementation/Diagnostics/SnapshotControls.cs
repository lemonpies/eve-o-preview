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
	// Write a snapshot, beside Delete the logs in the Files and logs card of the Setup page's "EVE-O files and logs" window (the card was
	// on the Profiles page), and its one line: before a snapshot, that it holds character names and titles, so the player knows before
	// sending it; after one, which file it wrote or why none. A class of its own; the card places the controls (MainForm.FilesAndLogs.cs),
	// and its texts are the Setup page's
	sealed class SnapshotControls
	{
		private const string Page = "GeneralTabPage";
		private const string NoteEnglish = "A snapshot holds character names, window titles and labels. Look at it before you send it.";
		private const string WrittenEnglish = "Snapshot written to the log folder: {0}. It holds character names, window titles and labels.";
		private const string NotWrittenEnglish = "The snapshot could not be written: {0}";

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
				Margin = new Padding(0, 0, 6, 0)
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
		}

		public Button Button { get; }
		public Label Note { get; }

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
