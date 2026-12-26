// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Controllers;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Api.Application.Constants;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Every write route either needs an unrestricted session (a policy with <c>UnrestrictedSessionRequirement</c>) or stands on the list
/// below with the reason why a session signed in with a recovery code may use it (owner decision 2026-12-06). A new write route fails
/// the first test until it is guarded or listed with a reason; a listed route that is gone or guarded fails the second.
/// </summary>
[TestFixture]
public sealed class UnrestrictedRouteGuardTests
{
    private const string Anonymous = "anonymous: needs no session at all (sign-in, set-up, cancel with the app code, the exchange of a link code, the shared sign-in)";
    private const string AnnounceGate = "the change waits 48 hours on the recovery way (announce gate in the handler)";
    private const string StepUp = "confirms the own session only; restricted sessions stay restricted";
    private const string AssistantActions =
        "confirm and undo of an assistant action stay open; what a restricted session may not change the executor refuses per kind";
    private const string ModelSync =
        "It can set a missing default model and switch off vanished models; the session selects nothing and the provider address stays locked.";
    private const string NormalWork = "normal work the owner decided to keep open (notes, display names, icons, the assistant, the channel setup guide's own state)";
    private const string Additive =
        "adds something new (or finishes such a start); it is not undone by a cancel of the recovery way: what a restricted session added "
        + "stays until the owner deletes it, which needs an unrestricted session. The shared finish routes (complete, poll, code, password) "
        + "renew an existing account only when the guarded renewal start began them";
    private const string BudgetRaiseRefused =
        "the note language may change; a higher daily token budget is refused to a restricted session in the action (403, same mark)";
    private const string UiLanguage =
        "reports the UI language; the note language follows it only while the owner has not chosen one, a change PUT api/settings allows anyway";
    private const string DisplayPreference =
        "a display choice of the owner (colour theme, UI language); the note language follows the UI language only while the owner has not chosen one, a change PUT api/settings allows anyway";
    private const string DeviceToken = "device token only (vault extension); no session of any kind reaches it";
    private const string LinkToken = "link token only (a linked app ends its own link); no session of any kind reaches it";
    private const string McpToken =
        "MCP token only (an external AI tool, read skills only); no session of any kind reaches it, and it answers 404 while the owner's switch is off";
    private const string OwnNotice = "deletes only the asking session's own notice of what its sign-in cancelled (F47); a restricted session never has one";
    private const string PreviewOnly = "reads an uploaded package and describes it; stores and runs nothing";
    private const string SwitchingOffOnly =
        "switching spoken replies off is allowed to a restricted session; switching them on is refused by an endpoint filter";
    private const string NothingToAgree =
        "consent to a cloud speech service; only a linked app keeps consents, so in Auditus nothing ever waits or can be taken back";

    private const string NoEmergencyLink =
        "confirms the notice of a used emergency link; the library's endpoint filter refuses a restricted session and that of an emergency link";

