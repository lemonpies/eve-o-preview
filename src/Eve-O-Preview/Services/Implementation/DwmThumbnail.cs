using System;
using System.Runtime.InteropServices;
using EveOPreview.Services.Interop;

namespace EveOPreview.Services.Implementation
{
	class DwmThumbnail : IDwmThumbnail
	{
		#region Private fields
		private readonly IWindowManager _windowManager;
		private IntPtr _handle;
		private DWM_THUMBNAIL_PROPERTIES _properties;
		#endregion

		public DwmThumbnail(IWindowManager windowManager)
		{
			this._windowManager = windowManager;
			this._handle = IntPtr.Zero;
		}

		public bool IsRegistered => this._handle != IntPtr.Zero;

		// Why the last Register holds no handle, for the preview's log row (LiveThumbnailView): "composition-off", or the
		// exception's type and HRESULT; null after a Register that worked
		internal string LastRegisterError { get; private set; }

		public void Register(IntPtr destination, IntPtr source)
		{
			this.LastRegisterError = null;
			this._properties = new DWM_THUMBNAIL_PROPERTIES();
			this._properties.dwFlags = DWM_TNP_CONSTANTS.DWM_TNP_VISIBLE
									  + DWM_TNP_CONSTANTS.DWM_TNP_OPACITY
									  + DWM_TNP_CONSTANTS.DWM_TNP_RECTDESTINATION
									  + DWM_TNP_CONSTANTS.DWM_TNP_SOURCECLIENTAREAONLY;
			this._properties.opacity = 255;
			this._properties.fVisible = true;
			this._properties.fSourceClientAreaOnly = true;

			if (!this._windowManager.IsCompositionEnabled)
			{
				this.LastRegisterError = "composition-off";
				return;
			}

			try
			{
				this._handle = DwmNativeMethods.DwmRegisterThumbnail(destination, source);
			}
			catch (ArgumentException ex)
			{
				// This exception is raised if the source client is already closed
				// Can happen on a really slow CPU's that the window is still being
				// listed in the process list yet it already cannot be used as
				// a thumbnail source
				this._handle = IntPtr.Zero;
				this.LastRegisterError = DwmThumbnail.Describe(ex);
			}
			catch (COMException ex)
			{
				// This exception is raised if DWM is suddenly not available
				// (f.e. when switching between Windows user accounts)
				this._handle = IntPtr.Zero;
				this.LastRegisterError = DwmThumbnail.Describe(ex);
			}
			catch (NotImplementedException ex)
			{
				// Wine: its DwmRegisterThumbnail is a stub that returns E_NOTIMPL, which PreserveSig = false turns into this,
				// not a COMException, and it ended EVE-O at the first preview (review bin 3, p06, finding 3). The preview's
				// dwm-refused row names it; the next refresh tries again, as after a COMException
				this._handle = IntPtr.Zero;
				this.LastRegisterError = DwmThumbnail.Describe(ex);
			}
		}

		private static string Describe(Exception ex)
		{
			return ex.GetType().Name + " 0x" + ex.HResult.ToString("X8");
		}

		public void Unregister()
		{
			if ((!this._windowManager.IsCompositionEnabled) || (this._handle == IntPtr.Zero))
			{
				return;
			}

			try
			{
				DwmNativeMethods.DwmUnregisterThumbnail(this._handle);
			}
			// Handle is stale or invalid (E_INVALIDARG): nothing to unregister
			catch (ArgumentException)
			{
			}
			catch (COMException)
			{
				// This exception is raised when DWM is not available for some reason
			}

			this._handle = IntPtr.Zero;
		}

		public void Move(int left, int top, int right, int bottom)
		{
			this._properties.rcDestination = new RECT(left, top, right, bottom);
		}

		public void Update()
		{
			if ((!this._windowManager.IsCompositionEnabled) || (this._handle == IntPtr.Zero))
			{
				return;
			}

			try
			{
				DwmNativeMethods.DwmUpdateThumbnailProperties(this._handle, this._properties);
			}
			catch (ArgumentException)
			{
				// This exception will be thrown if the EVE client disappears while this method is running
			}
			catch (COMException)
			{
				// This exception is raised when DWM is not available for some reason
			}
		}
	}
}
