using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The window appears only once it is drawn (on a first launch the settings window showed holes with the program behind them for 300 to
	// 800 ms while its controls were created, laid out and painted). A window with a gate shows with Opacity 0 when it first becomes
	// visible: WinForms makes it a layered window, which still receives WM_PAINT and draws all its controls into its own bitmap, but shows
	// nothing. At the first idle of the message loop (every pending paint and posted message is done by then) the gate lays the window out,
	// paints it and gives back its opacity in one step. A time cap shows it anyway when the idle does not come, so no failure can leave the
	// window invisible. Only EVE-O's own windows get a gate, never a window of another process
	internal sealed class FirstShowGate
	{
		/// <summary>How long the window may stay invisible before it is shown anyway.</summary>
		internal const int DefaultCapMs = 1000;

		/// <summary>The cap in milliseconds. A field for a test to set (read when the gate begins).</summary>
		internal int CapMs = FirstShowGate.DefaultCapMs;

		private readonly Form _form;
		private Timer _capTimer;
		private double _opacity;

		internal FirstShowGate(Form form)
		{
			this._form = form;
		}

		/// <summary>True once the window became visible for the first time and the gate took over.</summary>
		internal bool Begun { get; private set; }

		/// <summary>True once the window was given back its opacity (by the idle, the cap or a test).</summary>
		internal bool Revealed { get; private set; }

		/// <summary>Set by a test: told every value a form's SetVisibleCore passes to <see cref="OnSetVisible"/>, so the forms' wiring can be tested without showing one.</summary>
		internal Action<bool> VisibleSeen = null;

		/// <summary>
		/// What a form's SetVisibleCore does: the first time the window becomes visible it goes invisible, its handle is created and it is laid out,
		/// and only then is the base call made (<paramref name="setVisibleBase"/>), which creates the controls' handles and shows the window.
		/// </summary>
		internal void OnSetVisible(bool value, Action<bool> setVisibleBase)
		{
			this.VisibleSeen?.Invoke(value);
			if (value)
			{
				this.Begin();
				this.Prepare();
			}

			setVisibleBase(value);
		}

		// The window has its handle and its layout before it is shown, with its opacity at 0: all of this work stays out of sight
		private void Prepare()
		{
			if (this._form.IsDisposed)
			{
				return;
			}

			if (!this._form.IsHandleCreated)
			{
				_ = this._form.Handle;
			}

			this._form.PerformLayout();
		}

		/// <summary>The window becomes visible for the first time: it goes invisible until it is drawn. Does nothing after the first call.</summary>
		internal void Begin()
		{
			if (this.Begun)
			{
				return;
			}

			this.Begun = true;
			this._opacity = this._form.Opacity;
			this._form.Opacity = 0;
			Application.Idle += this.OnIdle;
			this._form.Disposed += this.OnDisposed;
			this._capTimer = new Timer { Interval = Math.Max(1, this.CapMs) };
			this._capTimer.Tick += this.OnCap;
			this._capTimer.Start();
		}

		/// <summary>Lays the window out, paints it and gives back its opacity. Does nothing after the first call.</summary>
		internal void Reveal()
		{
			if (!this.Begun || this.Revealed)
			{
				return;
			}

			this.Revealed = true;
			this.Detach();
			if (this._form.IsDisposed)
			{
				return;
			}

			try
			{
				this._form.PerformLayout();
				if (this._form.IsHandleCreated && this._form.Visible)
				{
					this._form.Refresh();
				}
			}
			finally
			{
				// Whatever the layout or paint did, the window is shown
				this._form.Opacity = this._opacity;
			}
		}

		private void OnIdle(object sender, EventArgs e)
		{
			this.Reveal();
		}

		private void OnCap(object sender, EventArgs e)
		{
			this.Reveal();
		}

		private void OnDisposed(object sender, EventArgs e)
		{
			this.Detach();
		}

		private void Detach()
		{
			Application.Idle -= this.OnIdle;
			this._form.Disposed -= this.OnDisposed;
			if (this._capTimer != null)
			{
				this._capTimer.Stop();
				this._capTimer.Dispose();
				this._capTimer = null;
			}
		}
	}
}