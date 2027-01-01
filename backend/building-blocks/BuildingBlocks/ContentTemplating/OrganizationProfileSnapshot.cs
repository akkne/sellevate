using System.Text.Json;

namespace Sellevate.BuildingBlocks.ContentTemplating;

/// <summary>One objection the customer's reps actually hear, with the answer their РОП wants given.</summary>
public sealed record OrganizationObjectionSnapshot(string Text, string? BestResponse);

/// <summary>
/// Learning and AI parse their own SQL projections with this shared representation so
/// a lesson and a persona prompt resolve the same profile placeholders. The four JSON
/// collections are always present. Scalars may be absent, and <see cref="Empty"/> allows
/// rendering before the organization has filled out its profile.
/// </summary>
public sealed record OrganizationProfileSnapshot(
    string? Product,
    string? Icp,
    string? Tone,
    IReadOnlyList<OrganizationObjectionSnapshot> Objections,
    IReadOnlyList<string> ScriptStages,
    IReadOnlyDictionary<string, string> Glossary,
    IReadOnlyList<string> BannedClaims)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The profile of an organization that has not filled the form in — and also what a caller with
    /// no tenant at all gets. Rendering against it yields the neutral wording the base lesson was
    /// written with (see <see cref="OrganizationPlaceholderRenderer"/>), never a blank.
    /// </summary>
    public static OrganizationProfileSnapshot Empty { get; } = new(
        Product: null,
        Icp: null,
        Tone: null,
        Objections: [],
        ScriptStages: [],
        Glossary: new Dictionary<string, string>(),
        BannedClaims: []);

    /// <summary>
    /// Builds a snapshot from the four jsonb columns as they are stored.
    ///
    /// <para>
    /// Malformed JSON degrades to the empty collection for that one field instead of throwing. The
    /// caller is a learner opening a lesson or a persona answering a message: failing the whole read
    /// because somebody's glossary column got corrupted would take the product down to protect a
    /// substitution, and the neutral fallback is a correct lesson either way.
    /// </para>
    /// </summary>
    public static OrganizationProfileSnapshot FromJson(
        string? product,
        string? icp,
        string? tone,
        string? objectionsJson,
        string? scriptJson,
        string? glossaryJson,
        string? bannedClaimsJson)
        => new(
            product,
            icp,
            tone,
            Deserialize<List<OrganizationObjectionSnapshot>>(objectionsJson) ?? [],
            (Deserialize<List<string>>(scriptJson) ?? []).Where(stage => !string.IsNullOrWhiteSpace(stage)).ToList(),
            Deserialize<Dictionary<string, string>>(glossaryJson) ?? new Dictionary<string, string>(),
            (Deserialize<List<string>>(bannedClaimsJson) ?? []).Where(claim => !string.IsNullOrWhiteSpace(claim)).ToList());

    private static T? Deserialize<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
