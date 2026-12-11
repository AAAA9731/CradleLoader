using System;
using System.Collections.Generic;
using nel;

namespace CradleLoader.API
{
    internal static class WeatherOverrideRuntime
    {
        const string Flag = "cradleloader.weather.override";
        static readonly List<Scope> Scopes = new();
        static NightController controller;
        static int previousMask;

        internal static bool IsActive(NightController night) => night != null && ReferenceEquals(night, controller);

        internal static bool Conflicts(GameWeather first, GameWeather second)
        {
            Validate(first);
            Validate(second);
            return first != GameWeather.Normal && second != GameWeather.Normal && first != second
                && ((WeatherItem.getDescription((WeatherItem.WEATHER)first).conflict & (1u << (int)second)) != 0
                 || (WeatherItem.getDescription((WeatherItem.WEATHER)second).conflict & (1u << (int)first)) != 0);
        }

        internal static IDisposable Begin(GameWeather[] weather)
        {
            if (weather == null) throw new ArgumentNullException(nameof(weather));
            int mask = 0;
            foreach (GameWeather kind in weather)
            {
                Validate(kind);
                if (kind == GameWeather.Normal)
                {
                    mask = 0;
                    continue;
                }
                for (int i = 1; i <= (int)GameWeather.Plague; i++)
                {
                    if ((mask & (1 << i)) != 0 && Conflicts((GameWeather)i, kind)) mask &= ~(1 << i);
                }
                mask |= 1 << (int)kind;
            }

            NightController night = GameBinding.Night;
            if (!GameSessionRuntime.IsWorldActive || night == null) return null;
            if (!IsActive(night))
            {
                EndWorld();
                night.initTemporaryWeather(Flag, 0);
                previousMask = night.current_weather_bit;
                controller = night;
            }
            var scope = new Scope(mask);
            Scopes.Add(scope);
            try
            {
                Apply(night, mask);
                return scope;
            }
            catch
            {
                CLAPI.Errors.Guard(scope.Dispose, "restoring weather after a failed override");
                throw;
            }
        }

        internal static void Pump()
        {
            if (controller == null) return;
            if (!ReferenceEquals(controller, GameBinding.Night))
            {
                EndWorld();
                return;
            }
            Apply(controller, Scopes[Scopes.Count - 1].Mask);
        }

        internal static void EndWorld()
        {
            NightController night = controller;
            controller = null;
            Scopes.Clear();
            night?.initTemporaryWeather(Flag, -1);
        }

        static void Apply(NightController night, int mask)
        {
            int current = night.current_weather_bit;
            if (current == mask) return;
            WorldStateWatch.Instance.Enter();
            try
            {
                for (int i = 1; i <= (int)GameWeather.Plague; i++)
                {
                    int bit = 1 << i;
                    if ((current & bit) != 0 && (mask & bit) == 0)
                        night.applyWeatherDebug("!" + (WeatherItem.WEATHER)i);
                }
                night.initTemporaryWeather(Flag, mask);
            }
            finally { WorldStateWatch.Instance.Exit(); }
        }

        static void Validate(GameWeather weather)
        {
            if (!Enum.IsDefined(typeof(GameWeather), weather))
                throw new ArgumentException($"Unknown weather: {weather}.", nameof(weather));
        }

        sealed class Scope : IDisposable
        {
            internal Scope(int mask) { Mask = mask; }
            internal int Mask { get; }

            public void Dispose()
            {
                int index = Scopes.IndexOf(this);
                if (index < 0) return;
                Scopes.RemoveAt(index);
                if (index < Scopes.Count) return;
                NightController night = controller;
                if (Scopes.Count > 0)
                {
                    Apply(night, Scopes[Scopes.Count - 1].Mask);
                    return;
                }
                controller = null;
                try { Apply(night, previousMask); }
                finally
                {
                    // A WeatherChanged handler can start another override while the baseline is restored.
                    if (!IsActive(night)) night.initTemporaryWeather(Flag, -1);
                }
            }
        }
    }
}
