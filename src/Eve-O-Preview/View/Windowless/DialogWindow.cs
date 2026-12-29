using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Windowless.Layout;
using MonitorClamping = EveOPreview.Services.MonitorClamping;

namespace EveOPreview.View.Windowless
{
	/// <summary>Which of the mock-up's two dialog shapes (README section 6).</summary>
	public enum DialogKind
	{
		// Every question or message that is not critical: the shape of the Profiles mock-up's dialogs 2a to 2c, no red button
		Message,
		// Delete, forget, reset: exactly the shape of the Profiles mock-up's "Reset to Defaults" dialog (2d), the warning square and the red
		// confirm button
		Critical,
	}

	/// <summary>
	/// A dialog in the mock-up dialog style, drawn by the engine (README section 6; 06-profiles.geometry.txt's dialogs; tokens.md "Dialog"):
	/// 368 wide with a 1 px border and tokens.md's window radius (8, round on Windows 11 by DWM); its own 32 px title bar (the icon square 16 px, 8 px in; the bold title 7 px after it; the close "×" in a
	/// 24 x 22 box 8 px from the right; a 1 px line at its bottom), which moves the window; the body with 10 px padding (the message wrapped
	/// at a line of 1.35, a text box 8 px below it); the 34 px footer (its 1 px line at the top) with the buttons on the right, 6 px apart, 8 px
	/// from the edge, the first the accept (a primary at least 74 wide, a danger one in a critical dialog). Enter is the accept, Esc and the
	/// close "×" the cancel. Its window size follows its content at 368 wide; other languages' sizes come from the layout tools
	/// </summary>
	public sealed partial class DialogWindow : Form
	{
		public const float DialogWidth = 368f;
		public const float Border = 1f;
		public const float WindowRadius = 8f;

		// The close "×"'s screen-reader name in English (row bbfa773e5a)
		internal const string EnglishCloseName = "Close";
		internal const string CloseNameRow = "bbfa773e5a";
		public const float TitleBarHeight = 32f;
		public const float FooterHeight = 34f;
		public const float BarPadding = 8f;
		public const float IconSize = 16f;
		public const float IconRadius = 4f;
		public const float GlyphSize = 10f;
		public const float TitleGap = 7f;
		public const float CloseWidth = 24f;
		public const float CloseHeight = 22f;
		public const float BodyPadding = 10f;
		public const float BodyGap = 8f;
		public const float MessageLine = 1.35f;
		public const float ButtonGap = 6f;
		public const float PrimaryMinWidth = 74f;

		// The title bar's name in the records' dialog and wizard views: ms-top, and dlg-top in 02's own dialogs (its Dummy preview among them)
		private static readonly string[] HostedTitleBars = { "ms-top", "dlg-top" };

		/// <summary>The gap between the window a dialog is shown beside and the dialog (ShowBeside).</summary>
		public const float BesideGap = 8f;

		private readonly Canvas _canvas;
		private readonly DialogKind _kind;
		private readonly BoxElement _frame;
		private readonly List<(ButtonElement Button, DialogResult Result)> _buttons = new List<(ButtonElement Button, DialogResult Result)>();
		private LabelElement _message;
		private TextFieldElement _field;
		private Element _custom;
		private SizeF _customSize;
		private float _width = DialogWidth;
		private float _buttonMin;
		private ButtonElement _left;
		private DialogResult _accept = DialogResult.OK;
		// The accept button (Enter's), or null: a dialog without one accepts on Enter as before
		private ButtonElement _acceptButton;
		// A hosted view's other button (BindHostedButtons), or null: the first focus of a destructive question (SafeHostedButton)
		private ButtonElement _hostedCancel;
		private DialogResult _cancel = DialogResult.Cancel;
		private bool _hostsView;
		private Form _besideOwner;
		// The window ShowOver stands the dialog at the top of (TopWithOwner), until it is on screen; null: none
		private Form _topOwner;
		// The code-made title bar and footer; null once a view is hosted, which draws its own
		private BoxElement _titleBar;
		private BoxElement _footer;
		// The "×" on screen: the code-made one, a hosted view's (BindHostedButtons), or null where the view draws none
		private ButtonElement _close;
		// EVE-O's original icon on the window (its taskbar button, Alt+Tab), the dialog's own: disposed with it; null where the resource is missing
		private readonly Icon _ownIcon;

