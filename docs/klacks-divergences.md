# Divergences from the Klacks original

The LLM provider layer was copied from Klacks.Api (`Domain/Services/Assistant/Providers`, `Domain/Models/Assistant`,
`Domain/Constants`, `Infrastructure/Services/Assistant/Providers`) with only the namespace changed
(`Klacks.Api` to `Klacks.Distill.Api`). Everything not listed here is identical to the original apart from the namespace.
When a fix is made in Klacks, check this list before copying it over.

## Trimmed to what Distill needs (commit 9d7312c)

- `Domain/Models/Assistant/LLMProvider.cs`: no `BaseEntity` base class and no `Models` navigation collection.
  Distill stores providers in its own `LlmProviderSetting`; this type is only the configuration handed to `Configure`.
- `Domain/Models/Assistant/LLMModel.cs`: no `BaseEntity` base class and no `Usages` navigation collection.
  Distill stores models in `LlmModelSetting` and usage in `LlmUsageDay`.
- `Domain/Models/Assistant/LLMFunction.cs`: the toolset telemetry and clarification members `ToolsetSource`,
  `RetrievalScore`, `Labels` and `Effect` are removed. They belong to the Klacks skill toolset, which Distill does not have.
- `Domain/Constants/MutationGuardConstants.cs`: only the tool_choice policy values are kept. The confirmation templates,
  the no-action notice, the force-tool nudge and the recipe-failure texts belong to the Klacksy chat loop, which Distill
  does not have.

## Log statements (no provider text in logs)

Private mail is sent to the LLM and a provider's error body can echo the request. In the provider layer no log statement
may contain a response body, a provider-supplied error message, a model reply or a logged exception object.

- `Infrastructure/Services/Assistant/Providers/Base/BaseHttpProvider.cs`: the streaming error, the probe-rejected,
  non-chat, transient and generic API error logs now carry the status code and the body length instead of the body or
  the extracted provider message. `TestModelAsync` and model discovery log the exception type instead of the exception
  and its message.
- `Base/BaseOpenAICompatibleProvider.cs`: the "chat request skipped" debug log carries the status code instead of the
  exception message; the catch-all error log carries the exception type instead of the exception.
- `DeepSeek/DeepSeekProvider.cs`: same changes as in `BaseOpenAICompatibleProvider` plus the tool_choice fallback error log.
- `Generic/GenericOpenAICompatibleProvider.cs`, `Mistral/MistralProvider.cs`: the catch-all error log carries the exception
  type instead of the exception and its message.
- `Gemini/GeminiProvider.cs`: the "no candidates" log carries the candidate count instead of the serialized response;
  the HTTP and catch-all error logs and the model discovery log carry the exception type.
- `Anthropic/AnthropicProvider.cs`: the API error and streaming API error logs carry the status code and the body length;
  the catch-all, model discovery and `TestModelAsync` logs carry the exception type. Added `using Klacks.Distill.Api.Domain.Logging`
  for `LengthForLog`.
- `Domain/Services/Assistant/Providers/LLMProviderResponse.cs`: XML doc on `Error` states that the value can contain echoed
  request content and must not be logged, stored or returned to a client.

`LLMProviderResponse.Error`, `LLMModelTestResult.ErrorMessage` and the thrown `LLMProviderHttpException` message still carry
the provider's text; callers decide what to do with it. Guarded by `Klacks.Distill.Tests/Infrastructure/ProviderLogLeakTests.cs`.

## Assistant (delivery 1)

- `Infrastructure/Services/Assistant/Providers/Generic/GenericOpenAICompatibleProvider.cs`, `Mistral/MistralProvider.cs`:
  the tool-call sentinels were raw NUL characters written into the source (the divergence `LLMStreamingTokens` warns about).
  They now use `LLMStreamingTokens.ToolCallPrefix` and `ToolCallEnd`; the emitted protocol is byte-identical. Klacks.Api still
  has the raw literals in these two files and should be fixed there too.
  Guarded by `Klacks.Distill.Tests/Infrastructure/ProviderStreamToolCallTests.cs` (canned event streams for all six provider
  classes, delivered in small byte chunks, and a byte scan of the provider folder for NUL).
