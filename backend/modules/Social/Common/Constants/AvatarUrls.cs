namespace Sellevate.Social.Common.Constants;

/// <summary>Builds the stable public Identity URL used by all Social projections.</summary>
public static class AvatarUrls
{
    public static string For(Guid userId) => $"/avatars/{userId}";
}
