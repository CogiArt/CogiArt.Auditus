// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Klacks.Distill.Api.Domain.ChannelPlugins;

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Runs one exported function of a plugin (design section 3) in a fresh Jint engine on its own thread (synchronous calls block only
/// that thread, and the memory count covers that thread's allocations). The engine is strict, has no CLR access, no string
/// compilation (<c>eval</c>, <c>Function</c>), no module loader (an <c>import</c> fails), the recursion, array and regex limits
/// and the pausable script clock with its memory count of script allocations; Jint's own memory limit, at twice that because it also
/// counts the host's parsing of answers (bounded by <see cref="PluginAnswerBudget"/>), is the backstop that charges string
/// concatenations when they are made, so a lazily joined string cannot grow past it inside one expression; a module that awaits at
/// top level waits at most the script time; the
/// trusted prelude (<see cref="PluginScriptPrelude"/>) runs first. The module must export
/// <c>check</c>, <c>read</c> and <c>readOne</c>. The returned value is copied to plain JSON on the same thread under the same limits; a
/// promise is a failure. A run that exceeds <see cref="ChannelPluginRunOptions.WallTime"/> ends as time limit; a thread stuck in one
/// native call past it is abandoned (a background thread) and the run still ends.
/// </summary>
/// <param name="gateway">Sends the calls</param>
/// <param name="options">The limits</param>
internal sealed class PluginSandbox(PluginHttpGateway gateway, ChannelPluginRunOptions options)
{
    private const string ModuleSpecifier = "distill-plugin";
    private const string ThreadName = "distill-plugin-run";
    private const string CheckExport = "check";
    private const string ReadExport = "read";
    private const string ReadOneExport = "readOne";
    private const int AbandonGraceSeconds = 5;
    private const int EngineMemoryFactor = 2;

    internal async Task<PluginScriptOutcome> RunAsync(PluginRunInput input, PluginScriptRequest request, CancellationToken cancellationToken)
    {
        if (PluginSecretRules.TooShortField(input.Package.Manifest, input.Secrets.ByKey) is not null)
        {
            return new PluginScriptOutcome(PluginRunOutcome.Failed, null, null, nameof(PluginSecretRules.MinSecretChars));
        }

        var wall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wall.CancelAfter(options.WallTime);
        var completion = new TaskCompletionSource<PluginScriptOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(
            () =>
            {
                try
                {
                    completion.TrySetResult(Run(input, request, wall.Token));
                }
                finally
                {
                    wall.Dispose();
                }
            },
            options.StackBytes) { IsBackground = true, Name = ThreadName };
        thread.Start();

        var finished = await Task.WhenAny(completion.Task, Task.Delay(options.WallTime + TimeSpan.FromSeconds(AbandonGraceSeconds), CancellationToken.None));
        cancellationToken.ThrowIfCancellationRequested();
        return finished == completion.Task ? await completion.Task : new PluginScriptOutcome(PluginRunOutcome.TimeLimit, null);
    }

    private PluginScriptOutcome Run(PluginRunInput input, PluginScriptRequest request, CancellationToken cancellationToken)
    {
        var clock = new PluginScriptClock(options.ScriptTime, options.MemoryBytes);
        try
        {
            using var engine = CreateEngine(clock, cancellationToken);
            engine.Execute(PluginScriptPrelude.Source
                .Replace(PluginScriptPrelude.MaxPlaceholder, options.MaxStringChars.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace(PluginScriptPrelude.MaxItemsPlaceholder, options.MaxArrayLength.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
            var host = new PluginScriptHost(engine, input, gateway, clock, options, cancellationToken);
            host.InstallGlobals();
            var context = host.Context(request);

            clock.Start();
            engine.Modules.Add(ModuleSpecifier, input.Package.Script);
            var exports = engine.Modules.Import(ModuleSpecifier);
            if (!new[] { CheckExport, ReadExport, ReadOneExport }.All(name => exports.Get(name).IsCallable()))
            {
                return new PluginScriptOutcome(PluginRunOutcome.Failed, null);
            }

            JsValue[] arguments = request.Function == PluginScriptFunction.ReadOne
                ? [context, new JsString(request.Id!), request.Conversation is null ? JsValue.Null : new JsString(request.Conversation)]
                : [context];
            var result = engine.Invoke(exports.Get(ExportOf(request.Function)), (object?[])arguments);
            clock.Check();
            if (result.IsPromise())
            {
                return new PluginScriptOutcome(PluginRunOutcome.Failed, null);
            }

            using var snapshot = PluginJsSnapshot.Of(result);
            clock.Check();
            return new PluginScriptOutcome(PluginRunOutcome.Ok, snapshot.RootElement.Clone());
        }
        catch (PluginRunEndedException ended)
        {
            return Ended(clock.End(ended));
        }
        catch (Exception exception)
        {
            return clock.Ended is { } latched ? Ended(latched) : Unexpected(exception, cancellationToken);
        }
    }

    private Engine CreateEngine(PluginScriptClock clock, CancellationToken cancellationToken) =>
        new(engineOptions =>
        {
            engineOptions.Strict();
            engineOptions.LimitMemory(options.MemoryBytes * EngineMemoryFactor);
            engineOptions.LimitRecursion(options.MaxRecursion);
            engineOptions.RegexTimeoutInterval(options.RegexTimeout);
            engineOptions.CancellationToken(cancellationToken);
            engineOptions.DisableStringCompilation();
            engineOptions.Constraint(clock);
            engineOptions.Constraints.MaxArraySize = options.MaxArrayLength;
            engineOptions.Constraints.StackOverflowGuard = true;
            engineOptions.Constraints.PromiseTimeout = options.ScriptTime;
        });

    private static string ExportOf(PluginScriptFunction function) => function switch
    {
        PluginScriptFunction.Check => CheckExport,
        PluginScriptFunction.Read => ReadExport,
        _ => ReadOneExport,
    };

    private static PluginScriptOutcome Ended(PluginRunEndedException ended) =>
        new(ended.Outcome, null, ended.RetryAfterSeconds);

    private static PluginScriptOutcome Unexpected(Exception exception, CancellationToken cancellationToken) =>
        exception switch
        {
            _ when cancellationToken.IsCancellationRequested => new(PluginRunOutcome.TimeLimit, null, null, exception.GetType().Name),
            RegexMatchTimeoutException or TimeoutException => new(PluginRunOutcome.TimeLimit, null, null, exception.GetType().Name),
            _ => new(PluginRunOutcome.Failed, null, null, exception.GetType().Name),
        };
}
