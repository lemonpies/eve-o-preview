using MediatR;

namespace EveOPreview.Mediator.Messages
{
	// A cycle key of the group had nowhere to go, and open clients of the group are left out of the cycle (see CycleExclusionNotice)
	sealed class CycleGroupAllExcluded : INotification
	{
		public CycleGroupAllExcluded(string group)
		{
			this.Group = group;
		}

		public string Group { get; }
	}
}
