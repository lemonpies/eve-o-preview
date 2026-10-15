namespace EveOPreview
{
	/// <summary>
	/// Application controller
	/// </summary>
	public interface IApplicationController
	{
		IApplicationController RegisterView<TView, TPresenter>()
					where TPresenter : class, TView
					where TView : IView;

		IApplicationController RegisterInstance<T>(T instance);

		void Run<TPresenter>()
					where TPresenter : class, IPresenter;

		TService Create<TService>()
					where TService : class;
	}
}