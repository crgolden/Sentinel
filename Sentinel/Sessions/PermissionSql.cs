namespace Sentinel.Sessions;

internal static class PermissionSql
{
    internal const string Upsert = """
        INSERT INTO session_permissions (session_id, id, tool, detail, requested_at, closed_at, written_by) VALUES ($1, $2, $3, $4, $5, $6, $7)
        ON CONFLICT (session_id, id) DO UPDATE SET closed_at = COALESCE(session_permissions.closed_at, EXCLUDED.closed_at), written_by = EXCLUDED.written_by
        """;

    internal const string Decide = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        UPDATE session_permissions SET decision = $3, decided_at = $4, decided_by = $5, signed = $6, signature = $7, revision = next.revision
        FROM next
        WHERE session_id = $1 AND id = $2 AND decided_at IS NULL AND closed_at IS NULL AND tool = $8 AND detail = $9
        """;

    internal const string DecidedSince = """
        SELECT p.session_id, p.id, p.tool, p.detail, p.requested_at, p.closed_at, p.decision, p.decided_at, p.signed, p.signature
        FROM session_permissions p JOIN agent_sessions s ON s.id = p.session_id
        WHERE s.machine_id = $1 AND p.revision > $2 ORDER BY p.revision
        """;

    internal const string OfSession = """
        SELECT session_id, id, tool, detail, requested_at, closed_at, decision, decided_at, signed, signature
        FROM session_permissions WHERE session_id = $1 ORDER BY requested_at DESC, id
        """;
}
