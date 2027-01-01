using FluentAssertions;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Tests;

/// <summary>Handlers must bind the envelope organization or explicitly allow a platform event.</summary>
[TestFixture]
public sealed class LocalEventHandlerTenancyTests
{
    private sealed record SamplePayload(Guid UserId);

    [Test]
    public void ApplyTenantContext_SetsOrganization_WhenEnvelopeCarriesOne()
    {
        var organizationId = Guid.NewGuid();
        var envelope = EventEnvelope.Create(
            Topics.ExerciseCompleted, new SamplePayload(Guid.NewGuid()), organizationId: organizationId);
        var tenantContext = new TenantContext();

        LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: true, consumerName: "TestConsumer");

        tenantContext.OrganizationId.Should().Be(organizationId);
        tenantContext.IsSystem.Should().BeFalse();
    }

    [Test]
    public void ApplyTenantContext_Throws_WhenOrganizationIsMissingAndRequired()
    {
        var envelope = EventEnvelope.Create(Topics.ExerciseCompleted, new SamplePayload(Guid.NewGuid()));
        var tenantContext = new TenantContext();

        var act = () => LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: true, consumerName: "TestConsumer");

        act.Should().Throw<InvalidOperationException>().WithMessage("*TestConsumer*");
        tenantContext.OrganizationId.Should().BeNull();
        tenantContext.IsSystem.Should().BeFalse();
    }

    [Test]
    public void ApplyTenantContext_EntersSystemMode_WhenOrganizationIsMissingButNotRequired()
    {
        var envelope = EventEnvelope.Create(Topics.UserRegistered, new SamplePayload(Guid.NewGuid()));
        var tenantContext = new TenantContext();

        LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: false, consumerName: "UserReplicaConsumer");

        tenantContext.IsSystem.Should().BeTrue();
        tenantContext.OrganizationId.Should().BeNull();
    }

    [Test]
    public void ApplyTenantContext_IsIdempotent_AcrossRetriesWithTheSameOrganization()
    {
        var organizationId = Guid.NewGuid();
        var envelope = EventEnvelope.Create(
            Topics.ExerciseCompleted, new SamplePayload(Guid.NewGuid()), organizationId: organizationId);
        var tenantContext = new TenantContext();

        LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: true, consumerName: "TestConsumer");
        var act = () => LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: true, consumerName: "TestConsumer");

        act.Should().NotThrow();
        tenantContext.OrganizationId.Should().Be(organizationId);
    }

    [Test]
    public void ApplyTenantContext_IsIdempotent_AcrossRetriesInSystemMode()
    {
        var envelope = EventEnvelope.Create(Topics.UserRegistered, new SamplePayload(Guid.NewGuid()));
        var tenantContext = new TenantContext();

        LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: false, consumerName: "UserReplicaConsumer");
        var act = () => LocalEventHandler.ApplyTenantContext(
            tenantContext, envelope, requiresOrganization: false, consumerName: "UserReplicaConsumer");

        act.Should().NotThrow();
        tenantContext.IsSystem.Should().BeTrue();
    }
}
