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

    /// <summary>Put on a class implementing <see cref="IAddonModule"/> so Addons can find it.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class AddonModuleAttribute : Attribute { }

    /// <summary>A mod's service registration entry point; implement it and mark it with <see cref="AddonModuleAttribute"/>.</summary>
    public interface IAddonModule
    {
        /// <summary>Register services here.</summary>
        void Configure(AddonServiceCollection services);
    }

    /// <summary>Service registry; registered services are injected into the classes holding callbacks.</summary>
    public sealed class AddonServiceCollection
    {
        private readonly Dictionary<Type, AddonServiceDescriptor> descriptors =
            new Dictionary<Type, AddonServiceDescriptor>();

        /// <summary>Registers a singleton that has already been created.</summary>
        public void AddSingleton<TService>(TService instance) where TService : class
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            Add(new AddonServiceDescriptor(typeof(TService), instance.GetType(), AddonServiceLifetime.Singleton, instance));
        }

        /// <summary>Registers a singleton service: <typeparamref name="TImplementation"/> is created the first time it is requested, and the same instance is returned after that. Only requests by TService get that same instance; a constructor parameter typed as TImplementation gets a new instance.</summary>
        public void AddSingleton<TService, TImplementation>()
            where TImplementation : class, TService =>
            Add(new AddonServiceDescriptor(
                typeof(TService), typeof(TImplementation), AddonServiceLifetime.Singleton, null));

        /// <summary>Registers a transient service: a new <typeparamref name="TImplementation"/> is created for every request.</summary>
        public void AddTransient<TService, TImplementation>()
            where TImplementation : class, TService =>
            Add(new AddonServiceDescriptor(
                typeof(TService), typeof(TImplementation), AddonServiceLifetime.Transient, null));

        /// <summary>Merges in another whole registry; if any service is already registered, nothing is merged and it throws.</summary>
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

        /// <summary>Walks the dependencies by Create's rules without constructing objects; throws the same exception as Create when construction would fail.</summary>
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
