using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	// A window's AppUserModelID (an installed web app's window has its own, while it runs as the browser's process), for
	// the Other programs tab's "app window" match. Read from the window's shell property store: window metadata, no process
	// handle. Only ever asked for another program's window, never an EVE client's (see ThumbnailManager, ProcessMonitor).
	static partial class Shell32NativeMethods
	{
		[ComImport]
		[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IPropertyStore
		{
			[PreserveSig]
			int GetCount(out uint count);
			[PreserveSig]
			int GetAt(uint index, out PropertyKey key);
			[PreserveSig]
			int GetValue(ref PropertyKey key, out PropVariant value);
			[PreserveSig]
			int SetValue(ref PropertyKey key, ref PropVariant value);
			[PreserveSig]
			int Commit();
		}

		[StructLayout(LayoutKind.Sequential, Pack = 4)]
		private struct PropertyKey
		{
			public Guid FormatId;
			public uint PropertyId;
		}

		// PROPVARIANT: 16 bytes on x86, 24 on x64; the room of the larger one either way
		[StructLayout(LayoutKind.Explicit, Size = 24)]
		private struct PropVariant
		{
			[FieldOffset(0)]
			public ushort VarType;
			[FieldOffset(8)]
			public IntPtr Pointer;
		}

		private const ushort VT_LPWSTR = 31;

		// PKEY_AppUserModel_ID
		private static readonly Guid AppUserModelFormat = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
		private const uint AppUserModelIdProperty = 5;

		private static readonly Guid PropertyStoreId = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");


		// The window's AppUserModelID, or null (none set, or not readable here, e.g. under Wine). Only while the window
		// still belongs to processId, the other program's process it was found in: a handle Windows has given to a new
		// window since (an EVE client's, say) is never read. isKnownEveClient: whether a process id is one of the EVE clients
		// EVE-O knows (ThumbnailManager); null where the caller has left EVE's processes out by their name already
		// (ProcessMonitor.GetProgramWindows)
		public static string GetAppUserModelId(IntPtr window, int processId, Func<int, bool> isKnownEveClient = null)
		{
			if (window == IntPtr.Zero)
			{
				return null;
			}

			User32NativeMethods.GetWindowThreadProcessId(window, out uint owner);
			if ((processId <= 0) || (owner != (uint)processId))
			{
				return null;
			}

			// Right before the read: never a window of an EVE client EVE-O knows, should Windows have given the recorded
			// process id to that client since the window was found
			if ((isKnownEveClient != null) && isKnownEveClient((int)owner))
			{
				return null;
			}

			IPropertyStore store = null;
			try
			{
				Guid iid = Shell32NativeMethods.PropertyStoreId;
				if ((Shell32NativeMethods.SHGetPropertyStoreForWindow(window, ref iid, out store) != 0) || (store == null))
				{
					return null;
				}

				PropertyKey key = new PropertyKey { FormatId = Shell32NativeMethods.AppUserModelFormat, PropertyId = Shell32NativeMethods.AppUserModelIdProperty };
				if (store.GetValue(ref key, out PropVariant value) != 0)
				{
					return null;
				}

				try
				{
					return ((value.VarType == Shell32NativeMethods.VT_LPWSTR) && (value.Pointer != IntPtr.Zero)) ? Marshal.PtrToStringUni(value.Pointer) : null;
				}
				finally
				{
					Shell32NativeMethods.PropVariantClear(ref value);
				}
			}
			catch (Exception)
			{
				// No shell property store here (Wine), or the window is gone
				return null;
			}
			finally
			{
				if (store != null)
				{
					Marshal.ReleaseComObject(store);
				}
			}
		}
	}
}