- `Domain/Services/Assistant/ProviderStreamReader.cs`, `StreamAccumulator.cs` (ported from Klacks.Api): the placeholder echo
  filter is dropped (Distill has no tool-call stand-in text). Every log line carries the exception type or a length, never an
  exception object, an exception message, a token text, a function name or arguments (Klacks logged `LogError(ex, ...)`, the
  raw error message and the function name). A transient failure is recognised by the typed
  `ITransientProviderFailure` (implemented by `LLMProviderHttpException`) instead of markers in the message text, because the
  Distill messages carry the status name ("TooManyRequests"), not the number the Klacks markers look for. The reader takes a
  `TimeProvider` for the backoff. `StreamAccumulator` has no `AppendFunctionCallDelta`, `AppendCompleteFunctionCalls` or `Reset`
  (nothing in Distill uses them).
- `Application/Assistant/Skills/SkillParameterReader.cs`, `SkillParameterTypeValidator.cs`, `SkillParameterValueUnwrapper.cs`
  (ported from Klacks.Api; the type conversion of the reader and the validator is one shared `SkillParameterConverter`):
  only text, integer, boolean, id and ISO date (`yyyy-MM-dd`, no culture-dependent date parsing, no relative day words) are
  supported; the validator also refuses a missing required argument, works on the declared `SkillParameter` list instead of the
  Klacks `SkillDescriptor`, and its refusal texts never echo the received value (Klacks echoes it).
  `SkillParameter`, `SkillParameterType` (String, Integer, Boolean, Date, Enum) and `SkillResult` are Distill-written, not copies.
- `Application/Assistant/Skills/AssistantSkillCatalogue.cs` (new, no Klacks counterpart): a fixed list built from the registered
  skills, refusing a duplicate name, a name outside `^[a-z][a-z0-9_]{2,40}$` and a skill that is not read-only; it describes every
  skill as an `LLMFunction` (the Klacks provider adapters are not copied, see the plan, finding F-S).
- `Domain/Services/Assistant/ToolResultFormatter.cs`, `ToolResultSanitizer.cs`, `ToolResultEntry.cs`, `Domain/Constants/ToolResultMarkers.cs`
  (ported from Klacks.Api): the per-skill list `UntrustedSkillOutputs` and the overload over `LLMFunctionCall` are dropped; the
  untrusted flag travels with each result (`ToolResultEntry.ContainsExternalContent`); the notice no longer mentions web pages; the
  truncation notice is a constant format. `ToolResultSanitizer` is widened: besides the four exact delimiters it finds variants (white
  space or format characters inside the brackets and between the letters, so a zero-width non-joiner or joiner does not hide a
  delimiter; full-width brackets, slash and colon; no space after the colon) with one bounded-gap pattern on the non-backtracking engine
  (linear time). The turn service applies it to every raw text that enters a request again (stored history of both roles, the owner's
  message, the text before a skill call), not only to skill results.
- `Domain/Services/Assistant/ToolsetMembershipGuard.cs` (ported from Klacks.Api): no observe mode, no skill-name aliases, no
  `LLMContext`; it takes the offered names and always rejects (an empty toolset rejects every call, Klacks judges nothing then);
  the log line carries a count only, never the name the model chose.
- `Domain/Constants/LLMRetryConstants.cs` (ported unchanged), `AssistantUsageConstants.cs` and `Domain/Services/Assistant/UsageEstimate.cs`
  (new): fail-closed token estimate for providers that report no stream usage (Gemini, Mistral, Generic).