    private static readonly Dictionary<string, string> AllowList = new(StringComparer.Ordinal)
    {
        ["POST api/session/setup"] = Anonymous,
        ["POST api/session/setup/code"] = Anonymous,
        ["POST api/session/setup/authenticator"] = Anonymous,
        ["POST api/session/setup/passkey/options"] = Anonymous,
        ["POST api/session/login"] = Anonymous,
        ["POST api/session/logout"] = Anonymous,
        ["POST api/session/passkey/options"] = Anonymous,
        ["POST api/session/passkey"] = Anonymous,
        ["POST api/session/pending-changes/cancel"] = Anonymous,
        ["DELETE api/session/pending-changes/notice"] = OwnNotice,
        ["POST api/session/password"] = AnnounceGate,
        ["POST api/session/totp/enrolment"] = AnnounceGate,
        ["POST api/session/totp"] = AnnounceGate,
        ["POST api/session/totp/disable"] = AnnounceGate,
        ["POST api/session/recovery-codes"] = AnnounceGate,
        ["POST api/session/passkeys/options"] = AnnounceGate,
        ["POST api/session/passkeys"] = AnnounceGate,
        ["DELETE api/session/passkeys/{id:guid}"] = AnnounceGate,
        ["POST api/session/step-up"] = StepUp,
        ["POST api/session/step-up/passkey/options"] = StepUp,
        ["POST api/session/step-up/passkey"] = StepUp,
        ["POST api/notes/done"] = NormalWork,
        ["POST api/briefing/seen"] = NormalWork,
        ["PUT api/notes/{messageRefId:guid}/done"] = NormalWork,
        ["DELETE api/notes/{messageRefId:guid}/done"] = NormalWork,
        ["PUT api/notes/{messageRefId:guid}/kept-open"] = NormalWork,
        ["DELETE api/notes/{messageRefId:guid}/kept-open"] = NormalWork,
        ["POST api/notes/{messageRefId:guid}/open-link"] = NormalWork,
        ["POST api/notes/{messageRefId:guid}/recheck"] = NormalWork,
        ["PUT api/source-accounts/{id:guid}/display-name"] = NormalWork,
        ["PUT api/source-accounts/{id:guid}/icon"] = NormalWork,
        ["POST api/source-accounts/{id:guid}/test"] = NormalWork,
        ["POST api/source-accounts/{id:guid}/sign-in-halt/release"] = NormalWork,
        ["POST api/assistant/turns"] = NormalWork,
        ["POST api/assistant/welcome"] = NormalWork,
        ["POST api/assistant/actions/{pendingId:guid}/confirm"] = AssistantActions,
        ["DELETE api/assistant/actions/{pendingId:guid}"] = NormalWork,
        ["POST api/assistant/actions/log/{logId:guid}/undo"] = AssistantActions,
        ["POST api/vault/device/pair"] = Anonymous,
        ["POST api/app-link/exchange"] = Anonymous,
        ["POST api/app-link/sign-in/start"] = Anonymous,
        ["POST api/app-link/sign-in/finish"] = Anonymous,
        ["POST api/app-link/sign-in/fresh/start"] = Anonymous,
        ["POST api/app-link/sign-in/once"] = Anonymous,
        ["POST api/app-link/sign-in/once/notices/{id:guid}/seen"] = NoEmergencyLink,
        ["DELETE api/app-link/link"] = LinkToken,
        ["PUT api/vault/device/vault/key"] = DeviceToken,
        ["POST api/vault/device/entries"] = DeviceToken,
        ["PUT api/vault/device/entries/{id:guid}"] = DeviceToken,
        ["DELETE api/vault/device/entries/{id:guid}"] = DeviceToken,
        ["POST mcp/"] = McpToken,
        ["POST api/channel-setup/auto-open"] = NormalWork,
        ["POST api/channel-setup/choose"] = NormalWork,
        ["POST api/channel-setup/skip/{kind}"] = NormalWork,
        ["POST api/channel-setup/postpone"] = NormalWork,
        ["POST api/channel-setup/finish"] = NormalWork,
        ["POST api/channel-setup/discard"] = NormalWork,
        ["POST api/setup-playbook/run"] = NormalWork,
        ["DELETE api/setup-playbook/run"] = NormalWork,
        ["POST api/setup-playbook/run/provider"] = NormalWork,
        ["POST api/speech/transcribe"] = NormalWork,
        ["POST api/speech/synthesize"] = NormalWork,
        ["POST api/speech/glossary"] = Additive,
        ["POST api/pipeline/start"] = NormalWork,
        ["POST api/pipeline/run"] = NormalWork,
        ["POST api/owner-notifications/test"] = NormalWork,
        ["POST api/mailbox-settings/proposal"] = NormalWork,
        ["POST api/llm/providers/discover"] = NormalWork,
        ["POST api/llm/models/sync"] = ModelSync,
        ["POST api/llm/providers/{providerId}/models/sync"] = Additive,
        ["POST api/llm/models"] = Additive,
        ["POST api/source-accounts"] = Additive,
        ["POST api/hacker-news-accounts"] = Additive,
        ["POST api/mastodon-accounts"] = Additive,
        ["POST api/plugin-accounts"] = Additive,
        ["POST api/channel-plugins/preview"] = PreviewOnly,
        ["POST api/slack-accounts"] = Additive,
        ["POST api/linked-device-links"] = Additive,
        ["POST api/linked-device-links/{linkId:guid}"] = Additive,
        ["POST api/discourse-accounts/authorisations"] = Additive,
        ["POST api/discourse-accounts/authorisations/{attemptId:guid}/poll"] = Additive,
        ["DELETE api/discourse-accounts/authorisations/{attemptId:guid}"] = Additive,
        ["POST api/misskey-accounts/authorisations"] = Additive,
        ["POST api/misskey-accounts/authorisations/{attemptId:guid}/poll"] = Additive,
        ["DELETE api/misskey-accounts/authorisations/{attemptId:guid}"] = Additive,
        ["POST api/microsoft-sign-ins"] = Additive,
        ["POST api/microsoft-sign-ins/{signInId:guid}/complete"] = Additive,
        ["POST api/telegram-sign-ins"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/code"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/code/resend"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/password"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/cancel"] = Additive,
        ["PUT api/settings"] = BudgetRaiseRefused,
        ["PUT api/settings/note-language/ui-language"] = UiLanguage,
        ["PUT api/preferences/theme"] = DisplayPreference,
        ["PUT api/preferences/language"] = DisplayPreference,
        ["POST api/speech/settings/cloud-consent"] = NothingToAgree,
        ["DELETE api/speech/settings/cloud-consent"] = NothingToAgree,
        ["PUT api/speech/voice/spoken-replies"] = SwitchingOffOnly,
    };

