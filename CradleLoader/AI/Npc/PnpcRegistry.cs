#nullable enable
using System;
using CradleLoader.AI.Registration;
using CradleLoader.Content;

namespace CradleLoader.AI;

internal static class PnpcRegistry
{
    static readonly ContentCatalog<string, PnpcSubmission> Definitions =
        new ContentCatalog<string, PnpcSubmission>(StringComparer.Ordinal, ContentConflictPolicy.ThrowImmediately);

    internal static void ScanModules()
    {
        ContentRegistrarScanner.ScanAndRun<PnpcAutoRegistrationAttribute, IPnpcRegistrar>(
            (registrar, type) =>
            {
                string owner = type.Assembly.GetName().Name;
                var context = new PnpcRegistrationContext(owner);
                registrar.Register(context);
                foreach (PnpcSubmission submission in context.Submissions) Add(submission);
            },
            (ex, type) => CLAPI.Errors.Report(ex, $"Registering .cnpc from '{type.FullName}'"));
    }

    internal static bool TryGet(string id, out PnpcSubmission definition)
        => Definitions.TryGet(id ?? string.Empty, out definition!);

    internal static void Clear() => Definitions.Clear();

    static void Add(PnpcSubmission submission)
    {
        string id = submission.Definition.Id;
        if (BuiltInNpcIds.IsReserved(id))
            throw new InvalidOperationException($".cnpc id '{id}' is reserved by CradleLoader.AI.");
        Definitions.TryRegister(id, submission, submission.Owner);
    }
}