- `Domain/Services/Assistant/Pseudonymization/*` (ported in part from the Klacks.Api pseudonymisation, `PseudonymWords`, the mail and
  phone patterns, the restorer and the stream restorer; the rest is new): the map lives for one turn in memory and is never stored
  (Klacks keeps `llm_pseudonyms` per installation); the dictionary is built from plain strings (sender names, handles, hosts), not from
  an employee, customer and address register; tokens are `NAME`, `MAIL`, `TEL`, `URL`, `IBAN`, `AHV`, `REF` (no personnel number,
  birthdate, street or legend); numbering is by first appearance in the text; the restorer accepts the canonical form only (no `ma-17`,
  `MA0017` or lower case) and only tokens the turn minted; foreign token-shaped text is neutralised (U+2011) before pseudonymising;
  tool-call markers in the stream pass through and the held text is released first; the arguments are restored structurally after the
  call is assembled; the value walker pseudonymises string values only (numbers, ids, dates, enums are not text); log lines carry no
  value and the map, dictionary and entries print counts only. The dictionary holds every account display name, user name and host
  (the accounts are few and are never capped) and the newest `MaxDictionaryNames` (5000) distinct sender names and addresses.
  **Residual risk (documented, pinned by an ignored test in `AssistantTurnServiceTests`):** a sender beyond the newest 5000 stored
  references is not in the dictionary, so its name in the owner's question or in a stored answer is not masked in the next turn (the
  sender field of a skill result is masked as a whole whatever the dictionary knows). Closing it would mean storing the pseudonyms.
- `Domain/Services/Assistant/Pseudonymization/LocalModelEndpoint.cs` (ported from Klacks.Api, same rule and same test cases): moved
  from the infrastructure to the domain; the decision is made by `Application/Assistant/AssistantLlmResolver.cs`, not by the provider
  decorator. Klacks hands the base URL only to the generic OpenAI-compatible client; Distill does the same through the new member
  `ConfiguredLlm.LocalCandidateBaseUrl`, set by `LlmProviderFactory` (null for every named cloud client).
  Same rule as in Klacks, including its limit: a host name without a dot (a container proxy such as `litellm`) counts as local, and a
  proxy behind such an address that forwards to a cloud service sends everything unmasked (the local
  judgement comes first, owner decision Q3); a host name with a dot that does not end in `.local` is masked. There is no switch: the
  masking is always on for a model that is not local (owner decision 2026-12-02; Klacks has a switch, Distill has none). The knowledge
  nuggets `WhatGoesToTheModel` and `Pseudonymisation` say so in plain words. The pseudonymising
  decorator (`Application/Assistant/PseudonymizingLlmProvider.cs`) only restores: the request is pseudonymised once by the turn
  service through `IPseudonymSession` (Klacks pseudonymises inside its decorator), because a second pass over a request that already
  carries the tokens of the turn would neutralise them.
- `Domain/Services/Assistant/Pseudonymization/PseudonymWords.cs`: unchanged folding, with an added `FormC` normalisation before folding so
  a decomposed umlaut in the text matches the stored one.
- `Domain/Services/Assistant/Pseudonymization/PseudonymPatterns.cs` (mail and phone rules ported from Klacks.Api `PseudonymPatterns`, the
  rest new): the mail rule takes letters and digits of any script (Klacks: ASCII only); the phone rule is not blocked by a colon in front
  of it, so a number after a label ("Tel: 079 ...") is found; it is blocked only after a digit and a colon (a time such as "12:30 ...") or
  a double colon (Klacks: after any colon); it has no branch for known numbers of a communication table (Distill has none); it also finds web addresses (with a scheme or
  `www`, or a host followed by a path; a host alone is left, because it is as often a file name), IBANs (checksum checked), Swiss AHV
  numbers, card numbers (Luhn checked) and long digit runs (eight or more, never a date written as yyyyMMdd). A web address is found
  before a mail address so an address inside a link stays part of the link.
