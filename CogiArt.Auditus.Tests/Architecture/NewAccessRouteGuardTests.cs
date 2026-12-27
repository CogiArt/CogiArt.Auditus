// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// A fresh sign-in is asked of what gives a new access, sets a secret or sends content to a new destination. Every write route either
/// asks for it (by its policy, or by the conditional step for only some of its requests) or stands on the list below with the reason.
/// A new route fails the first test until it is one or the other.
/// </summary>
[TestFixture]
public sealed class NewAccessRouteGuardTests
{
    private const string Removes = "removes, switches off or stops something";
    private const string Continues = "continues a flow whose start asks for the fresh sign-in";
    private const string Work = "everyday work with accounts, providers and content already connected";
    private const string Setting = "a setting of this installation: no access, secret or destination";
    private const string Guide = "the state of the setup guide";
    private const string LooksUp = "reads or looks something up and connects nothing";
    private const string PublicContent = "no secret: reads public content only";
    private const string ModelSync =
        "only at a provider that is switched on: adds models, switches on or off those an update added, sets a default only while none is set";
    private const string SenderRules = "changes which messages are processed; where they are processed stays the same";
    private const string LocalProgram = "loads a program or model onto this server";
    private const string NothingToAgree = "consent to a cloud speech service: only a linked app keeps consents";
    private const string SignIn = "a way of signing in, confirming or cancelling: it proves itself";
    private const string Program = "a program with its own token; no owner session reaches it";

