using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitPriority()
		{
			this.View.PriorityBoostEnabledChanged = this.UserEdit<bool>(this.SavePriorityBoostEnabled);
			this.View.DefaultCoreAffinityChanged = this.UserEdit<string>(this.SaveDefaultCoreAffinity);
			this.View.PriorityBoostNextInCycleChanged = this.UserEdit<bool>(this.SavePriorityBoostNextInCycle);
			this.View.EveOPriorityHighChanged = this.UserEdit<bool>(this.SaveEveOPriorityHigh);
		}

		private void PushPriorityToView()
		{
			this.View.PriorityBoostEnabled = this._configuration.PriorityBoostEnabled;
			this.View.DefaultCoreAffinity = this._configuration.DefaultCoreAffinity;
			this.View.PriorityBoostNextInCycle = this._configuration.PriorityBoostNextInCycle;
			this.View.EveOPriorityHigh = this._configuration.EveOPriorityHigh;
		}

		private async void SavePriorityBoostEnabled(bool enabled)
		{
			this._configuration.PriorityBoostEnabled = enabled;
			await this._mediator.Send(new SaveConfiguration());
		}

		// The picker's text: empty for "All cores", else the 0 and 1 of the cores (with any cores beyond the shown ones kept)
		private async void SaveDefaultCoreAffinity(string mask)
		{
			this._configuration.DefaultCoreAffinity = mask;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SavePriorityBoostNextInCycle(bool enabled)
		{
			this._configuration.PriorityBoostNextInCycle = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEveOPriorityHigh(bool enabled)
		{
			this._configuration.EveOPriorityHigh = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
