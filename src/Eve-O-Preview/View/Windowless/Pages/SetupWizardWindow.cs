using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard (07-setup wizard-1 to wizard-8, W1-W5; the Existing settings found screen, 07-setup-wizard-states wizard-1, W6): one
	/// window of the wizard's size in its language (window-sizes.tsv's "wizard" row, from 860 x 624 in English), never resized between its
	/// steps (it is taller only while a message line needs the room: FitHeight), showing one step at a time on its canvas. Steps 2, 3, 5 and 6 are the built pages themselves on the wizard's drawing of them
	/// (CharactersPage, CycleGroupsPage, PreviewsPage and PreviewsMarkersPage, IntelPage: BuildAlso), Steps 1, 4 and 7 and the found screen
	/// classes of their own; the settings window binds each as it shows (StepShown) with the page's own handlers. The footer is the window's:
	/// Back and Next walk the steps (Step 5's two tabs are two of them: W23), Skip setup, Esc and the title bar's close ask Skip setup? first
	/// (C7), Finish ends the wizard; a click on a step of the bar at the top that was reached before goes to it; on the found screen Close and the close decide nothing
	/// </summary>
	internal sealed class SetupWizardWindow
	{
		/// <summary>The window's name in window-sizes.tsv: one size per language for every step.</summary>
		internal const string WindowName = "wizard";

		// The footer's buttons and the title bar's close, as every step draws them
		internal const string SkipButton = "btn:87e1f60f41";
		internal const string BackButton = "btn:b52b36b726";
		internal const string NextButton = "btn.pri:bc981983e7";
		internal const string FinishButton = "btn.pri:b74bdee9c3";
		internal const string CloseButton = "btn:bbfa773e5a";
		internal const string CloseX = "ms-x";
		private const string TitleBar = "ms-top";

		/// <summary>The bar of the seven steps at the top of every step, and the step each of its pills stands for (Step 5's two tabs share one).</summary>
		internal const string StepBar = "wiz-steps";
		internal static readonly IReadOnlyList<Step> StepPills = new[] { Step.Welcome, Step.Characters, Step.CycleGroups, Step.Switching, Step.PreviewSettings, Step.LoginIntel, Step.Done };

		/// <summary>Step 6's Character Selection Screen support box (07-setup wizard-7), the step's own beside the Intel page's cards.</summary>
		internal const string LoginBox = "ck@a29b2ee2b1";

		// Skip setup? (C7): its title, message, Skip setup and Cancel
		private const string SkipTitleRow = "f82803265b";
		private const string SkipMessageRow = "85bf1a0ec4";
		private const string SkipRow = "87e1f60f41";
		private const string CancelRow = "77dfd2135f";

		// The title bar's close for a screen reader (W43)
		private const string CloseNameRow = "bbfa773e5a";

		/// <summary>The wizard's screens in their order: the found screen first where a first start found settings (W4, W6).</summary>
		internal enum Step
		{
			Found,
			Welcome,
			Characters,
			CycleGroups,
			Switching,
			PreviewSettings,
			StatusMarkers,
			LoginIntel,
			Done,
		}

		private readonly bool _found;

		// The furthest step shown while the wizard is open: the bar goes back to every step up to it, and forward to it again
		private Step _highestReached;

		// The window is taller than its size in the language, for a message line under a key box (FitHeight)
		private bool _grown;

		private SetupWizardWindow(DialogWindow dialog, bool found)
		{
			this.Dialog = dialog;
			this._found = found;
		}

		/// <summary>The window the wizard shows in.</summary>
		internal DialogWindow Dialog { get; }

		/// <summary>The wizard's canvas: the step shown.</summary>
		internal Canvas Canvas => this.Dialog.DialogCanvas;

		/// <summary>The step shown.</summary>
		internal Step Shown { get; private set; }

		/// <summary>The step's built page (its type by the step: SetupWizardWelcomePage, CharactersPage, …), or null before the first.</summary>
		internal object Page { get; private set; }

		/// <summary>The step's built elements.</summary>
		internal PageFromData.Built Built { get; private set; }

		/// <summary>A step was built and shows: the settings window binds its page and shows its values.</summary>
		internal Action<Step> StepShown { get; set; }

		/// <summary>A step is about to go (Back, Next, Finish, a skip or the wizard closing): the settings window lets its page go.</summary>
		internal Action<Step> StepLeaving { get; set; }

		/// <summary>Whether Status markers is ticked on Step 5's first tab: unticked, Next from it goes to Step 6 and Back from Step 6 to it (W23).</summary>
		internal Func<bool> StatusMarkersOn { get; set; }

		/// <summary>Next was clicked on a step, before the next shows (Step 5's suggested size is written then: W24).</summary>
		internal Action<Step> NextClicked { get; set; }

		/// <summary>Finish was clicked: the wizard ends as done.</summary>
		internal Action Finished { get; set; }

		/// <summary>Skip setup?'s answer, or Close on the found screen: the wizard ends, nothing more chosen.</summary>
		internal Action Left { get; set; }

		/// <summary>Test seam: answers Skip setup? in place of the shown question (true: Skip setup).</summary>
		internal Func<bool> SkipQuestionRun { get; set; }

		/// <summary>Test seam: shows the built Skip setup? question in place of the modal show, returning its answer.</summary>
		internal Func<DialogWindow, DialogResult> SkipDialogRun { get; set; }

		/// <summary>The wizard in a language, opening on the found screen where a first start found settings, else on Step 1 (not shown yet).</summary>
		internal static SetupWizardWindow Open(string language, bool found)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.MenuSetup);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				// The dialog hosts a view at the wizard's size: its own title bar and footer drawn, the code-made ones gone
				dialog.HostView(found ? SetupWizardFoundPage.Data.View("wizard-1") : SetupPage.Data.View("wizard-1"), null, WindowName);
				dialog.DialogCanvas.LaysOutAtOwnSize = false;
				SetupWizardWindow wizard = new SetupWizardWindow(dialog, found);
				// Moved to a screen of another scale, the window takes the wizard's size there (after the dialog's own resize, which keeps the
				// device px of the screen it came from: the canvas lays out at its window's size)
				dialog.DialogCanvas.ScaleChanged += (sender, e) => wizard.SizeAtNewScale();
				dialog.DialogCanvas.LayoutDone += (sender, e) => wizard.FitHeight();
				// Esc asks as the close does; Enter acts on the focused element only (a step's text box or button), never ends the wizard
				dialog.DialogCanvas.CancelAction = wizard.CloseAsked;
				// Alt+F4 and the system menu's Close ask as Esc does, never ending the wizard unasked
				dialog.SystemCloseAsked = wizard.CloseAsked;
				dialog.DialogCanvas.AcceptAction = null;
				wizard.SizeTo(language);
				handedOver = true;
				return wizard;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>The first step: the found screen where settings were found, else Step 1.</summary>
		internal void ShowFirst()
		{
			this.ShowStep(this._found ? Step.Found : Step.Welcome);
		}

		/// <summary>Shows a step: the one shown lets its page go, the step's page is built on the canvas in its language and bound (StepShown).</summary>
		internal void ShowStep(Step step)
		{
			if (this.Page != null)
			{
				this.StepLeaving?.Invoke(this.Shown);
			}

			Canvas canvas = this.Canvas;
			string focused = canvas.FocusedElement?.Name;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			// the step shown last lets its states go (Steps 2 and 3 run on states; the next step is built from its own view)
			ViewStates.Release(canvas);
			this.RestHeight();
			this.Shown = step;
			this._highestReached = step > this._highestReached ? step : this._highestReached;
			this.Page = SetupWizardWindow.BuildStep(canvas, step);
			this.Built = SetupWizardWindow.BuiltOf(this.Page);
			this.BindChrome();
			this.ShowTab();
			this.StepShown?.Invoke(step);
			canvas.LayOut();
			if (focused != null)
			{
				this.KeepFocus(focused);
			}
		}

		// The keyboard after a step is built again: on the control it was on, else on the step's way forward (Back on Step 1 is greyed, the
		// last step has Finish for Next)
		private void KeepFocus(string name)
		{
			Element next = new[] { NextButton, FinishButton, CloseButton }
				.Select(key => this.Built.Elements.TryGetValue(key, out Element made) ? made : null)
				.FirstOrDefault(e => e != null && e.IsLive);
			Element same = this.Canvas.Find(name);
			this.Canvas.FocusElement(same != null && same.Focusable && same.IsLive ? same : next);
		}

		/// <summary>
		/// A language picked on Step 1 (C9, UW11): every text in it, the window at the language's size at once, centred where it stood; the step
		/// built again in it
		/// </summary>
		internal void SetLanguage(string language)
		{
			Rectangle was = this.Dialog.Bounds;
			this.Canvas.Language = language;
			this.SizeTo(language);
			if (this.Dialog.Visible)
			{
				this.Dialog.Location = new Point(was.Left + ((was.Width - this.Dialog.Width) / 2), was.Top + ((was.Height - this.Dialog.Height) / 2));
			}

			this.ShowStep(this.Shown);
		}

		/// <summary>The page of a step built on a canvas: the step's own class, or the built page on the wizard's drawing of it.</summary>
		internal static object BuildStep(Canvas canvas, Step step)
		{
			switch (step)
			{
				case Step.Found:
					return SetupWizardFoundPage.Build(canvas);
				case Step.Characters:
					return CharactersPage.BuildAlso(canvas);
				case Step.CycleGroups:
					return CycleGroupsPage.BuildAlso(canvas);
				case Step.Switching:
					return SetupWizardSwitchingPage.InWizard(canvas);
				case Step.PreviewSettings:
					return PreviewsPage.BuildAlso(canvas);
				case Step.StatusMarkers:
					return PreviewsMarkersPage.BuildAlso(canvas);
				case Step.LoginIntel:
					return IntelPage.BuildAlso(canvas);
				case Step.Done:
					return SetupWizardDonePage.Build(canvas);
				default:
					return SetupWizardWelcomePage.Build(canvas);
			}
		}

		/// <summary>The step drawn by a wizard view's name (07-setup wizard-1 to wizard-8), or null.</summary>
		internal static Step? StepOf(string view)
		{
			switch (view)
			{
				case "wizard-1":
					return Step.Welcome;
				case "wizard-2":
					return Step.Characters;
				case "wizard-3":
					return Step.CycleGroups;
				case "wizard-4":
					return Step.Switching;
				case "wizard-5":
					return Step.PreviewSettings;
				case "wizard-6":
					return Step.StatusMarkers;
				case "wizard-7":
					return Step.LoginIntel;
				case "wizard-8":
					return Step.Done;
				default:
					return null;
			}
		}

		// A step page's built elements
		private static PageFromData.Built BuiltOf(object page)
		{
			switch (page)
			{
				case SetupWizardFoundPage found:
					return found.Built;
				case SetupWizardWelcomePage welcome:
					return welcome.Built;
				case CharactersPage characters:
					return characters.Built;
				case CycleGroupsPage groups:
					return groups.Built;
				case SetupWizardSwitchingPage switching:
					return switching.Built;
				case PreviewsPage settings:
					return settings.Built;
				case PreviewsMarkersPage markers:
					return markers.Built;
				case IntelPage intel:
					return intel.Built;
				default:
					return ((SetupWizardDonePage)page).Built;
			}
		}

		// The window at the wizard's size in a language, never laid out at a size of its own (no resize between steps: W1; FitHeight for a message line)
		private void SizeTo(string language)
		{
			SizeF size = WindowSizes.Of(WindowName, language) ?? SetupPage.Data.View("wizard-1").Size;
			this._grown = false;
			this.Dialog.ClientSize = this.Canvas.WindowToDevice(size);
		}

		/// <summary>A message line under one of the step's key boxes came, went or took another text: the step is laid out again, at the wizard's own size where that holds it.</summary>
		internal void LinesChanged()
		{
			this.RestHeight();
			this.Canvas.LayOut();
		}

		// The step's lines need more room than the window has: the window grows down to hold the step and its footer, at most to the ceiling, as
		// the settings window does for the Intel item's lines (MainForm.FitIntelHeight). Where the ceiling doesn't hold them, Step 4's body scrolls
		// and its footer stays whole (README section 3: a window taller than the ceiling)
		private void FitHeight()
		{
			SizeF laid = this.Canvas.LayoutResult?.Size ?? SizeF.Empty;
			int height = this.Canvas.WindowToDevice(new SizeF(laid.Width, Math.Min(laid.Height, LayoutPass.CeilingHeight))).Height;
			if (height > this.Dialog.ClientSize.Height)
			{
				this._grown = true;
				this.Dialog.ResizeOnScreen(() => this.Dialog.ClientSize = new Size(this.Dialog.ClientSize.Width, height));
			}

			if (this.Shown == Step.Switching && laid.Height > LayoutPass.CeilingHeight + 0.5f)
			{
				this.Canvas.ScrollPastCeiling(SetupWizardSwitchingPage.Body, true);
			}
		}

		private void RestHeight()
		{
			if (this._grown)
			{
				this.SizeTo(this.Canvas.Language);
				this.Canvas.ScrollPastCeiling(SetupWizardSwitchingPage.Body, false);
			}
		}

		// The canvas's scale changed (the window dragged to a screen of another DPI): the window at the wizard's size at the new scale, its
		// centre kept where it stood. A window dragged from 150 % to 100 % would otherwise stay at its 150 % size in px
		private void SizeAtNewScale()
		{
			Rectangle was = this.Dialog.Bounds;
			this.SizeTo(this.Canvas.Language);
			if (this.Dialog.Visible)
			{
				this.Dialog.Location = new Point(was.Left + ((was.Width - this.Dialog.Width) / 2), was.Top + ((was.Height - this.Dialog.Height) / 2));
			}
		}

		// The footer and title bar every step draws: the title bar moves the window, × is named Close for a screen reader (W43)
		private void BindChrome()
		{
			if (this.Built.Elements.TryGetValue(TitleBar, out Element top) && top is BoxElement bar)
			{
				bar.MovesWindowOnDrag = true;
			}

			this.Dialog.Text = this.Built.Elements.Values.OfType<LabelElement>().FirstOrDefault(l => l.Name.StartsWith("ms-title", StringComparison.Ordinal))?.Text ?? string.Empty;
			this.Bind(CloseX, this.CloseAsked);
			if (this.Built.Elements.TryGetValue(CloseX, out Element close))
			{
				close.ScreenReaderName = SetupPage.Filled(CloseNameRow, this.Canvas.Language);
			}

			this.BindStepBar();
			this.Bind(SkipButton, this.AskSkip);
			this.Bind(BackButton, this.Back);
			this.Bind(NextButton, this.Next);
			this.Bind(FinishButton, () => this.Finished?.Invoke());
			this.Bind(CloseButton, () => this.Left?.Invoke());
		}

		// The bar's pills: each step reached before, but the one shown, is a click away; one not reached yet does nothing. A step passed before
		// keeps its "✓" when the player goes back; the furthest one reached is not passed yet and keeps its number. The found screen has no bar
		private void BindStepBar()
		{
			if (!this.Built.Elements.TryGetValue(StepBar, out Element bar))
			{
				return;
			}

			Step shown = SetupWizardWindow.PillStep(this.Shown);
			Step furthest = SetupWizardWindow.PillStep(this._highestReached);
			foreach ((Element pill, Step step) in bar.Children.Zip(StepPills))
			{
				if (pill is BoxElement box && step != shown && step <= furthest)
				{
					box.ClickAction = () => this.JumpTo(step);
					if (step > shown && step < furthest)
					{
						this.DrawPassed(box, step);
					}
				}
			}
		}

		// The step whose pill stands for a step: Step 5's two tabs share one, so its second tab reached doesn't make Step 5 passed
		private static Step PillStep(Step step) => step == Step.StatusMarkers ? Step.PreviewSettings : step;

		// A pill the shown step's view draws as still to come, drawn as a passed one: as the last step's view, which draws every step before it
		// passed, draws the same pill. Both draw it at one size, so only its colours and its badge change. A screen reader says it as it says
		// a pill drawn passed: its name without its number
		private void DrawPassed(BoxElement pill, Step step)
		{
			ElementData passed = SetupPage.Data.View("wizard-8").Elements.First(e => e.Key == StepBar).Children[StepPills.ToList().IndexOf(step)];
			LabelElement[] drawn = pill.Children.OfType<LabelElement>().ToArray();
			LabelElement name = (LabelElement)PageFromData.Create(passed.Children[1], LayoutPass.LocaleText, this.Canvas.Language);
			drawn[0].DrawnAs = (BoxElement)PageFromData.Create(passed.Children[0], LayoutPass.LocaleText, this.Canvas.Language);
			drawn[1].Color = name.Color;
			pill.ScreenReaderName = name.Text;
		}

		// A step reached before, by its pill. Forward leaves the step shown as Next does (Step 5's suggested size is written: W24), back as Back does
		private void JumpTo(Step step)
		{
			if (step > this.Shown)
			{
				this.NextClicked?.Invoke(this.Shown);
			}

			this.ShowStep(step);
		}

		private void Bind(string key, Action act)
		{
			if (this.Built.Elements.TryGetValue(key, out Element element) && element is ButtonElement button)
			{
				button.Clicked += (sender, e) => act();
			}
		}

		// Esc and the title bar's close: on the found screen as Close (nothing decided), on a step as Skip setup (C7)
		private void CloseAsked()
		{
			if (this.Shown == Step.Found)
			{
				this.Left?.Invoke();
				return;
			}

			this.AskSkip();
		}

		// Skip setup? (C7): Skip setup leaves the wizard, Cancel stays on the step
		private void AskSkip()
		{
			bool skip;
			if (this.SkipQuestionRun != null)
			{
				skip = this.SkipQuestionRun();
			}
			else
			{
				string language = this.Canvas.Language;
				using (DialogWindow question = EngineMessages.BuildQuestion(SetupPage.Plain(SkipTitleRow, language), SetupPage.Plain(SkipMessageRow, language),
					SetupPage.Plain(SkipRow, language), SetupPage.Plain(CancelRow, language), false, IconName.MenuSetup))
				{
					// The engine's question answers Yes (Skip setup) or No (Cancel)
					DialogResult answer = this.SkipDialogRun != null ? this.SkipDialogRun(question) : EngineMessages.Show(question, this.Dialog);
					skip = answer == DialogResult.Yes;
				}
			}

			if (skip)
			{
				this.Left?.Invoke();
				return;
			}

			// The question closing gave the focus back to a key box it was asked over, which started a capture with no time limit
			this.Canvas.EndKeyCapture();
		}

		/// <summary>Back: the step before (Step 6 to Step 5's first tab while Status markers is unticked: W23).</summary>
		internal void Back()
		{
			Step step = this.Shown;
			if (step <= Step.Welcome)
			{
				return;
			}

			bool markers = this.StatusMarkersOn?.Invoke() ?? true;
			this.ShowStep(step == Step.LoginIntel && !markers ? Step.PreviewSettings : step - 1);
		}

		/// <summary>Next: the step after (Step 5's first tab to Step 6 while Status markers is unticked: W23).</summary>
		internal void Next()
		{
			Step step = this.Shown;
			if (step >= Step.Done)
			{
				return;
			}

			this.NextClicked?.Invoke(step);
			bool markers = this.StatusMarkersOn?.Invoke() ?? true;
			this.ShowStep(step == Step.PreviewSettings && !markers ? Step.LoginIntel : step + 1);
		}

		/// <summary>Step 5's tab strip: a tab chosen shows its step; Status markers, unticked, keeps the first (W23).</summary>
		internal void ChooseTab(int tab)
		{
			bool markers = this.StatusMarkersOn?.Invoke() ?? true;
			Step step = tab == 1 && markers ? Step.StatusMarkers : Step.PreviewSettings;
			if (step != this.Shown)
			{
				this.ShowStep(step);
				return;
			}

			// a refused tab: the strip shows the tab shown again
			this.ShowTab();
		}

		// Step 5's tab strip on the tab of the step shown (as PreviewsTabs.ShowTab puts each canvas's strip on its own tab): a strip starts on its
		// first tab, whichever its drawing shows, and a click on the tab it is on says nothing
		private void ShowTab()
		{
			if (this.Built.Elements.TryGetValue("tabstrip", out Element strip) && strip is TabStripElement tabs)
			{
				tabs.SelectedIndex = this.Shown == Step.StatusMarkers ? 1 : 0;
			}
		}
	}
}
