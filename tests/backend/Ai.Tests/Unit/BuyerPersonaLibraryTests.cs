using System.Text.Json;
using FluentAssertions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Tests.Research;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class BuyerPersonaLibraryTests
{
    private const string CaseId = "crm-archive";
    private const string CardId = "whole-bill";

    [Test]
    public async Task PublicCatalogContainsOnlyAuthoredDescriptionsAndTwoExamplesForEveryCharacter()
    {
        await using var probe = new BuyerProbe();
        (await probe.Service.GetBuyerLibraryAsync()).Should().BeNull();
        await probe.SeedLibraryAsync();
        var library = (await probe.Service.GetBuyerLibraryAsync())!;
        var personas = library.Personas;
        personas.Select(item => item.Id).Should().Equal(BuyerPersonas.All.Select(item => item.Id));
        personas.Select(item => item.Description).Should().HaveCount(50).And.OnlyHaveUniqueItems();
        personas.SelectMany(item => item.Examples).Should().HaveCount(100).And.OnlyHaveUniqueItems();
        personas.GroupBy(item => item.Focus).Should().HaveCount(10).And.OnlyContain(group => group.Count() == 5);
        personas.SelectMany(item => item.ScenarioIds).Should().BeEquivalentTo(library.Scenarios.Select(item => item.Id));
        var wire = JsonSerializer.SerializeToElement(library, BuyerProbe.Json);
        wire.EnumerateObject().Select(field => field.Name)
            .Should().BeEquivalentTo("bundleId", "modeId", "voiceEnabled", "scenarios", "personas");
        foreach (var card in personas)
        {
            var profile = BuyerCatalog.FindPersona(card.Id);
            card.Title.Should().Be(profile.Title);
            card.Examples.Should().HaveCount(2).And.OnlyContain(line => !string.IsNullOrWhiteSpace(line));
            card.ScenarioIds.Should().HaveCount(2);
            foreach (var id in card.ScenarioIds)
            {
                BuyerCatalog.GetPersona(BuyerCatalog.Find(id)).Should().Be(profile);
            }

            var data = JsonSerializer.SerializeToElement(card, BuyerProbe.Json);
            data.EnumerateObject().Select(field => field.Name)
                .Should().BeEquivalentTo("id", "title", "focus", "description", "examples", "scenarioIds");
            data.GetRawText().Should().NotContain(profile.TurningPoint).And.NotContain(profile.Temperament)
                .And.NotContain(profile.Speech).And.NotContain(profile.Motivation);
        }

        probe.Transport.Calls.Should().Be(0);
        await probe.Sessions.DidNotReceiveWithAnyArgs().InsertAsync(default!, default);
    }

    [TestCase("novice", BuyerLevel.Novice)]
    [TestCase("standard", BuyerLevel.Standard)]
    [TestCase("advanced", BuyerLevel.Advanced)]
    [TestCase("expert", BuyerLevel.Expert)]
    [TestCase("professional", BuyerLevel.Professional)]
    public void EveryPairKeepsTheChosenPersonaLevelAndCaseFacts(string level, BuyerLevel expected)
    {
        var mode = new DialogMode();
        foreach (var scenario in BuyerScenarios.All)
        {
            foreach (var card in BuyerCatalog.PublicPersonas)
            {
                var choice = new CustomScenarioContext { ScenarioId = scenario.Id, PersonaId = card.Id, Difficulty = level };
                var profile = BuyerProfile.Create(mode, null, choice, null, scenario);
                Assert.That(profile.Persona.Id, Is.EqualTo(card.Id));
                Assert.That(profile.Level, Is.EqualTo(expected));
                Assert.That(profile.Scenario, Is.SameAs(scenario));
                Assert.That(profile.LimitRubles, Is.EqualTo(scenario.BudgetRubles));
                var state = BuyerState.Start(profile);
                Assert.That(state.BudgetRubles, Is.InRange(1, scenario.BudgetRubles));
                Assert.That(state.Disclosed, Is.EqualTo(BuyerDisclosure.None));
                Assert.That(state.Urgency, Is.EqualTo(scenario.Urgency));
                Assert.That(state.Loyalty, Is.EqualTo(scenario.Loyalty));
            }
        }
    }

    [Test]
    public async Task ChosenPersonaSurvivesPersistenceAndPowersTheSameChatAndSpeechPrompts()
    {
        await using var probe = new BuyerProbe();
        var offer = BuyerCatalog.Find(CaseId);
        BuyerCatalog.GetPersona(offer).Id.Should().NotBe(CardId);
        await probe.StartWithAsync(new CustomScenarioContext { ScenarioId = CaseId, PersonaId = CardId, Difficulty = "advanced" });
        var snapshot = BsonSerializer.Deserialize<DialogSession>(probe.Session.ToBson());
        var profile = snapshot.BuyerProfile!;
        profile.Persona.Id.Should().Be(CardId);
        profile.Level.Should().Be(BuyerLevel.Advanced);
        snapshot.PartnerVoice.Should().Be(offer.Voice);
        var dto = DialogSessionDto.FromEntity(snapshot);
        dto.Persona.Should().Be(new BuyerPersonaSelectionDto(CardId, profile.Persona.Title));
        dto.Scenario!.Id.Should().Be(CaseId);
        var wire = JsonSerializer.SerializeToElement(dto, BuyerProbe.Json);
        wire.GetProperty("persona").EnumerateObject().Select(field => field.Name).Should().BeEquivalentTo("id", "title");
        wire.GetRawText().Should().NotContain(offer.HiddenNeed).And.NotContain(offer.BadExperience)
            .And.NotContain("priceSensitivity").And.NotContain("buyerProfile").And.NotContain("buyerState");
        probe.Transport.Calls.Should().Be(0);
        const string line = "Ирина, добрый день. Расскажу о переносе.";
        await probe.SayAsync(line);
        var prompt = probe.Transport.SystemPrompt;
        prompt.Should().Contain(profile.Persona.Speech).And.Contain(offer.Brief);
        foreach (var example in BuyerCatalog.PublicPersonas.Single(item => item.Id == CardId).Examples)
        {
            prompt.Should().NotContain(example);
        }

        probe.Session.Messages.Clear();
        await probe.SpeakAsync(line);
        probe.Transport.SystemPrompt.Should().Be(prompt);
    }

    [TestCase(null, CardId, "")]
    [TestCase(null, CardId, "Свой текст")]
    [TestCase(CaseId, CardId, "Свой текст")]
    [TestCase(CaseId, "OTHER", "")]
    [TestCase(CaseId, "", "")]
    [TestCase(CaseId, "whole-bill ", "")]
    public async Task RejectsInvalidChoicesBeforeValidationAndWrites(string? scenario, string persona, string brief)
    {
        await using var probe = new BuyerProbe();
        var start = () => probe.StartWithAsync(new CustomScenarioContext { ScenarioId = scenario, PersonaId = persona, Scenario = brief });
        await start.Should().ThrowAsync<InvalidOperationException>();
        await probe.Validation.DidNotReceiveWithAnyArgs().ValidateAsync(default, "", default);
        await probe.Sessions.DidNotReceiveWithAnyArgs().InsertAsync(default!, default);
        probe.Transport.Calls.Should().Be(0);
    }

    [Test]
    public async Task ServerAssignmentOverridesPersonalChoiceAndDoesNotAdvertiseTheIgnoredProfile()
    {
        await using var probe = new BuyerProbe();
        probe.Assignments.GetPracticeContextAsync(BuyerProbe.UserId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AssignmentPracticeContext { PersonaName = "Ирина", PersonaPersonality = "Требует отчёт о проверке", PersonaDifficulty = "Hard" });
        await probe.StartWithAsync(new CustomScenarioContext { ScenarioId = CaseId, PersonaId = CardId, Difficulty = "novice" });
        probe.Session.BuyerProfile!.Level.Should().Be(BuyerLevel.Expert);
        probe.Session.BuyerProfile.Persona.Id.Should().NotBe(CardId);
        DialogSessionDto.FromEntity(probe.Session).Persona.Should().BeNull();
        await probe.SayAsync("Здравствуйте.");
        probe.Transport.SystemPrompt.Should().Contain("Требует отчёт о проверке")
            .And.NotContain(BuyerCatalog.FindPersona(CardId).Speech);
    }

    [Test]
    public async Task ExistingStartsKeepTheirPairingAndDoNotPublishFreeTextPersonas()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync(CaseId);
        DialogSessionDto.FromEntity(probe.Session).Persona!.Id.Should().Be(BuyerCatalog.GetPersona(BuyerCatalog.Find(CaseId)).Id);
        await using var custom = new BuyerProbe();
        await custom.StartAsync();
        DialogSessionDto.FromEntity(custom.Session).Persona.Should().BeNull();
    }
}
