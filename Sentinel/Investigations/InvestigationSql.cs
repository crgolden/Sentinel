namespace Sentinel.Investigations;

internal static class InvestigationSql
{
    internal const string Upsert = """
        INSERT INTO investigations
            (machine_id, id, summary, status, application, cause, closed_reason, opened_at, changed_at, runs, draft)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)
        ON CONFLICT (machine_id, id) DO UPDATE SET
            summary = EXCLUDED.summary, status = EXCLUDED.status, application = EXCLUDED.application,
            cause = EXCLUDED.cause, closed_reason = EXCLUDED.closed_reason, opened_at = EXCLUDED.opened_at,
            changed_at = EXCLUDED.changed_at, runs = EXCLUDED.runs, draft = EXCLUDED.draft
        """;

    internal const string List = """
        SELECT machine_id, id, summary, status, application, cause, closed_reason, opened_at, changed_at, runs, draft
        FROM investigations ORDER BY status IN ('Validated', 'Closed'), changed_at DESC, machine_id, id LIMIT 200
        """;

    internal const string Find = """
        SELECT machine_id, id, summary, status, application, cause, closed_reason, opened_at, changed_at, runs, draft
        FROM investigations WHERE machine_id = $1 AND id = $2
        """;
}
