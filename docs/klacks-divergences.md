# Divergences from the Klacks original

The LLM provider layer was copied from Klacks.Api (`Domain/Services/Assistant/Providers`, `Domain/Models/Assistant`,
`Domain/Constants`, `Infrastructure/Services/Assistant/Providers`) with only the namespace changed
(`Klacks.Api` to `CogiArt.Auditus.Api`). Everything not listed here is identical to the original apart from the namespace.
When a fix is made in Klacks, check this list before copying it over.

## Trimmed to what Auditus needs (commit 9d7312c)

- `Domain/Models/Assistant/LLMProvider.cs`: no `BaseEntity` base class and no `Models` navigation collection.
  Auditus stores providers in its own `LlmProviderSetting`; this type is only the configuration handed to `Configure`.
- `Domain/Models/Assistant/LLMModel.cs`: no `BaseEntity` base class and no `Usages` navigation collection.
  Auditus stores models in `LlmModelSetting` and usage in `LlmUsageDay`.
- `Domain/Models/Assistant/LLMFunction.cs`: the toolset telemetry and clarification members `ToolsetSource`,
  `RetrievalScore`, `Labels` and `Effect` are removed. They belong to the Klacks skill toolset, which Auditus does not have.
- `Domain/Constants/MutationGuardConstants.cs`: only the tool_choice policy values are kept. The confirmation templates,
  the no-action notice, the force-tool nudge and the recipe-failure texts belong to the Klacksy chat loop, which Auditus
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
  the catch-all, model discovery and `TestModelAsync` logs carry the exception type. Added `using CogiArt.Auditus.Api.Domain.Logging`
  for `LengthForLog`.
- `Domain/Services/Assistant/Providers/LLMProviderResponse.cs`: XML doc on `Error` states that the value can contain echoed
  request content and must not be logged, stored or returned to a client.

`LLMProviderResponse.Error`, `LLMModelTestResult.ErrorMessage` and the thrown `LLMProviderHttpException` message still carry
the provider's text; callers decide what to do with it. Guarded by `CogiArt.Auditus.Tests/Infrastructure/ProviderLogLeakTests.cs`.

## Assistant (delivery 1)

- `Infrastructure/Services/Assistant/Providers/Generic/GenericOpenAICompatibleProvider.cs`, `Mistral/MistralProvider.cs`:
  the tool-call sentinels were raw NUL characters written into the source (the divergence `LLMStreamingTokens` warns about).
  They now use `LLMStreamingTokens.ToolCallPrefix` and `ToolCallEnd`; the emitted protocol is byte-identical. Klacks.Api still
  has the raw literals in these two files and should be fixed there too.
  Guarded by `CogiArt.Auditus.Tests/Infrastructure/ProviderStreamToolCallTests.cs` (canned event streams for all six provider
  classes, delivered in small byte chunks, and a byte scan of the provider folder for NUL).
- `Domain/Services/Assistant/ProviderStreamReader.cs`, `StreamAccumulator.cs` (ported from Klacks.Api): the placeholder echo
  filter is dropped (Auditus has no tool-call stand-in text). Every log line carries the exception type or a length, never an
  exception object, an exception message, a token text, a function name or arguments (Klacks logged `LogError(ex, ...)`, the
  raw error message and the function name). A transient failure is recognised by the typed
  `ITransientProviderFailure` (implemented by `LLMProviderHttpException`) instead of markers in the message text, because the
  Auditus messages carry the status name ("TooManyRequests"), not the number the Klacks markers look for. The reader takes a
  `TimeProvider` for the backoff. `StreamAccumulator` has no `AppendFunctionCallDelta`, `AppendCompleteFunctionCalls` or `Reset`
  (nothing in Auditus uses them).
- `Application/Assistant/Skills/SkillParameterReader.cs`, `SkillParameterTypeValidator.cs`, `SkillParameterValueUnwrapper.cs`
  (ported from Klacks.Api; the type conversion of the reader and the validator is one shared `SkillParameterConverter`):
  only text, integer, boolean, id and ISO date (`yyyy-MM-dd`, no culture-dependent date parsing, no relative day words) are
  supported; the validator also refuses a missing required argument, works on the declared `SkillParameter` list instead of the
  Klacks `SkillDescriptor`, and its refusal texts never echo the received value (Klacks echoes it).
  `SkillParameter`, `SkillParameterType` (String, Integer, Boolean, Date, Enum) and `SkillResult` are Auditus-written, not copies.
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
  an employee, customer and address register; tokens are `NAME`, `MAIL`, `TEL`, `URL`, `IBAN`, `AHV`, `REF`, `ADDR` (recognisable street with
  house number, or postcode; no personnel number, birthdate or legend); numbering is by first appearance in the text; the restorer accepts the canonical form only (no `ma-17`,
  `MA0017` or lower case; in the arguments of a tool call such a form refuses the call) and only tokens the turn minted; foreign token-shaped text is neutralised (U+2011) before pseudonymising;
  tool-call markers in the stream pass through and the held text is released first; the arguments are restored structurally after the
  call is assembled; the value walker pseudonymises string values only (numbers, ids, dates, enums are not text); log lines carry no
  value and the map, dictionary and entries print counts only. The dictionary holds every account display name, user name and host
  (the accounts are few and are never capped) and the newest `MaxDictionaryNames` (5000) distinct sender names and addresses.
  **Residual risk (documented, pinned by an ignored test in `AssistantTurnServiceTests`):** a sender beyond the newest 5000 stored
  references is not in the dictionary, so its name in the owner's question or in a stored answer is not masked in the next turn (the
  sender field of a skill result is masked as a whole whatever the dictionary knows). Closing it would mean storing the pseudonyms.
- `Domain/Services/Assistant/Pseudonymization/LocalModelEndpoint.cs` (ported from Klacks.Api, same rule except that a name with a dot at the end such as `ai.` is not local): moved
  from the infrastructure to the domain; the decision is made by `Application/Assistant/AssistantLlmResolver.cs`, not by the provider
  decorator. Klacks hands the base URL only to the generic OpenAI-compatible client; Auditus does the same through the new member
  `ConfiguredLlm.LocalCandidateBaseUrl`, set by `LlmProviderFactory` (null for every named cloud client).
  Same rule as in Klacks, including its limit: a host name without a dot (a container proxy such as `litellm`) counts as local, and a
  proxy behind such an address that forwards to a cloud service sends everything unmasked (the local
  judgement comes first, owner decision Q3); a host name with a dot that does not end in `.local` is masked. There is no switch: the
  masking is always on for a model that is not local (owner decision 2026-12-02; Klacks has a switch, Auditus has none). The knowledge
  nuggets `WhatGoesToTheModel` and `Pseudonymisation` say so in plain words. The pseudonymising
  decorator (`Application/Assistant/PseudonymizingLlmProvider.cs`) only restores: the request is pseudonymised once by the turn
  service through `IPseudonymSession` (Klacks pseudonymises inside its decorator), because a second pass over a request that already
  carries the tokens of the turn would neutralise them.
- `Domain/Services/Assistant/Pseudonymization/PseudonymWords.cs`: unchanged folding, with an added `FormC` normalisation before folding so
  a decomposed umlaut in the text matches the stored one.
- `Domain/Services/Assistant/Pseudonymization/PseudonymPatterns.cs` (mail and phone rules ported from Klacks.Api `PseudonymPatterns`, the
  rest new): the mail rule takes letters and digits of any script (Klacks: ASCII only); the phone rule is not blocked by a colon in front
  of it, so a number after a label ("Tel: 079 ...") is found; it is blocked only after a digit and a colon (a time such as "12:30 ...") or
  a double colon (Klacks: after any colon); it has no branch for known numbers of a communication table (Auditus has none); it also finds web addresses (with a scheme or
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
  prompt) for a value the session would still mask, in text that is neither Auditus' own words nor a token, and refuses the call with
  a fixed text when it finds one: nothing is sent, the turn ends with the code `PseudonymRefused`. A request with an image is refused
  while the session masks. Every member of `ILLMProvider` is forwarded explicitly, default members included.
- `Infrastructure/Services/Assistant/Providers/Base/LLMProviderHttpException.cs` (copied provider file, edited): it implements the new
  `Domain/Services/Assistant/Providers/ITransientProviderFailure.cs` (`IsTransient`), so the stream reader and the turn service
  recognise a temporary failure without reading the message text.
- `Application/Interfaces/IAssistantSkill.cs` (new; replaces the Klacks `ISkill`): name, description, declared parameters, `IsReadOnly`
  and `ExecuteAsync(parameters, cancellationToken)`. No `SkillCategory`, `RequiredPermissions`, `RequiredCapabilities` or
  `SkillExecutionContext`: Auditus has one owner and no permission model, and the catalogue refuses a skill that is not read-only.