		public DialogWindow(string title, DialogKind kind, IconName icon)
		{
			this._kind = kind;
			this.Text = title;
			this.FormBorderStyle = FormBorderStyle.None;
			this.StartPosition = FormStartPosition.CenterParent;
			this.ShowInTaskbar = false;
			this._ownIcon = MainForm.LoadOriginalIcon();
			if (this._ownIcon != null)
			{
				this.Icon = this._ownIcon;
			}

			this.AutoScaleMode = AutoScaleMode.None;
			this.KeyPreview = false;
			this._canvas = new Canvas { Dock = DockStyle.Fill, Background = Token.DialogBorder, WindowRadius = WindowRadius };
			this._canvas.EdgeColourChanged += this.CanvasEdgeColourChanged;
			this.Controls.Add(this._canvas);
			// Enter accepts as the accept button does, so not while that button is greyed or hidden
			this._canvas.AcceptAction = () =>
			{
				if (this._acceptButton == null || this._acceptButton.IsLive)
				{
					this.Finish(this._accept);
				}
			};
			this._canvas.CancelAction = () => this.Finish(this._cancel);
			this._canvas.ScaleChanged += this.CanvasScaleChanged;
			// A hosted view's window follows the height of the state shown (ViewStates.ShowView lays out another view)
			this._canvas.LayoutDone += this.CanvasLaidOut;

			Element root = this._canvas.Root;
			this._frame = root.Add(new BoxElement("Frame") { Fill = Token.WindowBack });
			this._titleBar = root.Add(new BoxElement("TitleBar") { Fill = Token.DialogTitleBack, BottomLine = Token.DialogTitleLine, MovesWindowOnDrag = true });
			bool critical = kind == DialogKind.Critical;
			this._titleBar.Add(new BoxElement("IconSquare")
			{
				Fill = critical ? Token.WarningIconBack : Token.DialogIconBack,
				Border = critical ? Token.WarningIconBorder : Token.DialogIconBorder,
				Radius = IconRadius,
			});
			this._titleBar.Add(new IconElement("IconGlyph", critical ? IconName.Warn : icon, critical ? Token.WarningIconGlyph : Token.DialogIconGlyph));
			this._titleBar.Add(new LabelElement("Title", title, FontRole.BodyBold, Token.DialogTitle));
			// Its screen-reader name "Close", row bbfa773e5a (the names for icon-only elements, 2026-12-07), in the window's language (a code-made
			// message or question is made in it); a caller may give another (CloseScreenReaderName)
			this._close = this._titleBar.Add(new ButtonElement("Close", string.Empty, ButtonStyle.Bare) { Icon = IconName.Cross, BareIconSize = IconRegistry.CrossWidth, LookVariant = "DialogClose", ScreenReaderName = DialogWindow.CloseNameIn(LocalizationExtensions.CurrentLanguage) });
			this._close.Clicked += (sender, e) => this.Finish(this._cancel);
			this._footer = root.Add(new BoxElement("Footer") { Fill = Token.DialogFooterBack, TopLine = Token.DialogFooterLine });
		}

		/// <summary>The dialog's canvas (the test seam reads its elements).</summary>
		public Canvas DialogCanvas => this._canvas;

		/// <summary>The close "×"'s screen-reader name in a language: row bbfa773e5a ("Close" in English).</summary>
		internal static string CloseNameIn(string language)
		{
			return TextAlternates.Text(new TextAlternate { Key = DialogWindow.CloseNameRow, Locale = "Windowless.t." + DialogWindow.CloseNameRow }, language, DialogWindow.EnglishCloseName);
		}

		/// <summary>
		/// The name a screen reader says for the close "×" (an icon-only element; README section 6): the one on screen, a hosted view's after
		/// HostView; null, and nothing to name, where a hosted view draws none
		/// </summary>
		public string CloseScreenReaderName
		{
			get => this._close?.ScreenReaderName;
			set
			{
				if (this._close != null)
				{
					this._close.ScreenReaderName = value;
				}
			}
		}

		/// <summary>The message (wrapped).</summary>
		public LabelElement AddMessage(string text)
		{
			this._message = this._canvas.Root.Add(new LabelElement("Message", text, FontRole.Body, Token.DialogMessage) { Wrap = true, LineFactor = MessageLine });
			return this._message;
		}

