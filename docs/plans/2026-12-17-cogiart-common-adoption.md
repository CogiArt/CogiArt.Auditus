# Plan: Auditus adopts CogiArt.Common (theme/language, speech, LLM area, model install)

Date: 2026-12-17. Written on PC 1. Status: **slice 0 done** (2026-12-17, see "Slice 0: status" below); **slice 1 done** (2026-12-18, see "Slice 1: status"); **slice 2 done** (2026-12-18, see "Slice 2: status"); **pin raised to `2384c72`** (2026-12-18, see "Pin 2384c72: status"); **slice 3 done in step D0** (2026-12-20, see "Slice 3: status"; the gate D0.8 with the owner's live test is open); the shared input bar (steps D2 to D6) is done as well, see "Unified bar: status"; slices 4-5 open.

- **Owner decision 2026-12-17:** PC 2 builds `CogiArt.Common` (Angular lib sources + .NET lib, git submodule); PC 1 integrates it into
  Dictor and Auditus. Auditus ends up using the library for theme/language, speech (recognition cloud + local Klacks.Stt, name
  list, AI correction, voice, talk mode, speech pause, mic selection/test, speaker buttons) and the LLM area (providers, models,
  model per task). Only persona texts (Dodi), assistant skills and knowledge stay in Auditus. A third app (a master agent talking to
  Dictor/Auditus over MCP) will use the library soon, so **nothing Auditus-specific may go into the library**: every gap is solved
  by an Auditus port implementation or by a generic library request to PC 2 (section 3).
- **Bases:** Auditus `main` = `3e584f76` (= the library's copy base; zero Auditus drift in these areas, checked with
  `git log 3e584f76..origin/main`). CogiArt.Common `main` = `7f498fb` (2026-12-17 evening). Dictor pins CogiArt.Common `024cf73`
  (S1 + S2, **before** the LLM area), so Dictor is the reference integration for theme/language and speech only; for the LLM area
  the library demo (`demo/`, commit `7f498fb`) is the only proof so far.
- **LLM area is still being finished.** At `7f498fb` the README has no LLM section (status table still says "planned"; the plan's
  Task 17 "README section 7, Auditus integration notes" is open). Items marked **[LLM-final]** depend on the final LLM commit and on
  that README section and must be re-checked against it before the LLM slice starts.
- **Live system:** Auditus runs natively on a server with real users (`deploy/deploy.ps1` → `auditus-install-release`), plus the
  company-server (Docker, several instances) and the Windows bundle. The super-repo hand-off
  `docs/superpowers/handoffs/2026-12-17-cogiart-common-shared-settings.md` still says "Auditus is not live yet"; this plan follows
  the owner's brief (live) and treats every slice as a production change.

## 1. Facts this plan rests on (checked 2026-12-17)

| Fact | Source |
|---|---|
| Table, column, index and constraint names of `owner_preference`, `speech_setting`, `speech_glossary_entry`, `llm_provider_setting`, `llm_model_setting`, `llm_model_sync_log` are Auditus'; the only new table is `llm_task_model` | library `*Tables.cs`, LLM plan "Global Constraints", Auditus snapshot |
| `ApplyCogiArtCommonConfigurations()` **always** maps preferences **and** speech; LLM only with `CogiArtCommonAreas.Llm`. `AddCogiArtCommon` **always** registers the speech services (incl. named clients `local-stt`, `local-cleanup`) | `Core/CogiArtCommonModelBuilderExtensions.cs`, `Core/CogiArtCommonServiceCollectionExtensions.cs` |
| Library ports are registered with `TryAdd`; an app registration made **after** `AddCogiArtCommon` loses silently | same files, `LlmSpeech/LlmSpeechServiceCollectionExtensions.cs` |
| With `Llm.Enabled` the bridge `LlmTaskSpeechCorrectionModelResolver` becomes the default correction resolver and sends text **unmasked**; since `daf4956` it corrects only with a usable model chosen for task `speech-correction` (no fallback to the default model) | `LlmSpeech/*`, commit `daf4956` |
| Auditus protects all stored secrets (LLM keys, mailbox passwords, tokens; 34 API files) with purpose `CogiArt.Auditus.Secrets.v1`, application name `CogiArt.Auditus`, key ring `Security:KeyRingPath` (`/var/lib/auditus/keyring`, certificate-protected in internet mode) | `Infrastructure/Security/DataProtectionSecretProtector.cs`, `DataProtectionSetup.cs` |
| The library has its **own** `ISecretProtector` (`CogiArt.Common.Api.Llm.Secrets`), default `DataProtectionSecretProtector` over `KcLlmOptions.SecretPurpose` (no default, start fails when empty); it never calls `AddDataProtection` | library `Llm/Secrets/*`, `KcLlmOptions.cs` |
| Named HTTP clients with the **same names** in Auditus and in the library: `llm`, `llm-sync`, `llm-discovery`, `cloud-stt`, `local-stt` (and `local-cleanup`). `AddHttpClient` with an existing name adds configuration, it does not replace it | Auditus `Infrastructure/Llm/*`, `Infrastructure/Speech/*`; library `LlmHttpClientNames.cs`, `LocalSttContract.cs` |
| Auditus' `errorKeyFor`/`statusOf` have a recovery-way branch (`HANDLED_ON_RECOVERY_WAY = -1` → empty key, no second message); the library's do not (`statusOf` returns 0 for a non-HTTP error → `errors.unreachable`) | Auditus `domain/helpers/error-key.helper.ts`, `application/shared/http-status.helper.ts`; library `core/error-key.helper.ts`, `core/http-status.helper.ts` |
| Auditus' `ExplanationStateService`, `SpeechInputPreferencesService` and the library's `ExplanationStateService`/speech preference services each **read the browser key once and write the whole value back**. Two owners of one key in one page overwrite each other | both code bases |
| `deploy/build-release.sh` clones a **git bundle**; a bundle carries no submodule objects. The company-server Dockerfile copies only `CogiArt.Auditus.Ui/` and `CogiArt.Auditus.Api/`. `scripts/AuditusUi.ps1` decides "rebuild needed" from `CogiArt.Auditus.Ui` timestamps only | the files named |
| Migrations run at start (`Program.cs:459` `MigrateAsync`); `auditus-install-release` writes an encrypted dump before every install and switches back on a failed health check; a migration is **not** rolled back by `--rollback` | `Program.cs`, `docs/deployment.md` "Deploying a release" |
| Auditus has no release-notes mechanism today | grep over repo |
| Four Auditus readers use the default model directly via `FindDefaultModelAsync`: `StartGreetingFirstStepReader`, `ChannelSetupOverviewReader`, `ClaimChannelSetupAutoOpenCommandHandler`, `ProviderWebSearch` (plus `SyncLlmModelsCommandHandler` ×2 and `LlmProviderFactory.ResolveDefaultAsync`, which move into the library) | API inventory |

## 2. Slice order and size

Each slice is its own Auditus commit series and its own release; nothing is deployed before its verification gate is green.

| # | Slice | Ships | Size (PC 1 work) |
|---|---|---|---|
| 0 | Build plumbing: submodule, path mapping, three build paths, pin check, guard scaffolding | no user change | M (1–1.5 d) |
| 1 | Theme + UI language + explanation component (incl. the shared `expandedExplanations` owner) | API + UI | M (1–1.5 d) |
| 2 | Speech API (S1 recognition, name list, AI correction, cleanup **and** S2 voice API) | API only; UI unchanged (identical JSON + additive `correction`) | L (2–3 d) |
| 3 | Speech UI (S1 cards + S2 voice card + input bar + speaker buttons + talk mode/barge-in), all at once | UI only | L (2–3 d) |
| 4 | LLM area (API + UI together), model per task, guarded customizer, secret purpose | API + UI + migration `LlmTaskModel` | XL (4–5 d) **[LLM-final]** |
| 5 | S3 model install service (library) replaces Auditus' installer | API | S–M (1 d), after PC 2 builds S3 |

Why this differs slightly from "theme/language → S1 → S2 → LLM → S3":
- **S1 and S2 share one entity** (`speech_setting` holds `spoken_replies`, `reply_voice`), and `AddCogiArtCommon` registers all speech
  services at once, so the API side of S1 and S2 cannot be split without two copies of the speech engine in one process (duplicate
  `local-stt` client configuration). Slice 2 therefore swaps the whole speech API; the order S1 → S2 is kept inside the slice.
- **The UI side of S1 and S2 cannot be split either:** Auditus' bar (`AssistantMicrophoneService`) and voice (`AssistantSpeechService`)
  would run next to the library's `SpeechInputController`/`SpeechOutputController`. The library's recording calls only *its own*
  `SpeechOutputController.stop()`, so Auditus' voice would be recorded, and the pause/talk-mode/barge-in/device keys would have two
  in-memory owners (fact table). Slice 3 switches all speech UI in one release.
- **Slice 1 needs a library change or must absorb slice 2's entity swap**, because `ApplyCogiArtCommonConfigurations()` maps the
  speech tables already. Preferred: PC 2 makes speech an optional area (request R1, section 3). Fallback: merge slices 1 and 2.

## 3. Requests to CogiArt.Common (PC 2), generic, before the named slice

None of these names Auditus; each is useful for Dictor and the master-agent app too.

| Id | Request | Needed before | Why |
|---|---|---|---|
| R1 | `CogiArtCommonAreas.Speech` (model) + `o.Speech.Enabled` (registration), default on for backwards compatibility | slice 1 | an app that takes theme/language first (or the master agent, which has no speech) must not get speech tables and clients |
| R2 | A "handled elsewhere" hook for errors: e.g. `KC_HANDLED_ERROR: (error: unknown) => boolean`; `statusOf` returns a library constant `HANDLED` and `errorKeyFor` returns `''` for it | slice 1 (first library card with a write) | otherwise every library card shows `errors.unreachable` after Auditus' recovery-way toast (double message) |
| R3 | Export `ExplanationStateService` (and the speech preference service of `@cogiart/common/speech`) from the entry `index.ts` | slice 1 / 3 | Auditus' 45 templates keep `<app-explanation>`; it must use the **same** state service as `kc-explanation`, otherwise the key `auditus.expandedExplanations` loses ids |
| R4 | README section 7 "LLM" incl. the Auditus integration notes and the outbound file list (`LlmProviderClient` suffix, `LlmProviderFactory`, `ResponseObservingHandler`) | slice 4 | the LLM slice is planned against the plan file; the README is the contract |
| R5 | Fix the known gap of 8.4: the duration line says `correction model -` when the correction ran into the deadline | slice 2 (nice to have) | the live latency check reads exactly that line |
| R6 | S3 install service (install-only, idempotent, keyed by model id) with a port for the extra models (Auditus: the voice model) | slice 5 | Auditus' installer stays until then |
| R7 | A port so the app can say whether the resolved correction model masks text **and** which model it is, also in the duration line | optional | lets Auditus log "masked" without its own log line |

## 4. Cross-cutting rules for every slice

- **Pin and update:** submodule at `common/CogiArt.Common` (same nesting as Dictor, so guard paths match). Each slice pins one reviewed
  library commit; the pin is part of the slice's commit. Never `npm ci` inside the submodule.
- **Schema gate:** after each slice, `dotnet ef migrations has-pending-model-changes` against `AuditusDbContext` must report **no
  change** (slice 4: exactly the new table `llm_task_model`, one migration `LlmTaskModel`). Check-constraint SQL text equality
  (e.g. `ck_speech_setting_recognition_model`, `ck_owner_preference_ui_language`) is verified by this gate, not assumed.
- **No data move:** all existing tables are kept as they are; rows are read by the library unchanged. Hence "data migration" means:
  schema identity + key decryption identity + a down-migration for the one new table + the pre-deploy dump.
- **Fail-closed port guard (new Auditus test, real composed host = `WebApplicationFactory<Program>` with production registrations):**
  resolves each library port and asserts Auditus' implementation, not the library default:

  | Port | Must be | Weaker library default |
  |---|---|---|
  | `ISpeechCorrectionModelResolver` | Auditus' pseudonymising resolver | none (S1/S2) / unmasked bridge (once `Llm.Enabled`) |
  | `ICloudSpeechProviderSource` | Auditus' source over its guarded `cloud-stt` client | none / bridge with library client |
  | `ISpeechGlossaryNameSource` | Auditus' (account names + mail senders) | empty |
  | `ISpokenTextFilter` | `SpokenTokenFilter` | no filter (pseudonym tokens would be read aloud) |
  | `ILlmUsageMeter` | `AssistantUsageMeter` | unlimited (budget bypass) |
  | `ILlmHttpClientCustomizer` (slice 4) | Auditus' private-destination customizer | none (LAN/private addresses open in internet mode) |
  | `ILlmProviderChangeAudit` (slice 4) | adapter over `SignInEventRecorder` | no-op (no security alert) |
  | `ILlmProviderWebSearch` (slice 4) | adapter over `ProviderWebSearch` | not available |
  | `ICurrentOwnerId`, `IUiLanguageChangedHook`, `TimeProvider` | Auditus' (`SingleRowIds.OwnerAccount`, note-language follow, clock adapter) | constant 1 / no-op / system |

  The correction resolver is guarded **from slice 2 on**, before `Llm.Enabled` exists: a registration order mistake in slice 2 only
  costs the correction, in slice 4 it would leak names. Plus a **wire test** on the transcribe path (fake model behind the composed
  host, a known name in the dictation): the bytes sent to a non-local model contain no real name, and a leftover pseudonym makes the
  outcome `uncorrected-error`.
- **Outbound HTTP guard:** Auditus has no single outbound guard like Dictor's; slice 0 adds one modelled on
  `CogiArt.Dictor.Tests/Architecture/OutboundHttpGuardTests.cs` that scans `common/CogiArt.Common/CogiArt.Common.Api/` with the exact file
  list of the library README (speech: `LocalSttClient`, `CloudSttClient`, `LocalCleanupClient`, `LocalTtsClient`,
  `LocalSttApiKeyHandler` + wiring files; slice 4 adds the suffix `LlmProviderClient` and the files `LlmProviderFactory`,
  `ResponseObservingHandler` **[LLM-final]**). A new library file that names an HTTP type fails the guard and needs a decision on the
  next pin.
- **UI guards** (`src/app/*.guard.spec.ts`) cover only `src/`. Library code is checked by the library's own guards; Auditus'
  guards are re-pointed where they name moved files (table per slice). `i18n-catalogue` must load the merged catalogue (library keys
  + Auditus overrides) so keys used only by library code are not reported missing and the required app keys are checked with
  `missingRequiredAppKeys` for de/en/fr/it.
- **Texts:** Auditus passes `appName: 'Auditus'` (the library texts read "{{appName}}"); Auditus' file wins on every shared key, so
  Auditus' wording (Swiss German with "du", French with "vous") stays where Auditus overrides. Each slice runs the
  `i18n-catalogue` guard over the merged result.
- **Dodi knowledge** (`CogiArt.Auditus.Api/Application/Assistant/Knowledge/*.md`, embedded; `AuditusKnowledgeCatalogueTests`) is updated
  in the same change as the behaviour (table per slice). Persona texts and the skills `SetReplyVoice`/`SetSpokenReplies` stay.
- **Review:** each slice gets an independent review (clean-architecture + security for slices 2 and 4) over the staged diff,
  including the pinned library diff since the previous pin.

## 5. Slices in detail

### Slice 0: build plumbing (no user-visible change)

Work:
1. `git submodule add https://github.com/CogiArt/CogiArt.Common.git common/CogiArt.Common`, pin `7f498fb` (or the reviewed commit
   of the day). Add `deploy/common-commit` only if the gitlink is not enough for the checks below (recommendation: the gitlink is the pin).
2. **Release build (`deploy/deploy.ps1` + `deploy/build-release.sh`):** `deploy.ps1` makes a second bundle of the submodule at the
   gitlink commit (`git -C common/CogiArt.Common bundle create … <commit>`), sends it next to `auditus.bundle`; `build-release.sh`
   clones it into `$src/common/CogiArt.Common`, checks out the gitlink commit (`git -C $src ls-tree HEAD common/CogiArt.Common`) and
   stops when they differ, and writes `common <commit>` into `RELEASE`. The runner never fetches from GitHub for this (same trust
   model as the Auditus bundle).
3. **Windows bundle** (`deploy/windows/build-windows-bundle.ps1`, workflow `auditus-windows-bundle.yml`): `actions/checkout` with
   `submodules: true` (public repo), local script with `git submodule update --init` + the same gitlink check.
4. **Company server** (`company-server/docker/Dockerfile`): `COPY common/CogiArt.Common/CogiArt.Common.Ui/src` and
   `…/CogiArt.Common.Api` into the build stages at the same relative path; the build context must contain the initialised submodule
   (document in `company-server` README; the image build fails fast when `common/CogiArt.Common/README.md` is missing).
5. `scripts/AuditusUi.ps1`: include `common/CogiArt.Common/CogiArt.Common.Ui/src` in the staleness check; `start-auditus.ps1` warns
   when the submodule is not initialised.
6. Angular: `tsconfig.json` and `tsconfig.app.json` `paths` exactly as Dictor (`@cogiart/common/*` → `../common/CogiArt.Common/CogiArt.Common.Ui/src/*`
   plus the ten package mappings), `importHelpers: false`, `angular.json` serve `prebundle: false`. Package versions already match
   (Angular 22.3.0, ngx-translate 15, rxjs 7.8.2, FontAwesome 5.1/6.7.2, ng-bootstrap 21, popper 2.11.8, `@angular/localize/init`).
7. .NET: `ProjectReference` to `common/CogiArt.Common/CogiArt.Common.Api` in Api and Tests; `ConfigureHttpJsonOptions` with
   `JsonStringEnumConverter` (check Auditus' MVC JSON setup stays unchanged).
8. Guards: outbound guard (section 4), `PinnedCommonGuardTests` (gitlink exists, submodule clean, README "Copy base" or pin noted in
   `docs/klacks-divergences.md`), UI guard specs unchanged.

Gate: release build on the runner, Windows bundle workflow and the company-server image all build with the submodule; the
published app is byte-identical in behaviour (smoke run `scripts/smoke-run.ps1`). Deploy optional (no user change); recommended once
to prove the pipeline on the live server.

#### Slice 0: status (done 2026-12-17)

- Submodule `common/CogiArt.Common`, https URL as in Dictor, pinned to **`024cf73`** (the commit Dictor pinned on 2026-12-17: S1 + S2,
  before the LLM area) instead of `7f498fb`, by the owner's brief. Dictor has since moved to `4100ea4`; `024cf73` stays (it is on
  the library's `main`, checked 2026-12-18), because a newer pin brings LLM-area files the outbound guard does not list yet. The gitlink is the pin (D9), recorded in `docs/klacks-divergences.md`.
- Release build: `deploy.ps1` sends `cogiart-common.bundle` of the gitlink commit when the built commit has the gitlink;
  `build-release.sh` (optional 6th argument) clones it, checks out the gitlink commit, stops without bundle or commit, checks
  `CogiArt.Common.Api.dll` in the publish and writes `common <commit>` into `RELEASE`; `deploy.ps1` compares that line with the gitlink.
- Windows bundle: `build-windows-bundle.ps1` initialises the submodule when needed, compares HEAD of the library with the gitlink,
  checks the DLL, writes `common <commit>`; workflow jobs `build` and `test` of `auditus-windows-bundle.yml` and `sign` of
  `plugin-sign.yml` (the plugin CLI references the API) check out with `submodules: true` (guard in `WindowsBundleWorkflowGuardTests`).
- Company server: `Dockerfile` copies `README.md` (fail-fast), `CogiArt.Common.Ui/src` (ui stage) and `CogiArt.Common.Api` (api stage),
  checks the DLL (guard in `CompanyServerImageGuardTests`); documented in the Dockerfile header and `docs/deployment.md` (there is no
  company-server README).
- Dev scripts: `AuditusUi.ps1` counts the library UI sources for "rebuild needed"; `start-auditus.ps1` **stops** (instead of warning)
  with the fetch command when the submodule is missing, because the API build stops anyway (`RequireCogiArtCommon` target in the Api
  csproj: without it a missing submodule would build green, since nothing uses the library yet).
- Angular: `paths` as Dictor (the **eight** packages the library imports at `024cf73`, not ten) and `importHelpers: false`; the
  production build output is byte-identical to before (142 files). `prebundle: false` not set: Dictor does not set it either and it
  only affects `ng serve`; revisit in slice 1 if the dev server needs it.
- .NET: `ProjectReference` in the Api only (Tests get it transitively, as in Dictor). `ConfigureHttpJsonOptions` with
  `JsonStringEnumConverter` **deferred to slice 1**: it changes minimal-API JSON, which slice 0 must not do. The library has no
  controllers, hosting startup or module initializer, so the reference is inert until `AddCogiArtCommon` is called.
- Guards: `CommonOutboundHttpGuardTests` (library folder only, README file list at the pin), `PinnedCommonGuardTests`.
- Open from the gate: runner build, company-server image and Windows workflow were not run (no server/runner contact in this slice);
  proven locally instead (results below). The owner's live test (section 7, one deploy of an unchanged build) is open.
- Verification 2026-12-18 (commit `28eee5c1`, independent re-check, no server or runner contact):
  - Library repository public (`gh repo view`), anonymous `ls-remote` works, `024cf73` is an ancestor of the library's `main`.
  - Fresh clone with `--recurse-submodules` (submodule from GitHub at `024cf73`): `dotnet build CogiArt.Auditus.slnx` 0 errors, the
    tree stays clean after the build (`git status --porcelain` empty, also inside the submodule).
  - `dotnet test CogiArt.Auditus.Tests` in that clone: console 15318 tests, 15313 passed, 4 skipped, 1 failed (the TRX counts 15333
    with 19 not executed: the 4 skipped plus fixtures whose `OneTimeSetUp` needs the local cleanup service or Linux). The failure:
    `LinkedDeviceAccountSessionTests.The_unlink_wait_is_bounded_by_its_fake_time` (elapsed 11 s instead of 10 s). The fixture alone
    at `28eee5c1`: 1 of 3 runs red; at `d2dc3b69` (before the submodule): 1 of 5 runs red. A timing flake that predates slice 0. The four affected guard fixtures all green
    (`CommonOutboundHttpGuardTests` 6, `PinnedCommonGuardTests` 3, `CompanyServerImageGuardTests` 12, `WindowsBundleWorkflowGuardTests` 7).
  - UI in that clone: `ng lint` clean, `ng test` 452 files / 7738 tests green; production build of `d2dc3b69` (before) and
    `28eee5c1` byte-identical (142 files, MD5 per file).
  - API publish (linux-x64) of `d2dc3b69` and `28eee5c1`: the only new files are `CogiArt.Common.Api.dll`/`.pdb`, every other DLL is
    byte-identical, `deps.json` gains only `CogiArt.Common.Api/1.0.0` (no EF Core/Npgsql version change, no new NuGet package for the
    runner). MVC registers the library as an application part; it has no controllers, so no route is added.
  - Release dry run: both bundles made as `deploy.ps1` makes them (its CogiArt.Common block run verbatim: gitlink parsed, temporary
    branch removed, 6th argument and `cogiart-common.bundle` added), then lines 26-67 of `build-release.sh` run verbatim: the source
    tree holds `common/CogiArt.Common` at `024cf73` with README, Api project and Ui sources; without the library bundle the script
    stops; a commit from before the submodule (`d2dc3b69`) builds without it. `dotnet publish` of that tree carries
    `CogiArt.Common.Api.dll` and the script's DLL check passes. `RELEASE` readers (`install-release.sh` reads only its own keys with
    `awk`, `Read-AuditusRelease` ignores unknown lines) accept the new `common` line.
  - Plain clone (no `--recurse-submodules`): the Api build stops with the `RequireCogiArtCommon` message; the CogiArt.Common block of
    `build-windows-bundle.ps1` (run verbatim with its helpers under Windows PowerShell 5.1) initialises the submodule
    (`git submodule update --init`), finds `024cf73` = gitlink and leaves the tree clean.
  - `CommonOutboundHttpGuardTests` allows 12 files; the library README lists 14. The two extra README entries
    (`Core/Http/CappedContentReader.cs`, `Speech/Stt/SpeechAnswerReader.cs`) only read `HttpContent`/`HttpResponseMessage`, which the
    guard's token list does not match; the guard's tokens are narrower than the README's grep. Re-check both lists at the next pin.
  - Not verified: the rest of `build-release.sh` on the runner (Stt, Go helper, UI build there), the company-server image build
    (`docker buildx`; no Docker engine on PC 1), the GitHub workflows `auditus-windows-bundle` and `plugin-sign` with `submodules: true`, and a live deploy.

### Slice 1: theme, UI language, explanation component

Delete/replace (Auditus):
- API: `Domain/Models/OwnerPreference.cs`, `Infrastructure/Persistence/OwnerPreferenceTables.cs` (+ its `AuditusDbContext` mapping),
  `Domain/Constants/UiThemes.cs`, `UiLanguages.cs`, `PreferencesController`, `OwnerPreferenceErrorTexts`, the three handlers,
  commands/query, resources, `IOwnerPreferenceRepository` + repository → `ApplyCogiArtCommonConfigurations()` (with R1: without the
  speech flag) + `AddCogiArtCommon<AuditusDbContext>(o => o.SupportedUiLanguages = ["de","en","fr","it"])` +
  `MapCogiArtCommonPreferences` with the kind mapping (Read: session; Write: session + guard header, as today).
  Auditus keeps the FK `owner_preference.owner_id → owner_account` in `OnModelCreating`.
- Ports: `ICurrentOwnerId` → `SingleRowIds.OwnerAccount`; `IUiLanguageChangedHook` → `IAuditusSettingsRepository.FollowUiLanguageAsync`
  (today in `UpdateOwnerUiLanguageCommandHandler`); `TimeProvider` adapter over `IAuditusClock` (tests keep their clock fakes).
- UI: `ThemeService`, `LanguageService`, `PreferenceSyncService` + write queue, `DataPreferencesService`, theme/language constants
  and types, `profile-custom-setting/*` → `<kc-appearance-card>` on the profile page; `provideCogiArtCommon({ storagePrefix:
  'auditus.', appName: 'Auditus', supportedLanguages: CORE_LANGUAGES, fallbackLanguage: 'en', notifier: ToastService-adapter,
  languageHooks: { changed: OwnerNotificationLanguageSyncService.follow }, explanationExtras: <Auditus read-aloud + explain buttons> })`;
  `kcTranslateLoader(new AuditusTranslateLoader(...))`. Remove the subscription of `PreferenceSyncService.failures` to the toast
  (the library notifies itself).
- Styles: `angular.json` `styles` gets `kc-global.scss` before `src/styles.scss`; `includePaths` adds the library
  `standard-styles`. Decide per partial whether Auditus keeps its copy or uses the library's (recommendation: Auditus keeps
  `src/assets/standard-styles` as the only token source **until** a diff shows them identical; then delete Auditus' copy and
  re-point `style-tokens-only`, `color-themes-global-only`, `icon-command-global-only`, `dialog-buttons-grow`, `shell-padding-shared`).
  `guide-highlight.scss` stays.
