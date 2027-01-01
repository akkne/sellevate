using Amazon.S3;
using Amazon.S3.Model;
using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Identity.Infrastructure.Storage.Implementation;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class AvatarStorageTests
{
    [Test]
    public async Task Seed_writes_are_conditional_but_a_user_can_replace_their_own_avatar()
    {
        var client = Substitute.For<IAmazonS3>();
        using var storage = new S3ObjectStorage(client, "avatars");
        using var content = new MemoryStream([1, 2, 3]);

        await storage.CreateAsync("stock.png", content, "image/png");
        await storage.PutAsync("user.png", content, "image/png");

        await client.Received(1).PutObjectAsync(Arg.Is<PutObjectRequest>(request =>
            request.BucketName == "avatars" && request.Key == "stock.png" && request.IfNoneMatch == "*"),
            Arg.Any<CancellationToken>());
        await client.Received(1).PutObjectAsync(Arg.Is<PutObjectRequest>(request =>
            request.BucketName == "avatars" && request.Key == "user.png" && request.IfNoneMatch == null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_empty_object_is_not_treated_as_ready_or_safe_to_overwrite()
    {
        var client = Substitute.For<IAmazonS3>();
        client.GetObjectMetadataAsync("avatars", "stock.png", Arg.Any<CancellationToken>())
            .Returns(new GetObjectMetadataResponse { ContentLength = 0 });
        using var storage = new S3ObjectStorage(client, "avatars");

        await FluentActions.Awaiting(() => storage.ExistsAsync("stock.png"))
            .Should().ThrowAsync<InvalidDataException>().WithMessage("*stock.png*");
    }
}
