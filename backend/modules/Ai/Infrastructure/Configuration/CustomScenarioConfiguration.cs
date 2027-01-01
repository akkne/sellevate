namespace Sellevate.Ai.Infrastructure.Configuration;

public sealed class CustomScenarioConfiguration
{
    public const string SectionName = "CustomScenario";

    public Guid? AnyTopicUserId { get; init; }
}
