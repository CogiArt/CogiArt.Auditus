// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// LLM settings: providers with their key (create, change, delete), models, and the default model. Keys are accepted and never
/// returned. A provider body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read. A refusal the
/// handler decides (endpoint not allowed, name empty after cleaning) is a 400 with the problem-details key of the field. Adding and
/// changing a provider need a fresh sign-in (its endpoint decides where the messages go); a new endpoint is a security alert. Deleting a
/// provider and choosing the default model need a fresh sign-in too. The model
/// update runs for every enabled provider or, on the provider route, for that one provider only (the UI calls it right after a key was
/// saved); both answer 409 while another update runs. While the IT lock is on (<see cref="ProviderSettingsLockAttribute"/>), creating,
/// changing, deleting and discovering providers answer 403; reading, the model update and the model choice stay open.
/// The routes under <c>shared</c> concern the AI providers of the other app this one is linked to: the status is stored state, looking at
/// the offer asks that app and stores nothing, taking a model over and going back need a fresh sign-in and are answered to this app's
/// own page only; while the IT lock is on nothing is taken over.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/llm")]
public sealed class LlmSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet("providers")]
    public Task<List<LlmProviderSummary>> ListProviders(CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmProvidersQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HouseProof]
    [HttpPost("providers")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> CreateProvider([FromBody] LlmProviderCreateInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateLlmProviderCommand(input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id), cancellationToken);
        return result switch
        {
            CreateLlmProviderResult.Created => NoContent(),
            CreateLlmProviderResult.DuplicateProviderId => Conflict(),
            CreateLlmProviderResult.InvalidProviderName => Refused(nameof(LlmProviderCreateInput.ProviderName), LlmSettingsErrorTexts.NameEmptyAfterCleaning),
            _ => Refused(nameof(LlmProviderCreateInput.BaseUrl), LlmSettingsErrorTexts.EndpointNotAllowed),
        };
    }

    [ProviderSettingsLock]
    [RefusedToEmergencyLink]
    [HttpPost("providers/discover")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> DiscoverProviders([FromBody] DiscoverLlmProvidersInput? input, CancellationToken cancellationToken)
    {
        var discovery = await mediator.Send(new DiscoverLlmProvidersQuery(input?.WebSearch ?? false), cancellationToken);
        return discovery is null ? Conflict() : Ok(discovery);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HouseProof]
    [HttpPut("providers/{providerId}")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> UpdateProvider(
        string providerId, [FromBody] LlmProviderUpdateInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new UpdateLlmProviderCommand(providerId, input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return result switch
        {
            UpdateLlmProviderResult.Updated => NoContent(),
            UpdateLlmProviderResult.UnknownProvider => NotFound(),
            UpdateLlmProviderResult.InvalidProviderName => Refused(nameof(LlmProviderUpdateInput.ProviderName), LlmSettingsErrorTexts.NameEmptyAfterCleaning),
            _ => Refused(nameof(LlmProviderUpdateInput.BaseUrl), LlmSettingsErrorTexts.EndpointNotAllowed),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpDelete("providers/{providerId}")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> DeleteProvider(string providerId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteLlmProviderCommand(providerId), cancellationToken);
        return result switch
        {
            DeleteLlmProviderResult.Deleted => NoContent(),
            DeleteLlmProviderResult.UnknownProvider => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpGet("administration")]
    public Task<LlmAdministrationSummary> GetAdministration(CancellationToken cancellationToken) =>
        mediator.Send(new GetLlmAdministrationQuery(), cancellationToken);

    [HttpGet("models")]
    public Task<List<LlmModelSummary>> ListModels(CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmModelsQuery(), cancellationToken);

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HouseProof]
    [RefusedToEmergencyLink]
    [HttpPost("models")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> AddModel([FromBody] LlmModelInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddLlmModelCommand(input), cancellationToken);
        return result switch
        {
            AddLlmModelResult.Added => NoContent(),
            AddLlmModelResult.UnknownProvider => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpPost("models/sync")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RefusedToEmergencyLink]
    public async Task<IActionResult> SyncModels(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SyncLlmModelsCommand(), cancellationToken);
        return result is null ? Conflict() : Ok(result);
    }

    [HttpPost("providers/{providerId}/models/sync")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RefusedToEmergencyLink]
    public async Task<IActionResult> SyncProviderModels(string providerId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SyncLlmModelsCommand(providerId), cancellationToken);
        return result is null ? Conflict() : Ok(result);
    }

    [HttpGet("models/sync-log")]
    public Task<List<LlmModelSyncLogEntry>> ListModelSyncLog(
        [FromQuery] LlmModelSyncLogQueryInput query, CancellationToken cancellationToken) =>
        mediator.Send(new ListLlmModelSyncLogQuery(query.Limit), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [ModelSwitchOnFreshSignIn]
    [HttpPut("models/{modelId}/enabled")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> SetModelEnabled(string modelId, [FromBody] LlmModelEnabledInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetLlmModelEnabledCommand(modelId, input.IsEnabled!.Value), cancellationToken);
        return result switch
        {
            SetLlmModelEnabledResult.Done => NoContent(),
            SetLlmModelEnabledResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("models/{modelId}")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> DeleteModel(string modelId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteLlmModelCommand(modelId), cancellationToken);
        return result switch
        {
            DeleteLlmModelResult.Deleted => NoContent(),
            DeleteLlmModelResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut("models/{modelId}/default")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> SetDefaultModel(string modelId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetDefaultLlmModelCommand(modelId), cancellationToken);
        return result switch
        {
            SetDefaultLlmModelResult.Done => NoContent(),
            SetDefaultLlmModelResult.UnknownModel => NotFound(),
            _ => Conflict(),
        };
    }

    [HttpGet("shared")]
    public Task<SharedAiStatus> GetSharedAi(CancellationToken cancellationToken) =>
        mediator.Send(new GetSharedAiStatusQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RefusedToEmergencyLink]
    [HttpPost("shared/offer")]
    [KcWrite(KcWriteKind.Ordinary)]
    public Task<SharedAiOffer> ViewSharedAiOffer(CancellationToken cancellationToken) =>
        mediator.Send(new ViewSharedAiOfferQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HouseProof]
    [HttpPut("shared/choice")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> UseSharedAi([FromBody] SharedAiUseInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new UseSharedAiCommand(input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id), cancellationToken);
        return result switch
        {
            UseSharedAiResult.Done => NoContent(),
            UseSharedAiResult.NotAvailable => Conflict(),
            UseSharedAiResult.OfferChanged => Conflict(),
            _ => Refused(nameof(SharedAiUseInput.Address), LlmSettingsErrorTexts.EndpointNotAllowed),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("shared/choice")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> UseOwnAi(CancellationToken cancellationToken)
    {
        var removed = await mediator.Send(
            new UseOwnAiCommand(SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id), cancellationToken);
        return removed ? NoContent() : NotFound();
    }

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