		/// <summary>
		/// A body of the window's own (a picker, 00 sections 6 and 7): its fixed size in the body's padding, the dialog's width, and the least
		/// width of every footer button. The body lays its parts out in its bounds (CustomBodyElement.LayoutParts)
		/// </summary>
		public T SetCustomBody<T>(T body, SizeF size, float dialogWidth, float buttonMin) where T : Element
		{
			this._custom = this._canvas.Root.Add(body);
			this._customSize = size;
			this._width = dialogWidth;
			this._buttonMin = buttonMin;
			return body;
		}

		/// <summary>A small button at the footer's left (it splits the footer, 00 4257-4258); it doesn't close the dialog.</summary>
		public ButtonElement AddFooterLeftButton(string name, string text)
		{
			this._left = this._canvas.Root.Add(new ButtonElement(name, text) { Small = true });
			return this._left;
		}

		/// <summary>The body's text box, below the message.</summary>
		public TextFieldElement AddTextField(string value, string placeholder)
		{
			this._field = this._canvas.Root.Add(new TextFieldElement("Field", value, placeholder));
			return this._field;
		}

		/// <summary>
		/// A footer button after the ones before it. The first one added is the accept (Enter): a primary button, or the red confirm of a
		/// critical dialog, at least 74 wide; the one marked cancel is Esc's and the close "×"'s answer
		/// </summary>
		public ButtonElement AddButton(string name, string text, DialogResult result, bool cancel = false)
		{
			bool accept = this._buttons.Count == 0;
			ButtonStyle style = !accept ? ButtonStyle.Normal : this._kind == DialogKind.Critical ? ButtonStyle.Danger : ButtonStyle.Primary;
			ButtonElement button = this._canvas.Root.Add(new ButtonElement(name, text, style));
			button.Clicked += (sender, e) => this.Finish(result);
			this._buttons.Add((button, result));
			if (accept)
			{
				this._accept = result;
				this._acceptButton = button;
			}

			if (cancel)
			{
				this._cancel = result;
			}

			return button;
		}

		/// <summary>
		/// A hosted view's buttons (DialogFromData): its accept button answers OK, as Enter; its other button and its "×" (close, the one
		/// CloseScreenReaderName names; either may be null) Cancel, as Esc
		/// </summary>
		internal void BindHostedButtons(ButtonElement accept, ButtonElement cancel, ButtonElement close)
		{
			this._accept = DialogResult.OK;
			this._acceptButton = accept;
			this._hostedCancel = cancel;
			this._cancel = DialogResult.Cancel;
			this._close = close;
			accept.Clicked += (sender, e) => this.Finish(DialogResult.OK);
			foreach (ButtonElement button in new[] { cancel, close }.Where(b => b != null))
			{
				button.Clicked += (sender, e) => this.Finish(DialogResult.Cancel);
			}

			// The drawn "×" is icon-only: named for a screen reader in the dialog's language (row bbfa773e5a) unless the record or the
			// caller named it
			if (close != null && string.IsNullOrEmpty(close.ScreenReaderName))
			{
				close.ScreenReaderName = DialogWindow.CloseNameIn(this.DialogCanvas.Language);
			}
		}

		/// <summary>The answer the dialog closed with (also a test's: the dialog is never shown in a test).</summary>
		public DialogResult Answer { get; private set; } = DialogResult.None;

		/// <summary>
		/// Test seam (/R-66, the coordinator's of 2026-12-07): when set, it takes the place of showing a dialog (ShowOver, so
		/// EngineMessages.Show and every page's dialog, and ShowBeside, step 6, whose answer it ignores: a dialog shown beside its owner
		/// answers later) and its answer is the dialog's; the test acts on the dialog's canvas meanwhile (DialogCanvas), never shown. Per
		/// thread, as each test runs on its own STA thread
		/// </summary>
		internal static Func<DialogWindow, IWin32Window, DialogResult> ShowHook
		{
			get => DialogWindow._showHook;
			set => DialogWindow._showHook = value;
		}

		[ThreadStatic]
		private static Func<DialogWindow, IWin32Window, DialogResult> _showHook;

