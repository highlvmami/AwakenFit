using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AwakenFit.Infrastructure.Persistence;

/// <summary>
/// One-time move to a new PostgreSQL host. With DbCopy__SourceUrl set, a freshly migrated, still empty database
/// (no users yet) is filled with every table of the source, which must run the same migrations. Rows travel with
/// binary COPY in foreign-key order and identity sequences are moved past the copied ids. Remove the variable
/// afterwards; an already filled database is never touched.
/// </summary>
public static class DatabaseCopier
{
    public static async Task CopyIfRequestedAsync(AppDbContext db, IConfiguration config, ILogger logger, CancellationToken ct)
    {
        var sourceUrl = config["DbCopy:SourceUrl"];
        // "DATABASE_URL" means: copy from the host-linked database while Database__Url points at the new one.
        if (sourceUrl == "DATABASE_URL") sourceUrl = config["DATABASE_URL"];
        if (string.IsNullOrWhiteSpace(sourceUrl) || !db.Database.IsRelational()) return;
        if (await db.Users.AnyAsync(ct))
        {
            logger.LogInformation("DbCopy skipped: the target database already has users");
            return;
        }

        await using var source = new NpgsqlConnection(DependencyInjection.FromDatabaseUrl(sourceUrl));
        await using var target = new NpgsqlConnection(db.Database.GetConnectionString());
        await source.OpenAsync(ct);
        await target.OpenAsync(ct);

        var sourceMigrations = await ScalarListAsync(source, "select \"MigrationId\" from \"__EFMigrationsHistory\" order by 1", ct);
        var targetMigrations = await ScalarListAsync(target, "select \"MigrationId\" from \"__EFMigrationsHistory\" order by 1", ct);
        if (!sourceMigrations.SequenceEqual(targetMigrations))
            throw new InvalidOperationException("DbCopy: source and target are on different migrations");

        var tables = await TablesInDependencyOrderAsync(target, ct);
        await using var tx = await target.BeginTransactionAsync(ct);
        // Rows written by migrations or earlier start-up steps would collide with the copied ones.
        // Append-only tables (audit log) refuse TRUNCATE, so only tables that already hold rows are emptied.
        var filled = new List<string>();
        foreach (var t in tables)
            if ((await ScalarListAsync(target, $"select 'x' from {Quote(t)} limit 1", ct)).Count > 0) filled.Add(t);
        if (filled.Count > 0) await ExecAsync(target, "truncate " + string.Join(", ", filled.Select(Quote)), ct);

        foreach (var table in tables)
        {
            var columns = await ScalarListAsync(target,
                $"select column_name from information_schema.columns where table_schema = 'public' and table_name = '{table.Replace("'", "''")}' and is_generated = 'NEVER' order by ordinal_position", ct);
            var list = string.Join(", ", columns.Select(Quote));
            await using (var reader = await source.BeginRawBinaryCopyAsync($"COPY {Quote(table)} ({list}) TO STDOUT (FORMAT BINARY)", ct))
            await using (var writer = await target.BeginRawBinaryCopyAsync($"COPY {Quote(table)} ({list}) FROM STDIN (FORMAT BINARY)", ct))
            {
                await reader.CopyToAsync(writer, ct);
            }
            logger.LogInformation("DbCopy: {Table} copied", table);
        }

        // Identity / serial columns continue after the copied ids.
        await using (var cmd = new NpgsqlCommand("""
            select c.table_name, c.column_name, pg_get_serial_sequence(quote_ident(c.table_name), c.column_name)
            from information_schema.columns c
            where c.table_schema = 'public' and pg_get_serial_sequence(quote_ident(c.table_name), c.column_name) is not null
            """, target))
        {
            var sequences = new List<(string Table, string Column, string Seq)>();
            await using (var r = await cmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct)) sequences.Add((r.GetString(0), r.GetString(1), r.GetString(2)));
            foreach (var (t, c, s) in sequences)
                await ExecAsync(target, $"select setval('{s}', coalesce((select max({Quote(c)}) from {Quote(t)}), 0) + 1, false)", ct);
        }

        await tx.CommitAsync(ct);
        logger.LogWarning("DbCopy finished: {Count} tables copied. Remove DbCopy__SourceUrl now.", tables.Count);
    }

    private static async Task<List<string>> TablesInDependencyOrderAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var tables = (await ScalarListAsync(conn,
            "select table_name from information_schema.tables where table_schema = 'public' and table_type = 'BASE TABLE' and table_name <> '__EFMigrationsHistory' order by 1", ct)).ToList();
        var deps = tables.ToDictionary(t => t, _ => new HashSet<string>());
        await using (var cmd = new NpgsqlCommand("""
            select child.relname, parent.relname from pg_constraint k
            join pg_class child on child.oid = k.conrelid join pg_class parent on parent.oid = k.confrelid
            join pg_namespace n on n.oid = child.relnamespace
            where k.contype = 'f' and n.nspname = 'public'
            """, conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
            {
                var (child, parent) = (r.GetString(0), r.GetString(1));
                if (child != parent && deps.ContainsKey(child)) deps[child].Add(parent);
            }

        var ordered = new List<string>();
        var done = new HashSet<string>();
        while (ordered.Count < tables.Count)
        {
            var ready = tables.Where(t => !done.Contains(t) && deps[t].All(d => done.Contains(d) || !deps.ContainsKey(d))).ToList();
            if (ready.Count == 0) throw new InvalidOperationException("DbCopy: circular foreign keys");
            foreach (var t in ready) { ordered.Add(t); done.Add(t); }
        }
        return ordered;
    }

    private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

    private static async Task ExecAsync(NpgsqlConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<List<string>> ScalarListAsync(NpgsqlConnection conn, string sql, CancellationToken ct)
    {
        var list = new List<string>();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) list.Add(r.GetString(0));
        return list;
    }
}
