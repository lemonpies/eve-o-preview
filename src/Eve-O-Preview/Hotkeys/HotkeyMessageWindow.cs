using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	sealed class HotkeyMessageWindow : NativeWindow, IDisposable
	{
		private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

		public HotkeyMessageWindow()
		{
			this.EnsureHandle();
		}

		public IntPtr EnsureHandle()
		{
			if (this.Handle == IntPtr.Zero)
			{
				var cp = new CreateParams
				{
					Parent = HWND_MESSAGE
				};
				this.CreateHandle(cp);
			}

			return this.Handle;
		}

		public void Dispose()
		{
			if (this.Handle != IntPtr.Zero)
			{
				this.DestroyHandle();
			}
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