- `Domain/Services/Assistant/Pseudonymization/PseudonymValueWalker.cs`, `Application/Assistant/AssistantResultMasker.cs` (new, no Klacks
  counterpart): a skill result is masked structurally, string value by string value (Klacks masks the serialised text, with the
  escape trap of `ü`). The fields that name a person or an account (sender name, sender address, account name) are masked as a
  whole whatever the dictionary knows, because the dictionary is capped at `MaxDictionaryNames`; numbers, ids, dates and enum values
  are never text and never meet a text rule, so a released word such as a platform name stays readable when a sender is named alike.
- `Application/Assistant/PseudonymizingLlmProvider.cs`, `AssistantNetText.cs` (decorator ported in shape from Klacks, not in behaviour):
  besides restoring, it is a second net. Before a call it looks over the final request (the last message and the history, not the system
  prompt) for a value the session would still mask, in text that is neither Distill's own words nor a token, and refuses the call with
  a fixed text when it finds one: nothing is sent, the turn ends with the code `PseudonymRefused`. A request with an image is refused
  while the session masks. Every member of `ILLMProvider` is forwarded explicitly, default members included.
- `Infrastructure/Services/Assistant/Providers/Base/LLMProviderHttpException.cs` (copied provider file, edited): it implements the new
  `Domain/Services/Assistant/Providers/ITransientProviderFailure.cs` (`IsTransient`), so the stream reader and the turn service
  recognise a temporary failure without reading the message text.
- `Application/Interfaces/IAssistantSkill.cs` (new; replaces the Klacks `ISkill`): name, description, declared parameters, `IsReadOnly`
  and `ExecuteAsync(parameters, cancellationToken)`. No `SkillCategory`, `RequiredPermissions`, `RequiredCapabilities` or
  `SkillExecutionContext`: Distill has one owner and no permission model, and the catalogue refuses a skill that is not read-only.
