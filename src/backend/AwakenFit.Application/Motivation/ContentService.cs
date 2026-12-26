using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AwakenFit.Application.Motivation;

public sealed record ContentDto(Guid Id, string Type, string Key, JsonNode Spec, bool IsActive, int SortOrder, DateTimeOffset UpdatedAt);

public sealed record SaveContentRequest(string Key, JsonNode Spec, bool IsActive = true, int SortOrder = 0);

/// <summary>A loaded content row with its typed spec.</summary>
public sealed record Content<T>(Guid Id, string Key, T Spec, int SortOrder);

public interface IContentService
{
    Task<IReadOnlyList<Content<T>>> ActiveAsync<T>(string type, CancellationToken ct = default) where T : class;
    Task<IReadOnlyList<ContentDto>> ListAsync(string type, CancellationToken ct = default);
    Task<ContentDto> CreateAsync(string type, SaveContentRequest request, CancellationToken ct = default);
    Task<ContentDto> UpdateAsync(Guid id, SaveContentRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Admin-managed motivation content (spec §10 "İçerik yönetimi"). Specs are validated through their domain records before
/// saving, so a bad edit never reaches users. Reads are cached briefly.
/// </summary>
public sealed class ContentService(IAppDbContext db, IAuditService audit, IClock clock, IMemoryCache cache) : IContentService
{
    public static readonly JsonSerializerOptions Json = Create();

    private static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }

    public async Task<IReadOnlyList<Content<T>>> ActiveAsync<T>(string type, CancellationToken ct = default) where T : class
    {
        var key = "content:" + type;
        if (cache.TryGetValue(key, out IReadOnlyList<Content<T>>? cached) && cached is not null) return cached;
        var rows = await db.ContentDefinitions.AsNoTracking().Where(c => c.Type == type && c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Key).ToListAsync(ct);
        var list = new List<Content<T>>();
        foreach (var r in rows)
        {
            try
            {
                if (JsonSerializer.Deserialize<T>(r.Json, Json) is { } spec) list.Add(new Content<T>(r.Id, r.Key, spec, r.SortOrder));
            }
            catch (JsonException) { /* a broken row is skipped, never fatal */ }
        }
        cache.Set(key, (IReadOnlyList<Content<T>>)list, TimeSpan.FromSeconds(30));
        return list;
    }

    public async Task<IReadOnlyList<ContentDto>> ListAsync(string type, CancellationToken ct = default)
    {
        type = ContentTypes.Normalize(type);
        var rows = await db.ContentDefinitions.AsNoTracking().Where(c => c.Type == type).OrderBy(c => c.SortOrder).ThenBy(c => c.Key).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ContentDto> CreateAsync(string type, SaveContentRequest request, CancellationToken ct = default)
    {
        type = ContentTypes.Normalize(type);
        var json = Validate(type, request.Spec);
        var row = ContentDefinition.Create(type, request.Key, json, request.IsActive, request.SortOrder, clock.UtcNow);
        if (await db.ContentDefinitions.AnyAsync(c => c.Type == type && c.Key == row.Key, ct))
            throw new ConflictException("KEY_EXISTS", "Key already exists");
        db.ContentDefinitions.Add(row);
        audit.Record(AuditActions.ContentCreated, "Content:" + type, row.Key, null, JsonNode.Parse(json));
        await db.SaveChangesAsync(ct);
        cache.Remove("content:" + type);
        return ToDto(row);
    }

    public async Task<ContentDto> UpdateAsync(Guid id, SaveContentRequest request, CancellationToken ct = default)
    {
        var row = await db.ContentDefinitions.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException();
        var json = Validate(row.Type, request.Spec);
        var before = new { spec = JsonNode.Parse(row.Json), row.IsActive, row.SortOrder };
        row.Update(json, request.IsActive, request.SortOrder, clock.UtcNow);
        audit.Record(AuditActions.ContentUpdated, "Content:" + row.Type, row.Key, before, new { spec = JsonNode.Parse(json), row.IsActive, row.SortOrder });
        await db.SaveChangesAsync(ct);
        cache.Remove("content:" + row.Type);
        return ToDto(row);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.ContentDefinitions.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException();
        db.ContentDefinitions.Remove(row);
        audit.Record(AuditActions.ContentDeleted, "Content:" + row.Type, row.Key, JsonNode.Parse(row.Json), null);
        await db.SaveChangesAsync(ct);
        cache.Remove("content:" + row.Type);
    }

    /// <summary>Parses the spec into its domain record, validates it and returns canonical JSON.</summary>
    public static string Validate(string type, JsonNode? spec)
    {
        if (spec is null) throw new DomainException("Spec is required", "CONTENT_INVALID");
        try
        {
            object parsed = type switch
            {
                ContentTypes.Quest => Parse<QuestSpec>(spec, s => s.Validate()),
                ContentTypes.Achievement => Parse<AchievementSpec>(spec, s => s.Validate()),
                ContentTypes.Chain => Parse<ChainSpec>(spec, s => s.Validate()),
                ContentTypes.Combo => Parse<ComboSpec>(spec, s => s.Validate()),
                ContentTypes.Message => Parse<MessageSpec>(spec, s => s.Validate()),
                ContentTypes.Lock => Parse<LockSpec>(spec, s => s.Validate()),
                ContentTypes.Part => Parse<AwakenFit.Domain.Character.PartSpec>(spec, s => s.Validate()),
                ContentTypes.Item => Parse<AwakenFit.Domain.Economy.ItemSpec>(spec, s => s.Validate()),
                ContentTypes.Set => Parse<AwakenFit.Domain.Economy.SetSpec>(spec, s => s.Validate()),
                ContentTypes.Offer => Parse<AwakenFit.Domain.Economy.OfferSpec>(spec, s => s.Validate()),
                ContentTypes.Monster => Parse<AwakenFit.Domain.Combat.MonsterSpec>(spec, s => s.Validate()),
                ContentTypes.Gate => Parse<AwakenFit.Domain.Combat.GateSpec>(spec, s => s.Validate()),
                ContentTypes.Boss => Parse<AwakenFit.Domain.Combat.BossSpec>(spec, s => s.Validate()),
                ContentTypes.Class => Parse<AwakenFit.Domain.Combat.ClassSpec>(spec, s => s.Validate()),
                ContentTypes.Skill => Parse<AwakenFit.Domain.Combat.SkillSpec>(spec, s => s.Validate()),
                ContentTypes.Title => Parse<AwakenFit.Domain.Combat.TitleSpec>(spec, s => s.Validate()),
                ContentTypes.Event => Parse<AwakenFit.Domain.Combat.EventSpec>(spec, s => s.Validate()),
                _ => throw new DomainException("Unknown content type", "CONTENT_TYPE_UNKNOWN"),
            };
            return JsonSerializer.Serialize(parsed, parsed.GetType(), Json);
        }
        catch (JsonException e)
        {
            throw new DomainException("Spec JSON is invalid: " + e.Message, "CONTENT_INVALID");
        }
    }

    private static T Parse<T>(JsonNode node, Action<T> validate) where T : class
    {
        var spec = node.Deserialize<T>(Json) ?? throw new DomainException("Spec is required", "CONTENT_INVALID");
        validate(spec);
        return spec;
    }

    private static ContentDto ToDto(ContentDefinition c) =>
        new(c.Id, c.Type, c.Key, JsonNode.Parse(c.Json)!, c.IsActive, c.SortOrder, c.UpdatedAt);
}
