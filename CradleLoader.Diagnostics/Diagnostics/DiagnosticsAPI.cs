using System;
using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.Diagnostics
{
    /// <summary>CradleLoader.Diagnostics 的统一公开入口；底层状态仍由 Core 的诊断契约承载。</summary>
    public static class DiagnosticsAPI
    {
        public static bool IsFatal => CLAPI.Errors.IsFatal;

        public static IReadOnlyList<ErrorIncident> Incidents => CLAPI.Errors.Session;

        public static LastSessionInfo LastSession => CLAPI.Health.LastSession;

        public static SessionEndKind LastSessionEnd => CLAPI.Health.LastSessionEnd;

        public static double SecondsSinceLastFrame => CLAPI.Health.SecondsSinceLastFrame;

        public static int HangCount => CLAPI.Health.HangCount;

        public static void Report(Exception exception, string context = null, Assembly culprit = null) =>
            CLAPI.Errors.Report(exception, context, culprit);

        public static IDisposable ExpectStall(string reason, double seconds = 60d) =>
            CLAPI.Health.ExpectStall(reason, seconds);

        public static IDisposable Activity(string what, Assembly owner = null) =>
            CLAPI.Health.Activity(what, owner);

        public static event Action<ErrorIncident> IncidentRecorded
        {
            add => CLAPI.Errors.IncidentRecorded += value;
            remove => CLAPI.Errors.IncidentRecorded -= value;
        }

        public static event Action<HangReport> HangSuspected
        {
            add => CLAPI.Health.HangSuspected += value;
            remove => CLAPI.Health.HangSuspected -= value;
        }
    }
}