    private static readonly Dictionary<string, string> Reasons = new(StringComparer.Ordinal)
    {
        ["DELETE api/assistant/actions/{pendingId:guid}"] = Removes,
        ["DELETE api/assistant/history"] = Removes,
        ["DELETE api/vault/devices/{id:guid}"] = Removes,
        ["DELETE api/vault/devices/{id:guid}/record"] = Removes,
        ["DELETE api/llm/models/{modelId}"] = Removes,
        ["DELETE api/discourse-accounts/authorisations/{attemptId:guid}"] = Removes,
        ["DELETE api/misskey-accounts/authorisations/{attemptId:guid}"] = Removes,
        ["POST api/linked-device-links/{linkId:guid}/cancel"] = Removes,
        ["POST api/telegram-sign-ins/{signInId:guid}/cancel"] = Removes,
        ["DELETE api/speech/glossary/{id:guid}"] = Removes,
        ["DELETE api/speech/settings/cloud-consent"] = Removes,
        ["DELETE api/profile/picture"] = Removes,
        ["DELETE api/mcp/tokens/{tokenId:guid}"] = Removes,
        ["DELETE api/app-link/clients/{clientId:guid}"] = Removes,
        ["DELETE api/app-link/clients/{clientId:guid}/shared-settings"] = Removes,
        ["DELETE api/app-link/link"] = Removes,
        ["POST api/session/logout"] = Removes,
        ["POST api/discourse-accounts/authorisations/{attemptId:guid}/poll"] = Continues,
        ["POST api/misskey-accounts/authorisations/{attemptId:guid}/poll"] = Continues,
        ["POST api/linked-device-links/{linkId:guid}"] = Continues,
        ["POST api/microsoft-sign-ins/{signInId:guid}/complete"] = Continues,
        ["POST api/telegram-sign-ins/{signInId:guid}/code"] = Continues,
        ["POST api/telegram-sign-ins/{signInId:guid}/code/resend"] = Continues,
        ["POST api/telegram-sign-ins/{signInId:guid}/password"] = Continues,
        ["POST api/assistant/turns"] = Work,
        ["POST api/assistant/welcome"] = Work,
        ["POST api/assistant/actions/{pendingId:guid}/confirm"] = Work,
        ["POST api/assistant/actions/log/{logId:guid}/undo"] = Work,
        ["POST api/briefing/seen"] = Work,
        ["POST api/notes/done"] = Work,
        ["PUT api/notes/{messageRefId:guid}/done"] = Work,
        ["DELETE api/notes/{messageRefId:guid}/done"] = Work,
        ["PUT api/notes/{messageRefId:guid}/kept-open"] = Work,
        ["DELETE api/notes/{messageRefId:guid}/kept-open"] = Work,
        ["POST api/notes/{messageRefId:guid}/open-link"] = Work,
        ["POST api/notes/{messageRefId:guid}/recheck"] = Work,
        ["POST api/pipeline/start"] = Work,
        ["POST api/pipeline/run"] = Work,
        ["POST api/source-accounts/{id:guid}/test"] = Work,
        ["POST api/source-accounts/{id:guid}/sign-in-halt/release"] = Work,
        ["POST api/linked-device-sessions/{accountId:guid}/restart"] = Work,
        ["POST api/owner-notifications/test"] = Work,
        ["POST api/speech/transcribe"] = Work,
        ["POST api/speech/synthesize"] = Work,
        ["PUT api/settings"] = Setting,
        ["PUT api/settings/note-language/ui-language"] = Setting,
        ["PUT api/settings/briefing"] = Setting,
        ["PUT api/settings/polling"] = Setting,
        ["PUT api/owner-notifications/language"] = Setting,
        ["PUT api/preferences/theme"] = Setting,
        ["PUT api/preferences/language"] = Setting,
        ["PUT api/profile/picture"] = Setting,
        ["PUT api/vault/devices/{id:guid}"] = Setting,
        ["PUT api/session/passkeys/{id:guid}"] = Setting,
        ["PUT api/source-accounts/{id:guid}/display-name"] = Setting,
        ["PUT api/source-accounts/{id:guid}/icon"] = Setting,
        ["PUT api/source-accounts/{id:guid}/step-back-when-read"] = Setting,
        ["PUT api/source-accounts/{id:guid}/step-back-when-answered"] = Setting,
        ["PUT api/source-accounts/{id:guid}/open-links-declined"] = Setting,
        ["POST api/sender-block-rules"] = SenderRules,
        ["POST api/sender-block-rules/by-sender"] = SenderRules,
        ["PUT api/sender-block-rules/{id:guid}"] = SenderRules,
        ["DELETE api/sender-block-rules/{id:guid}"] = SenderRules,
        ["POST api/speech/glossary"] = Setting,
        ["PUT api/speech/glossary/{id:guid}"] = Setting,
        ["PUT api/speech/voice/spoken-replies"] = Setting,
        ["POST api/channel-setup/auto-open"] = Guide,
        ["POST api/channel-setup/choose"] = Guide,
        ["POST api/channel-setup/skip/{kind}"] = Guide,
        ["POST api/channel-setup/postpone"] = Guide,
        ["POST api/channel-setup/finish"] = Guide,
        ["POST api/channel-setup/discard"] = Guide,
        ["POST api/setup-playbook/run"] = Guide,
        ["DELETE api/setup-playbook/run"] = Guide,
        ["POST api/setup-playbook/run/provider"] = Guide,
        ["POST api/channel-plugins/preview"] = LooksUp,
        ["POST api/llm/providers/discover"] = LooksUp,
        ["POST api/llm/shared/offer"] = LooksUp,
        ["POST api/mailbox-settings/proposal"] = LooksUp,
        ["POST api/hacker-news-accounts"] = PublicContent,
        ["POST api/llm/models/sync"] = ModelSync,
        ["POST api/llm/providers/{providerId}/models/sync"] = ModelSync,
        ["POST api/linked-device-helpers/signal/install"] = LocalProgram,
        ["POST api/speech/models/install"] = LocalProgram,
        ["POST api/speech/settings/cloud-consent"] = NothingToAgree,
        ["POST api/session/setup"] = SignIn,
        ["POST api/session/setup/code"] = SignIn,
        ["POST api/session/setup/authenticator"] = SignIn,
        ["POST api/session/setup/passkey/options"] = SignIn,
        ["POST api/session/login"] = SignIn,
        ["POST api/session/passkey/options"] = SignIn,
        ["POST api/session/passkey"] = SignIn,
        ["POST api/session/step-up"] = SignIn,
        ["POST api/session/step-up/passkey/options"] = SignIn,
        ["POST api/session/step-up/passkey"] = SignIn,
        ["DELETE api/session/pending-changes/notice"] = SignIn,
        ["POST api/session/pending-changes/cancel"] = SignIn,
        ["POST api/app-link/exchange"] = SignIn,
        ["POST api/app-link/sign-in/fresh/start"] = SignIn,
        ["POST api/app-link/sign-in/once"] = SignIn,
        ["POST api/app-link/sign-in/once/notices/{id:guid}/seen"] = SignIn,
        ["POST api/app-link/sign-in/start"] = SignIn,
        ["POST api/app-link/sign-in/finish"] = SignIn,
        ["POST api/vault/device/pair"] = Program,
        ["PUT api/vault/device/vault/key"] = Program,
        ["POST api/vault/device/entries"] = Program,
        ["PUT api/vault/device/entries/{id:guid}"] = Program,
        ["DELETE api/vault/device/entries/{id:guid}"] = Program,
        ["POST mcp/"] = Program,
    };

    [Test]
    public void Every_write_route_asks_for_a_fresh_sign_in_or_is_listed_with_a_reason()
    {
        var unclassified = WriteRouteScan.Routes.Where(route => !Asks(route) && !Reasons.ContainsKey(route.Key)).Select(route => route.Key);

        unclassified.ShouldBeEmpty(
            "A route that gives a new access, sets a secret or sends content to a new destination asks for a fresh sign-in. "
            + "Otherwise list it here with the reason.");
    }

    [Test]
    public void Every_listed_route_exists_and_does_not_ask_already()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        Reasons.Keys.Where(key => !routes.TryGetValue(key, out var route) || Asks(route)).ShouldBeEmpty();
        Reasons.Values.ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason));
    }

    private static bool Asks(WriteRoute route) => route.NeedsFreshSignIn || route.AsksWhenSendingMore;
}
