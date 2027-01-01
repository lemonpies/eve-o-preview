using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 08 About page's own rules (the hand half of page_code_gen.py's AboutPage, README 9.15): the Runtime values the program builds
	/// (D7, D8) through one settable source (D20), Copy version info writing the clipboard once through one settable action (D17) and
	/// telling the window how it went (the footer's line, D14, D15), and the GitHub link of the support line (D9)
	/// </summary>
	internal sealed partial class AboutPage
	{
		/// <summary>The address the support line's link opens (D9).</summary>
		internal const string GitHubUrl = "https://github.com/lemonpies/eve-bridgeview";

		// The Runtime card's value labels (08-about.layout.json: rt-v is the Version's, the other two are text rows of the locale)
		private const string VersionValue = "rt-v";
		private const string PlatformValue = "rt-v:a1084d46dd";
		private const string RuntimeValue = "rt-v:6e8c50243b";

		private AboutValues _values;
		private Func<AboutValues> _valueSource = AboutValues.Running;

		/// <summary>
		/// Where the Runtime values come from: the running program by default; a test and the pictures give the record's sample data
		/// (AboutValues.Sample). Set, the card shows the new values at once
		/// </summary>
		internal Func<AboutValues> ValueSource
		{
			get => this._valueSource;
			set
			{
				this._valueSource = value ?? AboutValues.Running;
				this.ShowValues();
			}
		}

		/// <summary>
		/// The one write to the clipboard (D17): the real Clipboard.SetText by default, which throws ExternalException while another program
		/// holds the clipboard; a test gives one that records the text or throws, so no test touches the real clipboard
		/// </summary>
		internal Action<string> ClipboardWrite { get; set; } = text => Clipboard.SetText(text);

		/// <summary>Copy version info was done: true when the text is on the clipboard, false when another program holds it (D14, D15).</summary>
		internal Action<bool> VersionInfoCopied { get; set; }

		/// <summary>The support line's link was activated: the address to open (D9); the window hands it to the presenter's OpenLink.</summary>
		internal Action<string> OpenLinkRequested { get; set; }

		/// <summary>The values the card shows now.</summary>
		internal AboutValues Shown => this._values;

		/// <summary>The card's three values from the source, written into their labels as program-built text (the same in every language).</summary>
		internal void ShowValues()
		{
			this._values = this._valueSource();
			this.Canvas.SetNodeText(VersionValue, this._values.Version);
			this.Canvas.SetNodeText(PlatformValue, this._values.Platform);
			this.Canvas.SetNodeText(RuntimeValue, this._values.Runtime);
		}

		// Copy version info (D17): one write attempt; the clipboard held by another program is an ExternalException, and shows the warning line
		private void CopyVersionInfo()
		{
			bool copied = true;
			try
			{
				this.ClipboardWrite(this._values.CopyText());
			}
			// Another program holds the clipboard (Clipboard.SetText throws ExternalException then); D15 shows its line instead of the copy's
			catch (ExternalException)
			{
				copied = false;
			}

			this.VersionInfoCopied?.Invoke(copied);
		}

		private partial void Bound()
		{
			this.CopyVersionInfoClicked = this.CopyVersionInfo;
			this.Find<LinkElement>("lnk").Activated += (sender, e) => this.Raise(() => this.OpenLinkRequested?.Invoke(GitHubUrl));
			// The EULA cards' bullets are text to read: no list holds them and nothing acts on them, so the pointer lights none
			foreach (ListRowElement bullet in this.Built.Elements.Values.OfType<ListRowElement>().Where(row => row.List == null))
			{
				bullet.ReadOnly = true;
			}

			this.ShowValues();
		}
	}
}