		/// <summary>
		/// How many dialogs are open modally (ShowOver, under ShowHook too) on this thread: the settings window counts them as modal over it
		/// (MainForm.ModalWindowOpen), so the tray menu and the profile hotkeys switch no profile under one (1265a). Per thread, as ShowHook is
		/// </summary>
		internal static int OpenModalCount => DialogWindow._openModal;

		[ThreadStatic]
		private static int _openModal;

		/// <summary>
		/// ShowOver stands the dialog at its owner's top, centred across it (PlaceAtTop), in place of in its middle: 03's More settings, which
		/// grows down as its sections open. Every other dialog opens centred
		/// </summary>
		internal bool TopWithOwner { get; set; }

		/// <summary>Shows the dialog modally over its owner window and gives its answer (Answer); a page shows every engine dialog through here.</summary>
		public DialogResult ShowOver(IWin32Window owner)
		{
			this.FollowOwnersTopMost(owner);
			if (this.TopWithOwner && owner is Form top)
			{
				this._topOwner = top;
				this.StartPosition = FormStartPosition.Manual;
				// Its sections opened before it shows (a search hit in one): laid out again where the screen it opens on hasn't the room
				if (this._hostsView && this.RoomOnScreen() < this._canvas.LayoutResult?.Size.Height)
				{
					this._canvas.LayOut();
				}

				this.LayoutDialog();
				this.StandAtOwnersTop();
			}

			Func<DialogWindow, IWin32Window, DialogResult> hook = DialogWindow.ShowHook;
			DialogWindow._openModal++;
			try
			{
				if (hook != null)
				{
					this.Answer = hook(this, owner);
					return this.Answer;
				}

				this._staysClickable = DialogWindow.StaysClickable(Application.OpenForms.Cast<Form>());
				this.ShowDialog(owner);
				return this.Answer;
			}
			finally
			{
				// Closed, or the show threw: never counted open after it
				DialogWindow._openModal--;
				this._staysClickable = Array.Empty<Form>();
			}
		}

		/// <summary>
		/// Shows the dialog without blocking its owner (modeless: 02's Dummy preview, step 6): beside, BesideGap right of it and top aligned,
		/// moved into the work area where it would leave it (PlaceBeside); shown again while it is open, it comes to the front. It closes with
		/// Cancel when its owner hides (the settings window goes to the tray). Under ShowHook (the test seam) the hook takes the show's place, as
		/// for ShowOver
		/// </summary>
		public void ShowBeside(Form owner)
		{
			if (this._besideOwner != null)
			{
				this.Activate();
				return;
			}

			this._besideOwner = owner;
			owner.VisibleChanged += this.OwnerVisibleChanged;
			this.FollowOwnersTopMost(owner);
			Func<DialogWindow, IWin32Window, DialogResult> hook = DialogWindow.ShowHook;
			if (hook != null)
			{
				hook(this, owner);
				return;
			}

			this.LayoutDialog();
			this.StartPosition = FormStartPosition.Manual;
			this.Location = DialogWindow.PlaceBeside(owner.Bounds, this.Size, Screen.FromControl(owner).WorkingArea, owner.DeviceDpi / 96f);
			this.Show(owner);
		}

		// An owner that stays on top of other windows (the settings window with Always on top: its TopMost) keeps its dialog on top too: a
		// dialog that isn't would open behind it, out of the player's reach; over one that doesn't, a dialog kept from an earlier show doesn't
		// either (also under ShowHook, so a test reads it)
		private void FollowOwnersTopMost(IWin32Window owner)
		{
			if (owner is Form ownerForm)
			{
				this.TopMost = ownerForm.TopMost;
			}
		}

		// Shown, the dialog comes to the front and takes the activation, also when its owner was shown from the tray: a dialog that isn't on
		// top already goes on top for a moment, as DialogBase does; one on top over a topmost owner stays there
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			this._topOwner = null;
			if (this.Modal)
			{
				DialogWindow.EnableAgain(this._staysClickable);
			}

			if (!this.TopMost)
			{
				this.TopMost = true;
				this.TopMost = false;
			}

			this.Activate();
		}

		/// <summary>Where a window of a size goes beside its owner: BesideGap (at a scale) right of it, top aligned, kept inside a work area.</summary>
		public static Point PlaceBeside(Rectangle owner, Size size, Rectangle workArea, float scale)
		{
			int x = owner.Right + (int)Math.Round(BesideGap * scale, MidpointRounding.AwayFromZero);
			return MonitorClamping.Within(new Point(x, owner.Top), size, workArea);
		}