- `Application/Assistant/AssistantTurnService.cs`, `AssistantToolRunner.cs`, `AssistantPromptBuilder.cs`, `AssistantUsageMeter.cs`,
  `AssistantTurnGate.cs` (Auditus-written, not a copy of the Klacks chat loop): at most six model calls per turn, the sixth sent
  without skills so a turn always ends in text; at most five skill calls run per round (the rest get the code `TooManyCalls`) and the
  results of a round share a character budget, so a foreign mail cannot talk the model into a flood of reads that empties the daily
  budget shared with the pipeline; no forced tool choice (the providers differ); the skill results of a round go back as
  one framed user message; the budget is checked before every round with a fail-closed estimate and the usage is stored after it
  (the provider's report, else the estimate); one turn at a time per process; only a finished turn is stored. Not carried over from
  Klacks: `RepeatedWriteCallGuard` (no write skill yet), `PlaceholderEchoFilter`, `InternalIdentifierRedactor`, retrieval,
  `find_tools`, recipes, learning and the Klacks provider adapters (the Auditus providers already map `LLMFunction` to the schema of
  their API).
- `Presentation/Controllers/AssistantController.cs`, `Presentation/Hosting/SseWriter.cs` (Auditus-written, against the Klacks
  `ChatController.StartEventStreamAsync`): `Cache-Control` stays the `no-store` of the security middleware (Klacks sets `no-cache`);
  no `Connection: keep-alive` header (a connection-specific header is invalid in HTTP/2; Klacks sets it); `X-Accel-Buffering: no` is
  kept; the cookie session and the `X-Auditus-Request` header guard the request (Klacks: JWT); the events are `stream_start`,
  `content`, `function_call`, `function_result`, `done` and `error` and carry no parameter, no result and no pseudonym; every failure is
  an `error` event with a code, never a message; a turn that cannot start answers 400, 409 or 424 with the same code body.
- `Application/Assistant/Knowledge/*.md`, `AuditusKnowledgeCatalogue.cs`, `Skills/ExplainAuditusSkill.cs` (new): Auditus has no
  Klacksy knowledge seeder, so the "Klacksy knows everything" rule is met by embedded English nuggets, one per
  `AuditusKnowledgeTopic`, which the skill `explain_auditus` returns by enum value only (no free text path). A feature that changes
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

Since slice 2 of the CogiArt.Common adoption the classes named in this section live in the library (`common/CogiArt.Common`,
`CogiArt.Common.Api/Speech/...`) with the same behaviour; see "Slice 2: the speech area" below for what differs.

- `Application/Services/TtsTextSanitizer.cs`: copied 1:1 from Klacks.Api (namespace only).
- `TtsTextChunker` is not ported to the API: its meaning moved to the Ui (`speech-sentence-splitter.helper.ts`), which cuts the
  streamed answer into sentences (a sentence end plus white space from 24 characters, a forced cut at 400, surrogate safe). The API
  takes one sentence of at most 400 characters per request and has no `WavConcatenator`.
- `ITtsProvider` and the provider choice are not ported: the one voice is the local Klacks.Stt, so `ILocalTtsClient` (after
  `LocalSttClient`) returns a `SpeechSynthesisResult` (audio or a failure kind) and never throws for a service or network failure.
- `LocalTtsService` is rewritten, not copied: no `LogError(ex)`, no address in a log line, no `ex.Message`, failure kinds instead of
  exceptions, the error body of the service is read up to 1 KiB and only for its `error.code`, the answer must be a mono 16-bit
  PCM WAV of at most 4 MiB, no key is sent; the address is the configured one (`Auditus:Speech:LocalSttUrl`, checked by the
  endpoint rule when the API starts), never one from the database.
- `TtsController` is not copied: no provider choice, no test route that returns the text of an exception, busy is **429** (Klacks
  answers 503), the voice model is never installed by an Auditus route (an owner step with the recorded licence consent).
- `SpokenTokenFilter` is new (Klacks has no pseudonyms): every pseudonym token and every form of it that the neutraliser makes
  is replaced by the word "unknown" in the language of the request before synthesis, so a token is never spoken.
- Voice ids live in `Domain/Constants/SpeechVoiceIds` (the Domain model needs them; the plan had put the list into
  `SpeechSynthesisRules` in the Application).
- Klacks.Ui `audio-queue.service.ts` is not copied: its behaviour (a queue of audio pieces, stop at once) is rebuilt on the Web
  Audio API (`SpeechPlaybackQueueService`), because blob addresses for an audio element would be blocked by the
  Content-Security-Policy of Auditus (no `media-src`).
- The transcription timeout of `POST /api/speech/transcribe` is 60 seconds (was 30) because the assistant bar records up to 30
  seconds. Like Klacks (whose installer registers the address), the owner never enters the address of Klacks.Stt or a key: the
  start script hands the address to the API (`LocalSpeechTarget`), and without a stored row speech is on.

## Owner notifications (delivery 5)

Auditus tells its owner about four urgent situations over a Telegram bot the owner creates himself. Klacks has a Telegram messaging
plugin (`Klacks.Plugin.Messaging`, `TelegramMessagingProvider`); it was **not copied**, because it does the opposite of what Auditus
needs in several places:

- Klacks logs the failure with `_logger.LogError(ex, "Failed to send Telegram message")` and the Bot API error body with
  `LogWarning("Telegram API error: {StatusCode} - {Body}", ...)`, and it returns `ex.Message` as the error text. Auditus logs nothing
  of the service's answer, never an exception object and never an exception message (the type name and the outcome name only); the
  address of every call carries the bot token, so the named HTTP client has no logger at all (`RemoveAllLoggers`) and a failed call
  carries no text of the service into a result, a log or an error body (fixed words only: `BotUnreachable`, `NoBot`, `PairingBusy`,
  `NothingReceived`, `NotReady`, `Cooldown`).
- Klacks reaches Telegram through webhooks (`IWebhookRegistrar`, webhook validation and inspection, a `getWebhookInfo` call).
  Auditus listens on `127.0.0.1` only, so it has no webhook: it calls `getUpdates` **only during pairing** (to read the one-time
  code a `/start <code>` message carries) and never otherwise. Exactly three Bot API calls exist (`getMe`, `getUpdates`,
  `sendMessage`), and a guard on the one named client refuses any other path, method, host, query key or body before a connection
  opens (`TelegramBotRequestGuardHandler`); the client follows no redirect, keeps no cookie, uses no proxy and refuses private
  addresses at connect time.
- Klacks's `SendMessageAsync` takes a recipient and a free text from its caller. Auditus' channel takes **no recipient parameter
  and no free text**: the recipient is the chat the owner confirmed (the server read it itself from the bot; no chat id is typed or
  sent by the client), and the text is rendered from fixed per-language templates and counts (`OwnerNotificationTemplateTexts`).
  Link previews are switched off.
- Klacks stores the bot token in the provider configuration JSON; Auditus stores it encrypted (`ISecretProtector`) in one settings
  row and never returns it (the summary has `hasBotToken` and the bot's public name only; the chat is shown by its last four digits).
- Klacks pairs by a recipient the user enters; Auditus pairs by a one-time code in a deep link (`https://t.me/<bot>?start=<code>`,
  10 minutes) and an owner confirmation of the chat the server found.
- New in Auditus (Klacks has no counterpart): the event ledger with at-most-once reservation, the quiet hours 22:00-07:00, the
  two-hour cap, the bundle after the quiet hours, the fetch-failure rule (3 hours, or twice the polling interval when that is longer,
  with an evidence window) and the rule `OwnerNotificationKindRules.FollowsSchedule`, which keeps a later security kind with an
  immediate path out of the schedule without a rebuild.
- The product sentence that goes with it: Auditus never sends anything through your accounts; its only sending path is its own
  notification channel to you (`docs/api.md`, "Owner notifications").

## CogiArt.Common library (submodule `common/CogiArt.Common`)

The shared settings library of Dictor and Auditus is a git submodule, not a copy. The gitlink is the only pin (plan
`docs/plans/2026-12-17-cogiart-common-adoption.md`, decision D9); every pin change is reviewed and recorded here, and
`PinnedCommonGuardTests` fails when this section does not name the commit of the gitlink.

- Pinned commit: `2384c7212b6e56cce8f75fd352710a53d200186e` (2026-12-18, the library's main with the MCP area, the hosting area and
  the fixes D1, D2, I1, O1; the pin of slices 1 and 2 was `d158698bc2a9a9c8c9277cbe14c2a16abb1757df`, see "Pin 2384c72" below). Slice 1
  calls the library for the colour theme, the UI language and the open explanations (`AddCogiArtCommon`, `MapCogiArtCommonPreferences`,
  `provideCogiArtCommon`), slice 2 for the speech area. Same table `owner_preference`, same routes `api/preferences`, same browser keys
  `auditus.theme`, `auditus.language` and `auditus.expandedExplanations`; no migration. The library's LLM and MCP code is compiled in
  but neither registered nor mapped.
- The library's preference writes are open to a session signed in with a recovery code, as Auditus' own were (they are display
  preferences on the allow-list of `UnrestrictedRouteGuardTests`); its secret writes would need a fresh sign-in and its deletions an
  unrestricted session (`KcEndpointKindPolicies`), though slice 1 maps none.
- Outbound HTTP of the library at this pin: the files of its README section "Outbound HTTP", guarded by
  `CommonOutboundHttpGuardTests`.

### Slice 2: the speech area (2026-12-18)

The pin stays at `d158698`. The speech area is now registered and mapped (`Speech.Enabled`, `ApplyCogiArtCommonConfigurations()`
with the speech tables, `MapCogiArtCommonSpeech`); the LLM area stays off. Auditus' own speech code is gone apart from what the
library leaves to the app. Differences a reader of the code or the owner can notice:

- **InstallKey not adopted.** The library's `Speech.InstallKey` (only from library commit `b2bb0ed`, one commit above the pin) sends
  model installations only with a separate key. Auditus' Klacks.Stt on the owner's computer and in the Windows bundle runs without
  any key, so with that commit the models would never be installed there by themselves. At `d158698` the installer sends the speech
  key (`Auditus:Speech:ApiKey`, on the native server the same value as `Stt__ApiKey`), exactly as Auditus' own installer did. The
  library's main also adds a new package (`ModelContextProtocol.AspNetCore`), which this slice may not take. Request to the library:
  allow installing without a key when Klacks.Stt itself runs without one, or let the app opt in.
- **Installer moved early.** The plan kept Auditus' installer until slice 5; at this pin the library's speech area brings its own
  hosted installer with the same rules, and two installers must not run, so Auditus' copy was deleted in this slice.
- **One time budget.** The cleanup and the AI correction share 3 seconds after the recognition (`SpeechPostProcessingLimits`), the
  correction needs at least 0.5 seconds of it. Auditus' own code gave each step 3 seconds.
- **Output token cap.** The correction asks for at most `min(1024, 2 × estimated transcript tokens + 32)` output tokens
  (`SpeechOutputTokenCap`); Auditus' own code asked for a fixed 1024. The system text and the message format are the same.
- **Answers.** `POST /api/speech/transcribe` also answers `correction` (`corrected`, `uncorrected-timeout`, `uncorrected-error`,
  `skipped`), `GET /api/speech/settings` also `localModelsAvailable`; both additive, the UI ignores them. The library writes one
  duration log line per transcription and per model installation (ids, milliseconds and outcomes, no text).
- **Correction model.** With the LLM area off, the correction keeps using the owner's default model through Auditus' resolver, as
  before (`AuditusSpeechCorrectionModelResolver`). The library's own resolver would need an explicitly chosen model; that comes with the
  LLM area (slice 4).
- **Named HTTP clients.** Only the two the library registers in its speech area (`local-stt`, `local-cleanup`) were duplicates and are
  gone from Auditus. `llm`, `llm-sync`, `llm-discovery` and `cloud-stt` stay Auditus' (with its private-address guard), because the
  library registers them only with its LLM area; moving the private-address rules into an `ILlmHttpClientCustomizer` waits for slice
  4. `LlmStoredEndpointGuardTests` builds these clients together with the library and passes.
- **Guards over library code.** `SpeechSynthesisCodeFiles` now lists the moved files in the submodule, so Auditus' log and shape rules
  keep running over the code Auditus ships; a log template held in a constant of the same file is checked as the literal it holds.

### Pin 2384c72: hosting, MCP, InstallKey, D1, D2 (2026-12-18)

The pin moved from `d158698` to `2384c72` (library main of 2026-12-18; 61 commits: the MCP area, the hosting area with its security
review H1-H11, the keyless installation I1, the extension origins O1, the leaner core entry D1, the raw error for `errorHandledByApp` D2).
No change a user notices in a working setup; the rest is listed here.

- **Hosting area: local mode with all three local steps off.** From this pin `AddCogiArtCommon` always registers the hosting area. Its
  local mode (the default) would put a host filter that accepts only `localhost`, `127.0.0.1` and `[::1]` and an Origin rule for writes
  in front of Auditus' pipeline, and would refuse to start on any listener beyond this computer. That would break every Auditus
  installation except the owner's own computer: the native server behind Caddy gets requests for its public host with the public
  `https://` Origin (400 and 403), the company server listens on its container address (start refused), a local network setup listens
  on every interface (start refused), and the browser extension writes with its `chrome-extension://` Origin (403). Auditus therefore
  sets `Hosting.Mode = Local`, `LocalHostFilteringEnabled = false`, `LocalOriginRuleEnabled = false` and `AllowLanAccess = true` in
  `CogiArtCommonSetup` (constants, not configuration): Auditus' own rules stay in charge exactly as before (`DeploymentSetup`,
  `InternetModeStartupCheck`, `DeploymentWarnings`, `RequestGuardMiddleware`, `SecurityHeadersMiddleware`, `CanonicalLocalHostMiddleware`).
  What remains of the library is its start check, which refuses nothing with these values, and one log warning when `AllowedHosts`
  holds `*` (the same text Auditus' own warning already writes, so such an installation logs it twice). Proven on the composed host
  by `CogiArtCommonHostingAdoptionTests`: the native server on the unix socket (public host, HSTS, a write with the public Origin), the
  company server (proxy network, container listener, internal speech host with a key), the Windows installation (127.0.0.1, setup
  code, Klacks.Stt without a key, the extension's write) and a local network (listener on `0.0.0.0`, the LAN name, a cleanup service on a
  private address, the extension's write); each control case switches one library step back on and the setup fails as described.
  **Superseded the same day** for every setup but the native server, see "Hosting guards on per setup" below.

### Hosting guards on per setup (2026-12-18)

The library's host filter and Origin rule (its local mode; the server mode is still the later slice above) now run in front of
Auditus' own rules, configured per setup by `AuditusHostingProfile` from what the installation already configures. No new setting.

| Setup | How Auditus recognises it | Library hosting options |
|---|---|---|
| Owner's computer, Windows installation | local mode, only loopback listeners, only loopback names in `AllowedHosts` | defaults: host filter `localhost`, `127.0.0.1`, `[::1]`; Origin rule on; no LAN access |
| Local network | local mode, a listener beyond this computer (`Urls`, `Kestrel:Endpoints`, `http_ports`/`https_ports`) or a non-loopback name in `AllowedHosts` | `AllowLanAccess`, `LanHosts` = the non-loopback names of `AllowedHosts`; host filter and Origin rule on |
| Company server | internet mode, TCP listener, `TrustedProxyNetwork` | `AllowLanAccess`, `LanHosts` = the public host, `AllowedCookieOrigins` = the public origin; host filter and Origin rule on; afterwards Auditus narrows `HostFilteringOptions` back to exactly the public host |
| Native server (live, Hetzner) | internet mode, every listener a unix socket, no proxy network | unchanged: host filter and Origin rule off, `AllowLanAccess` on, no extra origins |

Common to the first three: `AllowedOrigins = ["chrome-extension://*", "moz-extension://*"]` (the extension writes with its device
token and `credentials: 'omit'`), `OriginRuleCookieNames = ["auditus_session", "__Host-auditus_webauthn"]` (the base name also matches
`__Host-auditus_session`), `OriginRuleExemptPaths = ["/mcp"]` (Auditus' MCP route has its own origin rule), `AllowTauriOrigins` off; in
the Development environment `AllowedCookieOrigins` also holds the UI's development server `http://localhost:4200` (its proxy sends the
target's host, `changeOrigin: true`, so its writes arrive with that origin; `AuditusHostingProfileTests` compares it with `angular.json`).

What changes for a user (everything else as before; `CogiArtCommonHostingAdoptionTests` proves each refusal that only the library
makes with a control case with that step off):

- A browser extension request that carries Auditus' session or passkey cookie is 403, also on the device routes (before: Auditus
  ignored the cookie there). The extension never sends one.
- A write that carries one of these cookies without `Origin` is 403 unless `Sec-Fetch-Site: same-origin`. Browsers send `Origin` on
  every write; only a script with a copied cookie meets this. Auditus' own test client therefore marks its requests `same-origin`.
- On this computer and in a local network a cookie-signed write from a foreign origin is 403 (before: only `Sec-Fetch-Site: cross-site`
  was refused there). `[::1]` is now accepted as a host next to `localhost` and `127.0.0.1`.
- A local network whose `AllowedHosts` holds `*` or a name with a port stops the start with a message that names `AllowedHosts` (before:
  a warning). On this computer alone a `*` is no longer used (only the three loopback names are accepted); Auditus' start warning about
  it stays, although the library's filter now closes what it warns about.
- In a local network the own origin of a LAN page is recognised by the library itself (same scheme and port as the `Host`, the name in
  `LanHosts`), so `AllowedCookieOrigins` stays empty there: listing the same origins again would add nothing.

Library gaps (requests to the library owner):

- **Local mode behind a TLS proxy sees plain http.** The library's steps run before Auditus' forwarded headers, so on the company
  server it takes `http://<public host>` (port 80) and `http://localhost` as the API's "own origin". Auditus' request guard still
  refuses both in the internet mode (403, tested), so nothing opens; but the library alone would let them write with the session cookie.
  Request: an option that switches the own-origin check off (only `AllowedCookieOrigins` count), or the server mode with Auditus'
  internet mode (the later slice).
- **Loopback names are "own" for remote clients too.** With LAN access the library also counts `http://localhost:<port>` and
  `http://127.0.0.1:<port>` (same scheme and port as the `Host`) as the API's own origin when a LAN client sends them. A page on the
  LAN client's own `localhost` with that port passes the library's rule; such a fetch is cross-site for the browser, which then sends
  no `SameSite` session cookie, and Auditus' own rule refuses `Sec-Fetch-Site: cross-site` (403), so nothing opens. Same library request as the first point (own origin only for the host of the request).
- **The local host list always holds the loopback names.** With `LanHosts` the library adds the public host to `localhost`,
  `127.0.0.1` and `[::1]`; for the company server Auditus narrows the resolved `HostFilteringOptions` back to the public host with a
  `PostConfigure` (the library's resolved-host check accepts it). Request: an option for a host list without the loopback names.
- **Local network behind a TLS proxy of its own.** A local installation on a loopback listener with a LAN name in `AllowedHosts` and a
  TLS proxy in front (not a setup Auditus ships or documents) counts as a local network; the library sees plain http there, so the page's
  `https://name` Origin is not the own origin and every cookie-signed write is 403 (fail closed, nothing opens). Such an installation
  belongs in the internet mode. Same library request as the first point.
- **No wildcard host names.** `LanHosts` takes names one by one; a LAN installation with `AllowedHosts=*` cannot be expressed and stops
  the start (see above). This is deliberate in the library and accepted here.
- **Server mode:** taken with the pin a104c33, see "Server mode" below.
- **InstallKey = the speech key.** From this pin the library sends a model installation only with `Speech.InstallKey`, without one it
  sends none (I1), never the api key. The native server's Klacks.Stt has one key (`Stt__ApiKey` = `Auditus__Speech__ApiKey`) and
  refuses a keyless installation (Klacks.Stt `RequestGuardMiddleware`), so `AuditusSpeechAddresses` hands the speech key over as
  `InstallKey` when one is set and none otherwise. The requests are the same as before: the native server installs with its key, the
  owner's computer and the Windows installation without a key (`SpeechKeyDestinationTests`: the installation request carries exactly
  the speech key, or no `Authorization` at all, and goes only to the speech service). A separate installation key (least privilege) is
  possible later as its own configuration value; Auditus has none today.
- **Two new installation states.** A 401/403 to an installation now ends in `NeedsAdminKey` and a 4xx refusal for good in `Refused`;
  both stop retrying until the speech settings change (before: `FailedWillRetry` with a growing wait for ever). Klacks.Stt's
  installation route answers only 200, 201, 404 and 502 (plus 401/403 from its guard), so a 404 (an id the service does not know, for
  example Ribbon 1 on an older Klacks.Stt) is the only new `Refused` it can cause; a 408 or 429 from something between Auditus and
  Klacks.Stt would also end in `Refused` instead of a retry (library request: treat 408 and 429 like 5xx). Only the company server
  meets the first (its instances hold a client key, which Klacks.Stt never lets install; the server's installer installs the models
  with the admin key). Auditus' own speech UI (still Auditus' until slice 3) knows both, with texts in de/en/fr/it that send the owner
  to the person who runs the server (Auditus has no installation key setting, unlike the library text); Dodi's `SpeechModels.md` says so.
- **Speech key over plain http.** The library now refuses a speech key over plain http to another machine unless
  `Speech.AllowKeyOverPlainHttp`; its rule equals Auditus' own (loopback or `localhost`, or the internal service host with a key), so
  Auditus leaves the switch off and nothing changes.
- **MCP area off.** `Mcp.Enabled = false` (the default, set explicitly); Auditus keeps its own MCP route. The library's only new
  package is `ModelContextProtocol.AspNetCore` 2.4.0, the version Auditus already references; no other package or version changes.
- **D1/D2 (UI).** Auditus imports nothing that moved to `@cogiart/common/core/forms` or `/core/dialog`. `errorHandledByApp` counts
  `RecoveryWayHandledError` (the recovery-way interceptor's own toast) as handled, so a library write refused on the recovery way shows
  one toast, not two (`cogiart-common.config.spec.ts`). The initial bundle went from 1.04 MB to 1.00 MB (1,003.51 kB raw, 3.51 kB above the
  1 MB budget warning): the remaining library share of `main` is the barrels the eager code imports, because the library is compiled from
  source and its components' static initialisers keep every module an entry re-exports (`@cogiart/common/appearance` brings the
  appearance card, about 4 kB, with `kc-explanation` and the icons of `@cogiart/common/core`, about 5 kB, although the card is only used by
  the lazy profile page).
- **Guards.** `CommonOutboundHttpGuardTests` keeps the README section 7 lists unchanged (identical at both pins); Auditus' own token
  `System.Net.Sockets` (wider than the README pattern) meets two new library files that use only `AddressFamily` to compare IP addresses
  (`Hosting/KcHostingConfigurationCheck.cs`, `Mcp/Auth/McpClientAddress.cs`), listed separately and checked for socket types.
  `cookie-only-session.guard.spec.ts` leaves out the library's `mcp` entry, which Auditus does not import (its connection example shows the
  text "Authorization: Bearer <TOKEN>"), and fails if an Auditus source imports it.

### Pin 7e96bb5627de007fee2520f29586358e14d29b4a: MCP from the library (2026-12-19)

The pin moved from `2384c72` over `c64c040` (library main of 2026-12-19, 181 commits) to `7e96bb5`, which adds four MCP app extension
points for Auditus (`0785f3e`, `7c4997d`, `9c04f7f`, `7e96bb5`: result limit with a floor of 8000, tool source, confirm scopes, call
counter; additive, defaults unchanged for Dictor and Ratio).

- **MCP area on, Auditus' own MCP server gone.** The token store, the token sign-in with its failure brake and limits, the body limit,
  the dispatcher (untrusted frame, result cap), the owner routes `api/mcp/settings` and `api/mcp/tokens`, the token card and the cleanup
  of ended tokens are the library's (`AuditusMcpSetup`). Auditus keeps its tools (`AuditusMcpToolSource`, one per read skill), the
  knowledge resources, the masking, the call gate and timeout, the call log (SDK request filters `McpRequestAudit`, message filter
  `McpMessageAudit`) with its count per token (`AuditusMcpCallCounter`), the gate (`McpGateMiddleware`: foreign Origin 403, switch off /
  forbidden / internet mode 404) and the main switch, now at `api/mcp-access`. The session rules are Auditus'
  (`KcEndpointKindPolicies`): creating a token needs a fresh sign-in and an unrestricted session, revoking an unrestricted session, as
  before. In the internet mode creating a token answers 409 `NotAvailableInInternetMode` (endpoint filter).
- **Migration `LibraryMcpTokens`** converts `mcp_access_token` in place (scope from masking, columns `kind`, `access_mode`, `masking`,
  `oauth_grant_id` dropped after revoking any row of another kind or access mode, hash index renamed `ux_…`); existing tokens keep
  working, the call log keeps its rows (`McpLibraryTokenMigrationTests`).
- **Behaviour changes the owner sees:** "key" is now "token"; every successful result is framed as foreign data (before: only results
  with outside text); the cut text ends with ` [result truncated]` instead of Auditus' longer sentence; a revoked or expired token is
  deleted 30 days after its end; a refused create answers a validation problem (`Label`, `Scope`, `Confirmation`) instead of
  `{ result: "LabelInvalid" }`; the tools now send all four hints (not destructive, idempotent added), so Ratio sees them as changed
  once; an unknown tool is the protocol error `InvalidParams` instead of an `isError` result (tool names are now compared with case);
  `Busy` is an `isError` result with the code `Busy` instead of the protocol error -32603; all tokens of the owner together have a new
  cap of 120 calls a minute (with one owner, an installation-wide cap); a POST to `/mcp` that is not JSON is 415 with or without a
  token (before: without a token a counted 401), a body over 64 KB is 413 only after the sign-in (without a token 401), and requests
  without an `Authorization` header never count for the failure brake; `//mcp` no longer reaches MCP (401 of the owner session).
  `result_chars` in the call log now measures the framed and cut text.
- **Less text per result (known, library).** The library writes results with the default JSON encoder, so non-ASCII letters (umlauts,
  accents) and `<`, `>`, `&`, `'`, `+` become six-character `\uXXXX` escapes that count against the 12000-character cap; the frame
  notice (about 220 characters) counts on every result too. Nothing is lost semantically, but less note text fits than in the chat.
  Fix belongs in the library (relaxed escaping in `McpToolDispatcher.Answer`), reported to its maintainers.
- **Invalid time zone.** The library's start check builds every tool at host start; Auditus' skills need the clock, which refuses an
  invalid time zone. `AuditusMcpToolSource` resolves the skill catalogue only when the tools are read and offers no tool on a
  time-zone error, so the host still starts and the owner can sign in and fix the setting (`InvalidTimeZoneApiTests`).
- **UI.** `<kc-mcp-token-card>` replaces Auditus' key list and dialog; `KC_MCP_PUBLIC_BASE_URL` is `http://127.0.0.1:5080`;
  `mcp-settings.intro`, `mcp-settings.privacy` and the scope names are Auditus' words. `AppearanceCardComponent` comes from
  `@cogiart/common/appearance/card` (moved by the library, F3). `cookie-only-session.guard.spec.ts` now scans the library's `mcp` entry
  too and exempts only `mcp/shared/mcp-connection-snippets.helper.ts` (copy text with a placeholder, it sends nothing).
- **Hosting switches new at this pin** (`ExplicitOwnOriginsOnly`, `OmitLoopbackHosts`, `WarnOnWildcardAllowedHosts`): reviewed, left at
  their defaults. The first two only change the library's host filter and Origin rule, which Auditus keeps off where it has its own;
  the third only silences a log line, so the known double warning about `*` in `AllowedHosts` stays.
- **Outbound guard.** The library's new `McpClient/*` and `Core/Outbound/*` files are listed in `CommonOutboundHttpGuardTests` with
  reasons (the McpClient area stays off in Auditus; the outbound address guard is opt-in and off).


### Pin d355c086befe3c58f2ed2ed96678e5b6fd574610: speech controllers and the shared bar (2026-12-20)

The pin moved from 7e96bb5 to d355c08 (library main of 2026-12-20, 32 commits) as the base of step D0 (Auditus' speech stack moves to
the library controllers). Reviewed by file list first; Auditus' speech stack (the input and output controllers, the hold-to-talk directive and the four speech cards) now comes from this library state (D0), the rest of the pin is not used by Auditus yet.

- **New in the library:** the bar area (frame, field provenance, own role icons, hold-to-talk controller behind the directive), the Atrium
  registry reader in the Api (read only, not registered, no HTTP type: checked by grep, CommonOutboundHttpGuardTests lists unchanged),
  the own icons kc-ear, kc-brain, kc-mouth and the role stripe tokens. At this pin step only the hold-to-talk directive and controller (D0) were used; the frame, the field directive and the role icons follow in D2 to D5 (below).
- **Build mapping.** The own icons import @fortawesome/fontawesome-svg-core; tsconfig.json and tsconfig.app.json of the Ui map it
  like the other FontAwesome packages (without the mapping the library files fail with TS2307).

### Pin b2e34f43b91a705ccf99a74224b8a0900ad76c97: bar and frame changes (2026-12-20)

The pin moved from d355c08 to b2e34f4 (library main of 2026-12-20, 2 commits, Ui only: the bar and frame area and the README; no Api file,
no HTTP type, `CommonOutboundHttpGuardTests` lists unchanged). Reviewed by file list. The pin change itself needed no change; Auditus'
assistant bar uses the area from D2 on (sections "Library gaps of the shared bar" and "Decisions of D3 to D5").

### Pin b07fec9b25401a987a819e2f396b0b5d42a0eeb6: role icons as components in the role colour (2026-12-20)

The pin moved from b2e34f4 to b07fec9 (library main of 2026-12-20, 2 commits, Ui only; no Api file, no HTTP type, CommonOutboundHttpGuardTests lists unchanged). Reviewed by the diff of the bar and icon area and the README.

- **New in the library:** the three role icons are the components kc-icon-ear, kc-icon-mouth and kc-icon-brain (stroke icons, inline SVG), each in the fixed colour of its role (kc-icon-ear: --kcRoleStripeListen, in Auditus the turquoise of the theme). kc-bar, kc-bar-circle and kc-panel-frame draw the component of the role; there is no selected input, and oleListen, oleWrite and oleConduct are no longer in COMMAND_ICONS.
- **What Auditus needed:** nothing in the app code. The assistant bar passes only ole; it never used selected, COMMAND_ICONS.role* or the old FontAwesome definition. Only the spec helper BAR_FRAME changed: the ear is no longer an svg[data-icon] but the element kc-icon-ear with its class kc-icon-listen, which the assistant-bar frame spec now checks. The ontawesome-svg-core mapping of the Ui tsconfig files stays (the library's other files still import FontAwesome).

### Pin bb298af3c7f360669acf236584ce5184e7b0ee31: the bar closes gaps, new outputs (2026-12-21)

The pin moved from b07fec9 to bb298af (library main of 2026-12-20/21, 17 commits, Ui only: the bar area, the bar i18n files in four languages, the contrast guard and the README; no Api file, no HTTP type, `CommonOutboundHttpGuardTests` lists unchanged; `kc-notifier.interface.ts` is unchanged, its optional `success` was already there). Reviewed by the diff and the README.

- **What the pin forced in the app tests (no app code):** the pin changes visible behaviour that the spec pinned as "known gap": the microphone shows "listening" (own label, active tone) and a spinner with `aria-busy` while starting and sending (`2edef2e`); the grip carries `aria-keyshortcuts` and its hint names the arrow keys and Home (`a75c5ef`, hint text "Drag to move the bar. Arrow keys move it, Home resets its position"); an arrow key with Ctrl, Alt or Meta is neither handled nor swallowed (`d8dd019`); the fold button has `aria-expanded="true"` and `aria-controls` (the row) and the conversation toggle `aria-expanded` (its `aria-controls` needs the library directive on the transcript, see the list below) and no longer `aria-pressed` (`b503212`, `bb298af`). `assistant-bar.component.spec.ts` states these now as behaviour instead of gaps. The accessible name of the row changed in the library catalogue: `bar.role-label` is now "{{bar}}, role {{role}}" (all four languages), so the row reads "Ianus, role Auditus" (was "Auditus: Ianus"); the Dodi text `AssistantBar.md` and its catalogue test follow. Auditus still overrides neither key (`i18n-catalogue.guard.spec.ts` passes unchanged).
- **Fold icon in right-to-left:** the library now mirrors it with `.kc-bar-fold fa-icon:dir(rtl)` (`24dd5d7`). The spec that pinned the gap was removed; jsdom computes no `:dir()` style, so the mirror cannot be tested in the app.
- **Offered by the library, not adopted by the assistant bar at this pin (taken over on 2026-12-21, see the next section):** `[microphoneLocked]` (a locked, `aria-disabled` microphone, `20939f7`), `moveStarted` with `clientX` and `clientY` (`5cecfa7`), the distinct outputs `moveHomeRequested` and `moveResetRequested` (`aff6a3b`; `moveReset` is deprecated but still emits for both), `textChange` with the origin runs, which also reports a paste (`00bd551`, `a439294`), the output `microphonePressed` (`7d0d36e`) and `[multiline]`.

### Adoption of the offered bar inputs and outputs (2026-12-21, no pin change)

- **Taken over:** `[microphoneLocked]` (true while an answer runs and no recording does, the condition of the pre-D2 bar: a recording that an interruption started during an answer still ends with a click); `moveHomeRequested` (Home resets at once, the 500 ms guard is gone for Home) and `moveResetRequested` (a double click keeps the guard `DOUBLE_CLICK_GUARD_MS`, because two quick drags still raise a `dblclick`); `textChange` (replaces the own `input` listener, a paste or drop reaches the bar, which closes the greeting and clears the microphone message as for typing); `microphonePressed` (replaces the click listener on the frame that looked the microphone button up in the DOM, and no longer fires for a locked microphone); `KcBarTranscriptDirective` on the transcript (the conversation toggle has `aria-controls` while the transcript is shown).
- **Not taken over:** `moveStarted` with `clientX`/`clientY`: the press must be cancelled on its `pointerdown` anyway (no text selection, no focus), and only that event carries the `pointerId`, so the start position is read there too. `[multiline]`: the field is a single-line `input`.

- **The Saved toast is back (app change, not the pin):** `ToastKcNotifier` now implements `KcNotifier.success`: the key becomes a success toast in the current language. The library calls `success` after saving the speech settings, the voice, the name list and after creating or revoking an MCP token (and in cards Auditus does not show).

## Library gaps of the shared bar (D2 to D5)

The one list of what the assistant bar cannot do with the shared bar (`kc-bar`) as the old bar could, or does differently. Release notes and
README point here and repeat none of it. The specs in `assistant-bar.component.spec.ts` whose titles start with "known gap of the shared
bar" state the behaviour as it is today (only the pointer-capture gap still has one). Status at pin `bb298af`:
the library closed the gaps listed under "Closed" (verified in its diff and in the app specs); the assistant bar took over what the library
offered on 2026-12-21.

Closed by the library at pin bb298af:
- Listening display of the microphone (barge-in) and the starting and sending spinner (`aria-busy`, own labels).
- Grip: the hint names the keys and the grip has `aria-keyshortcuts`; an arrow key or Home with Ctrl, Alt or Meta is left alone.
- Fold and conversation: `aria-expanded` on both and `aria-controls` on the fold command (the toggle no longer has `aria-pressed`); the fold icon mirrors in a
  right-to-left page (CSS only, not testable in jsdom).

Closed in the assistant bar on 2026-12-21 (the library offered it, the bar took it over; the specs "known gap" for these are replaced by
behaviour specs):
- `aria-controls` of the conversation toggle (directive `KcBarTranscriptDirective` on the transcript).
- The microphone is locked (`aria-disabled`, a click does nothing) while an answer runs; a recording that an interruption started during an
  answer still ends with a click.
- Home resets at once (`moveHomeRequested`); only a double click keeps the guard against two quick drags (`moveResetRequested`).
- A pasted or dropped text reaches the bar through `textChange`; the own `input` listener is gone.

Offered by the library, not used (one line each): `moveStarted` start position: the press must be cancelled on its own `pointerdown` (no
selection, no focus), which also carries the `pointerId`, so the start is read there.

Still open in the library:
- The fold command has no `aria-disabled` (it keeps a native `disabled`); the old bar set both.
- A pointer that cannot be captured still drags (the frame emits `moveStarted` and the moves anyway); the old grip did not drag then.
  (Spec: "a pointer that cannot be captured still drags".)

Name:
- The name of the bar (`bar.label`, "Ianus") and the pattern of the row's name (`bar.role-label`, now "{{bar}}, role {{role}}") come from the
  library catalogue only; `kc-bar` has no input for either. An app can word the role (`roleName`) but not the pattern; Auditus leaves both
  keys alone and pins that in `i18n-catalogue.guard.spec.ts`.


## Decisions of D3 to D5 (the assistant bar on the shared bar)

- Name of the bar (owner decision 2026-12-20): the shared bar is called Ianus; its name (`bar.label`) comes from the library in all four
  languages (the D2 override with the assistant's name is removed), and the role of the bar is named like the app: `assistant.bar.role-name`
  is "Auditus" in all four catalogues (the assistant's name Dodi stays in knowledge and docs, never in the bar). The row therefore reads in
  the library's own pattern `bar.role-label` ("Ianus, role Auditus" since pin bb298af; "Auditus: Ianus" before); Auditus does not override the pattern (the circle's pattern
  `bar.circle-open` is "Ianus, role Auditus, open the bar", a different key).
- Shift+Enter: the frame does not send and does not cancel the key, so the field takes a new line; the spec "does not send on Shift+Enter
  and leaves the key to the field" pins the not-cancelled key. Since the chat look was made the same in all apps, the field is a growing
  textarea (`[multiline]`, `kcBarGrow`) instead of a single-line `input`; a bar moved near the top is clamped anew when the text changes.
- Slots: the bubbles (channel setup, greeting) stay in one container in `kcBarAbove` and flip below the row with CSS when the bar is near
  the top; a second container in `kcBarBelow` would recreate the bubble components at every flip. The transcript overlay is in
  `kcBarTranscript` (flipped the same way). "Insert original" and "stop the voice" are in `kcBarFieldActions`; the microphone hint is
  drawn by the bar (`ownSpeechMessage` off) in the default slot; the collapsed round icon (`bar-bubble`) is Auditus' own, the library's
  `kc-bar-circle` is not used (plan D4).
- Fold and conversation toggle are the frame's (`canFold`, `foldRequested`, `conversationShown`, `conversationToggled`); the texts are
  the library's ("Fold the bar away", "Show or hide conversation"); the keys `assistant.bar.collapse` and
  `assistant.overlay.open` are deleted (since the pin 3afa0eba also `assistant.overlay.close`: the shared panel names its cross).
- Arrow-key step of the grip: the frame's step (10 px, `KC_BAR_GRIP_STEP`) replaces Auditus' 16 px (`moveOfKey` and the key table are
  deleted); the clamping, the stored place per device, the dialog lift and the folded icon are unchanged.
- Taking the held space back: the field directive restores only a field that still holds exactly what the typed space produced
  (`kcBarRestore` 'exact', the library default). Auditus' old hold-to-talk restored the text from before the space whatever the field
  held, so the bar sets `kcBarRestore="always"` (the library input exists; no gap). Pinned by the spec "takes the held space back even
  when the field changed during the hold".
- Hold-to-talk copy: the local directive was deleted in D0; D5 adds the guard `no-local-hold-to-talk.guard.spec.ts` (it passed from the
  start, so it pins the state and does not show a red phase). The speech tests of the library cover the behaviour.
- Icons: `ASSISTANT_BAR_ICONS` keeps only what is Auditus' own (robot, stopSpeaking, original); grip, fold and overlay are the frame's.
  Auditus' own command vocabulary (`presentation/shared/icon-command/command-icons.constants.ts`, used by eleven files outside the
  bar) stays, so `command-icons-vocabulary.guard.spec.ts` and `icon-command-global-only.guard.spec.ts` need no change; moving the whole
  app to the library's `COMMAND_ICONS` is a separate step, not part of the bar.

### Pin e4ef60998fb15ac01028100a8bc04f8cb228d682: library renamed to CogiArt.Common, text contrast (2026-12-21)

The pin moved from bb298af to e4ef609 (library main of 2026-12-21, 16 commits). Two kinds of change: the library carries its own rename (projects, packages and paths now carry the CogiArt family name; Auditus references the new names after its own rename in the same step) and the text tokens now reach WCAG AA in every theme (`989d03f`) with a shared contrast guard (`e4ef609`). The error, link and inactive text colours are slightly darker than before; The app specs and the screenshots of the rename step are the check; whether an Auditus spec pins one of these colours is settled by the Ui test run.

### Pin ee00ce0e8a70b2c7e41d362762652f3d8222ee1a: Atrium registry schema with the optional shell object (2026-12-21)

The pin moved from e4ef609 to ee00ce0 (one library commit). It only pins the Atrium registry schema with the optional `shell` object (schema file, sample and pin note in the library, plus one reader test there). Auditus does not read the registry, so nothing changed in Auditus code.

### Pin 774c34a0240003e6932fe3176d8956988d143b83: shell detection, a hidden window ends the recording (2026-12-22)

The pin moved from ee00ce0 to 774c34a (four library commits): `KcShellHostService` detects the Ianus marker (with a shell detection guard), a hidden window ends a running recording and drops a starting one, and the AI settings card no longer warns about a missing default model while every task runs on its own model. The full UI suite passed unchanged apart from the residue guard, which was already red on this machine (untracked `.claude/` folder, git-ignored chunks in `Api/wwwroot`).

### Pin 4f18a42705b8923a7d347c38818c5eeca832de85: round bar, app-link and frame in the library (2026-12-22)

The pin moved from 774c34a to 4f18a42. Auditus takes the pill form of the shared bar (tokens copied into `standard-tokens.scss`, the own field styles removed). The library's app-link areas, shared AI providers and app frame are not switched on.

### Pin 1a79f77021ad95017f0c95ffa9b69ec5a1eafc3b: theme and language across windows, speech in a hidden shell window

Base of the shared AI provider settings (AppLink source). `origin/main` of the library was already one commit further (`e833868`,
bar text hand-over) when this pin was set; it is not taken.

### AppLink: Auditus is a source of the shared AI provider settings (2026-12-23)

Auditus switches on `AppLink.SourceEnabled` only. Own parts: the reader over its own provider tables, the alarm (sign-in log kind
`AppConnected`), the cookie scheme with `UnrestrictedSessionRequirement.PolicyName` as fresh sign-in, one exact-path request-guard
exception for the exchange, and the card in the AI section (its step-up runs through `freshSignInInterceptor`; the library's own
step-up form is never shown, its sign-in routes do not exist here). The source stays on even without an address a linked app could
reach (the library refuses a model with the table and the source off); such an installation creates no codes. Open for the security
review: a sign-in reset marks every connected app revoked (in the same statement) and deletes a waiting code; ending a session and
every change that raises the credential version delete only a waiting code, connected apps stay until the owner disconnects them. A newly
connected app is an alert that is not folded into a summary.

### Shared sign-in: Auditus takes the sign-in and keeps its own sessions (2026-12-25)

Auditus switches on `AppLink.SignInOnlyEnabled` and implements `ISignInAppSessions` over `owner_session`
(`AuditusSignInAppSessions`): the owner's stamp is `credential_version`, a derived session has the method `House`. It takes a proof of the
owner from the other app, and root can create an emergency link once the sign-in was handed over. Auditus reads its own sessions, so the library's own check of routes marked
`ProvenAtHouse` does not see them: the step is taken by `AuditusHouseProofGate` (`docs/api.md`, "Proof at the other app"). The switch is on in every installation, because the library requires switch and
tables to agree; an installation in a local network maps no route. "Sign out everywhere" at the other app leaves `credential_version`
as it is: that number belongs to the credentials here, and a sign-in that is under way stays valid.

### Pin 4f1569ebd37c719a6d326ae8b3a5204495998be6: the bar hands text over to the other apps (2026-12-23)

The pin moved from 4f18a42 to 4f1569e. Auditus joins the automatic role switch of the bar (shell contract 2) as the third app, in `/bar`
only. Differences from Dictor's version, which pins the older e833868: a click on the role icon uses the library's `pressRole` and
`switchTo`, so it also switches with an empty field; no text travels when Ianus does not allow Auditus itself to hand over; text taken over
never confirms an action card (the next send goes without the card id until the field was empty again) and is sent by itself only when it is
proven to come from this computer and holds no foreign run.

### Pin 844ced4ba2fa5766e6ea1445f1a8fd59e760d66a: held keys, short hand-over texts, shared font (2026-12-23)

The pin moved to 844ced4, which holds both 4f1569e and 1a79f77. Taken: `kcRefuseHeldKey` on the
confirmations of Auditus, a held-Enter refusal on the element that opened a dialog (`refuseHeldEnter` in `openGuardedDialog`;
not on the root component, because the capture listener would hide the repeat from the bar field, which uses it to cancel send on release), `failureDetailKey` in the bar, the library's Roboto files (latin and latin-ext only: other
scripts fall back to a system font), the four `--kcRoleFill*` tokens in `color-themes.scss`. Auditus has its own
confirm, step-up and dialog components, so the library's guard does not cover them; its other dialogs do not refuse held keys yet.
Not wired: `kcUnsavedInputGuard` (needs the app frame's sections, which Auditus does not switch on).

### Pin 0674c9764278d5571033aea157ebabaa3f3f5cb6: shared app frame, sections and looks (2026-12-23)

Taken: `kc-app-frame` (header, rail, footer, search, bell, sign-out; search and filter are concealed in place on pages without
them), `kc-app-sections` for settings and profile, `kcUnsavedInputGuard` and `kcReportUnsavedInput` (Auditus' guard only lets a
signed-out window go) and `kc-adopt.scss` in the styles of angular.json (role and action colours, buttons, icon commands, accents,
card buttons, chips, card grid). Auditus' copies of those partials and its own card widths are removed. The bell panel and narrow
header come from the library. Differences that come from the library or are kept on purpose: inactive rail icons use
`--colorInactive`; the bell has no attention tone; its tooltip can show over the open panel; outside the client the first section
is headed "General"; Auditus' cards keep their right and bottom edge only, the library's appearance card has a full frame. The
speech settings and the token budget belong to Auditus' own server: "For all apps" is only true for the AI providers, and there
only for apps connected to Auditus.

Not wired: `kcReloadOnChunkError` / `KcReloadAfterUpdateService` (`@cogiart/common/reload`). Not registered: the server part of the
shared sign-in (`AppLink/SignIn`; its linked side holds an HTTP client that stays dormant).

Server: the pin adds `DELETE api/app-link/link` (a linked app ends its own link). The request guard lets exactly this method on
exactly this path pass without `X-Auditus-Request`.

### Pin a104c335222164c7bb3e7838d8510c0111112ac5: proxy marking, MCP server access, sign-in-only side (2026-12-24)

- **Taken without a switch.** A linked app on the same computer gets the loopback providers (`AppLink` source side; never in the
  server mode). The consent of the shared settings names what is shared. A locked microphone hears no interruption. A refused theme
  or language write goes back to what was shown.
- **No effect.** Token lifetime limit (Auditus keeps the default of 90 days), device pairing limit, job registry, MCP client, frame
  jumps, own-proof password change, server deploy scripts: Auditus does not use these parts. `ICloudSpeechProviderSource.IsRestingAsync`
  keeps its default (only a linked app has resting providers).
- **Not switched on:** `AppLink.SignInOnlyEnabled`.
- **No migration:** the tables of the areas `Mcp` and `AppLinkSource` are unchanged.
- **Outbound HTTP:** one new type-only file in the guard list (`SignInLinkedServiceCollectionExtensions.cs`).
- **One more hosted service of the library:** `KcInstanceSecretPublisher`. It writes only when the app maps the instance proof
  (`MapCogiArtCommonInstanceProof`) and never in the server mode; Auditus does not map it, so there is no `GET api/instance/ping`.

### Server mode (2026-12-24, pin a104c33)

The internet mode (native server and company server) runs the library's server mode; the owner's computer and a local network stay in
the local mode, unchanged. `AuditusHostingProfile` passes `PublicOrigin`, `KeyRingPath` (`Security:KeyRingPath`),
`TrustedProxyNetwork` (company server only), the extension origins, the cookie names, the exempt path `/mcp`, Auditus' CSP and the
Permissions-Policy with the microphone; `Mcp.ServerAccess` is `ThisMachine` with `McpSameMachineAccess` on and `Closed` otherwise.
Auditus has no known-proxy list of its own and registers no startup filter for this.

- **Removed, now the library's:** Auditus' `ForwardedHeadersOptions` and `UseForwardedHeaders` call, the proxy-socket mark, the
  narrowing of the host filter on the company server.
- **Kept beside the library** (same values): the host filter options, HSTS, the security headers middleware (also `Cache-Control:
  no-store` on API answers), the socket file mode, the request guard, the MCP gate with its switches. The gate's loopback check of a
  program on the same server is a second check behind the library's 404.
- **Open point:** the host filter options, HSTS (`DeploymentSetup`, `UseAuditusHsts` in `Program.cs`), the security headers
  (`SecurityHeadersMiddleware`) and the socket file mode (`UseAuditusUnixSocketFileMode`) exist in Auditus and in the library's server
  mode. Removing Auditus' copies is not done and not scheduled; until then a change to one of these values has to be checked in both
  places.
- **Different from before on a server:** `/mcp` answers a caller that is not admitted with the library's 404 (without
  `Cache-Control: no-store`), before Auditus' own 403 for a foreign origin. A request from an extension that carries a session cookie
  and a cookie-signed write without `Origin` or `Sec-Fetch-Site: same-origin` are 403 on the native server too. The start check is
  wider (see `docs/api.md`, "Deployment mode").
- **Order at start:** `Program` also runs the library's start check (`StartingAsync`) before the migration and the other database
  steps, so a start that this check refuses leaves the database unchanged, and since the pin of 2026-12-25 the key ring folder too:
  the check reads the ring first and writes the first key of an empty one only when it finds no problem at all. The host runs it
  again and logs its warnings.
- **Not passed:** `DataPaths` (the helpers' data folder); `UnixSocketPath` stays empty, the socket comes from `Urls`.
- **Switching back:** this step had no migration, settings, unit and Caddyfile unchanged, so the previous release is expected to start
  as before; `deploy/tests/rollback-probe.sh` proves it (run it before the switch). The pin of 2026-12-25 has a migration that only
  adds; it stays in the database when the release is switched back.

### Pin 6e76e4600ed3bac4526f2410f4915eae66702f1e: cloud consent, shared speech settings, one settings page with a house (2026-12-24)

Spans the library's R1, S1 and R2 steps (see its CHANGELOG). What it means for Auditus:

- **Cloud consent does not apply.** The library keeps consents only in a linked app. Auditus is only a source today, so an own cloud
  recognition choice stays on, no host is asked for and `PUT api/speech/settings` needs no `recognitionHost`
  (`SpeechCloudChoiceApiTests`). Switching the linked side on later would turn a stored cloud choice off until the owner agrees;
  that needs its own release note.
- **Source side.** Auditus as source now offers the sections speech settings and name list besides the AI providers; a link gets
  them only with the tick, which is preselected for a new code (an existing link gets it only when the owner sets it). The name
  list can contain names of persons.
- **Migration** `SpeechPause`: `speech_setting.speech_pause_ms`.
- **House** (`sharedInHouse`, `settingsSections`): the frame names Auditus' sections; the AI, the speech and the profile picture move
  from "General" into Auditus' own part there, because Auditus keeps its own. Theme and language are only in the house then. The rail
  pages carry no `symbol`, so the house outline does not list them.
- **Not switched on:** `Auth.OwnProofPerAction`, the profile area, `Speech.SettingsOnly`, the library source ports.
- **Outbound HTTP:** the guard's file lists are unchanged.

### Pin d13dd485467bf6fba8a7f1b683fc4001624aaed2: key ring written only by an accepted start, tokens for apps, sign-in at another app (2026-12-25)

A raise without new functions in Auditus: no new setting, no new route, no change in Auditus' own production code. The commit stands
only in this heading.

- **Key ring, taken without a switch.** The start check reads every stored key first and writes only after the whole check found
  nothing. A start it refuses leaves no key behind, whether the ring is empty or belongs to another certificate. An expired key that
  cannot be read beside a usable one is a warning in the log. When every key has expired, the ring must still be readable; the start
  then writes a new key, and `--check-key-ring` answers `yes` without one. A start that fails after the library's check may already have written
  the first key. Tests: `StartCheckKeyRingTests`, `KeyRingCheckCommandLineTests`.
- **Migration `AppTokensAndPairing`, additive.** `mcp_access_token` gets `issued_for`, `renewed_utc`, `renewal_hash`, `renewal_suffix`,
  `renewal_expires_utc` and `renewal_set_utc` (all nullable, unique indexes on `issued_for` and `renewal_hash`); the table
  `mcp_app_token_event` is new; `app_link_client` gets `pairing_app_name` and `return_origin` (nullable) and `paired_by_root` (not null,
  database default `false`). Auditus fills none of them: they belong to tokens the library issues to another app by a command and to
  pairings made on the server.
- **One more hosted service of the library:** `LocalAppStateStartupService`. It does nothing without `LocalApp.Name`, which Auditus does
  not set.
- **Outbound HTTP:** two new senders in the guard list (`AppLinkServerHttpsHandler.cs`, `AppLinkThisMachineDialer.cs`), both of the
  linked side, which Auditus does not register.
- **Browser storage:** `kc-house-wanted-page.helper.ts` keeps the page wanted before a sign-in at another app in the session storage (a
  path of the app itself). `cookie-only-session.guard.spec.ts` allows exactly its three accesses.
- **What a user notices:** the speech pause is kept in the browser only when the server took it, and the slider goes back when it was
  refused; a held Enter or Space key triggers nothing again in the speech card.
- **No effect in Auditus:** the chat panel passes over a jump to a section (Auditus listens for jumps only in its main window); the step before a sensitive change in the speech and the MCP token card (`kc-step-up-again`) answers the
  library's own header `X-Kc-Fresh-Sign-In`, Auditus sends `X-Auditus-Fresh-Sign-In`; the check of the library's own sessions when a
  lasting access is stored and the start warnings about a foreign sign-in scheme (`Auth` is off); the new wording of the sign-in at
  another app; the stricter list of release commands (`deploy/app.conf` names no `HOUSE_SIGN_IN_SETTING`); the server scripts of
  the library (Auditus has its own).
- **Not switched on:** `LocalApp`, `Mcp.AppPartners`, `AppLink.SignInOnlyEnabled`, `AppLink.ReturnOrigin`, `AppLink.EmergencyLinkFile`,
  `AppLink.FreshProofEnabled`, `Auth.SignInAtHouse`.

### Pin f2efa1d2f33a521949f85dffcbd446c321ff2199: no speech model is downloaded without a yes, owner notices, key ring check (2026-12-25)

The commit is on the library's `main`.

- **Speech models.** The library's new switch `AutoInstallModels` is off by default. Auditus leaves it off
  (owner decision 2026-12-25: no model is downloaded without an explicit yes), which ends the automatic installation of 2026-12-09:
  the speech card names a missing model with size and source and only its button has it loaded. A server that already has the models
  changes nothing. Tests: `SpeechModelConsentApiTests`.
- **New route `POST api/speech/models/install`.** It needs an unrestricted session (neither a recovery code nor an emergency link):
  the library closes it to a restricted session by a check that reads its own sessions, the call starts a large download, and
  choosing the model is refused to such a session already (`SpeechEndpointPolicies`). The library marks it as proven at the other
  app; Auditus takes no proof step for it (`KcEndpointKindPolicies`), because it loads offered models into the local speech service
  and sends nothing new out, and choosing such a model takes no step either. Tests: `UnrestrictedRouteGuardTests`,
  `RecoveryRefusedRoutesApiTests`, `HouseProofRouteGuardTests`.
- **No migration.** The only new table of the library belongs to the owner notices, which stay off: Auditus keeps its own
  `IOwnerSecurityNotices`.
- **Not switched on:** `OwnerNotices`, the MCP client, the key ring start check of the library (its command line check before the pairing and owner commands does run; Auditus has its own `--check-key-ring`, and
  `deploy/app.conf` does not list `key-ring-check`). The server scripts of the library are not used.

### Pin 25c71a46d3f96dd2b15b780c5cb26d2fbc09f620: assistant answers shown by the library, speech service of another app (2026-12-25)

- **Assistant answers.** The renderer Auditus had (`app-chat-markdown`) moved into the library as `@cogiart/common/markdown`
  (`kc-markdown`) and gained tables. Auditus keeps no copy; `assistant-transcript.component.spec.ts` covers its use.
- **No effect in Auditus:** the server scripts of the library (`SPEECH_APP` in `app.conf`, the join of an app with a password of its
  own), which Auditus does not use; the removal of an app's own password after the first sign-in at another app and its texts
  (`Auth` is off).
- **No migration, no new route, nothing to switch on.**

### Pin 8c2d87003b77fac8dd5c645392e0b98bbe6fd62d: switcher, pages that load a new version, settings lead to the house (2026-12-25)

The commit is the head of the library's branch `feat/app-switcher`, not yet on its `main`.

- **Switcher between the apps of the shared sign-in** in the head of the shared frame (see "Adoption of the switcher" below).
- **Gear and picture lead to the other app's house** in a plain browser under the shared sign-in, and the row of sections above an app's
  pages is gone in the client. Auditus used that row only through the frame.
- **A page that stays open loads a new version by itself.** It waits for what the page shows; Auditus says what else it holds (below).
- **Not used:** the overview blocks, the server scripts and the changes of the library's own sessions.
- **No migration.** No switch is turned on; `AutoInstallModels` stays off.

### Adoption of the switcher between the apps (2026-12-25, pin 8c2d8700)

- **Kind of the session.** `SessionService` tells the library the kind of the session (`setKind`), because Auditus reads its session
  itself; without it the frame shows no other apps.
- **Sessions the library is told about.** `ISignInAppSessions.CurrentSessionAsync` answers for every owner session, derived or own,
  and for that of an emergency link always as restricted.
- **New routes.** `GET api/app-link/sign-in/apps` is anonymous for the framework and checks the session itself (401 without one, 403 to
  a restricted one). `GET api/app-link/sections/apps` takes a link token only and answers "not offered", and
  `GET api/app-link/clients/apps` answers an empty list, because Auditus offers no sign-in to other apps.
- **Owner list for unrestricted sessions.** `GET api/app-link/clients/apps` is for unrestricted sessions; Auditus applies its own
  session rule to the route (`AuditusAppLinkSetup`).
- **The name for the icon.** Auditus gives the other app the name `auditus` (the pairing code is bound to it); the role of an app is
  looked up there without regard to case.
- **What a page holds.** The running turn, a running card action and an open action card are held against loading the page again
  (`AssistantTurnService`), and leaving for another app asks first while the assistant holds one of these (`KC_HELD_ON_APP_SWITCH`, `app.config.ts`).
- **Own profile page.** In a plain browser under the shared sign-in gear and picture lead to the house, and the menu of the apps opens an app at
  its start page or its settings; the profile page of Auditus is then reached by its address only.

### Pin ed6ca63583e1c510ecf91619074974ee55cf4a35: Markdown keeps what a text says (2026-12-25)

The commit is the head of the library's branch `fix/markdown-content`, not yet on its `main`.

- **Answers show their content as written.** `kc-markdown` takes out clear markers only: stars in calculations and paths, plus and minus
  signs, quote signs and item numbers stay; an item of a list with a digit or a currency sign shows its `-` or `*` in place of the bullet;
  the address of a link stands as plain text behind its text, and nothing can be clicked. `assistant-transcript.component.spec.ts` covers
  this use.
- **Reading aloud** follows the same rules (`TtsTextSanitizer`).
- **No migration, no new route, nothing to switch on.**

### Pin eb88958feeeed85b9ba8048b3f2f287ef381677f: one page for several apps (2026-12-26)

The commit is the head of the library's branch `feat/frame-polish`, not yet on its `main`.

- **Restricted sessions.** Auditus tells the library how far its own session is restricted (`AuditusSessionRestriction`); the library's
  owner routes, the cloud consent among them, answer a restricted session with their own header.
- **Who may call a writing route.** Every writing route states it (`KcWrite`), and a test fails for one that does not.
- **Shared page.** `Auditus:Hosting:FrameOrigins` names the origins of a page that shows several apps; it is empty by default.
- **A changing read.** `POST api/linked-device-links/{linkId}` replaces the `GET` of the same address.
- **No migration.**

### Pin b7945704f363f4f2b271f5b297a4fb5fef995326: settings on one level, passkey follow-up (2026-12-26)

- **Settings cards** in a shared page stand on one level without a heading for the app; every card shows its title.
- **Passkey notices.** The two new kinds of security notices have a text in the four languages. The library's passkeys stay off.
- **Migration `PasskeyNoticeKinds`:** the check constraint of the notice kinds takes the two new values.

### Pin fc42f748c15a484f5561c89a5ac62aadd6cc567d: passkeys, one bell, shorter speech hint (2026-12-26)

- **Passkeys of the library are not switched on.** Auditus keeps its own passkeys and does not ask for the library's model area.
- **Speech hint.** The library's text for a local service that does not answer is shorter and leads to the speech settings.
- **One bell and one chat window** in a shared page: see `shared-page.md`.
- **No migration.**

### Pin 09bc9256ccaf90542fc6c18958ee8af5f32830f0: one lifetime for stored conversations (2026-12-26)

The commit is the head of the library's branch `feat/five-day-conversations`, not yet on its `main`.

- **Conversations.** `KcConversationRetention.Days` (5) is the one lifetime of every app. Auditus keeps one running thread, so it counts
  per message: each message is deleted that many days after it was written (before: 30 days).
- **Not affected:** notes, mails, fetched messages, backups and the action list.
- **No migration.**

### Pin 55badef9eefae1ace5da9321b9f485016df0a498: library branch next/five-day (2026-12-26)

The commit is the head of the library's branch `next/five-day`: its `main`, the one lifetime for stored conversations and the
fix that keeps the speech outage message away from the section heading. Not yet on the library's `main`.

- **No migration.**

### Pin 16c97547abd8e74a65d3af968573d9f8506ff15c: app menu, card widths (2026-12-27)

The commit is the head of the library's branch `next/five-day`. Not yet on the library's `main`.

- **App menu.** The row of app symbols in the head is gone (`kc-app-switcher` no longer exists); the symbol at the top left carries a
  menu of all apps (`kc-app-menu`): a right click or the context key on the symbol, or the arrow beside it. Auditus keeps no copy;
  `shell.component.spec.ts` covers the entries.
- **Card widths.** A card is one column of the card grid or two (`container-setting-double`, from `kc-shared-looks.scss`, which Auditus
  loads through `kc-adopt.scss`). Auditus' own rule that drew the double cards over the whole width is gone; the MCP card, the vault card
  and the log of the model update are double. Only the accounts card spans the whole width.
- **Profile picture.** The shared page is told the address of the picture Auditus already gives its frame; nothing to change in Auditus.
- **No migration, no new route, no server change.**

### Pin ebcdf79360bd5f8b3afd344e6ec80e64778777e5: one chat line (2026-12-27)

The commit is the head of the library's local branch `next/one-chat-2`. Not yet on the library's `main`.

- **Chat line.** The assistant transcript draws each line with the shared `kc-chat-line` (an action card with its `plain` input);
  Auditus keeps no own avatar or bubble styles. The symbol of the assistant is the ear of Auditus instead of the robot.
- **Confirmation page.** The library also leads from a signed-out confirmation to a named sign-in page; Auditus names none.
- **No migration, no new route, no server change.**

### Pin 036694dc34a880d1a8b8ef5e7f8078b59247c828: one chat window (2026-12-27)

The commit is the head of the library's branch `next/one-panel`. Not yet on the library's `main`.

- **Chat panel.** The assistant transcript sits in the shared `kc-panel-frame`, on `/panel` (with `fill`) and as the overlay beside the
  bar. Auditus keeps no own card, head or scrolling; its word for the bin ("Delete conversation") goes along as `newLabel`. The head
  shows the ear and "Auditus" instead of "Assistant". The panel follows the newest line only while the owner has not scrolled up.
- **A page of several apps** may draw card and head itself: `main.ts` starts with `panelOutside: true` (see `shared-page.md`).
- **Escape** on `/panel` stays Auditus' own listener on the document; one from inside the panel is left to the panel, and none counts while the
  page hides the app.
- **Theme and language.** `kc-panel-frame` puts its window in the listening role inside the client. The overlay therefore must not be
  shown in the client's text window; it is not, because that window has no input bar (`shell.component.spec.ts`).
- **Speech.** A transcription in German, English, French or Italian holds no Cyrillic or Greek letters any more (library rule).
- **No migration, no new route.**

### Pin 37fe8599ce15d7890045aab7e73da87c867b9a51: the owner sets how long conversations are kept (2026-12-29)

- **Conversations.** The library's fixed 5 days are gone. Auditus follows the house's setting over the shared sign-in
  (`IConversationRetention`, 92 days without a house) and keeps the last valid value in its own table `kept_conversation_retention`
  (`KeptConversationRetentionStore`); while the house cannot be heard, the sweeper deletes by 365 days only. It still counts per message of its one running thread. No new pairing or right.
- **Migration** `KeptConversationRetention`, one table.
- **Also in this pin, not switched on in Auditus:** the details about the owner ("About me"), the readable names beside an MCP
  tool answer, the sign-in log by post and the own proof for model changes (Auditus has its own sign-in and log and keeps the
  library's models off), a number at a frame page, and the
  notice kind `ConversationRetentionShortened`, which only the house raises: Auditus stores no notice of a kind it has no
  text for.

### Pin 73ecfbd7cfc96ebf2949aa3cf68bc0f3c989a420: notices of the library, conversation mode (2026-12-30)

- **Notice kinds.** The library has five more (password, authenticator, recovery codes, emergency link created and used). It writes
  them, like `ConversationRetentionShortened`, into its own table `owner_notice`, and only for a model that has that table. Auditus
  has none, stores no notice of these kinds and has no text for them. Its own sign-in log records the creation and the use of an
  emergency link and sends the alert for both.
- **Shared page.** `POST /api/app-link/sign-in/once/notices/{id}/seen` is taken from Auditus' own page only.
- **Speech.** The status says when recordings go to the configured speech service (`localRecognition`); the settings can name the
  host of each usable cloud model; a transcription may ask for the local service only (`localOnly=true`). Two faults are fixed: an
  interrupted audio output resumes, and a newer recording is no longer ended by an older one that is still opening.
- **Also in this pin, not switched on in Auditus:** the conversation mode (no host of it is provided), the small window for the
  notices, and the proof for a shorter time for keeping conversations (the house's part).
- **No migration, no new route.**

### The voice of the shared settings (2026-12-30)

- While linked, Auditus reads with the voice chosen in the app that holds the shared settings (see "Voice from the shared
  settings" in `docs/api.md`). The library has no such follower for an app that keeps its own speech settings, so Auditus lays
  the voice over the library's repository.
- **Apps linked to Auditus itself** with the right on the speech section receive that voice too: the `speech` section Auditus offers as source reads the same
  repository, so it names the voice that applies, not the stored one.

### Pin f5c97f9b54d80b993cc3d3000db655e06b53c371: one more question before a call is sent (2026-12-30)

- **MCP client of the library:** right before a tool call it reads connection and tool from the store once more, a new failure
  value `Withheld` exists, and a log row of a call names its connection by id only while it is stored. Auditus does not switch the
  MCP client on, so there is nothing to adapt.
- **No migration, no new route, no new text.**

### Pin 23e705eda74146095027746c324729b84d70addb: events that matter, daily count, plainer wording (2026-12-31)

- **Daily count of model calls of the library:** off (`Llm.CountDailyUsage` not set, the LLM area not switched on): no table, no
  migration, no route, and the library's «used today» line is part of no screen of Auditus. Auditus keeps its own usage counter.
- **Sign-in log:** the library's list of the events that matter, its new repository members and its notice rows belong to the
  library's sign-in and notice areas, which Auditus does not switch on; Auditus keeps its own sign-in log.
- **Library texts:** the German texts of the library's cards now say «Zugangsschlüssel», among them the token card. The speech texts
  that changed are either Auditus' own under the same keys (cloud model warning, AI correction: daily budget and masked names) or
  belong to the merged post-processing, which Auditus does not use.
- **Styles (through `kc-adopt.scss`):** red text reads the theme's danger colour, a heading or line focused by the program shows the
  focus ring, a hovered page number stands on the page background. The link colours of the themes were in Auditus already.
- **Speech input:** a failed status question is repeated only while a conversation runs; Auditus provides no host of that mode.
- **Small text on tinted grounds:** the library's cards and the shared bar use the standard text colour there. The guard that
  goes with it reads the library's own style sheets; it asks nothing of Auditus' styles.

### Pin 81db9c3caaf4eed214e1109f2da419c619652ef1: stored speech engine, one label for the conversation button (2026-12-31)

- **Voice card and settings card:** a change that does not choose the engine reads the settings right before the save and sends the
  stored engine along; when that read fails nothing is saved. Auditus uses the library's cards, so there is no Auditus code to
  change; a spec of the Auditus voice card pins it.
- **Conversation button of the bar:** one label in all states; in a browser the open state stays announced. Specs and the knowledge
  text follow.
- **Notice rows of the sign-in log:** belong to the library's sign-in area, which Auditus does not switch on.
- **No migration, no new route.**

### Pin 4aade5fdb3e841e2b07c3da8219fc751d8502945: one word for the key of a tool in every language (2026-12-31)

- **Library texts:** the token card, the connections and the confirmations say «access key» (en), «clé d’autorisation» (fr) and
  «chiave di accesso» (it), as German already says «Zugangsschlüssel». Auditus' own texts under `mcp-settings.*` and `mcp.*` use the
  same words. «Token» stays where another service says it (Slack, Mastodon, Telegram), for the bearer token of the header and for the
  units of the AI budget.
- **Linked sign-in:** a click on «Sign in» while the client reports the sign-in as unavailable ends with the sentence that it cannot
  be reached. No new texts.
- **Frame and «About me» card:** `followsPage` and four more suggested fields. Left out, a start stays as it was; Auditus uses neither.
- **No migration, no new route.**

### Pin c7395166dc2f0764aec10c2b310f45e457136b68: words added to a reading, connections card, app loader (2026-12-31)

- **Voice:** `SpeechOutputController.append` says words after a text that is read. Auditus reads as before and does not call it.
- **Connections card, list of tool calls, app loader:** changed in the library; Auditus shows only the token card and loads no other
  app, so nothing changes here.
- **No new text, no migration, no new route.**

### Pin 81ccbb239651f6eb9d381387bc4532bd139bdd12: sign-out deadline, nothing listens in a bar that is gone (2027-01-01)

- **Signing out:** the library's sign-out call and the session state wait at most five seconds. Auditus signs out with its own
  deadline and never loads the library's session state, so nothing changes here.
- **Bar and microphone:** holding the space bar talks only while the field is on the screen. A recording that starts or runs, and
  the listening for an interruption, end once the bar is no longer on the screen; what was said stays unsent in the field. Auditus
  uses the library's bar and speech controller, so there is no Auditus code to change.
- **That look runs outside the Angular zone:** Auditus runs with zone.js, and an interval inside the zone kept the app from ever
  being stable while it recorded; four specs of the assistant bar failed on that before the library changed it.
- **Spoken replies:** when the browser keeps the audio closed, speaking now ends two seconds after the first piece was started.
- **Secrets of the security cards, conversation mode, forwarded bar:** changed in the library; Auditus shows none of those cards,
  provides no conversation host and its bar is drawn by itself.
- **No migration, no new route.**

### Pin d0d2262c68473578140132a4aa6d8637e4063bf4: secrets leave at sign-out, the reload after an update asks about work (2027-01-01)

- **Sign-out:** the library's secret fields (AI provider, MCP connection, link code, password and authenticator set-up) empty with
  the click, and its session state believes a confirmed sign-out it cannot read back. Auditus draws these cards itself and never
  loads the library's session state; its own sign-out is unchanged here.
- **Reload after an update:** it now asks while a recording, a conversation, a spoken answer or an unanswered request of the
  person runs, and about typed text only, not about fields the app filled. A request that only reads no longer counts, so a
  running download of the browser extension is ended without a question. An open assistant card still holds the page.
- **No migration, no new route.**

### Pin bde08e521498165e9a8a43aac70e215e353e8f0d: a page's sign-out reaches the other windows of the app (2027-01-01)

- **Sign-out button of a page:** the library's session state now blocks the silent sign-in from the click on and tells the
  other windows of the app, but not the client (the pin a2df8db3 before it did, which could end the next session).
  Auditus signs out on its own and never uses that session state, so nothing changes here.
- **Other windows:** `kcFollowSignOutWindows` is new and works only in an app that calls it; Auditus does not. A bar that heard of a
  sign-out in another window asks for no silent sign-in; the bar of Auditus is its own and names no such channel.
- **No new text, no migration, no new route.**

### Pin e40ace097ca0ab3de691e2c54d1bd050ce79b85e: a sign-out on a page is remembered, windows tell of a new sign-in (2027-01-01)

- **Remembered sign-out:** the library keeps `signed-out-by-person` in the browser's storage under the app's prefix, so that a bar
  loaded later asks for no silent sign-in. Only the library's session state sets it; Auditus signs out on its own and never writes it.
- **Other windows:** a window that was signed out tells the others of a new sign-in. This works only in an app that calls
  `kcFollowSignOutWindows`; Auditus does not.
- **Overtaken answers:** an old answer about the session no longer replaces a newer one. Only the library's session state is concerned.
- **No new text, no migration, no new route.**

### Pin 9d38c006c69f62ef0d02a210ffde9b4e9b494614: one click saves the details of a conversation, a partner's tool may stay accepted (2027-01-01)

- **Card «About me»:** three tabs, and a suggestion may be saved on the click that says so (`KcAboutMeSuggestion.save`). Auditus does
  not use the card, so nothing changes here.
- **Connected apps (the library's MCP client):** `KcMcpClientAppPartner.KeepsOnTextChange`, the audit kind `ToolTextKept` and the input
  `reveal` of the connections card. Auditus does not use the library's MCP client, so nothing changes here.
- **No new text of Auditus, no migration, no new route.**

### Pin 3357a8cd2f958a9cc0c1fa3ccae47b12f326b1e0: first and last name, one field for hobbies and interests (2027-01-01)

- **Card «About me» and its reader:** two new kinds (`firstName`, `lastName`), hobbies and interests as one field, a word about an unclear
  street. Auditus uses neither the card nor the reader, so nothing changes here.
- **Frame (`kc-app-frame`):** the path of a page may carry a query. The pages of Auditus have none, their links stay the same.
- **No new text of Auditus, no migration, no new route.**

### Pin c130f42c036467d46009fadb6f35f7e0af3bb024: readable red and blue, one scrollbar in the house (2027-01-01)

- **Frame (`kc-app-frame`):** inside the house, which draws the input bar, a page is lower by that bar, so the area around it no longer shows
  a second scrollbar. Auditus alone is unchanged.
- **Commands (through `kc-adopt.scss`):** the red buttons and the red words of a command take `--kcDangerFill`, `--kcDangerHover` and
  `--kcDangerMark` (= `--colorInvalid`), a deleting icon command under the pointer brings the ground of a danger alert. Without a role the edge and
  the outline form of a blue command take the link colour.
- **Own colour themes of Auditus:** the blue of a command without a role is `#2e68ff` (pointer: `#1f5dff`) as in the library, and the own copies
  of the dialog buttons, the dashboard error and the channel problem of the bell use the new red. `--standartRedColor` stays for
  signs (ring, dots, bars), where it keeps 3:1 on a card. In the dark themes `--standartHoverBackground` is the hover ground of the theme. A guard (`link-contrast.guard.spec.ts`) pins both.
- **Input bar:** in a narrow window the field takes a line of its own above the commands before it gets narrower than 160px.
- **Public pages (`_auth-card.scss`):** inside the house they have the height of the frame's area (`:host-context(.surface-app)`), so their end can be reached.
- **Card «About me»:** Auditus does not use it.
- **No new text, no migration, no new route.**

### Pin 0db425aa96dcce4d4d068fc3212f0ec91b739316: the masking layer of the library, releases that name their build (2027-01-02)

- **Masking (`AddCogiArtCommonLlmMasking`):** not switched on. Auditus keeps its own masking, its own provider factory and its own resolver of
  the speech correction, so the layer of the library changes nothing here.
- **Release builds:** the library's `deploy/server/build-release.sh` fills `src/build-info.ts` now; Auditus does the same in its two own scripts.
- **Card «About me»:** Auditus does not use it.
- **No new text, no migration, no new route.**

### Pin 3774ceb3a77a3427fd0698165cda14908b992ad0: values an app gets only to replace them, what a masked answer tells the app (2027-01-02)

- **Details only for replacing (`MaskKinds`, `AddCogiArtCommonHouseMaskValues`):** Auditus is no house for «About me» and takes no values from one, so
  it has neither the new routes nor the new section. The connected apps card shows no tick for it, because no connection is listed for such details.
- **Masking of the library:** still not switched on. Auditus keeps its own, so the new reading of streets, postcodes and codes and the new fields of the
  answer (`UnknownPseudonyms`, `MaskedInMessage`, `ValuesUnknown`) change nothing here.
- **Protected window `app-mask`:** not added to the steps of Auditus, for the same reason.
- **New texts come with the library only and are not shown in Auditus. No migration, no new route.**
