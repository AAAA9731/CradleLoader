#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.AI.Registration;
using CradleLoader.Content;

namespace CradleLoader.AI;

internal static class CnpcRegistry
{
    static readonly ContentCatalog<string, CnpcSubmission> Definitions =
        new ContentCatalog<string, CnpcSubmission>(StringComparer.Ordinal, ContentConflictPolicy.ThrowImmediately);

    internal static void ScanModules()
    {
        ContentRegistrarScanner.ScanAndRun<CnpcAutoRegistrationAttribute, ICnpcRegistrar>(
            (registrar, type) =>
            {
                string owner = type.Assembly.GetName().Name;
                var context = new CnpcRegistrationContext(owner);
                registrar.Register(context);
                foreach (CnpcSubmission submission in context.Submissions) Add(submission);
            },
            (ex, type) => CLAPI.Errors.Report(ex, $"Registering .cnpc from '{type.FullName}'"));
    }

    internal static bool TryGet(string id, out CnpcSubmission definition)
        => Definitions.TryGet(id ?? string.Empty, out definition!);

    internal static IReadOnlyDictionary<string, CnpcSubmission> Snapshot => Definitions.Snapshot;

    static void Add(CnpcSubmission submission)
    {
        string id = submission.Definition.Id;
        if (BuiltInNpcIds.IsReserved(id))
            throw new InvalidOperationException($".cnpc id '{id}' is reserved by CradleLoader.AI.");
        Definitions.TryRegister(id, submission, submission.Owner);
    }
}