		/// <summary>Where a window of a size stands at its owner's top (TopWithOwner): centred across it, their tops level, kept inside a work area.</summary>
		public static Point PlaceAtTop(Rectangle owner, Size size, Rectangle workArea)
		{
			return MonitorClamping.Within(new Point(owner.Left + ((owner.Width - size.Width) / 2), owner.Top), size, workArea);
		}

		// The dialog at its size now stands at its owner's top while it opens (TopWithOwner); nothing once it is on screen, where the player may
		// have moved it
		private void StandAtOwnersTop()
		{
			if (this._topOwner != null)
			{
				this.Location = DialogWindow.PlaceAtTop(this._topOwner.Bounds, this.Size, Screen.FromControl(this._topOwner).WorkingArea);
			}
		}

		/// <summary>Test seam: the work area of the screen the dialog stands on, as if it were shown there; null: the shown dialog's own.</summary>
		internal Func<Rectangle> WorkAreaSeam { get; set; }

		// The work area of the screen the shown dialog stands on; null while it isn't shown
		private Rectangle? ShownWorkArea => this.WorkAreaSeam != null ? this.WorkAreaSeam()
			: this.Visible ? Screen.FromControl(this).WorkingArea : (Rectangle?)null;

		/// <summary>The window the dialog is about to be shown beside, told before the show (PreviewsTabs.ShowDummyBeside), so it opens at the size its screen has room for; null: none.</summary>
		internal Form OpensBeside { get; set; }

		/// <summary>The work area of the screen the dialog stands on, or, not shown yet, of the window it opens at the top of or beside; null: on none.</summary>
		internal Rectangle? WorkArea => this.ShownWorkArea
			?? ((this._topOwner ?? this.OpensBeside) is Form opener ? Screen.FromControl(opener).WorkingArea : (Rectangle?)null);

		// The height that screen has for the window, in logical px
		private float? RoomOnScreen()
		{
			return this.WorkArea?.Height / this._canvas.EngineScale;
		}

		// The scale the window was last placed at; null before it loaded
		private float? _placedScale;

		/// <summary>
		/// The shown dialog takes another size: one that grows past the work area of the screen it stands on moves back inside it (03's More
		/// settings, whose sections open downwards; the wizard's message lines). Not while its scale changes, which places it itself
		/// (CanvasScaleChanged)
		/// </summary>
		internal void ResizeOnScreen(Action resize)
		{
			// Its screen before it grows: grown at a screen's edge, it can lie for the larger part on the next one
			Rectangle? area = this.ShownWorkArea;
			Size was = this.Size;
			resize();
			bool grown = this.Width > was.Width || this.Height > was.Height;
			if (area.HasValue && grown && (this._placedScale ?? this._canvas.EngineScale) == this._canvas.EngineScale)
			{
				this.Location = MonitorClamping.Within(this.Location, this.Size, area.Value);
			}
		}

		// hid: a dialog shown beside it closes with it
		private void OwnerVisibleChanged(object sender, EventArgs e)
		{
			if (sender is Control owner && !owner.Visible && this.Answer == DialogResult.None)
			{
				this.Finish(DialogResult.Cancel);
			}
		}

		/// <summary>
		/// The dialog was answered (a button, Enter, Esc or the "×"), or closed another way (Alt+F4: Cancel); raised before it closes, also in a
		/// test, where the dialog is never shown (the font window puts the old font back on anything but OK)
		/// </summary>
		public event EventHandler<DialogResult> Finished;

		private void Finish(DialogResult result)
		{
			if (this._besideOwner != null)
			{
				this._besideOwner.VisibleChanged -= this.OwnerVisibleChanged;
			}

			this.CommitFocusedNumber();
			this.Answer = result;
			this.DialogResult = result;
			this.Finished?.Invoke(this, result);
			if (this.Modal || this.Visible)
			{
				this.Close();
			}
		}

		/// <summary>
		/// What the window's system close does (Alt+F4, the system menu's Close) in place of closing the window, or null: it closes, answering
		/// Cancel. The setup wizard asks Skip setup? there, as its Esc and its "×" do (C7)
		/// </summary>
		internal Action SystemCloseAsked { get; set; }