- Explanation: `<app-explanation>` (45 templates) keeps its markup but uses the library `ExplanationStateService` (R3); Auditus'
  `ExplanationStateService` and `expanded-explanations.helper` are deleted. Same release as the first `kc-` card.

Behaviour users notice: none intended. One-time: none in this slice (the `kc-` prefix affects only speech explanation ids, slice 3).

Guard rewrites: `PreferenceUiMirrorTests` (compare library `UiThemes`/`UiLanguages` with the UI types), `cookie-only-session.guard`
(storage key list: same keys, now written by the library), `layer-dependencies` (imports from `@cogiart/common/*` allowed only in
`application`/`presentation`), `PreferencesApiTests`, `NoteLanguageFollowApiTests` re-run unchanged against the library routes.

Dodi: no dedicated file; check `NoteLanguage.md` (language follow still true).

Verification: `has-pending-model-changes` none; API tests for the three routes with identical JSON; UI spec: stored `auditus.theme`/
`auditus.language` are read; the recovery-way case shows one toast (R2). Live test by owner: change theme and language on two
browsers, reload, sign out/in; note language follows.

### Slice 1: status (2026-12-18, not deployed)

- Pin `d158698` (library main; only a docs commit above `65ea9f3`). Fresh clone green: 1476 .NET tests, demo build, 33 UI tests,
  lint. Speech and LLM areas off (`options.Speech.Enabled = false`, `Llm.Enabled = false`,
  `ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.WithoutSpeech)`); the B3 start check passes on the composed host.
