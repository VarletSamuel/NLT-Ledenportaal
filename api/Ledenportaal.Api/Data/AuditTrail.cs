using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Ledenportaal.Api.Data;

public static class AuditActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Delete = "delete";
    public const string Login = "login";
    public const string LoginFailed = "login_failed";
    public const string LoginLocked = "login_locked";
    public const string PasswordChanged = "password_changed";
    public const string PasswordReset = "password_reset";
    public const string TwoFactorEnabled = "two_factor_enabled";
    public const string TwoFactorReset = "two_factor_reset";
    public const string RecoveryCodesReplaced = "recovery_codes_replaced";
    public const string Export = "export";
    public const string Removed = "removed";
}

// Saves an audit line with every change, in the same transaction. That way a change can't be saved without its line.
public partial class AppDb
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Switched off while a member is removed: the log mustn't keep what was just deleted.</summary>
    public bool AuditChanges { get; set; } = true;

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ChangeTracker.DetectChanges();
        var changes = AuditChanges ? ChangeTracker.Entries<IAudited>().Select(Describe).OfType<Change>().ToList() : [];
        if (changes.Count == 0) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        await using var transaction = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Only now do new records have their number.
        foreach (var change in changes)
            Log(change.Action, change.Entity, change.Record.AuditId, change.Record.AuditMemberId, change.Details);
        await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return saved;
    }

    /// <summary>Adds a line to the audit log. It is saved with the next SaveChanges.</summary>
    public void Log(string action, string entity, int? entityId = null, int? memberId = null, object? details = null, int? userId = null) =>
        AuditLog.Add(new AuditEntry
        {
            UserId = userId ?? currentUser.IdOrNull,
            Action = action,
            Entity = entity,
            EntityId = entityId,
            MemberId = memberId,
            Details = details is null ? null : JsonSerializer.Serialize(details, Json),
        });

    private sealed record Change(string Action, string Entity, IAudited Record, Dictionary<string, object?>? Details);

    private static Change? Describe(EntityEntry<IAudited> entry)
    {
        var entity = entry.Metadata.GetTableName()!;
        var properties = entry.Properties.Where(p => p.Metadata.ClrType != typeof(byte[]) && !p.Metadata.IsPrimaryKey());
        switch (entry.State)
        {
            case EntityState.Added:
                return new(AuditActions.Create, entity, entry.Entity, null);
            case EntityState.Modified:
                var changed = properties
                    .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                    .ToDictionary(p => p.Metadata.GetColumnName(), p => (object?)new[] { p.OriginalValue, p.CurrentValue });
                return changed.Count == 0 ? null : new(AuditActions.Update, entity, entry.Entity, changed);
            case EntityState.Deleted:
                // Keep what was deleted, so a mistake can be corrected.
                var old = properties.Where(p => p.OriginalValue is not null).ToDictionary(p => p.Metadata.GetColumnName(), p => p.OriginalValue);
                return new(AuditActions.Delete, entity, entry.Entity, old);
            default:
                return null;
        }
    }
}