    private static readonly string[] OpenToEmergencySessions =
    [
        "DELETE api/session/pending-changes/notice",
        "POST api/session/step-up",
        "POST api/session/step-up/passkey/options",
        "POST api/session/step-up/passkey",
        "POST api/notes/done",
        "POST api/briefing/seen",
        "PUT api/notes/{messageRefId:guid}/done",
        "DELETE api/notes/{messageRefId:guid}/done",
        "PUT api/notes/{messageRefId:guid}/kept-open",
        "DELETE api/notes/{messageRefId:guid}/kept-open",
        "POST api/notes/{messageRefId:guid}/open-link",
        "POST api/notes/{messageRefId:guid}/recheck",
        "PUT api/source-accounts/{id:guid}/display-name",
        "PUT api/source-accounts/{id:guid}/icon",
        "POST api/source-accounts/{id:guid}/test",
        "POST api/source-accounts/{id:guid}/sign-in-halt/release",
        "POST api/assistant/turns",
        "POST api/assistant/welcome",
        "POST api/assistant/actions/{pendingId:guid}/confirm",
        "DELETE api/assistant/actions/{pendingId:guid}",
        "POST api/assistant/actions/log/{logId:guid}/undo",
        "POST api/channel-setup/auto-open",
        "POST api/channel-setup/choose",
        "POST api/channel-setup/skip/{kind}",
        "POST api/channel-setup/postpone",
        "POST api/channel-setup/finish",
        "POST api/channel-setup/discard",
        "POST api/setup-playbook/run",
        "DELETE api/setup-playbook/run",
        "POST api/setup-playbook/run/provider",
        "POST api/speech/transcribe",
        "POST api/speech/synthesize",
        "POST api/speech/glossary",
        "POST api/pipeline/start",
        "POST api/pipeline/run",
        "POST api/owner-notifications/test",
        "POST api/channel-plugins/preview",
        "PUT api/settings",
        "PUT api/settings/note-language/ui-language",
        "PUT api/preferences/theme",
        "PUT api/preferences/language",
        "PUT api/speech/voice/spoken-replies",
    ];