- API: Auditus' preference entity, repository, controller, handlers, commands, query, resources and lists deleted; wiring in
  `Presentation/Hosting/CogiArtCommonSetup.cs` (`AuditusOwnerId`, `NoteLanguageFollowsUiLanguage`, `KcEndpointKindPolicies`: Read
  and Write need the owner session on the endpoint itself, Destructive the unrestricted session, SecretWrite and unknown kinds the
  fresh unrestricted sign-in). FK `owner_preference.owner_id -> owner_account` kept. `TimeProvider` needs no adapter (Auditus
  registers `TimeProvider.System`; `AuditusClock` wraps it). `JsonStringEnumConverter` again deferred (to slice 2): the preference
  JSON has no enum, `PreferencesApiTests` pass unchanged.
- Migration: none. `has-pending-model-changes`: no changes; `CogiArtCommonAdoptionTests` checks no pending migration and no model
  change and that a row written the way the previous release wrote it is read and changed in the same columns.
- UI: `provideCogiArtCommon(AUDITUS_COGIART_COMMON_CONFIG)` (shared with `src/test-providers.ts`, the builder's `providersFile`),
  `ToastKcNotifier`, language hook for the notification language as a separate `KC_LANGUAGE_HOOKS` provider (it needs `inject`),
  `kcTranslateLoader(new AuditusTranslateLoader(...))`, `<kc-appearance-card>` on the profile page (host id `profile-custom-setting`
  kept; inner ids now `kc-appearance-*`), `<app-explanation>` on the library `ExplanationStateService`. `explanationExtras` not set:
  slice 1 shows no `kc-explanation`. `kc-global.scss` not added: Auditus' `standard-styles` equal the library's except one comment
  line in `standard-tokens.scss`; the global CSS of the production build is byte-identical (`styles-7OWL27NL.css`) and the card's
  SCSS equals the deleted one. Switching to the library tokens stays open (D7).
- Guards: outbound HTTP to the README section 7 lists (19 senders, 16 type-only, exact paths), pin, `PreferenceUiMirrorTests`,
  `WriteRouteScan` reads the library's mapped routes, layer guard (library only in application/presentation), cookie-only guard
  (Auditus' 9 keys; the library's UI sources scanned by the same rules), i18n guard (`missingAppKeys` and Auditus words every theme
  and appearance text itself).
- Open findings: (a) R2 is only half there: `KC_ERROR_HANDLED_BY_APP` gets an `HttpErrorResponse`, but Auditus' recovery-way
  interceptor throws `RecoveryWayHandledError`; inert in slice 1 (the preference writes are on the recovery allow-list and the 202
  applies only to `api/session`), needed before slice 3/4: library request to accept `unknown`. (b) The initial bundle grows by
  about 55 kB (989 kB to 1.04 MB, budget warning 1 MB): the `@cogiart/common/core` barrel pulls the password input, confirm dialog and
  `@angular/forms` into `main`; library request (finer entry points or side-effect-free barrels) or a budget decision by the owner.
  (c) Slice 2: extend the cookie guard's "one owner per key" to every `KcStorageKey` (the library's speech keys have the same names
  as Auditus').

### Slice 2: speech API (S1 + S2 API)

Delete/replace (Auditus API): `SpeechController`, `SpeechGlossaryController`, their error texts, the speech
commands/queries/handlers, `SpeechSettingsReader`, `SpeechSettingsRepository`, `SpeechGlossaryRepository`, the speech resources and
enums, `LocalSttClient`, `LocalSttContract`, `LocalSttHttpClientSetup`, `LocalSttApiKeyHandler`, `LocalSpeechModelsClient`,
`SpeechAnswerReader`, `CloudSttClient`, `LocalTtsClient`, `SpokenTextPreparer`, `TtsTextSanitizer`, `SpeechTranscriptRefiner`,
`SpeechCleaner`, cleanup guard/limits, glossary applier/limits/input rule, `SpeechCorrectionGuard`, `SpeechCorrectionLimits`, the
speech DB mappings → `AddCogiArtCommon` speech + `MapCogiArtCommonSpeech` (kinds: Read = session; Write = session + guard header;
Destructive (glossary PUT/DELETE) = `AuditusUnrestrictedSession` as today).

Stays in Auditus and becomes a port implementation (registered **before** `AddCogiArtCommon`):
- `ISpeechCorrectionModelResolver` → Auditus resolver over `IAssistantLlmResolver` (pseudonymisation session as mask,
  `HasLeftover` = pseudonym-token regex, thinking off, temperature 0, no streaming); `SpeechAiCorrector`'s prompt logic moves into
  the model adapter only as far as the library does not already do it (diff the prompts; Auditus' `SpeechCorrectionPrompt` wins if
  they differ, recorded in `docs/klacks-divergences.md`).
- `ICloudSpeechProviderSource` → Auditus' `CloudSpeechProviders` + its guarded `cloud-stt` client (still Auditus' LLM code here).
- `ISpeechGlossaryNameSource` → `SpeechGlossaryNameSource`; `ILlmUsageMeter` → `AssistantUsageMeter`; `ISpokenTextFilter` →
  `SpokenTokenFilter`; `o.Speech.BuiltInGlossary = SpeechGlossaryBuiltIns.All`.
