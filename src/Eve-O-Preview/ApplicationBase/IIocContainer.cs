using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;

namespace EveOPreview
{
	/// <summary>
	/// Generic interface for an Inversion Of Control container
	/// </summary>
	public interface IIocContainer
	{
		void Register<TService, TImplementation>()
			where TImplementation : TService;
		void Register(Type serviceType, Assembly container);
		void Register<TService>();
		void Register<TService>(Expression<Func<TService>> factory);
		void RegisterInstance<TService>(TService instance);
		TService Resolve<TService>();
		object Resolve(Type serviceType);
		bool IsRegistered<TService>();
	}
}