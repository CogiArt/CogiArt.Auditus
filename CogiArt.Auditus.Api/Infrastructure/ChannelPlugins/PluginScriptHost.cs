// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime.Interop;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The host side of one run: builds the frozen <c>ctx</c> and the frozen global <c>auditus</c> before the plugin is loaded, and serves
/// <c>ctx.call</c>, <c>ctx.note</c> and <c>auditus.htmlToText</c>. A call is copied into plain values once, planned only from the
/// manifest's routes and sent through the guarded client and parsed while the script clock and memory count are paused; its answer reaches the script as
/// <c>{ status, json }</c>, parsed by the engine's own <c>JSON.parse</c> taken before the plugin could replace it. Every end the host
/// decides (a 401, a 429, a transport failure, a refused or the 21st call, a call from inside a call) is latched on the clock and
/// thrown as a CLR exception, which the script cannot catch. No secret is ever put into the engine.
/// </summary>
internal sealed partial class PluginScriptHost
{
    private const string FreezeName = "freeze";
    private const string ParseName = "parse";
    private const string ObjectName = "Object";
    private const string JsonName = "JSON";
    private const string AuditusName = "auditus";
    private const string HtmlToTextName = "htmlToText";
    private const string CallName = "call";
    private const string NoteName = "note";
    private const string SettingsName = "settings";
    private const string AccountName = "account";
    private const string StateName = "state";
    private const string SinceName = "sinceUtc";
    private const string NowName = "nowUtc";
    private const string MaxMessagesName = "maxMessages";
    private const string UserIdName = "userId";
    private const string UserNameName = "userName";
    private const string StatusName = "status";
    private const string JsonResultName = "json";
    private const string PathName = "path";
    private const string QueryName = "query";
    private const string BodyName = "body";
    private const string TimeFormat = "yyyy-MM-ddTHH:mm:ssZ";
    private const int MaxNotes = 100;
    private const int CallArity = 2;

    private readonly Engine _engine;
    private readonly PluginRunInput _input;
    private readonly PluginHttpGateway _gateway;
    private readonly PluginScriptClock _clock;
    private readonly ChannelPluginRunOptions _options;
    private readonly CancellationToken _cancellationToken;
    private readonly JsValue _freeze;
    private readonly JsValue _parse;
    private readonly PluginSecretEcho _echo;
    private readonly PluginAnswerBudget _budget = new();
    private int _calls;
    private int _notes;
    private bool _inCall;

    internal PluginScriptHost(
        Engine engine, PluginRunInput input, PluginHttpGateway gateway, PluginScriptClock clock, ChannelPluginRunOptions options,
        CancellationToken cancellationToken)
    {
        _engine = engine;
        _input = input;
        _gateway = gateway;
        _clock = clock;
        _options = options;
        _cancellationToken = cancellationToken;
        _freeze = engine.GetValue(ObjectName).AsObject().Get(FreezeName);
        _parse = engine.GetValue(JsonName).AsObject().Get(ParseName);
        _echo = PluginSecretEcho.Of(input.Package.Manifest, input.Settings, input.Secrets);
    }

    /// <summary>
    /// Sets the frozen global <c>auditus</c>.
    /// </summary>
    internal void InstallGlobals()
    {
        var auditus = new JsObject(_engine);
        auditus.Set(HtmlToTextName, new ClrFunction(_engine, HtmlToTextName, HtmlToText, 1));
        _engine.SetValue(AuditusName, Freeze(auditus));
    }

