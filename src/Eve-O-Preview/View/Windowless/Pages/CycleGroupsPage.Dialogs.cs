using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 04 page's dialogs (group D of 04's differences): New cycle group (04-cycle-groups' dialog-new-cycle-group, rd:939-966: its name, its
	/// two key boxes, the priority box, Create and Cancel; B5-B10) with a refused key's reason line under its box (B9, L61: 01's line, rows
	/// 82ef3c2ead and 181db3f3fb), one size per language over its states; Duplicate cycle group (gl's dialog-duplicate-cycle-group, B29, B30);
	/// and the Delete question, a critical question in 06's drawn shape (B31, L63; EngineMessages.BuildQuestion, as 06's AskDeleteProfile)
	/// </summary>
	internal sealed partial class CycleGroupsPage
	{
		/// <summary>The record that draws the New cycle group dialog (the 04 page's own record).</summary>
		internal const string NewDataName = "04-cycle-groups";

		/// <summary>The New cycle group dialog's view.</summary>
		internal const string NewDialogView = "dialog-new-cycle-group";

		// A taken name's message (B7, B36, L64: row 6c1dad18e6, one OK), titled by the window the name was typed in: the New dialog's title
		// (aaceb15c7a), the Duplicate dialog's (6e8df91eb6), the page's for its Name box (ct:2c43b746d2). No row holds a title of its own
		internal const string NameTakenRow = "6c1dad18e6";
		internal const string NewTitleRow = "aaceb15c7a";
		internal const string DuplicateTitleRow = "6e8df91eb6";
		internal const string PageTitleRow = "2c43b746d2";

		// The Delete question's rows (approved, translations md 1788-1900): its title, its text naming the group, Yes (red) and No
		internal const string DeleteTitleRow = "a411b0122a";
		internal const string DeleteTextRow = "3ce75d3d85";
		internal const string YesRow = "5397e0583f";
		internal const string NoRow = "816c52fd2b";

		// The Duplicate dialog's hint: "Copies all {0} members in order. ..." (85b801e22d), and its one-member form (d11cd0bf1f)
		internal const string DuplicateHintRow = "85b801e22d";
		internal const string DuplicateHintOneRow = "d11cd0bf1f";

		/// <summary>A key the new group's forward box holds, refused for its backward box: "{0} is already used for the new cycle group (forward)."</summary>
		internal const string UsedForwardRow = "82ef3c2ead";

		/// <summary>A key the new group's backward box holds, refused for its forward box: "... (backward)."</summary>
		internal const string UsedBackwardRow = "181db3f3fb";

		// The copy's name the Duplicate dialog offers, "{0} ({1})" (4aec5d0a8b: "Mining fleet (2)", gl:1484)
		internal const string CopyNameRow = "4aec5d0a8b";

		// The New dialog's states with a reason line under a key box: the drawn view's name and which lines
		private const string ForwardLineSuffix = "-forward-line";
		private const string BackwardLineSuffix = "-backward-line";
		private const string BothLinesSuffix = "-both-lines";

		// The text of a sample reason line (the New dialog's states for the size solver): row 82ef3c2ead, "{0} is already used for {1}." with a
		// drawn key and 01's sample holder, each language measuring its own words
		private const string SampleKey = "F13";

		/// <summary>The New cycle group dialog's record, shared by every reader (LayoutData.Load).</summary>
		internal static LayoutData NewData => LayoutData.Load(CycleGroupsPage.NewDataName);

		/// <summary>A name typed in the page's Name box and not yet committed is committed now (the window closes, minimizes or switches profile), as the box's own commit does.</summary>
		internal void CommitActiveName()
		{
			if (this._nameTyped)
			{
				this.CommitName();
			}
		}

		// The lines' own names, one per box, so each is its own element in every state (ViewStates places by name)
		internal static string LineName(bool forward) => forward ? "hk-err-row-fwd" : "hk-err-row-bwd";

		internal static string LineTextName(bool forward) => forward ? "kmsg.err-fwd" : "kmsg.err-bwd";

		/// <summary>The view of the New dialog's state with a line under the forward box, the backward box or both.</summary>
		internal static string LineView(bool forward, bool backward)
		{
			return CycleGroupsPage.NewDialogView + (forward && backward ? CycleGroupsPage.BothLinesSuffix : forward ? CycleGroupsPage.ForwardLineSuffix : CycleGroupsPage.BackwardLineSuffix);
		}

		/// <summary>
		/// The states no record draws that the size solver sizes with the New dialog (the brief: one size per language over the dialog's states,
		/// with and without a refused key's reason line): the drawn view with a line under each key box, its tallest; none for any other view
		/// </summary>
		internal static IEnumerable<ViewData> SolvedStates(string page, ViewData view)
		{
			if (page == CycleGroupsPage.NewDataName && view.Name == CycleGroupsPage.NewDialogView)
			{
				yield return CycleGroupsPage.WithReasonLines(view, true, true);
			}
		}

		/// <summary>
		/// The New dialog's drawn view with 01's reason line under the forward box, the backward box or both (B9, L61): 4 px under its box, its
		/// text where the box starts, the rows below it moved down, the dialog taller by the line and its 4 px. Its line holds a sample text
		/// (row 82ef3c2ead with "F13" and a sample holder); the dialog sets its text. Sized by the drawn view's row (SizedBy)
		/// </summary>
		internal static ViewData WithReasonLines(ViewData drawn, bool forward, bool backward)
		{
			ViewData view = ViewStates.Copy(drawn);
			view.Name = CycleGroupsPage.LineView(forward, backward);
			view.SizedBy = drawn.Page + "/" + drawn.Name;
			ElementData root = view.Root;
			ElementData body = root.Children.First(c => ViewStates.Stem(c) == "ms-body");
			ElementData donor = GeneralPage.Data.View("page-dark-930-560-px").Elements.First(e => e.Key == "hk-err-row");
			float gap = body.Gap?[0] ?? 0f;
			foreach ((bool shown, string row, bool isForward) in new[] { (backward, "fpair#2", false), (forward, "fpair#1", true) })
			{
				if (!shown)
				{
					continue;
				}

				ElementData field = body.Children.First(c => c.Key == row);
				ElementData line = CycleGroupsPage.LineIn(donor, field, field.Children.Last());
				line.Name = CycleGroupsPage.LineName(isForward);
				line.Id = null;
				// 4 px under the box, as 01 draws it (01-general-redesign.html:233), whatever this column's gap
				line.Margin = new[] { 4f - gap - field.MarginAt(2), 0f, 0f, 0f };
				ElementData text = line.Children[0];
				text.Name = CycleGroupsPage.LineTextName(isForward);
				text.Id = null;
				CycleGroupsPage.SampleLineText(text.Text, isForward);
				body.Children.Insert(body.Children.IndexOf(field) + 1, line);
			}

			root.Link(null);
			float before = body.Box.Height;
			ViewStates.Lay(body, null, new HashSet<ElementData> { body });
			float growth = body.Box.Height - before;
			// The rows under the body (the footer) move down by the lines; the dialog is taller by them, as drawn otherwise
			bool under = false;
			foreach (ElementData child in root.Children.Where(c => !c.IsAbsolute))
			{
				if (under)
				{
					foreach (ElementData node in child.Descendants())
					{
						TableRows.Move(node, 0f, growth);
					}
				}

				under |= child == body;
			}

			float height = drawn.Root.Box.Height + growth;
			root.BoxValues[3] = height;
			root.SpecH = Math.Round(height, 2).ToString(CultureInfo.InvariantCulture) + "px";
			view.SizeValues = new[] { drawn.SizeValues[0], drawn.SizeValues[1] + growth };
			root.Link(null);
			return view;
		}

		// A line's sample, the new group's other box holding the key (F13): under the forward box "{0} is already used for the new cycle group
		// (backward)." (181db3f3fb), under the backward box "... (forward)." (82ef3c2ead); each language measures its own words
		private static void SampleLineText(TextData text, bool forward)
		{
			text.Key = forward ? CycleGroupsPage.UsedBackwardRow : CycleGroupsPage.UsedForwardRow;
			text.Locale = "Windowless.t." + text.Key;
			text.Source = "{0} is already used for the new cycle group (" + (forward ? "backward" : "forward") + ").";
			text.English = text.Source;
			text.Slots = new List<TextSlot> { new TextSlot { Slot = 0, Source = CycleGroupsPage.SampleKey } };
			text.Twins = new List<TextAlternate>();
		}

		/// <summary>The New cycle group dialog in a language: its drawn view and its reason-line states, one window (ViewStates), shown as drawn.</summary>
		internal static NewCycleGroupDialog NewDialog(string language, LayoutTexts texts = null)
		{
			return new NewCycleGroupDialog(language, texts);
		}

		/// <summary>
		/// The Duplicate dialog for a group (B29): the copy's name "{0} ({1})" selected in its box (gl:1484-1488), the hint counting the members
		/// (one member: its own row), Duplicate and Cancel
		/// </summary>
		internal static DialogFromData DuplicateDialog(string language, string copyName, int members)
		{
			string hint = ProfilesPage.Row(members == 1 ? CycleGroupsPage.DuplicateHintOneRow : CycleGroupsPage.DuplicateHintRow, language, members.ToString(CultureInfo.InvariantCulture));
			LayoutTexts texts = (element, lang) => element.Text?.Key == CycleGroupsPage.DuplicateHintRow ? hint : LayoutPass.LocaleText(element, lang);
			DialogFromData made = CycleGroupsPage.DuplicateCycleGroupDialog(language, copyName, texts);
			made.Field.Box.SelectAll();
			// The mock-up's sample selection (.sel-txt) stands in the picture only: the box draws the copy name and its own selection
			foreach (Element sample in made.Field.Children.Where(c => c.Name == "sel-txt"))
			{
				sample.Visible = false;
			}

			return made;
		}

		/// <summary>
		/// The Delete question (B31, L63): a critical question in the shape of 06's Reset to Defaults, as 06's Delete profile asks
		/// (MainForm.AskDeleteProfile): "Delete cycle group", its text naming the group, a red Yes and No; Esc and the "x" are No
		/// </summary>
		internal static DialogFromData DeleteQuestion(string language, string group)
		{
			return ProfilesPage.ResetToDefaultsDialog(language, ProfilesPage.Row(CycleGroupsPage.DeleteTitleRow, language), ProfilesPage.Row(CycleGroupsPage.DeleteTextRow, language, group),
				ProfilesPage.Row(CycleGroupsPage.YesRow, language), ProfilesPage.Row(CycleGroupsPage.NoRow, language));
		}
	}

	/// <summary>
	/// The New cycle group dialog (B5-B10): its name box (empty: the generic "Cycle group N" the window offers), its forward and backward key
	/// boxes (each key pressed asked of the window, which says why it refuses one: the line under its box, B9), the priority box unticked (B10),
	/// Create and Cancel. Its states are the drawn view and the views with a line under a box (CycleGroupsPage.WithReasonLines), one window
	/// sized over them
	/// </summary>
	internal sealed class NewCycleGroupDialog : IDisposable
	{
		private readonly string[] _lines = new string[2];

		internal NewCycleGroupDialog(string language, LayoutTexts texts)
		{
			ViewData drawn = CycleGroupsPage.NewData.View(CycleGroupsPage.NewDialogView);
			List<ViewData> views = new List<ViewData>
			{
				drawn,
				CycleGroupsPage.WithReasonLines(drawn, true, false),
				CycleGroupsPage.WithReasonLines(drawn, false, true),
				CycleGroupsPage.WithReasonLines(drawn, true, true),
			};
			this.Dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.Cycle);
			bool handedOver = false;
			try
			{
				this.Dialog.DialogCanvas.Language = language;
				this.States = this.Dialog.HostStates(views, drawn.Name, texts, CycleGroupsPage.NewDataName);
				this.Create = (ButtonElement)this.States.Find("btn.pri:6e157c5da4");
				ButtonElement cancel = (ButtonElement)this.States.Find("btn:77dfd2135f");
				ButtonElement close = (ButtonElement)this.States.Find("ms-x@aaceb15c7a");
				// An icon-only element, named for a screen reader in the window's language (row bbfa773e5a, as the import window's)
				close.ScreenReaderName = TextAlternates.Text(new TextAlternate { Key = "bbfa773e5a", Locale = "Windowless.t.bbfa773e5a" }, language, DialogWindow.EnglishCloseName);
				this.Dialog.BindHostedButtons(this.Create, cancel, close);
				this.Name = (TextFieldElement)this.States.Find("tb.ph:76986e734e");
				this.Forward = (KeyBoxElement)this.States.Find("keybox@ba4e722612");
				this.Backward = (KeyBoxElement)this.States.Find("keybox@1f5bafe101");
				this.Priority = (CheckBoxElement)this.States.Find("cb");
				this.Dialog.Text = ProfilesPage.Row(CycleGroupsPage.NewTitleRow, language);
				// the priority choice as ticked (B10), read when Create closes the dialog
				this.Priority.CheckedChanged += (sender, e) => this.PriorityChosen = this.Priority.Checked;
				this.Forward.HotkeyChanged += (sender, e) => this.KeyChanged(true);
				this.Backward.HotkeyChanged += (sender, e) => this.KeyChanged(false);
				this.Forward.Box.CaptureStarted += (sender, e) => this.ShowLine(true, null);
				this.Backward.Box.CaptureStarted += (sender, e) => this.ShowLine(false, null);
				this.Forward.Box.MouseButtonRefused += (sender, e) => this.ShowLine(true, ProfilesPage.Row(CycleGroupsPage.MouseRow, language));
				this.Backward.Box.MouseButtonRefused += (sender, e) => this.ShowLine(false, ProfilesPage.Row(CycleGroupsPage.MouseRow, language));
				handedOver = true;
			}
			finally
			{
				if (!handedOver)
				{
					this.Dialog.Dispose();
				}
			}
		}

		internal DialogWindow Dialog { get; }

		internal ViewStates States { get; }

		internal ButtonElement Create { get; }

		internal TextFieldElement Name { get; }

		internal KeyBoxElement Forward { get; }

		internal KeyBoxElement Backward { get; }

		internal CheckBoxElement Priority { get; }

		/// <summary>Make this the priority group, as the player ticked it (B10).</summary>
		internal bool PriorityChosen { get; private set; }

		/// <summary>
		/// Why a key can't be in a box, or null: (forward, the key, the other box's key); the window's refusal of a key for a group that doesn't
		/// exist yet (the presenter's RefuseNewCycleGroupKey). A refused key goes from the box, which keeps the one it had
		/// </summary>
		internal Func<bool, Keys, Keys, string> Refusal { get; set; }

		/// <summary>The line under a box shown now (forward, backward), or null.</summary>
		internal string LineShown(bool forward) => this._lines[forward ? 0 : 1];

		/// <summary>The view shown: the drawn one, or a state with a line under a box.</summary>
		internal string ShownView => this.States.Shown.Name;

		public void Dispose()
		{
			this.Dialog.Dispose();
		}

		// A key captured: asked of the window; a refused one goes from the box (the box keeps its old key) and its line says why
		private Keys _forwardKept;
		private Keys _backwardKept;
		private bool _putting;

		private void KeyChanged(bool forward)
		{
			if (this._putting)
			{
				return;
			}

			KeyBoxElement box = forward ? this.Forward : this.Backward;
			Keys other = (forward ? this.Backward : this.Forward).Hotkey;
			string refusal = box.Hotkey == Keys.None ? null : this.Refusal?.Invoke(forward, box.Hotkey, other);
			if (refusal != null)
			{
				this._putting = true;
				try
				{
					box.Hotkey = forward ? this._forwardKept : this._backwardKept;
				}
				finally
				{
					this._putting = false;
				}
			}
			else if (forward)
			{
				this._forwardKept = box.Hotkey;
			}
			else
			{
				this._backwardKept = box.Hotkey;
			}

			this.ShowLine(forward, refusal);
		}

		// A box's line shown or gone: the dialog takes the state that draws the lines shown, their texts set
		private void ShowLine(bool forward, string text)
		{
			int at = forward ? 0 : 1;
			if (this._lines[at] == text)
			{
				return;
			}

			this._lines[at] = text;
			bool f = this._lines[0] != null;
			bool b = this._lines[1] != null;
			this.States.ShowView(f || b ? CycleGroupsPage.LineView(f, b) : CycleGroupsPage.NewDialogView);
			for (int i = 0; i < 2; i++)
			{
				if (this._lines[i] != null)
				{
					this.Dialog.DialogCanvas.SetNodeText(CycleGroupsPage.LineTextName(i == 0), this._lines[i]);
				}
			}
		}
	}
}