		// The system menu's Close (Alt+F4 sends it too), in the command word of WM_SYSCOMMAND (its low four bits are Windows' own)
		private const int SystemClose = 0xF060;

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == EveOPreview.Services.InteropConstants.WM_SYSCOMMAND && (m.WParam.ToInt64() & 0xFFF0) == DialogWindow.SystemClose
				&& this.SystemCloseAsked != null)
			{
				this.SystemCloseAsked();
				return;
			}

			base.WndProc(ref m);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			if (this._besideOwner != null)
			{
				this._besideOwner.VisibleChanged -= this.OwnerVisibleChanged;
			}

			if (this.Answer == DialogResult.None)
			{
				this.CommitFocusedNumber();
				this.Finished?.Invoke(this, DialogResult.Cancel);
			}

			base.OnFormClosed(e);
		}

		// A number typed in a number box that still has the focus (the box takes it when it loses the focus) is taken before the dialog is
		// answered or closed, however that happens: a button, Enter, Esc, the "×" or Alt+F4
		private void CommitFocusedNumber()
		{
			(this._canvas.FocusedElement as NumberBoxElement)?.Commit();
		}

		// The canvas's scale changed (the dialog moved to a screen of another DPI, also right after it was centred over its owner there): the
		// window takes its size at the new scale, a shown one's centre kept where it stood (one not shown yet is placed as it shows)
		private void CanvasScaleChanged(object sender, EventArgs e)
		{
			Point centre = new Point(this.Left + (this.Width / 2), this.Top + (this.Height / 2));
			this.LayoutDialog();
			if (this.Visible)
			{
				this.Location = new Point(centre.X - (this.Width / 2), centre.Y - (this.Height / 2));
			}

			// one still opening takes its place at its owner's top at the size of this scale
			this.StandAtOwnersTop();
			this._placedScale = this._canvas.EngineScale;
		}

		/// <summary>
		/// Lays every part out at the canvas's scale and language through LayoutPass, so the dialog grows by the same rules as a page: a longer
		/// button grows into the footer's free room, a longer title widens the dialog, the message wraps and makes it taller. The window takes the
		/// size the parts need. Called as the dialog loads, when it hosts a view or is shown beside its owner, and again when the canvas's scale
		/// changes (ScaleChanged)
		/// </summary>
		public void LayoutDialog()
		{
			if (this._hostsView)
			{
				this.LayoutResult = this._canvas.LayoutResult;
				// A canvas laid out at its window's size (the setup wizard's: one size per language, SetupWizardWindow.SizeTo, also at a new
				// scale) keeps the window's size: a step whose rows run past it scrolls them; the wizard alone grows it, for a message line (SetupWizardWindow.FitHeight)
				if (this._canvas.LaysOutAtOwnSize)
				{
					this.ClientSize = this._canvas.WindowToDevice(this._canvas.LayoutResult?.Size ?? this._canvas.LayoutView.Size);
				}

				return;
			}

			List<(string Name, string Text)> buttons = this._buttons.Select(b => (b.Button.Name, b.Button.Text)).ToList();
			ViewData view = DialogLayout.View(((LabelElement)this._canvas.Find("Title")).Text, this._message?.Text, this._field != null, buttons, this._width, this._custom != null ? this._customSize : SizeF.Empty, this._buttonMin, this._left != null ? (this._left.Name, this._left.Text) : null);
			LayoutPass pass = new LayoutPass(view, this._canvas.Language, (element, language) => element.Text.Source) { MeasureEveryText = true, ReportWhenRead = true };
			float width = pass.MeasureWidth();
			float height = pass.MeasureHeight(width);
			LayoutResult result = pass.Arrange(width, height);
			this.LayoutResult = result;
			RectangleF Place(string name) => result.Bounds[name];
			this._titleBar.Bounds = Place("TitleBar");
			RectangleF square = Place("IconSquare");
			this._canvas.Find("IconSquare").Bounds = square;
			this._canvas.Find("IconGlyph").Bounds = new RectangleF(square.Left + ((IconSize - GlyphSize) / 2f), square.Top + ((IconSize - GlyphSize) / 2f), GlyphSize, GlyphSize);
			this._close.Bounds = Place("Close");
			Element title = this._canvas.Find("Title");
			title.Bounds = Place("Title");
			title.LayoutLines = result.Lines["Title"];
			if (this._message != null)
			{
				this._message.Bounds = Place("Message");
				this._message.LayoutLines = result.Lines["Message"];
			}

			if (this._field != null)
			{
				this._field.Bounds = Place("Field");
			}

			if (this._custom != null)
			{
				this._custom.Bounds = Place("Custom");
				(this._custom as CustomBodyElement)?.LayoutParts();
			}

			this._footer.Bounds = Place("Footer");
			if (this._left != null)
			{
				this._left.Bounds = Place(this._left.Name);
				this._left.LayoutLines = result.Lines[this._left.Name];
			}
			foreach ((ButtonElement button, DialogResult _) in this._buttons)
			{
				button.Bounds = Place(button.Name);
				button.LayoutLines = result.Lines[button.Name];
			}

			SizeF size = result.Size;
			this._frame.Bounds = new RectangleF(Border, Border, size.Width - (2 * Border), size.Height - (2 * Border));
			this.ClientSize = this._canvas.WindowToDevice(size);
		}

		/// <summary>The last layout of the dialog's parts: their bounds, lines and report (the test seam's check reads it).</summary>
		public LayoutResult LayoutResult { get; private set; }

		/// <summary>
		/// A dialog view of a page's layout data (its own dialogs, at their own widths), built on the canvas by PageFromData in place of the
		/// run-time parts; its buttons and fields are found by their names in the data. window: its name in window-sizes.tsv ("06-profiles/
		/// dialog-new-profile"): its width in the language and its texts' forms there (E8); null: the view's own width
		/// </summary>
		public PageFromData.Built HostView(ViewData view, LayoutTexts texts = null, string window = null)
		{
			this.ClearForView(window);
			PageFromData.Built built = PageFromData.Build(this._canvas, view, texts);
			this.BindHostedTitleBar();
			this.LayoutDialog();
			return built;
		}

		/// <summary>
		/// A dialog of a page's views, one per state (06's import preview: 20 views of one window), built by ViewStates and shown as the view
		/// named first; showing another state (ViewStates.ShowView) lays the dialog out as that view, and the window takes its size, its top left
		/// kept. window: the page's name in window-sizes.tsv ("06-profiles"), whose views' names follow it ("06-profiles/" + the view's name);
		/// null: each view's own width
		/// </summary>
		public ViewStates HostStates(IReadOnlyList<ViewData> views, string first, LayoutTexts texts = null, string window = null)
		{
			this.ClearForView(window == null ? null : window + "/" + first);
			ViewStates states = ViewStates.Build(this._canvas, views, first, texts);
			this.BindHostedTitleBar();
			this.LayoutDialog();
			return states;
		}

		// A hosted view's own title bar moves the window, as the code-made one does; its "×" takes its own press (Canvas.PointerDown)
		private void BindHostedTitleBar()
		{
			foreach (BoxElement bar in DialogWindow.HostedTitleBars.Select(this._canvas.Find).OfType<BoxElement>())
			{
				bar.MovesWindowOnDrag = true;
			}
		}

		private void CanvasLaidOut(object sender, EventArgs e)
		{
			if (this._hostsView)
			{
				this.ResizeOnScreen(this.LayoutDialog);
			}
		}

		// The run-time parts go: the dialog lays out the view it hosts at the view's own size
		private void ClearForView(string window)
		{
			foreach (Element child in this._canvas.Root.Children.ToList())
			{
				this._canvas.Root.Remove(child);
			}

			this._buttons.Clear();
			this._message = null;
			this._field = null;
			this._custom = null;
			this._left = null;
			this._acceptButton = null;
			this._titleBar = null;
			this._footer = null;
			this._close = null;
			this._hostsView = true;
			this._canvas.Background = Token.DialogBorder;
			// The dialog takes the view's own size (06's New 368 x 110), never the form's first one
			this._canvas.LaysOutAtOwnSize = true;
			this._canvas.RoomOnScreen = this.RoomOnScreen;
			this._canvas.LayoutWindow = window;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);

			// Windows 11's round corners (8 px, tokens.md's window radius), on EVE-O's own window only, as the settings window asks for its own:
			// DWM then draws the round border too, in the drawn border's colour (Canvas.SystemRoundsCorners). Windows 10 refuses the corners and
			// Wine takes them without rounding anything (SystemCorners): there the window stays square, with no system border over the drawn one,
			// and only its inside is drawn round (Canvas.WindowRadius)
			this._canvas.SystemRoundsCorners = SystemCorners.Rounds(this.SetOwnWindowAttribute(DwmNativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, DwmNativeMethods.DWMWCP_ROUND));
			this.SetSystemBorder();
		}

		// The system border: in the canvas's border colour where DWM rounds the window, none elsewhere
		private void SetSystemBorder()
		{
			this.SetOwnWindowAttribute(DwmNativeMethods.DWMWA_BORDER_COLOR,
				this._canvas.SystemRoundsCorners ? DialogWindow.ColorRef(this._canvas.Palette[this._canvas.Background]) : DwmNativeMethods.DWMWA_COLOR_NONE);
		}

		/// <summary>A colour as the COLORREF (0x00BBGGRR) DWMWA_BORDER_COLOR takes.</summary>
		internal static int ColorRef(Color c)
		{
			return c.R | (c.G << 8) | (c.B << 16);
		}

		// The theme changed, or a hosted view has another border: the border DWM draws takes the new colour
		private void CanvasEdgeColourChanged(object sender, EventArgs e)
		{
			if (this.IsHandleCreated && this._canvas.SystemRoundsCorners)
			{
				this.SetSystemBorder();
			}
		}

		// The call's HRESULT (0: DWM took the attribute)
		private int SetOwnWindowAttribute(int attribute, int value)
		{
			try
			{
				return DwmNativeMethods.DwmSetWindowAttribute(this.Handle, attribute, ref value, sizeof(int));
			}
			catch (InvalidOperationException)
			{
				// The unit tests' stand-in for dwmapi (DwmNativeMethods.Sim) throws this when a test runs no simulated desktop: E_FAIL, not
				// taken; dwmapi itself answers with an HRESULT
				return unchecked((int)0x80004005);
			}
		}

		protected override void OnLoad(EventArgs e)
		{
			this.LayoutDialog();
			this.StandAtOwnersTop();
			this._placedScale = this._canvas.EngineScale;
			base.OnLoad(e);
			this.TakeFirstFocus();
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (disposing)
			{
				this._ownIcon?.Dispose();
			}
		}

		/// <summary>
		/// The focus as the dialog opens (OnLoad; the test seam): the text box first, else the accept button; in a hosted view its first text box
		/// (06's New, Duplicate and Rename draw its caret on). A text box focused so shows its ring, as every focused text box does
		/// (all-pages-text-box-selected-text.html 219-234; withdrew E12's caret alone); an accept button shows no mark until the keyboard is used
		/// (Canvas.FocusVisible)
		/// </summary>
		internal void TakeFirstFocus()
		{
			// An element focused before the dialog opened (a search hit in More settings) keeps the focus: laid out now, its scrolling body shows
			// it, and its hidden box takes the real focus the window's show may have moved
			Element focused = this._canvas.FocusedElement;
			if (focused != null && focused.IsLive && ReferenceEquals(focused.Canvas, this._canvas))
			{
				for (Element walk = focused.Parent; walk != null; walk = walk.Parent)
				{
					walk.ShowDescendant(focused);
				}

				Control hidden = focused.HiddenControl;
				if (hidden != null && hidden.CanFocus && !hidden.Focused)
				{
					hidden.Focus();
				}

				return;
			}

			// A hosted view takes its first text box; a hosted question whose accept is red (a destructive one: Delete, Reset, Overwrite) takes
			// its other button, so Enter right after it opens answers Cancel, as Esc does, and never confirms what can't be undone
			Element first = this._hostsView ? this._canvas.TabStops.FirstOrDefault(e => e is TextFieldElement) ?? this.SafeHostedButton()
				: (Element)this._field ?? (this._buttons.Count > 0 ? this._buttons[0].Button : null);
			this._canvas.FocusElement(first);
		}

		// A hosted view's cancel button when its accept is the danger one and the cancel can take the focus, else null
		private Element SafeHostedButton()
		{
			return (this._acceptButton != null && this._acceptButton.Style == ButtonStyle.Danger && this._hostedCancel != null && this._hostedCancel.IsLive)
				? this._hostedCancel
				: null;
		}
	}
}
