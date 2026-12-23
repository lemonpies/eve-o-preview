using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "General" page: what it holds that is built with the page (the check boxes of Start that moved to it are read in
	// SaveApplicationSettings with the rest). The settings that came from the Windows and CPU page keep their save paths
	public partial class MainFormPresenter
	{
		private void InitProfileGeneral()
		{
			this.View.PriorityBoostEnabledChanged = this.UserEdit<bool>(this.SavePriorityBoostEnabled);
			this.View.PriorityBoostNextInCycleChanged = this.UserEdit<bool>(this.SavePriorityBoostNextInCycle);
			this.View.EveOPriorityHighChanged = this.UserEdit<bool>(this.SaveEveOPriorityHigh);
			this.View.CycleKeepStackOrderChanged = this.UserEdit<bool>(this.SaveCycleKeepStackOrder);
		}

		private void PushProfileGeneralToView()
		{
			this.View.PriorityBoostEnabled = this._configuration.PriorityBoostEnabled;
			this.View.PriorityBoostNextInCycle = this._configuration.PriorityBoostNextInCycle;
			this.View.EveOPriorityHigh = this._configuration.EveOPriorityHigh;
			this.View.CycleKeepStackOrder = this._configuration.CycleKeepStackOrder;
			this.PushFirstHotkeysToView();
			this.View.SetHotkeysOffSettings(this._configuration.CaretDisable, this._configuration.ContextualDisable);
			this.View.SetSwitchKeysWithHeldModifiers(this._configuration.SwitchKeysWithHeldModifiers);
			this.View.SetCharacterHotkeysWithHeldModifiers(this._configuration.CharacterHotkeysWithHeldModifiers);
		}

		private async void SavePriorityBoostEnabled(bool enabled)
		{
			this._configuration.PriorityBoostEnabled = enabled;
			this.Previews()?.ApplyPriorityBoost();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SavePriorityBoostNextInCycle(bool enabled)
		{
			this._configuration.PriorityBoostNextInCycle = enabled;
			this.Previews()?.ApplyPriorityBoost();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEveOPriorityHigh(bool enabled)
		{
			this._configuration.EveOPriorityHigh = enabled;
			this.Previews()?.ApplyEveOPriority();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveCycleKeepStackOrder(bool enabled)
		{
			this._configuration.CycleKeepStackOrder = enabled;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
