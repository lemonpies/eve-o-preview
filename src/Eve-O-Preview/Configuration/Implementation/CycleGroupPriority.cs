using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// The priority group: at most one cycle group of a profile resumes where it left off (KeepPlace, the stored name, kept). Every
	// writer of KeepPlace goes through here, so the profile load, a tick and an import can't differ:
	// - the load (ThumbnailConfiguration.ApplyRestrictions): the topmost group of the list that has it keeps it, every later one loses it;
	// - a tick for a group (the group settings' box, the New group question's box): that group gets it and every other group loses it;
	// - groups brought in beside the ones there are (Import cycle groups, the wizard's tick of a group the profile brought in came with):
	//   the first incoming group, in the import's order, that has it takes it, the existing group that had it loses it, and later
	//   incoming ones come in without it. An import in which no incoming group has it leaves the existing one alone.
	public static class CycleGroupPriority
	{
		// The load: the topmost group that has it keeps it. A null entry is skipped (the load removes those first)
		public static void KeepTopmost(IEnumerable<CycleGroupConfiguration> groups)
		{
			bool taken = false;
			foreach (CycleGroupConfiguration group in groups.Where(group => group != null))
			{
				if (group.KeepPlace && taken)
				{
					group.KeepPlace = false;
				}

				taken |= group.KeepPlace;
			}
		}

		// A tick: on gives the group the priority and takes it from every other group of groups; off takes it from the group only
		public static void Set(IEnumerable<CycleGroupConfiguration> groups, CycleGroupConfiguration group, bool on)
		{
			if (on)
			{
				foreach (CycleGroupConfiguration other in groups.Where(other => (other != null) && !ReferenceEquals(other, group)))
				{
					other.KeepPlace = false;
				}
			}

			group.KeepPlace = on;
		}

		// Groups brought in: groups holds the existing groups and the incoming ones; incoming lists each incoming group, in the import's
		// order, with whether it had the priority where it came from
		public static void BringIn(IEnumerable<CycleGroupConfiguration> groups, IEnumerable<(CycleGroupConfiguration Group, bool Priority)> incoming)
		{
			CycleGroupConfiguration first = null;
			foreach ((CycleGroupConfiguration group, bool priority) in incoming)
			{
				group.KeepPlace = false;
				if (priority && (first == null))
				{
					first = group;
				}
			}

			if (first != null)
			{
				CycleGroupPriority.Set(groups, first, true);
			}
		}
	}
}
