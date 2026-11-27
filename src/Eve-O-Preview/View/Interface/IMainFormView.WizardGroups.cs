using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// Where a group offered with a tick on the wizard's Cycle groups screen was found
	public enum LaunchGroupSource
	{
		// The EVE launcher's logs
		Launcher,
		// The profile brought in on the Bring in settings screen: one of its cycle groups, as it came in
		BroughtIn,
		// The wizard's own offer of a first group, made of the characters brought in, typed or open
		FirstGroup
	}

	// A group offered as a cycle group: a launch group of the EVE launcher, or a cycle group of a profile brought in, or the wizard's first group (`LaunchGroupSource.FirstGroup`, a tick makes it from the characters brought in, typed or open). Its name, the
	// characters a cycle group of it gets (those with a known name, as their window titles, in cycle order), every character seen in it as the player reads it (its name, or its id when no name is known), where it was found, and whether the wizard's tick for it is
	// set (it is a cycle group of the profile now)
	public sealed class LaunchGroupOffer
	{
		public LaunchGroupOffer(string name, IReadOnlyList<string> titles, IReadOnlyList<string> labels, LaunchGroupSource source = LaunchGroupSource.Launcher, bool ticked = false)
		{
			this.Name = name;
			this.Titles = titles;
			this.Labels = labels;
			this.Source = source;
			this.Ticked = ticked;
		}

		public string Name { get; }
		public IReadOnlyList<string> Titles { get; }
		public IReadOnlyList<string> Labels { get; }
		public LaunchGroupSource Source { get; }
		public bool Ticked { get; }

		// "Mining: Alpha Pilot, Bravo Pilot, 2100000003": the line of the tick box list
		public override string ToString()
		{
			return this.Name + ": " + string.Join(", ", this.Labels);
		}
	}

	// the offer of the launcher's launch groups, on the wizard's Cycle groups screen and behind the Cycle groups window's "Add from
	// launcher…". A view of its own beside IMainFormView; the presenter wires it when its view is one (MainFormPresenter.WireLaunchGroups).
	// PromptLaunchGroups runs its window through ShowModalDialog (ModalDialogSeam in a test)
	public interface ILaunchGroupsView
	{
		// The Cycle groups screen asks for the groups to offer whenever it lists them (the groups of a profile brought in too, and each with
		// its tick as it is now)
		Func<IReadOnlyList<LaunchGroupOffer>> WizardFoundGroupsRequested { get; set; }
		// A tick on that screen set (true: the group becomes a cycle group) or taken off (false: the cycle group the tick made goes)
		Action<LaunchGroupOffer, bool> WizardFoundGroupTicked { get; set; }
		// The Cycle groups window's "Add from launcher…"
		Action LaunchGroupsAddRequested { get; set; }
		// The window with a tick box for each group: the groups ticked on OK, null on Cancel
		IReadOnlyList<LaunchGroupOffer> PromptLaunchGroups(IReadOnlyList<LaunchGroupOffer> offers);
	}

	public partial interface IMainFormView
	{
		// The titles of the characters brought in, typed or open now (the Cycle groups screen is in the wizard's steps only while there is one)
		Func<IReadOnlyList<string>> WizardCharactersRequested { get; set; }
		// How many cycle groups the profile has (after a profile was brought in, the Cycle groups screen is in the steps while it has one)
		Func<int> WizardGroupCountRequested { get; set; }
	}
}
