using System;
using System.Linq.Expressions;
using System.Reflection;
using LightInject;

namespace EveOPreview
{
	// Adapts LighInject to the generic IoC interface
	sealed class LightInjectContainer : IIocContainer
	{
		// Lives for the process, never disposed
		private readonly ServiceContainer _container;

		public LightInjectContainer()
		{
			// Constructor injection only. With property injection on (LightInject's default), every settable Func<T> property of a
			// type the container builds got a factory that resolves T: MainFormPresenter's test seam WizardWindowShowing (Func<bool>)
			// threw "Unable to resolve type: System.Boolean" when the settings window was first shown (lab r144), and the character
			// import's clock was replaced. No EVE-O type takes a service through a property
			this._container = new ServiceContainer(new ContainerOptions { EnablePropertyInjection = false });
		}

		public bool IsRegistered<TService>()
		{
			return this._container.CanGetInstance(typeof(TService), "");
		}

		public void Register(Type serviceType, Assembly container)
		{
			if (!serviceType.IsInterface)
			{
				this._container.Register(serviceType, new PerContainerLifetime());
				return;
			}

			if (serviceType.IsInterface && serviceType.IsGenericType)
			{
				this._container.RegisterAssembly(container, (st, it) => st.IsConstructedGenericType && st.GetGenericTypeDefinition() == serviceType);
			}
			else
			{
				foreach (TypeInfo implementationType in container.DefinedTypes)
				{
					if (!implementationType.IsClass || implementationType.IsAbstract)
					{
						continue;
					}

					if (serviceType.IsAssignableFrom(implementationType))
					{
						this._container.Register(serviceType, implementationType, new PerContainerLifetime());
					}
				}
			}
		}

		public void Register<TService>()
		{
			this.Register(typeof(TService), typeof(TService).Assembly);
		}

		public void Register<TService, TImplementation>()
					where TImplementation : TService
		{
			this._container.Register<TService, TImplementation>();
		}

		public void Register<TService>(Expression<Func<TService>> factory)
		{
			Func<TService> compiled = factory.Compile();
			this._container.Register<TService>(f => compiled());
		}


		public void RegisterInstance<TService>(TService instance)
		{
			this._container.RegisterInstance(instance);
		}

		public TService Resolve<TService>()
		{
			return this._container.GetInstance<TService>();
		}

		public object Resolve(Type serviceType)
		{
			return this._container.GetInstance(serviceType);
		}
	}
}