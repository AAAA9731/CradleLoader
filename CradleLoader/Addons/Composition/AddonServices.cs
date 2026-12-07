using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CradleLoader.Addons.Composition
{
    internal enum AddonServiceLifetime
    {
        Singleton,
        Transient,
    }

    /// <summary>标在实现 <see cref="IAddonModule"/> 的类上，让 Addons 找到它。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class AddonModuleAttribute : Attribute { }

    /// <summary>模组的服务登记入口，实现它并标上 <see cref="AddonModuleAttribute"/>。</summary>
    public interface IAddonModule
    {
        /// <summary>在这里登记服务。</summary>
        void Configure(AddonServiceCollection services);
    }

    /// <summary>服务登记表，登记的服务注入给回调所在的类。</summary>
    public sealed class AddonServiceCollection
    {
        private readonly Dictionary<Type, AddonServiceDescriptor> descriptors =
            new Dictionary<Type, AddonServiceDescriptor>();

        /// <summary>登记一个已经建好的单例。</summary>
        public void AddSingleton<TService>(TService instance) where TService : class
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            Add(new AddonServiceDescriptor(typeof(TService), instance.GetType(), AddonServiceLifetime.Singleton, instance));
        }

        /// <summary>登记一个单例服务，第一次取时新建 <typeparamref name="TImplementation"/>，之后都给同一个实例。只有按 TService 取服务才拿到同一个实例；构造参数写的是 TImplementation 时会另建一个新实例。</summary>
        public void AddSingleton<TService, TImplementation>()
            where TImplementation : class, TService =>
            Add(new AddonServiceDescriptor(
                typeof(TService), typeof(TImplementation), AddonServiceLifetime.Singleton, null));

        /// <summary>登记一个瞬态服务，每次取服务都新建一个 <typeparamref name="TImplementation"/>。</summary>
        public void AddTransient<TService, TImplementation>()
            where TImplementation : class, TService =>
            Add(new AddonServiceDescriptor(
                typeof(TService), typeof(TImplementation), AddonServiceLifetime.Transient, null));

        /// <summary>整份并入另一份登记；有一个服务已登记过就整份不并入并抛出。</summary>
        internal void AddRange(AddonServiceCollection other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            foreach (Type serviceType in other.descriptors.Keys)
            {
                if (descriptors.ContainsKey(serviceType))
                {
                    throw new InvalidOperationException(
                        "Service '" + serviceType.FullName + "' is already registered.");
                }
            }

            foreach (AddonServiceDescriptor descriptor in other.descriptors.Values)
            {
                Add(descriptor);
            }
        }

        private void Add(AddonServiceDescriptor descriptor)
        {
            if (descriptors.ContainsKey(descriptor.ServiceType))
            {
                throw new InvalidOperationException(
                    "Service '" + descriptor.ServiceType.FullName + "' is already registered.");
            }

            descriptors.Add(descriptor.ServiceType, descriptor);
        }

        internal AddonServiceProvider Build() => new AddonServiceProvider(descriptors.Values);
    }

    internal sealed class AddonServiceDescriptor
    {
        internal AddonServiceDescriptor(
            Type serviceType,
            Type implementationType,
            AddonServiceLifetime lifetime,
            object instance)
        {
            ServiceType = serviceType;
            ImplementationType = implementationType;
            Lifetime = lifetime;
            Instance = instance;
        }

        internal Type ServiceType { get; }

        internal Type ImplementationType { get; }

        internal AddonServiceLifetime Lifetime { get; }

        internal object Instance { get; set; }
    }

    internal sealed class AddonServiceProvider
    {
        private readonly Dictionary<Type, AddonServiceDescriptor> descriptors;
        private readonly object gate = new object();

        internal AddonServiceProvider(IEnumerable<AddonServiceDescriptor> descriptors)
        {
            this.descriptors = descriptors.ToDictionary(x => x.ServiceType);
        }

        internal object Create(Type implementationType)
        {
            if (implementationType == null)
            {
                throw new ArgumentNullException(nameof(implementationType));
            }

            return Resolve(implementationType, new Stack<Type>(), true);
        }

        /// <summary>按 Create 的规则走一遍依赖但不构造对象，构造不出来时抛出和 Create 相同的异常。</summary>
        internal void Validate(Type implementationType)
        {
            if (implementationType == null)
            {
                throw new ArgumentNullException(nameof(implementationType));
            }

            Resolve(implementationType, new Stack<Type>(), false);
        }

        private object Resolve(Type requestedType, Stack<Type> chain, bool construct)
        {
            if (chain.Contains(requestedType))
            {
                throw new InvalidOperationException(
                    "Circular Addons service dependency: " +
                    string.Join(" -> ", chain.Reverse().Select(x => x.Name)) + " -> " + requestedType.Name + ".");
            }

            if (!descriptors.TryGetValue(requestedType, out AddonServiceDescriptor descriptor))
            {
                if (requestedType.IsAbstract || requestedType.IsInterface)
                {
                    throw new InvalidOperationException(
                        "No Addons service is registered for '" + requestedType.FullName + "'.");
                }

                descriptor = new AddonServiceDescriptor(
                    requestedType,
                    requestedType,
                    AddonServiceLifetime.Transient,
                    null);
            }

            if (descriptor.Lifetime == AddonServiceLifetime.Singleton)
            {
                if (!construct)
                {
                    return descriptor.Instance != null
                        ? null
                        : Construct(requestedType, descriptor.ImplementationType, chain, false);
                }

                lock (gate)
                {
                    return descriptor.Instance ??= Construct(requestedType, descriptor.ImplementationType, chain, true);
                }
            }

            return Construct(requestedType, descriptor.ImplementationType, chain, construct);
        }

        private object Construct(Type requestedType, Type implementationType, Stack<Type> chain, bool construct)
        {
            chain.Push(requestedType);
            try
            {
                ConstructorInfo constructor = SelectConstructor(implementationType);
                object[] arguments = constructor.GetParameters()
                    .Select(parameter => Resolve(parameter.ParameterType, chain, construct))
                    .ToArray();
                return construct ? constructor.Invoke(arguments) : null;
            }
            finally
            {
                chain.Pop();
            }
        }

        private static ConstructorInfo SelectConstructor(Type type)
        {
            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters)
            {
                throw new InvalidOperationException(
                    "Addons type '" + type.FullName + "' cannot be constructed.");
            }

            ConstructorInfo[] constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            if (constructors.Length != 1)
            {
                throw new InvalidOperationException(
                    "Addons type '" + type.FullName + "' must have exactly one public constructor.");
            }

            return constructors[0];
        }
    }
}
