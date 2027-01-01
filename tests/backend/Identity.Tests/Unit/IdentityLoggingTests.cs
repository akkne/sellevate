using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Identity.Features.Admin;
using Sellevate.Identity.Features.Admin.Models;
using Sellevate.Identity.Features.Auth.Exceptions;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Auth.Services.Abstract;
using Sellevate.Identity.Features.Auth.Services.Implementation;
using Sellevate.Identity.Features.Avatars.Services.Abstract;
using Sellevate.Identity.Infrastructure.Configuration;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class IdentityLoggingTests
{
    [Test]
    public async Task Login_and_registration_log_progress_without_addresses_codes_or_tokens()
    {
        const string address = "private-user@example.test";
        const string password = "PrivatePassword123!";
        const string googleToken = "private-google-token";
        var log = new RecordingLog();
        var emailSender = new RecordingEmailSender();
        var verification = Options.Create(new EmailVerificationConfiguration { Enabled = true });
        var google = Substitute.For<IGoogleTokenValidator>();
        google.ValidateAsync(googleToken, Arg.Any<CancellationToken>())
            .Returns(new GoogleUserPayload("google-user", address, "User", true));

        await using var database = InMemoryDbContextFactory.Create();
        var service = new AuthenticationService(
            database,
            new EmailVerificationService(database, emailSender, verification, log.For<EmailVerificationService>()),
            google,
            new OrganizationAuthConfigurationResolver(database, log.For<OrganizationAuthConfigurationResolver>()),
            [new PasswordAuthProvider(database, log.For<PasswordAuthProvider>())],
            new RecordingUserEventPublisher(),
            Options.Create(new JwtConfiguration
            {
                Key = JwtTestHelper.JwtKey,
                Issuer = JwtTestHelper.JwtIssuer,
                Audience = JwtTestHelper.JwtAudience
            }),
            verification,
            log.For<AuthenticationService>());

        await service.RegisterWithEmailAsync(address, password, address);
        var user = await database.Users.SingleAsync();
        var message = emailSender.SentMessages.Single();
        message.RecipientEmail.Should().Be(address);
        var code = TestCodeExtractor.ExtractSixDigitCode(message.TextBody);
        await FluentActions.Awaiting(() => service.RegisterWithEmailAsync(address, password, address))
            .Should().ThrowAsync<EmailAlreadyRegisteredException>();
        await FluentActions.Awaiting(() => service.ResendVerificationCodeAsync(address))
            .Should().ThrowAsync<EmailVerificationCooldownException>();
        await FluentActions.Awaiting(() => service.VerifyEmailAsync(address, "wrong-code"))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await service.VerifyEmailAsync(address, code);
        await FluentActions.Awaiting(() => service.LoginWithEmailAsync(address, "wrong-password"))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        var tokens = await service.LoginWithEmailAsync(address, password);
        await service.LoginWithGoogleAsync(googleToken);

        log.Exceptions.Should().BeEmpty();
        log.Text.Should().Contain("User registered").And.Contain("Login successful")
            .And.Contain($"UserId={user.Id}").And.Contain("AttemptCount=1").And.Contain("RetryAfterSeconds=");
        log.Text.Should().NotContain(address).And.NotContain(password).And.NotContain(googleToken)
            .And.NotContain("wrong-code").And.NotContain("wrong-password").And.NotMatchRegex($@"\b{code}\b")
            .And.NotContain(tokens.AccessToken).And.NotContain(tokens.RefreshToken);
    }

    [Test]
    public async Task Admin_audit_uses_ids_and_roles_without_recipient_or_display_names()
    {
        var log = new RecordingLog();
        var actorId = Guid.NewGuid();
        await using var database = InMemoryDbContextFactory.Create();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "person@example.test",
            DisplayName = "old-name@example.test",
            Role = UserRole.User
        };
        database.Users.Add(user);
        await database.SaveChangesAsync();
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId.ToString())]));
        var controller = new AdminUsersController(database, Substitute.For<IAvatarService>(), log.For<AdminUsersController>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = actor } }
        };

        await controller.UpdateUser(user.Id, new UpdateUserRequestDto("new-name@example.test"), default);
        await controller.ChangeRole(user.Id, new ChangeUserRoleRequestDto("Admin"), default);

        user.DisplayName.Should().Be("new-name@example.test");
        user.Role.Should().Be(UserRole.Admin);
        log.Text.Should().Contain($"ActorId={actorId}").And.Contain($"TargetUserId={user.Id}")
            .And.Contain("NewRole=Admin").And.NotContain("@example.test");
    }
}
