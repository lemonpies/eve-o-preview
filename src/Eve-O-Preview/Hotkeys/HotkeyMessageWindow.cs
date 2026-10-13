using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	sealed class HotkeyMessageWindow : NativeWindow
	{
		private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);
		private bool _handleCreated;

		public HotkeyMessageWindow()
		{
		}

		public IntPtr EnsureHandle()
		{
			if (this.Handle == IntPtr.Zero)
			{
				if (this._handleCreated)
				{
					throw new InvalidOperationException("Hotkey message window cannot be recreated.");
				}

				var cp = new CreateParams
				{
					Parent = HWND_MESSAGE
				};
				this.CreateHandle(cp);
				this._handleCreated = true;
			}

			return this.Handle;
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == (int)HotkeyHandlerNativeMethods.WM_HOTKEY)
			{
				if (HotkeyHandler.ProcessHotkey(ref m))
				{
					m.Result = IntPtr.Zero;
					return;
				}
			}

			base.WndProc(ref m);
		}

		internal void ProcessMessage(ref Message m)
		{
			this.WndProc(ref m);
		}
	}
}