- `Application/Assistant/AssistantTurnService.cs`, `AssistantToolRunner.cs`, `AssistantPromptBuilder.cs`, `AssistantUsageMeter.cs`,
  `AssistantTurnGate.cs` (Distill-written, not a copy of the Klacks chat loop): at most six model calls per turn, the sixth sent
  without skills so a turn always ends in text; at most five skill calls run per round (the rest get the code `TooManyCalls`) and the
  results of a round share a character budget, so a foreign mail cannot talk the model into a flood of reads that empties the daily
  budget shared with the pipeline; no forced tool choice (the providers differ); the skill results of a round go back as
  one framed user message; the budget is checked before every round with a fail-closed estimate and the usage is stored after it
  (the provider's report, else the estimate); one turn at a time per process; only a finished turn is stored. Not carried over from
  Klacks: `RepeatedWriteCallGuard` (no write skill yet), `PlaceholderEchoFilter`, `InternalIdentifierRedactor`, retrieval,
  `find_tools`, recipes, learning and the Klacks provider adapters (the Distill providers already map `LLMFunction` to the schema of
  their API).
- `Presentation/Controllers/AssistantController.cs`, `Presentation/Hosting/SseWriter.cs` (Distill-written, against the Klacks
  `ChatController.StartEventStreamAsync`): `Cache-Control` stays the `no-store` of the security middleware (Klacks sets `no-cache`);
  no `Connection: keep-alive` header (a connection-specific header is invalid in HTTP/2; Klacks sets it); `X-Accel-Buffering: no` is
  kept; the cookie session and the `X-Distill-Request` header guard the request (Klacks: JWT); the events are `stream_start`,
  `content`, `function_call`, `function_result`, `done` and `error` and carry no parameter, no result and no pseudonym; every failure is
  an `error` event with a code, never a message; a turn that cannot start answers 400, 409 or 424 with the same code body.
- `Application/Assistant/Knowledge/*.md`, `DistillKnowledgeCatalogue.cs`, `Skills/ExplainDistillSkill.cs` (new): Distill has no
  Klacksy knowledge seeder, so the "Klacksy knows everything" rule is met by embedded English nuggets, one per
  `DistillKnowledgeTopic`, which the skill `explain_distill` returns by enum value only (no free text path). A feature that changes
  what the assistant may say changes its nugget in the same change.
- `Application/Assistant/AssistantLlmResolver.cs` (new): the one place that asks the provider factory for the default model; the
  assistant decides there whether a call is masked (always, unless the model is local). `LlmProviderFactory` and the mail pipeline are not
  changed: the pipeline still sends sender, subject and text of an AI-eligible message to the model unmasked.

## Assistant (delivery 3: actions)

- `RepeatedWriteCallGuard` is not ported; its meaning is reduced to one rule: each action kind runs at most once per turn
  (`AssistantActionTurnState`, result code `OneActionPerTurn`).
- No `ConfirmationRedemptionGuard` and no confirm skill: the model can never confirm. The server matches the owner's message against
  a fixed word list and the id of the open card (`confirmsPendingId`) before any model is resolved; the check icon calls a route.
- The pending store is in memory (`PendingAssistantActionStore`, one card, 5 minutes); Klacks persists its pending actions. A restart
  drops the open card.
- One writer (`AssistantActionExecutor`) and an audit table `assistant_action_log` with undo (Klacks has no undo for assistant
  writes); a guard test pins who may reach the executor.

## Assistant (delivery 2: speech)

Since slice 2 of the Klacks.Common adoption the classes named in this section live in the library (`common/Klacks.Common`,
`Klacks.Common.Api/Speech/...`) with the same behaviour; see "Slice 2: the speech area" below for what differs.

- `Application/Services/TtsTextSanitizer.cs`: copied 1:1 from Klacks.Api (namespace only).
- `TtsTextChunker` is not ported to the API: its meaning moved to the Ui (`speech-sentence-splitter.helper.ts`), which cuts the
  streamed answer into sentences (a sentence end plus white space from 24 characters, a forced cut at 400, surrogate safe). The API
  takes one sentence of at most 400 characters per request and has no `WavConcatenator`.
- `ITtsProvider` and the provider choice are not ported: the one voice is the local Klacks.Stt, so `ILocalTtsClient` (after
  `LocalSttClient`) returns a `SpeechSynthesisResult` (audio or a failure kind) and never throws for a service or network failure.
- `LocalTtsService` is rewritten, not copied: no `LogError(ex)`, no address in a log line, no `ex.Message`, failure kinds instead of
  exceptions, the error body of the service is read up to 1 KiB and only for its `error.code`, the answer must be a mono 16-bit
  PCM WAV of at most 4 MiB, no key is sent; the address is the configured one (`Distill:Speech:LocalSttUrl`, checked by the
  endpoint rule when the API starts), never one from the database.
- `TtsController` is not copied: no provider choice, no test route that returns the text of an exception, busy is **429** (Klacks
  answers 503), the voice model is never installed by a Distill route (an owner step with the recorded licence consent).
- `SpokenTokenFilter` is new (Klacks has no pseudonyms): every pseudonym token and every form of it that the neutraliser makes
  is replaced by the word "unknown" in the language of the request before synthesis, so a token is never spoken.
- Voice ids live in `Domain/Constants/SpeechVoiceIds` (the Domain model needs them; the plan had put the list into
  `SpeechSynthesisRules` in the Application).
- Klacks.Ui `audio-queue.service.ts` is not copied: its behaviour (a queue of audio pieces, stop at once) is rebuilt on the Web
  Audio API (`SpeechPlaybackQueueService`), because blob addresses for an audio element would be blocked by the
  Content-Security-Policy of Distill (no `media-src`).
- The transcription timeout of `POST /api/speech/transcribe` is 60 seconds (was 30) because the assistant bar records up to 30
  seconds. Like Klacks (whose installer registers the address), the owner never enters the address of Klacks.Stt or a key: the
  start script hands the address to the API (`LocalSpeechTarget`), and without a stored row speech is on.

## Owner notifications (delivery 5)

Distill tells its owner about four urgent situations over a Telegram bot the owner creates himself. Klacks has a Telegram messaging
plugin (`Klacks.Plugin.Messaging`, `TelegramMessagingProvider`); it was **not copied**, because it does the opposite of what Distill
needs in several places:

- Klacks logs the failure with `_logger.LogError(ex, "Failed to send Telegram message")` and the Bot API error body with
  `LogWarning("Telegram API error: {StatusCode} - {Body}", ...)`, and it returns `ex.Message` as the error text. Distill logs nothing
  of the service's answer, never an exception object and never an exception message (the type name and the outcome name only); the
  address of every call carries the bot token, so the named HTTP client has no logger at all (`RemoveAllLoggers`) and a failed call
  carries no text of the service into a result, a log or an error body (fixed words only: `BotUnreachable`, `NoBot`, `PairingBusy`,
  `NothingReceived`, `NotReady`, `Cooldown`).
- Klacks reaches Telegram through webhooks (`IWebhookRegistrar`, webhook validation and inspection, a `getWebhookInfo` call).
  Distill listens on `127.0.0.1` only, so it has no webhook: it calls `getUpdates` **only during pairing** (to read the one-time
  code a `/start <code>` message carries) and never otherwise. Exactly three Bot API calls exist (`getMe`, `getUpdates`,
  `sendMessage`), and a guard on the one named client refuses any other path, method, host, query key or body before a connection
  opens (`TelegramBotRequestGuardHandler`); the client follows no redirect, keeps no cookie, uses no proxy and refuses private
  addresses at connect time.
- Klacks's `SendMessageAsync` takes a recipient and a free text from its caller. Distill's channel takes **no recipient parameter
  and no free text**: the recipient is the chat the owner confirmed (the server read it itself from the bot; no chat id is typed or
  sent by the client), and the text is rendered from fixed per-language templates and counts (`OwnerNotificationTemplateTexts`).
  Link previews are switched off.
- Klacks stores the bot token in the provider configuration JSON; Distill stores it encrypted (`ISecretProtector`) in one settings
  row and never returns it (the summary has `hasBotToken` and the bot's public name only; the chat is shown by its last four digits).
- Klacks pairs by a recipient the user enters; Distill pairs by a one-time code in a deep link (`https://t.me/<bot>?start=<code>`,
  10 minutes) and an owner confirmation of the chat the server found.
- New in Distill (Klacks has no counterpart): the event ledger with at-most-once reservation, the quiet hours 22:00-07:00, the
  two-hour cap, the bundle after the quiet hours, the fetch-failure rule (3 hours, or twice the polling interval when that is longer,
  with an evidence window) and the rule `OwnerNotificationKindRules.FollowsSchedule`, which keeps a later security kind with an
  immediate path out of the schedule without a rebuild.
- The product sentence that goes with it: Distill never sends anything through your accounts; its only sending path is its own
  notification channel to you (`docs/api.md`, "Owner notifications").

## Klacks.Common library (submodule `common/Klacks.Common`)

The shared settings library of Pennino and Distill is a git submodule, not a copy. The gitlink is the only pin (plan
`docs/plans/2026-12-17-klacks-common-adoption.md`, decision D9); every pin change is reviewed and recorded here, and
`PinnedCommonGuardTests` fails when this section does not name the commit of the gitlink.

- Pinned commit: `d158698bc2a9a9c8c9277cbe14c2a16abb1757df` (2026-12-18, the library's main after the LLM area and its README
  section 7; a fresh clone at this commit is green: 1476 .NET tests, the demo's build, 33 UI tests and lint). Slice 1 calls the
  library for the colour theme, the UI language and the open explanations (`AddKlacksCommon` with the speech and the LLM area
  switched off, `ApplyKlacksCommonConfigurations(KlacksCommonAreas.WithoutSpeech)`, `MapKlacksCommonPreferences`,
  `provideKlacksCommon`). Same table `owner_preference`, same routes `api/preferences`, same browser keys `distill.theme`,
  `distill.language` and `distill.expandedExplanations`; no migration. The library's speech and LLM code is compiled in but neither
  registered nor mapped.
- The library's preference writes are open to a session signed in with a recovery code, as Distill's own were (they are display
  preferences on the allow-list of `UnrestrictedRouteGuardTests`); its secret writes would need a fresh sign-in and its deletions an
  unrestricted session (`KcEndpointKindPolicies`), though slice 1 maps none.
- Outbound HTTP of the library at this pin: the files of its README section "Outbound HTTP", guarded by
  `CommonOutboundHttpGuardTests`.

### Slice 2: the speech area (2026-12-18)

The pin stays at `d158698`. The speech area is now registered and mapped (`Speech.Enabled`, `ApplyKlacksCommonConfigurations()`
with the speech tables, `MapKlacksCommonSpeech`); the LLM area stays off. Distill's own speech code is gone apart from what the
library leaves to the app. Differences a reader of the code or the owner can notice:

- **InstallKey not adopted.** The library's `Speech.InstallKey` (only from library commit `b2bb0ed`, one commit above the pin) sends
  model installations only with a separate key. Distill's Klacks.Stt on the owner's computer and in the Windows bundle runs without
  any key, so with that commit the models would never be installed there by themselves. At `d158698` the installer sends the speech
  key (`Distill:Speech:ApiKey`, on the native server the same value as `Stt__ApiKey`), exactly as Distill's own installer did. The
  library's main also adds a new package (`ModelContextProtocol.AspNetCore`), which this slice may not take. Request to the library:
  allow installing without a key when Klacks.Stt itself runs without one, or let the app opt in.
- **Installer moved early.** The plan kept Distill's installer until slice 5; at this pin the library's speech area brings its own
  hosted installer with the same rules, and two installers must not run, so Distill's copy was deleted in this slice.
- **One time budget.** The cleanup and the AI correction share 3 seconds after the recognition (`SpeechPostProcessingLimits`), the
  correction needs at least 0.5 seconds of it. Distill's own code gave each step 3 seconds.
- **Output token cap.** The correction asks for at most `min(1024, 2 × estimated transcript tokens + 32)` output tokens
  (`SpeechOutputTokenCap`); Distill's own code asked for a fixed 1024. The system text and the message format are the same.
- **Answers.** `POST /api/speech/transcribe` also answers `correction` (`corrected`, `uncorrected-timeout`, `uncorrected-error`,
  `skipped`), `GET /api/speech/settings` also `localModelsAvailable`; both additive, the UI ignores them. The library writes one
  duration log line per transcription and per model installation (ids, milliseconds and outcomes, no text).
- **Correction model.** With the LLM area off, the correction keeps using the owner's default model through Distill's resolver, as
  before (`DistillSpeechCorrectionModelResolver`). The library's own resolver would need an explicitly chosen model; that comes with the
  LLM area (slice 4).
- **Named HTTP clients.** Only the two the library registers in its speech area (`local-stt`, `local-cleanup`) were duplicates and are
  gone from Distill. `llm`, `llm-sync`, `llm-discovery` and `cloud-stt` stay Distill's (with its private-address guard), because the
  library registers them only with its LLM area; moving the private-address rules into an `ILlmHttpClientCustomizer` waits for slice
  4. `LlmStoredEndpointGuardTests` builds these clients together with the library and passes.
- **Guards over library code.** `SpeechSynthesisCodeFiles` now lists the moved files in the submodule, so Distill's log and shape rules
  keep running over the code Distill ships; a log template held in a constant of the same file is checked as the literal it holds.
