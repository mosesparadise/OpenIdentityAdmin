namespace IdentityPlatform.Core.Features.ConfigurationHealth;

/// <summary>One canonical application and its exact observed schedule revision. An empty revision represents no job.</summary>
internal sealed record EvaluationRequest(string ApplicationId, Guid Revision);