    private static readonly string[] RefusedToEmergencySessionsOnly =
    [
        "POST api/session/password",
        "POST api/session/totp/enrolment",
        "POST api/session/totp",
        "POST api/session/totp/disable",
        "POST api/session/recovery-codes",
        "POST api/session/passkeys/options",
        "POST api/session/passkeys",
        "DELETE api/session/passkeys/{id:guid}",
        "POST api/app-link/sign-in/once/notices/{id:guid}/seen",
        "POST api/llm/models/sync",
        "POST api/llm/providers/{providerId}/models/sync",
        "POST api/speech/settings/cloud-consent",
        "DELETE api/speech/settings/cloud-consent",
        "POST api/llm/providers/discover",
        "POST api/llm/models",
        "POST api/source-accounts",
        "POST api/hacker-news-accounts",
        "POST api/mastodon-accounts",
        "POST api/plugin-accounts",
        "POST api/slack-accounts",
        "POST api/linked-device-links",
        "POST api/linked-device-links/{linkId:guid}",
        "POST api/discourse-accounts/authorisations",
        "POST api/discourse-accounts/authorisations/{attemptId:guid}/poll",
        "POST api/misskey-accounts/authorisations",
        "POST api/misskey-accounts/authorisations/{attemptId:guid}/poll",
        "POST api/microsoft-sign-ins",
        "POST api/microsoft-sign-ins/{signInId:guid}/complete",
        "POST api/telegram-sign-ins",
        "POST api/telegram-sign-ins/{signInId:guid}/code",
        "POST api/telegram-sign-ins/{signInId:guid}/code/resend",
        "POST api/telegram-sign-ins/{signInId:guid}/password",
        "POST api/telegram-sign-ins/{signInId:guid}/cancel",
        "POST api/mailbox-settings/proposal",
        "DELETE api/discourse-accounts/authorisations/{attemptId:guid}",
        "DELETE api/misskey-accounts/authorisations/{attemptId:guid}",
    ];

    private const string DecisionNote = "decided by the project lead 2026-12-24, owner informed";

    private static readonly string[] SettingRoutes =
    [
        "PUT api/settings/polling",
        "PUT api/settings/briefing",
        "PUT api/speech/settings",
        "PUT api/profile/picture",
    ];

    [Test]
    public void Every_write_route_a_restricted_session_may_use_is_decided_for_the_session_of_an_emergency_link()
    {
        var restricted = AllowList.Where(entry => entry.Value is not (Anonymous or DeviceToken or LinkToken or McpToken))
            .Select(entry => entry.Key);

        restricted.ShouldBe(OpenToEmergencySessions.Concat(RefusedToEmergencySessionsOnly), ignoreOrder: true);
    }

    [Test]
    public void Every_route_refused_to_the_session_of_an_emergency_link_is_refused_by_something()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        RefusedToEmergencySessionsOnly
            .Where(key => !routes[key].RefusesEmergencyLink && !routes[key].NeedsFreshSignIn && AllowList[key] != NoEmergencyLink)
            .ShouldBeEmpty();
    }

    [Test]
    public void No_route_listed_as_open_refuses_the_session_of_an_emergency_link()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        OpenToEmergencySessions.Where(key => routes[key].RefusesEmergencyLink).ShouldBeEmpty();
    }

    [Test]
    public void The_setting_routes_need_an_unrestricted_session()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        SettingRoutes.Where(key => !routes[key].Unrestricted).ShouldBeEmpty(DecisionNote);
        RecoveryRefusedSettings.All.Where(setting => !setting.SwitchingOffAllowed).Select(setting => "PUT " + setting.PutRoute)
            .ShouldBeSubsetOf(SettingRoutes);
        RecoveryRefusedSettings.All.Where(setting => setting.SwitchingOffAllowed).Select(setting => "PUT " + setting.PutRoute)
            .ShouldAllBe(key => AllowList.GetValueOrDefault(key) == SwitchingOffOnly);
    }

    [Test]
    public void Every_write_route_needs_an_unrestricted_session_or_is_listed_with_a_reason()
    {
        var unguarded = WriteRouteScan.Routes.Where(route => !route.Unrestricted && !AllowList.ContainsKey(route.Key)).Select(route => route.Key);

        unguarded.ShouldBeEmpty();
    }

    [Test]
    public void Every_listed_route_exists_is_unguarded_and_anonymous_exactly_when_listed_so()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        AllowList.Keys.Where(key => !routes.TryGetValue(key, out var route) || route.Unrestricted).ShouldBeEmpty();
        AllowList.Where(entry => routes[entry.Key].Anonymous != (entry.Value == Anonymous)).Select(entry => entry.Key).ShouldBeEmpty();
        AllowList.Values.ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason));
    }
}
