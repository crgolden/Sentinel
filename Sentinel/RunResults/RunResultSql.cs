namespace Sentinel.RunResults;

internal static class RunResultSql
{
    internal const string Unlist = "UPDATE run_results SET is_listed = false, is_current = false WHERE machine_id = $1 AND is_listed";

    internal const string Upsert = """
        INSERT INTO run_results
            (machine_id, repository, checkout, session_id, started_at, completed_at, verdict, is_current, outdated_by, steps, is_listed)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, true)
        ON CONFLICT (machine_id, checkout, started_at) DO UPDATE SET
            repository = EXCLUDED.repository, session_id = EXCLUDED.session_id, completed_at = EXCLUDED.completed_at,
            verdict = EXCLUDED.verdict, is_current = EXCLUDED.is_current, outdated_by = EXCLUDED.outdated_by,
            steps = EXCLUDED.steps, is_listed = true
        """;

    internal const string Latest = """
        SELECT machine_id, repository, checkout, session_id, started_at, completed_at, verdict, is_current, outdated_by, steps
        FROM run_results WHERE is_listed ORDER BY repository, machine_id, checkout
        """;

    internal const string History = """
        SELECT machine_id, repository, checkout, session_id, started_at, completed_at, verdict, is_current, outdated_by, steps
        FROM run_results WHERE repository = $1 ORDER BY started_at DESC, machine_id, checkout LIMIT 50
        """;
}
