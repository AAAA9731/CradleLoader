#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using evt;
using m2d;
using XX;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// Marker hosting a <see cref="MapElement"/>. Map enter/leave, player rectangle, inspect events, per-frame updates and drawing are forwarded to the element here.
    /// Callback exceptions are logged by CallVoid / CallBool / CallText and do not affect other elements.
    /// </summary>
    internal sealed class MapElementLp : M2LabelPointEffect, IRunAndDestroy
    {
        private static readonly Dictionary<int, MapElementLp> live = new Dictionary<int, MapElementLp>();
        private static int nextId = 1;

        private readonly MapElementRegistry.Registration registration;
        private readonly int id;
        private readonly MapElement? element;
        private bool entered;
        private bool runnerAdded;
        private bool playerInside;
        private M2EventItem? checkEvent;

        internal MapElementLp(string key, M2MapLayer lay, MapElementRegistry.Registration registration)
            : base(key, 0, lay)
        {
            this.registration = registration;
            set_effect_on_initaction = false;
            id = nextId++;
            try
            {
                MapElement created = (MapElement)Activator.CreateInstance(registration.Type)!;
                created.Attach(this);
                element = created;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "create map element " + registration.Type.FullName + " for '" + key + "'");
            }
        }

        internal string Prefix => registration.Prefix;

        internal MapElement? Element => element;

        internal static IEnumerable<MapElementLp> Live => live.Values;

        /// <summary>Finds the element in the entered map by the number in the event command.</summary>
        internal static MapElementLp? Find(int id)
            => live.TryGetValue(id, out MapElementLp? lp) ? lp : null;

        /// <summary>
        /// true when the player's hitbox intersects the rectangle. Vanilla isContainingMover is not used: it requires the player's whole body inside the rectangle, so rectangles shorter than the body could never be entered.
        /// </summary>
        internal bool IsPlayerInside()
        {
            M2MoverPr? pr = Mp.Pr;
            if (pr == null) return false;
            float clen = CLEN;
            return pr.mright * clen > x && pr.mleft * clen < right && pr.mbottom * clen > y && pr.mtop * clen < bottom;
        }

        internal string[] ParamValues(string name)
        {
            if (Meta == null) return Array.Empty<string>();
            return Meta.Get(name) ?? Array.Empty<string>();
        }

        internal void RunScript(string script)
        {
            var reader = new EvReader("%CL_MAP_ELEMENT__" + key);
            reader.parseText(script);
            // Insert at the front of the queue: when called inside an inspect event it runs as soon as the current event ends, consistent with Run of C# map events.
            EV.stackReader(reader, 0);
        }

        /// <summary>Runs the inspect callback. Returns false when the element has not entered the map or was not built.</summary>
        internal bool InvokeCheck()
        {
            MapElement? el = element;
            if (el == null || !entered) return false;
            CallVoid("OnCheck", () => el.InvokeCheck());
            return true;
        }

        public override void initAction(bool normal_map)
        {
            base.initAction(normal_map);
            MapElement? el = element;
            if (!normal_map || el == null || entered) return;

            entered = true;
            playerInside = false;
            live[id] = this;
            FillParams();
            CallVoid("OnEnter", () => el.InvokeEnter());

            if (CallBool("Checkable", () => el.InvokeCheckable()))
            {
                SetupCheck(el);
            }

            if (!runnerAdded)
            {
                Mp.addRunnerObject(this);
                runnerAdded = true;
            }
            setEffect();
        }

        public override void closeAction(bool when_map_close)
        {
            MapElement? el = element;
            if (entered)
            {
                entered = false;
                if (el != null)
                {
                    CallVoid("OnLeave", () => el.InvokeLeave());
                }
            }
            live.Remove(id);
            if (runnerAdded)
            {
                Mp.remRunnerObject(this);
                runnerAdded = false;
            }
            if (checkEvent != null)
            {
                checkEvent.destruct();
                checkEvent = null;
            }
            base.closeAction(when_map_close);
        }

        public override void activate()
        {
            base.activate();
            MapElement? el = element;
            if (el != null && entered)
            {
                CallVoid("OnActivate", () => el.InvokeActivate());
            }
        }

        public override void deactivate()
        {
            base.deactivate();
            MapElement? el = element;
            if (el != null && entered)
            {
                CallVoid("OnDeactivate", () => el.InvokeDeactivate());
            }
        }

        public bool run(float fcnt)
        {
            MapElement? el = element;
            if (!entered || el == null) return false;

            bool inside = IsPlayerInside();
            if (inside != playerInside)
            {
                playerInside = inside;
                if (inside)
                {
                    CallVoid("OnPlayerEnter", () => el.InvokePlayerEnter());
                }
                else
                {
                    CallVoid("OnPlayerExit", () => el.InvokePlayerExit());
                }
            }

            CallVoid("animation", () => el.Look.Advance(fcnt));
            CallVoid("OnUpdate", () => el.InvokeUpdate(fcnt));
            return entered;
        }

        /// <summary>Method required by IRunAndDestroy; left empty. Cleanup is done in <see cref="closeAction"/>.</summary>
        public void destruct()
        {
        }

        public override bool fnDrawOnEffect(EffectItem Ef, M2DrawBinder Ed)
        {
            MapElement? el = element;
            if (el == null || !Ed.isinCamera(mapfocx, mapfocy, 4f, 6f))
            {
                return true;
            }

            Ef.x = mapfocx;
            Ef.y = mapfocy;
            CallVoid("draw", () => el.Look.Draw(Ef, Mp));
            return true;
        }

        private void FillParams()
        {
            MapElement? el = element;
            if (el == null) return;

            foreach (MapElementRegistry.ParamInfo param in registration.Params)
            {
                string[] values = ParamValues(param.Key);
                if (values.Length == 0) continue;

                if (!TryConvert(param.Property.PropertyType, values[0], out object? value))
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Map.Elements] '{key}' ({registration.Type.Name}): parameter '{param.Key}' = '{values[0]}' cannot be converted to {param.Property.PropertyType.Name}; the default is kept.");
                    continue;
                }

                try
                {
                    param.Property.SetValue(el, value, null);
                }
                catch (Exception ex)
                {
                    Report(ex, "set parameter " + param.Key);
                }
            }
        }

        /// <summary>
        /// Builds the inspect event, following <c>M2LpMapTransferDoor</c>. The event is destroyed with <see cref="closeAction"/>.
        /// An old event of the same marker that still exists is reused.
        /// </summary>
        private void SetupCheck(MapElement el)
        {
            M2EventContainer evc = Mp.getEventContainer();
            // An old event left by the same marker is also rebound: the instance id in the command changes with every construction, and assign replaces the old command.
            // No ??: M2EventItem is a Unity object, and destroyed objects need the overloaded == for the null check.
            M2EventItem? ev = evc.Get(unique_key, no_make: true, no_error: true);
            if (ev == null) ev = evc.CreateAndAssignT<M2EventItem>(unique_key);
            ev.setToArea(this);
            ev.assign("CHECK", MapElementRegistry.CheckCommandName + " " + id, do_not_announce: true);
            ev.check_desc_name = CallText("CheckDescription", () => el.InvokeCheckDescription());
            checkEvent = ev;
        }

        private static bool TryConvert(Type type, string raw, out object? value)
        {
            value = null;
            if (type == typeof(string))
            {
                value = raw;
                return true;
            }
            if (type == typeof(int))
            {
                bool ok = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i);
                value = i;
                return ok;
            }
            if (type == typeof(float))
            {
                bool ok = float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
                value = f;
                return ok;
            }
            if (type == typeof(bool))
            {
                if (raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase))
                {
                    value = true;
                    return true;
                }
                if (raw == "0" || raw.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    value = false;
                    return true;
                }
                return false;
            }
            if (type.IsEnum)
            {
                try
                {
                    value = Enum.Parse(type, raw, true);
                    return true;
                }
                // Out of the underlying type's range (e.g. "256" for a byte enum), Enum.Parse throws OverflowException, not ArgumentException.
                catch (Exception ex) when (ex is ArgumentException || ex is OverflowException)
                {
                    return false;
                }
            }
            return false;
        }

        private void Report(Exception ex, string where)
        {
            CLAPI.Errors.Report(ex, "map element " + registration.Type.FullName + " " + where + " ('" + key + "' on " + Lay?.name + ")");
        }

        private void CallVoid(string where, Action fn)
        {
            try
            {
                fn();
            }
            catch (Exception ex)
            {
                Report(ex, where);
            }
        }

        private bool CallBool(string where, Func<bool> fn)
        {
            try
            {
                return fn();
            }
            catch (Exception ex)
            {
                Report(ex, where);
                return false;
            }
        }

        private string? CallText(string where, Func<string?> fn)
        {
            try
            {
                return fn();
            }
            catch (Exception ex)
            {
                Report(ex, where);
                return null;
            }
        }
    }
}