    /// <summary>
    /// The frozen <c>ctx</c> of the run.
    /// </summary>
    /// <param name="request">The run</param>
    internal JsValue Context(PluginScriptRequest request)
    {
        var settings = new JsObject(_engine);
        foreach (var field in _input.Package.Manifest.Fields.Where(field => field.Type != PluginFieldType.Secret))
        {
            if (_input.Settings.TryGetValue(field.Key, out var value))
            {
                settings.Set(field.Key, new JsString(value));
            }
        }

        JsValue account = JsValue.Null;
        if (request.Function != PluginScriptFunction.Check && _input.Account is { } identity)
        {
            var accountObject = new JsObject(_engine);
            accountObject.Set(UserIdName, new JsString(identity.UserId));
            accountObject.Set(UserNameName, new JsString(identity.UserName));
            account = Freeze(accountObject);
        }

        var context = new JsObject(_engine);
        context.Set(SettingsName, Freeze(settings));
        context.Set(AccountName, account);
        context.Set(StateName, request.State is null ? JsValue.Null : new JsString(request.State));
        context.Set(SinceName, new JsString(request.SinceUtc.ToString(TimeFormat, CultureInfo.InvariantCulture)));
        context.Set(NowName, new JsString(request.NowUtc.ToString(TimeFormat, CultureInfo.InvariantCulture)));
        context.Set(MaxMessagesName, new JsNumber(request.MaxMessages));
        context.Set(CallName, new ClrFunction(_engine, CallName, Call, CallArity));
        context.Set(NoteName, new ClrFunction(_engine, NoteName, Note, 1));
        return Freeze(context);
    }

    private JsValue Freeze(ObjectInstance target) => _engine.Invoke(_freeze, target);

    private JsValue Call(JsValue thisObject, JsValue[] arguments)
    {
        _clock.Check();
        if (_inCall || ++_calls > _options.MaxCalls || arguments.Length == 0 || arguments[0] is not JsString route)
        {
            throw _clock.End(new PluginRunEndedException(PluginRunOutcome.Failed));
        }

        _inCall = true;
        try
        {
            var call = Snapshot(route.ToString(), arguments.Length > 1 ? arguments[1] : JsValue.Undefined);
            var plan = PluginRequestPlanner.Plan(_input.Package.Manifest, _input.Settings, _input.Secrets, call);
            _clock.Pause();
            try
            {
                var reply = _gateway.SendAsync(plan, _echo, _budget, _cancellationToken).GetAwaiter().GetResult();
                var answer = new JsObject(_engine);
                answer.Set(StatusName, new JsNumber(reply.Status));
                answer.Set(JsonResultName, reply.Json is null ? JsValue.Null : _engine.Invoke(_parse, reply.Json));
                return answer;
            }
            finally
            {
                _clock.Resume();
            }
        }
        catch (PluginRunEndedException ended)
        {
            throw _clock.End(ended);
        }
        finally
        {
            _inCall = false;
        }
    }

    private PluginCall Snapshot(string route, JsValue options)
    {
        if (options.IsUndefined() || options.IsNull())
        {
            return new PluginCall(route, [], [], []);
        }

        if (options is not ObjectInstance)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Failed);
        }

        using var document = PluginJsSnapshot.Of(options);
        var root = document.RootElement;
        foreach (var property in root.EnumerateObject())
        {
            if (property.Name is not (PathName or QueryName or BodyName))
            {
                throw new PluginRunEndedException(PluginRunOutcome.Failed);
            }
        }

        return new PluginCall(route, StringPairs(root, PathName), StringPairs(root, QueryName), ValuePairs(root, BodyName));
    }

    private static List<KeyValuePair<string, string>> StringPairs(JsonElement root, string name) =>
        ValuePairs(root, name)
            .Select(pair => KeyValuePair.Create(pair.Key, pair.Value.ValueKind switch
            {
                JsonValueKind.String => pair.Value.GetString()!,
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => pair.Value.GetRawText(),
                _ => throw new PluginRunEndedException(PluginRunOutcome.Failed),
            }))
            .ToList();

    private static List<KeyValuePair<string, JsonElement>> ValuePairs(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new PluginRunEndedException(PluginRunOutcome.Failed);
        }

        return value.EnumerateObject().Select(property => KeyValuePair.Create(property.Name, property.Value.Clone())).ToList();
    }

    private JsValue Note(JsValue thisObject, JsValue[] arguments)
    {
        _clock.Check();
        if (_options.NoteSink is { } sink && arguments.Length > 0 && arguments[0] is JsString code
            && NoteCode().IsMatch(code.ToString()) && ++_notes <= MaxNotes)
        {
            sink(code.ToString());
        }

        return JsValue.Undefined;
    }

    private JsValue HtmlToText(JsValue thisObject, JsValue[] arguments)
    {
        _clock.Check();
        return new JsString(arguments.Length > 0 && arguments[0] is JsString html ? PluginHtmlText.ToPlainText(html.ToString()) : string.Empty);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9._-]{1,40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NoteCode();
}