- Options: bind `Auditus:Speech` **after** Auditus' two address checks (README section 6): "no key over plain http" via
  `ProviderBaseUrlRule` + `NormalizedLocalSttUrl` (start fails as today), "cleanup only local" via `LocalModelEndpoint.IsLocal`
  (otherwise bind no `CleanupUrl`). `ProviderBaseUrlRule` stays in Auditus (LLM, web search, CLI use it until slice 4).
- Installer: `SpeechModelInstaller`/`SpeechModelInstallService` stay until slice 5 but must write the **library's**
  `SpeechModelInstallStatus` singleton (Auditus' own status class is deleted), so `ModelsInstalling`/`ModelsInstallRetrying` keep
  appearing in status, transcription and voice.
- Skills `SetReplyVoice`/`SetSpokenReplies` call `SpeechVoiceSettingsService`.

DB: none (tables identical). Gate `has-pending-model-changes` = none.

Behaviour users notice:
- **One shared 3 s post-processing budget** instead of 3 s cleanup + 3 s correction: worst case drops from about 6 s to 3 s; when a
  cleanup fails slowly, the correction may no longer start (`uncorrected-timeout`). In slice 2 the UI does not show the mark yet.
- The transcription answer gains `correction` (ignored by the current UI) and the log gains the duration line (numbers and ids only).
- Synthesis sends only `input`, `voice`, `language` per sentence (no model, no speed) — check with the owner that the voice sounds
  the same (live test).
- Unchanged: routes, JSON, status reasons, 409/429/502 kinds, name list limits (100 entries), audio limit 10 MiB.

Guard rewrites: `SpeechSynthesisCodeShapeGuardTests` + `SpeechSynthesisCodeFiles` (files moved into the library: re-point to the
library paths or drop with a note that the library's own guard covers them), `SpeechLogLeakTests`, `SpeechWireTests`,
`SpeechServiceConfigurationTests` (now: Auditus' address checks before binding), `UnrestrictedRouteGuardTests` (allow-list entries for
transcribe, synthesize, glossary POST, `PUT api/speech/settings` now come from the library endpoint table via `KcEndpointKind`, see
slice 4), new fail-closed port guard (section 4) incl. the wire test. Port the 48–56 speech test files: delete those that test moved
code (the library has its own: 537 .NET tests at S1), keep and re-point those that test Auditus' ports, pseudonymisation and options.

Dodi: `SpeechNameListAndCorrection.md`, `SpeechCleanup.md` (shared 3 s budget, outcome `correction`), `SpeechModels.md` (unchanged
unless the install text changes), `MicrophoneInput.md` (unchanged in this slice). `docs/api.md` speech section: `correction` field,
budget.

Verification: full Auditus test suite; composed-host wire test; on staging/locally with the real Klacks.Stt: dictation de/en/fr/it,
cloud model with a key, a glossary entry, cleanup on and off, voice sample. Live test by owner (section 7).

### Slice 2: status (2026-12-18, not deployed)

- Pin unchanged: `d158698`. Not raised to the library's main: `b2bb0ed` (Speech.InstallKey) would stop the automatic model
  installation for every keyless Klacks.Stt (the owner's computer, the Windows bundle), and main adds the package
  `ModelContextProtocol.AspNetCore`, which this slice may not take. `InstallKey` is therefore not used; the installer sends the
  speech key as before. Library request: install without a key when Klacks.Stt runs without one, or an app opt-in.
- API: Auditus' speech controllers, commands, queries, handlers, resources, enums, entities, repositories, clients, refiner,
  cleaner, corrector, guards, limits and installer deleted (about 150 files). Wiring in `Presentation/Hosting/CogiArtCommonSetup.cs`
  (`Speech.Enabled`, both `Require…` switches on, `BuiltInGlossary`, `JsonStringEnumConverter` for the minimal-API JSON);
  `AuditusSpeechAddresses` hands the addresses over only after Auditus' rules (a refused speech address stops the start, a remote
  cleanup address is not handed over). Ports: `AuditusSpeechCorrectionModelResolver` (default model through
  `IAssistantLlmResolver`, pseudonymised for a cloud model, leftover-token check), `AuditusCloudSpeechProviderSource` (guarded
  `cloud-stt` client), `SpeechGlossaryNameSource`, `AuditusLlmUsageMeter` (over `AssistantUsageMeter`), `AuditusSpokenTextFilter`
  (over `SpokenTokenFilter`). Skills call `SpeechVoiceSettingsService`; `ISpeechSettingsReader` stays as the assistant's read-only door.
- Deviations from the text above: the installer moved now, not in slice 5 (the library's speech area brings it at this pin; two
  installers must not run). Only `local-stt` and `local-cleanup` were duplicate client names; `llm`, `llm-sync`, `llm-discovery` and
  `cloud-stt` stay Auditus' (the library registers them only with its LLM area), so the move of the private-address rules into an
  `ILlmHttpClientCustomizer` stays in slice 4. The correction prompt is the library's: same system text and message, only the output
  cap differs (`SpeechOutputTokenCap`), recorded in `docs/klacks-divergences.md`.
- Migration: none. `has-pending-model-changes`: "No changes have been made to the model since the last migration." Rows written the old way (`speech_setting`, `speech_glossary_entry`) are
  read unchanged and changed in the same columns (`CogiArtCommonSpeechAdoptionTests`).
- Proof of the pseudonymisation: `SpeechCorrectionWireTests` (composed host, real OpenAI-compatible provider, recorded bytes: no name,
  no address, only tokens; restored answer `corrected`; an unknown token `uncorrected-error`); with `Mask` disabled on purpose both
  tests fail. Port guard: every port resolves to Auditus' type, once (`CogiArtCommonSpeechAdoptionTests`).
- Guards: `LlmStoredEndpointGuardTests` builds the clients together with the library (passes); `SpeechSynthesisCodeFiles` lists the
  moved files in the submodule (Auditus' log rules run over them; a const template is checked as its literal);
  `GuardHandlerSendOverrideGuardTests` without the moved `LocalSttApiKeyHandler`; open point (c) of slice 1 done: every
  `KcStorageKey` has exactly one owner under `auditus.` (`cookie-only-session.guard.spec.ts`).
- Tests: full Auditus suite on the final tree 14 872 (14 868 passed, 4 skipped, 0 failed). An earlier run before the review fixes
  had the known flake `LinkedDeviceAccountSessionTests.The_unlink_wait_is_bounded_by_its_fake_time` red once (green alone). New
  since the review: a host with the company-server shape (internal speech host with a key, cleanup on a single-label host or a
  private address) starts and hands the library its addresses; the cloud client test covers all three cloud providers. UI (one guard spec touched):
  lint clean, 445 files / 7 680 tests. Release publish of the API green.
- Reviews: clean-architecture 0 red (fixed: two orphaned enums, stale doc names; disposal of the cloud client on an exception),
  security 0 red (fixed: the code-shape guard now also covers the library's recognition clients, cleaner, corrector, refiner and
  duration log; one library log call of the failure kind is listed as reviewed).
- Security yellow point closed (2026-12-18): runtime tests on the composed host. `SpeechTranscriptionLogLeakTests` (20 cases:
  cloud recognition ok/500/401/429/not JSON/exception, AI correction by a pseudonymised cloud model and the cleanup each
  ok/500/401/not JSON/exception/unknown token, the providers' error answers holding a secret-looking string, the transcript, a name
  and a mail address): no log line or logged exception of any category holds the transcript, a name or address raw or as a token, a
  key or an error answer; each case proves its path ran (request sent, duration line written). `SpeechKeyDestinationTests` (29 cases,
  real clients and handlers, every service on a real loopback port; `AuditusApiFactory(realSpeechClient: true)` keeps the library's
  local speech client): the local speech key only to the speech address, the cloud key only to its provider's stored address, the
  correction key only to its provider, the cleanup service no key; 301/302/303/307/308 of each of the four is not followed (the
  target host receives nothing; with `AllowAutoRedirect = true` put in on purpose all 20 cases fail); a stored provider moved to
  plain http on another host is never called, such a speech address stops the start also with a key, a remote cleanup address is
  never called. Finding, fixed in Auditus: the `llm`, `llm-sync` and web search clients kept the HTTP client's own log lines, whose
  failure line holds the full exception text of the call (the correction's exception text reached the log); they now remove them
  like `cloud-stt` (`LlmHttpClientSetup`). No finding in the library. Full suite afterwards 14 921 (14 917 passed, 4 skipped, 0 failed).
- Owner checks live: dictation de/en/fr/it with AI correction (default model local and cloud), a name-list entry, cleanup on and off
  (shared 3 s), a voice sample (does it sound the same?), the automatic model installation on a fresh machine.

### Pin 2384c72: status (2026-12-18, not deployed)

- Pin `d158698` -> `2384c72` (library main; 61 commits: MCP area, hosting area H1-H11, I1, O1, D1, D2). No migration
  (`CogiArtCommonAdoptionTests`: no pending model change). Details and the reasons in `docs/klacks-divergences.md`, "Pin 2384c72".
- Hosting: the library's local mode with host filter, Origin rule and LAN refusal switched off (constants in `CogiArtCommonSetup`), so
  the native server, the company server, the Windows installation, a local network and the browser extension keep Auditus' own
  rules. `CogiArtCommonHostingAdoptionTests` starts each setup on the composed host, sends a request (public host over the socket,
  extension write, LAN name) and proves with control cases that each opt-out is needed. The library's server mode is **not** used; the
  step list for that later, owner-reviewed slice is in the divergences document. **Superseded the same day (owner-approved):** host
  filter and Origin rule are on for the owner's computer, the Windows installation, a local network and the company server, derived per
  setup by `AuditusHostingProfile` without a new setting; the native server keeps them off. Details: divergences document, "Hosting
  guards on per setup".
- Speech: `InstallKey` = the speech key when one is set (the requests are the same as before; I1 would otherwise stop the installation
  on the native server, whose Klacks.Stt refuses a keyless installation); the two new states `NeedsAdminKey`/`Refused` have texts in
  Auditus' speech UI and in Dodi's `SpeechModels.md`. `AllowKeyOverPlainHttp` stays off (the library's rule equals Auditus').
- MCP and LLM areas off; the only new package of the library is `ModelContextProtocol.AspNetCore` 2.4.0 (Auditus' version).
- UI: R2 done (D2: `errorHandledByApp` marks `RecoveryWayHandledError`; open finding (a) of slice 1 closed). D1 needs no import
  change in Auditus. Initial bundle 1.04 MB -> 1.00 MB (1,003.51 kB raw, 3.51 kB over the 1 MB budget warning): open finding (b) of
  slice 1 is smaller but not closed; the rest comes from the `appearance` and `core` barrels (library request, see the divergences
  document).

### Slice 3: status (2026-12-20, step D0, not deployed)

- Done as D0.0 to D0.7 of `docs/unified-client/2026-12-20-auditus-d0-speech-stack-plan.md` in the super-repo: library pin with the
  `svg-core` mappings (D0.0), configuration with `spokenTokenPrefixes`, `KC_SPEECH_SETTINGS_OPENER` and `explanationExtras` (D0.2), the
  `AssistantSpeechService` facade over `SpeechOutputController` (D0.3), the bar on `SpeechInputController` with `[kcHoldToTalk]` and the
  unreachable hint (D0.4), the four library cards in the settings with the ten `SPEECH_REQUIRED_APP_KEYS` (D0.5), the deletion of the
  local speech stack (D0.6: 139 files with specs and templates, the `SPEECH_*` routes, five storage keys, `assistant-speech.constants`),
  and Dodi, release notes and README (D0.7).
- Kept on purpose: `speech-model-licences.constants.ts`, the transcript-append helper and `originalOffer`, `BRIEFING_SPEECH_ID`,
  `ALERTS_MISSING_SPEECH_ID`. The browser keys `auditus.audio-input-device`, `auditus.audio-input-label`, `auditus.speech-pause-ms`,
  `auditus.barge-in`, `auditus.talk-mode` are unchanged but now owned by the library (guard `cookie-only-session`).
- Known differences, all in `docs/release-notes.md`: the opened state of the speech explanations is lost once (ids with `kc-`); no
  "Saved" toast after saving the speech settings (back since 2026-12-21: `ToastKcNotifier.success`). Two D0 differences are gone since the bar
  steps: the library's "uncorrected" mark is shown by the bar (D2, "Nicht korrigiert"), and the held space is taken back whatever the
  field holds (D5, `kcBarRestore="always"`, as before the library).
- Open: D0.8 (browser run with a fake microphone on a local Auditus, then the owner's live test with a real microphone, space bar,
  phone and barge-in).

### Unified bar (shared input bar «Ianus»): status (2026-12-20, steps D2 to D6, not deployed)

- Plan: `docs/unified-client/2026-12-20-shared-bar-plan.md` in the super-repo (part D) with the notes `...-auditus-bar-notes.md`. Name (owner
  decision 2026-12-20): the bar is Ianus, its role in Auditus is "Auditus", the row reads "Auditus: Ianus"; Dodi stays in knowledge and docs,
  not in the bar.
- Done: D2 (row on `kc-bar`, field directive, role stripe and ear icon, mark "Nicht korrigiert", Esc scope), D3 (grip, drag, arrow keys,
  Home, per-device place), D4 (fold, conversation toggle, bubbles and field actions in the slots), D5 (no local hold-to-talk, guard
  `no-local-hold-to-talk.guard.spec.ts`, icon set reduced), D6 (phone spec, Dodi knowledge `AssistantBar`, README, Ui README, list of
  library gaps). Entries in `docs/release-notes.md`, the one list of gaps in `docs/klacks-divergences.md` ("Library gaps of the shared bar
  (D2 to D5)"), style numbers in `docs/style-tokens.md`.
- Open: the owner's live check (arrow keys and Home, folding, hold-to-talk with a real microphone, phone layout, dialog lift, screen
  reader); the library gaps are requests to the library owner; Shift+Enter makes no new line in the single-line field (known mismatch).

### Pin of 2026-12-25: status (not deployed)

- Library raised without new functions in Auditus; tests, guards and documents adapted. Needs one additive migration before it can
  start. Details in `docs/klacks-divergences.md`, the section with this date.

### Slice 3: speech UI (S1 cards + S2 voice + bar), one release

Delete/replace (Auditus UI): `presentation/workplace/speech/*` cards (settings, glossary, voice, mic test) →
`<kc-speech-settings-card>`, `<kc-speech-glossary-card>`, `<kc-speech-voice-card>`, `<kc-speech-microphone-test-card>` in the
settings section "Sprache"; `application/speech/*` page services, `speech-settings-revision`, `speech-input-preferences`,
`microphone-test`; `infrastructure/media/*`; `data-speech*.service.ts`; `domain/models/speech/*` and speech constants/helpers not used
elsewhere; `AssistantMicrophoneService`, `AssistantSpeechService`, `SpeechPlaybackQueueService`, `hold-to-talk.directive.ts`.
The bar (`assistant-bar.component`) keeps its markup and uses `SpeechInputController` (`press`, `toggle`, `[kcHoldToTalk]`,
`transcripts`, `uncorrected()`, `resetCorrection()` after send, `listening()` mark); `AssistantTurnService.answerEvents` is forwarded
to `SpeechOutputController.prepare()/answer()`; greeting/message/explanation speakers call `read`/`readAutomatically`/`toggleRead`
(README table); `briefing-panel`, `alerts-missing-banner`, `start-greeting.service` move to `SpeechOutputController`. Config:
`spokenTokenPrefixes: ['NAME','MAIL','TEL','URL','IBAN','AHV','REF']`, `speechInputHooks` only if Auditus needs extras, no
`micPermissionReset` (browser app). Required app keys: the ten `SPEECH_REQUIRED_APP_KEYS` with Auditus' wording.

Behaviour users notice:
- **Uncorrected mark** in the bar with the hint `speech.correction.uncorrected-timeout|uncorrected-error` (new).
- **Barge-in** (switch in the voice card, default off, stored `auditus.barge-in` kept): the library listens only while an *answer* is
  read (never a sample or a read-aloud), needs 400 ms of speech above a raised threshold, keeps the start of the sentence in the
  recording, never asks for the microphone permission during a reply, and the bar shows a listening mark. Auditus' current
  `bargeInDenied` state becomes the library's behaviour (verify equivalence in the live test).
- Recording always stops the voice first (library rule).
- **One-time:** the opened state of the six speech explanations is lost once (ids got the `kc-` prefix: `speech-privacy`,
  `glossary-intro`, `speech-model-hint`, `speech-ai-correction-hint`, `speech-cleanup-hint`, `speech-pause-hint`; also the voice
  explanation ids if the library prefixes them — check at pin time). Recommendation: accept; optional one-line migration in
  Auditus' start code that renames the six ids inside `auditus.expandedExplanations` once (open decision D5).
- Unchanged: storage keys `auditus.speech-pause-ms`, `talk-mode`, `audio-input-device`, `audio-input-label`, `barge-in`.

Guard rewrites: `speech-cards-no-address.guard.spec.ts` (cards moved: delete it and rely on the library's no-address checks, or
re-point it to `../common/.../speech/**/*.html`; recommendation: re-point, it is a privacy guard), `cookie-only-session.guard`
(key list unchanged), `layer-dependencies`, `toast-translated-text`, `write-retry` (library data services are out of scope: note it),
`source-file-size` (Auditus' bar shrinks). Specs of deleted services go; bar/speaker specs are rewritten against the controllers.

Dodi: `MicrophoneInput.md` (talk mode, mark for uncorrected text, barge-in rules), `SpokenReplies.md` (what is read, mute = switch,
barge-in), `ExplainButton.md` if the read-aloud button changes.

Verification: UI specs; a headless browser check with a fake microphone (as the library demo did) on a local Auditus; then the
owner's live test.

### Slice 4: LLM area (API + UI together) **[LLM-final]**

Delete/replace (Auditus API): entities `LlmProviderSetting`, `LlmModelSetting`, `LlmModelSyncLog`, `ConfiguredLlm` and their mapping
(`AuditusDbContext` ~216–245; `llm_usage_day` stays), `LlmSettingsController`, `LlmSettingsErrorTexts`, `ProviderSettingsLockAttribute`/
`Filter`, the LLM handlers, `LlmProviderEndpointRule`, `LlmProviderReadiness`, `ProviderSyncChanges`, catalogue/preset/limit constants,
`LlmSettingsRepository`, `LlmModelSyncLogRepository`, `LlmModelSyncGate`, `LlmProviderFactory`, `LlmModelEndpointClient`,
`ProviderConnectivityProbe`, `ResponseObservingHandler`, `Infrastructure/Services/Assistant/Providers/**`, the provider domain
contracts, `LlmProviderPresetSeeder` → `o.Llm.Enabled = true` in the `AddCogiArtCommon` callback, `ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm)`,
`MapCogiArtCommonLlm` (SecretWrite → `AuditusUnrestrictedFreshSignIn`, Destructive → `AuditusUnrestrictedSession`, Write/Read as
today), library seeder at start.

Options and ports (Auditus):
- `o.Llm.SecretPurpose = DataProtectionSecretProtector.Purpose` (make Auditus' constant public; never a second literal),
  `ProviderSettingsLocked` ← `Auditus:Administration:ProviderSettingsLocked`, `DeepSeekDisableThinking` ← `LLM:DeepSeek:DisableThinking`,
  `AllowKeyOverPlainHttp = false` (Auditus' rule).
- Tasks: declare **only `speech-correction`** at first (recommendation D2). Auditus' speech-correction resolver calls
  `ResolveForTaskAsync("speech-correction")` and wraps the result in the pseudonymisation exactly as `AssistantLlmResolver` does
  (masking decided by the **resolved** model's `LocalCandidateBaseUrl`, never by the default's).
- `ILlmHttpClientCustomizer`: Auditus' `StoredEndpointHandler` logic (private method in `LlmHttpClientSetup`),
  `PrivateNetworkBlockingConnectCallback`, approvals (`ApprovedPrivateDestinations`), operator proxy, and "discovery always blocks
  private addresses" per client name; `IsRefusedDestination` maps Auditus' refusal exception. Auditus' own registrations of `llm`,
  `llm-sync`, `llm-discovery`, `cloud-stt` are deleted in the same commit; `llm-web-search` stays Auditus'.
- `ILlmProviderChangeAudit` → `SignInEventRecorder` (`LlmProviderEndpointChanged`); `ILlmProviderWebSearch` → `ProviderWebSearch` +
  `WebCandidateFilter`; UI `llmWebSearch: ['DeepSeek','Anthropic']` (Auditus' two).
- `ILlmUsageMeter` → `AssistantUsageMeter`. Sync budget semantics differ at the edge (library asks "does the next call fit"; Auditus
  "is it used up"): accept (recommendation of the library plan).
- The four default-model readers (`StartGreetingFirstStepReader`, `ChannelSetupOverviewReader`,
  `ClaimChannelSetupAutoOpenCommandHandler`, `ProviderWebSearch`) and `DistillPipeline`/`AssistantTurnService`/`StartGreetingService`
  move to the library's `ILlmSettingsRepository.FindDefaultModelAsync`/`ILlmProviderFactory.ResolveDefaultAsync`; behaviour unchanged.
- `ISecretProtector`: Auditus keeps its interface and registration for all other secrets (34 files); the library resolves its own
  interface with the same purpose over the same `IDataProtectionProvider`. `AiKeyCommandLine` (`--set-ai-key`) calls
  `LlmProviderService.UpdateAsync`. Cloud speech keeps Auditus' own `ICloudSpeechProviderSource`, now built on the library factory.

UI: `presentation/workplace/ai-settings/{providers-card,models-card,sync-log-card}` + dialogs, `application/ai-settings/ai-settings-page.service`,
error keys, outcome types, `data-llm-settings.service.ts`, `domain/models/llm/*`, the LLM helpers, `icon-star` →
`<kc-llm-settings-section>` with Auditus' general/polling/briefing cards projected (`<ng-content>`), `llmHooks: { afterAiStep:
ChannelSetupGuideService.offerAfterAiStep }`. Shared pieces stay because other features use them: `confirm-dialog`,
`open-guarded-dialog.helper` (wire `KC_DIALOG_OPENER` to it), `password-input`, `TimestampPipe`, `ExplainButtonComponent`;
`provider-address` and `provider-lock-error-key` stay or are imported from the library (they have users outside ai-settings);
`default-model-readiness` + the data service are still used by `note-writing-readiness` → that service reads the library
`LlmSettingsPageService`/data service. Required app keys `LLM_REQUIRED_APP_KEYS` (13) keep Auditus' mail wording.

DB migration `LlmTaskModel`:
- Up: create `llm_task_model` (`task_key text` PK, `model_setting_id uuid` FK → `llm_model_setting.id` ON DELETE CASCADE, index,
  `updated_utc timestamptz`). Nothing else may appear in the migration; any other diff stops the slice.
- Down: drop the table. Rollback with the previous release: the old code ignores the table; test that the previous release starts
  on the migrated schema (prod-dump copy) so `--rollback` works without a restore.
- Data: none. No row is pre-filled (see D3).

Keys decrypt as-is (same purpose, same application name, same key ring). Tests:
- **Cross-decrypt test** (both directions) on a test host configured by `AddAuditusDataProtection` (ephemeral key ring folder):
  Auditus `ISecretProtector.Protect` → library `ISecretProtector.Unprotect` and back; plus a test that fails when
  `o.Llm.SecretPurpose` differs from Auditus' constant.
- **Silent-failure warning:** a wrong purpose does not fail the start; resolve returns null, `hasApiKey` stays true, health stays
  green. Post-deploy verification therefore is a real per-provider model test/sync of each stored provider (not a health check).

Behaviour users notice:
- **New card "Modell pro Aufgabe"** with one row for the dictation correction (label key and wording chosen by Auditus).
- **AI correction of dictation runs only with a model chosen for it** (library `daf4956`): unset, disabled, provider off, key
  missing or undecryptable → no correction (`skipped`); the card offers "Keine Korrektur" and says "Ohne Modell keine Korrektur".
  Until the owner chooses, dictation is not corrected (today: corrected by the default model).
- **Slow-model hint** "langsam (Denkmodell)" on o-series/`*-reasoner`/`*thinking*` models; "schnelles Modell empfohlen" on the
  correction row.
- **Provider error texts are no longer shown raw**: test/sync failures show mapped texts (brief; the library's log rules forbid
  provider text in logs — the UI part is **unverified at `7f498fb`**, re-check at the final LLM commit).
- `docs/api.md:986` ("exactly one model, the default, no fallback") becomes wrong: rewrite (tasks exist; correction never falls back).

Guard rewrites: `ProviderSettingsLockGuardTests` (now: the library endpoint table marks exactly four locked provider routes, plus
Auditus' private-destination writes still carry Auditus' lock attribute), `UnrestrictedRouteGuardTests` (read kinds from endpoint
metadata `KcEndpointKind` of the composed host and assert the policy mapping; allow-list shrinks to Auditus routes), 
`AssistantProviderAccessGuardTests` and `McpMaskingGuardTests` (new type names from the rename table: only Auditus' resolver names
`ILlmProviderFactory`/`*LlmProviderClient`), `LlmStoredEndpointGuardTests` (re-run against the composed host: the four clients
`llm`, `llm-sync`, `llm-discovery`, `cloud-stt` refuse private/loopback/reserved addresses in internet mode unless approved and
respect the proxy), `ProviderLogLeakTests` (keep Auditus' cases against the library clients), `LlmProviderLockApiTests`,
`GuardHandlerSendOverrideGuardTests`, the outbound guard (new suffix + two files). Fakes `FakeLlmProviderFactory`,
`FakeAssistantLlmResolver` follow the new interfaces. The 62–116 LLM test files: those that test moved code are deleted (the library
ports them), those that test Auditus' resolver, pseudonymisation, budget, web search and guard stay.

Dodi: `AiProvidersAndModels.md` (task card, correction only with its own model, slow hint), `SpeechNameListAndCorrection.md`
(correction needs a chosen model), `WhatGoesToTheModel.md` and `Pseudonymisation.md` (correction model is masked when not local, same
rule as before), `ProviderDiscovery.md`, `TokenBudget.md` (sync budget edge), `ApprovedPrivateDestinations.md` (unchanged rule, new place).

### Slice 5: S3 model install service

After PC 2 delivers S3 (R6): delete `SpeechModelInstaller`, `SpeechModelInstallTrigger`, `SpeechModelInstallService`,
`SpeechModelInstallRules`; register the library service with Auditus' extra model (voice `supertonic-3-int8`). Klacks.Stt is shared
per server in the company-server: the library installs only, never uninstalls or changes a default (owner decision 8.1).
Behaviour: none intended. Dodi: `SpeechModels.md` if the install texts change. Verification: fresh install on a clean VM + update of
a server that already has the models (idempotent, no download).

## 6. Rollout, deploy and rollback (every slice)

1. **Before:** pinned library commit reviewed; Auditus tests green (`dotnet test`, `ng test`, lint, build); `has-pending-model-changes`
   gate; restore the latest **production backup** (fetched by `deploy/fetch-backup.ps1`) into a local scratch database and let the new
   build migrate it, to prove the schema step on real data. Stored keys cannot be opened there (the key ring certificate stays on the
   server), so decryption is proven by the cross-decrypt test and, after the deploy, by the per-provider model test.
2. **Rollback proof (slices 1, 2, 4):** start the previous release against the migrated scratch database; it must start and serve
   (old code + unchanged tables + extra `llm_task_model`).
3. **Deploy:** `pwsh deploy/deploy.ps1 -Ref origin/main -HideSetupLink` only after the owner says so (no deploy without
   verification). `auditus-install-release` writes the encrypted pre-deploy dump, switches, health-checks, switches back on failure.
4. **After (on the server, as the owner or with him):** version line in the log; `GET /api/speech/status`, `GET /api/speech/voice`;
   slice 4: per-provider model test of every stored provider (keys decrypt) and `GET api/llm/tasks`; check the log has the duration
   lines and no provider text.
5. **Rollback:** `auditus-install-release --rollback`. Slices 1–3 and 5 need no database step. Slice 4: the old release runs with the
   extra table (proved in step 2); only if that fails, restore the pre-deploy dump (`docs/deployment.md` "Restore", loses data written
   since the deploy) — owner decision at that moment.
6. **Company server:** `auditus-update <version>` per instance after the native server ran one day without findings.
7. **Windows bundle:** next bundle build after slice 0 proves the submodule path; no separate rollout.
8. **Release notes:** a short note per slice (German for the owner, plus what Dodi now says) — see D6 for where.

## 7. What the owner must test live (cannot be proven by tests)

| Slice | Test |
|---|---|
| 0 | One deploy of an unchanged build through the new pipeline; app starts, nothing differs |
| 1 | Theme and language on two browsers/devices, reload, sign-out/in; note language follows the UI language |
| 2 | Real dictation de/en/fr/it with the local model and one cloud model; a name from the name list; cleanup on/off; voice sample of 2 voices; time a slow correction (log line) |
| 3 | Talk mode (space bar), mic choice and mic test, speech pause, barge-in during an answer (and that a sample is not interrupted), speaker buttons on greeting/message/explanation, uncorrected mark, mute |
| 4 | Each stored provider: model test + sync (keys still decrypt), set default, choose a correction model and dictate (text masked for a cloud model: check the pseudonym log/preview), provider lock on the company server, discovery incl. web search, a refused private address in internet mode |
| 5 | Fresh install and update with the shared Klacks.Stt |

## 8. Top risks

1. **Unmasked dictation to a cloud model** if Auditus' correction resolver is registered after `AddCogiArtCommon` or the resolved
   task model bypasses the pseudonymisation. Mitigation: registration before the call, fail-closed port guard on the composed host,
   wire test, review focus (slices 2 and 4).
2. **Keys silently undecryptable** (wrong purpose, second protector, other key ring) — no start failure, health green, all models
   unusable. Mitigation: purpose from Auditus' constant, cross-decrypt test both ways, post-deploy per-provider model test.
3. **Private-destination guard lost** in internet mode because Auditus' and the library's same-named HTTP clients mix or the
   customizer misses a client name. Mitigation: delete Auditus' registrations in the same commit, `LlmStoredEndpointGuardTests`
   against the composed host for all four names, port guard on `ILlmHttpClientCustomizer`.
4. **Release pipeline builds without the library** (bundle without submodule, Dockerfile COPY, stale UI build) or with an unreviewed
   library commit. Mitigation: slice 0 first, gitlink check in `build-release.sh`, `RELEASE` names the common commit.
5. **Silent behaviour loss for live users:** AI correction stops until a model is chosen; shared 3 s budget cuts corrections; two
   in-memory owners of one browser key lose settings; recovery-way double messages. Mitigation: slice 3 switches all speech UI at
   once, R2/R3 before slice 1, Dodi + release note, D3 decided before slice 4.

## 9. Open decisions (each with a recommendation)

| Id | Decision | Recommendation |
|---|---|---|
| D1 | Slice 1 needs R1 (optional speech area in the library), else slices 1 and 2 merge | Ask PC 2 for R1; it also serves the master-agent app. Merge only if R1 is refused |
| D2 | Which LLM tasks Auditus declares | Only `speech-correction` now; `writing`-like tasks (notes, briefing, assistant) later, each with its own masking review |
| D3 | Pre-fill `speech-correction` with today's default model for owners who have AI correction on? | No (the library rule is "only a model the owner picked"); tell users via Dodi, release note and the card text. Alternative if the owner wants no visible loss: a one-time data step, documented as a deviation |
| D4 | Keep Auditus' own `ICloudSpeechProviderSource` after slice 4, or use the library bridge with Auditus' customizer on `cloud-stt` | Keep Auditus' own (explicit, already guarded); revisit after a month |
| D5 | Rename the six speech explanation ids once inside `auditus.expandedExplanations` | Accept the one-time loss (cosmetic); no migration code |
| D6 | Where release notes live (no mechanism today) | `docs/release-notes.md` in Auditus (one dated section per deploy, German owner summary) plus a Dodi knowledge topic "Was ist neu" for user-visible changes |
| D7 | Token/theme partials: Auditus copy or library copy | Keep Auditus' until a diff shows them identical, then switch and re-point the five style guards in one commit |
| D8 | `speech-cards-no-address` guard after the cards move | Re-point it to the library card templates (privacy guard stays in Auditus) |
| D9 | Submodule pin: gitlink only or additional `deploy/common-commit` like `stt-commit` | Gitlink only, checked by `build-release.sh` and written into `RELEASE` |
| D10 | Rollout order across installations | Native server first, company-server instances after one clean day, Windows bundle with the next bundle build |
| D11 | Hand-off says "Auditus is not live"; brief says live | Treat as live (this plan); correct the hand-off text on PC 1 |
