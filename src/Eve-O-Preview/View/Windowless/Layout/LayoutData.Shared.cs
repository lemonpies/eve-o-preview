using System.Reflection;

namespace EveOPreview.View.Windowless.Layout
{
	// EVE-O's own records, read once and shared: a page, its tables' companion records, its one-element look-ups and the wizard's steps read
	// the same record (07-setup was read up to six times, 03-characters and 04-cycle-groups twice). A record is read, never changed: a view
	// is copied before anything changes it (ViewStates.Copy)
	public sealed partial class LayoutData
	{
		private static readonly SharedRecords<LayoutData> Shared = new SharedRecords<LayoutData>(page => LayoutData.Read(page));

		/// <summary>
		/// A page's built-in layout data: with no assembly named, EVE-O's own record shared by every reader, read once (Read) while it is in
		/// use; from an assembly named (the layout tools' sweeps), read anew for the caller
		/// </summary>
		public static LayoutData Load(string page, Assembly assembly = null)
		{
			return (assembly == null) ? LayoutData.Shared.Get(page) : LayoutData.Read(page, assembly);
		}

		/// <summary>
		/// Lets go of the shared records (the settings window hidden to the tray): one nothing holds any more goes with the next collection;
		/// one a page still holds is shared again, never read beside it
		/// </summary>
		public static void ReleaseShared()
		{
			LayoutData.Shared.Release();
		}

		/// <summary>How many records the shared cache holds itself (test seam).</summary>
		internal static int SharedHeldCount => LayoutData.Shared.HeldCount;
	}
}
