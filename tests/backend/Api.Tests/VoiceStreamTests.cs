using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Features.Voice.Models;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.Learning.Features.Exercises.Services.Abstract;
using ExerciseChunk = Sellevate.Learning.Features.Exercises.Models.VoiceStreamChunk;

namespace Sellevate.Api.Tests;

/// <summary>The browser's two voice players expect the same binary format, including an early text frame.</summary>
[TestFixture]
public sealed class VoiceStreamTests
{
    [TestCase("dialog")]
    [TestCase("exercise")]
    public async Task First_frame_is_flushed_while_audio_is_still_being_generated(string source)
    {
        var user = Guid.NewGuid();
        var session = Guid.NewGuid();
        var connection = Guid.NewGuid();
        var audioReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var usage = Substitute.For<IVoiceUsageService>();

        await using var factory = new ApiFactory(services =>
        {
            var allowances = Substitute.For<ICallAllowanceService>();
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            allowances.ReadAsync(user, Arg.Any<CancellationToken>()).Returns(new CallAllowance(
                user.ToString(), Session: session.ToString(), Connection: connection.ToString(), Since: now, Until: now + 60_000));
            var speech = Substitute.For<ITtsRouter>();
            speech.IsConfigured.Returns(true);
            usage.ReserveSecondsAsync(user, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(30);

            var dialog = Substitute.For<IVoiceDialogService>();
            dialog.StreamVoiceMessageAsync(session.ToString(), user, "Вопрос", Arg.Any<CancellationToken>())
                .Returns(call => StreamAsync(
                    (text, audio, final) => new VoiceStreamChunk(text, audio, final, final),
                    audioReady.Task, call.Arg<CancellationToken>()));
            var exercises = Substitute.For<IExerciseService>();
            exercises.StreamExerciseVoiceAsync(user, session, "Вопрос", Arg.Any<CancellationToken>())
                .Returns(call => StreamAsync(
                    (text, audio, final) => new ExerciseChunk(text, audio, final, final),
                    audioReady.Task, call.Arg<CancellationToken>()));
            var access = Substitute.For<ILearningAi>();
            access.ReadExerciseCallAsync(session, connection, Arg.Any<CancellationToken>())
                .Returns(new ExerciseCallAllowance(60_000, true));

            services.AddSingleton(allowances);
            services.AddSingleton(usage);
            services.AddSingleton(speech);
            services.AddSingleton(dialog);
            services.AddSingleton(exercises);
            services.AddSingleton(access);
        });

        using var client = factory.CreateClient();
        var dialogRequest = source == "dialog";
        var path = dialogRequest ? $"/dialog/sessions/{session}/voice/stream" : $"/exercises/{session}/voice/stream";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = dialogRequest
                ? JsonContent.Create(new { transcript = "Вопрос", connection })
                : JsonContent.Create(new { message = "Вопрос", connection }),
        };
        request.Headers.Authorization = ApiFactory.Bearer(user, Guid.NewGuid());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.GetValues("X-Accel-Buffering").Should().Equal("no");
            response.Headers.CacheControl!.NoCache.Should().BeTrue();
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/octet-stream");

            await using var body = await response.Content.ReadAsStreamAsync(timeout.Token);
            var first = new byte[16];
            await body.ReadExactlyAsync(first, timeout.Token);
            // Big-endian flags, length of UTF-8 "Да", text, length of audio.
            first.Should().Equal(0, 0, 0, 0, 0, 0, 0, 4, 0xd0, 0x94, 0xd0, 0xb0, 0, 0, 0, 0);
            audioReady.SetResult();

            using var rest = new MemoryStream();
            await body.CopyToAsync(rest, timeout.Token);
            rest.ToArray().Should().Equal(
                0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0x12, 0x34,
                0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0);
            if (dialogRequest)
            {
                await usage.Received(1).RefundReservationAsync(
                    session.ToString(), user, 30, Arg.Any<int>(), CancellationToken.None);
            }
        }
        finally
        {
            audioReady.TrySetResult();
        }
    }

    private static async IAsyncEnumerable<T> StreamAsync<T>(
        Func<string, byte[], bool, T> chunk,
        Task release,
        [EnumeratorCancellation] CancellationToken token)
    {
        yield return chunk("Да", [], false);
        await release.WaitAsync(token);
        yield return chunk("", [0x12, 0x34], false);
        yield return chunk("", [], true);
    }
}
