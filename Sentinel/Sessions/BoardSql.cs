namespace Sentinel.Sessions;

internal static class BoardSql
{
    internal const string UpsertClaim = """
        INSERT INTO session_claims (session_id, id, repository, paths, claimed_at, released_at, written_by) VALUES ($1, $2, $3, $4, $5, $6, $7)
        ON CONFLICT (session_id, id) DO UPDATE SET
            repository = EXCLUDED.repository, paths = EXCLUDED.paths, released_at = EXCLUDED.released_at, written_by = EXCLUDED.written_by
        """;

    internal const string HandOver = """
        WITH next AS (
            UPDATE operator_changes SET revision = revision + 1
            WHERE NOT EXISTS (SELECT 1 FROM session_handoffs WHERE session_id = $1 AND id = $2)
            RETURNING revision)
        INSERT INTO session_handoffs (session_id, id, to_session_id, summary, detail, handed_at, written_by, revision)
        SELECT $1, $2, $3, $4, $5, $6, $7, next.revision FROM next
        """;

    internal const string TakeHandoff = """
        WITH next AS (
            UPDATE operator_changes SET revision = revision + 1
            WHERE EXISTS (SELECT 1 FROM session_handoffs WHERE session_id = $2 AND id = $3 AND to_session_id = $1 AND taken_at IS NULL)
            RETURNING revision)
        UPDATE session_handoffs SET outcome = $4, taken_at = $5, taken_from = $6, revision = next.revision
        FROM next
        WHERE session_id = $2 AND id = $3 AND to_session_id = $1 AND taken_at IS NULL
        """;

    internal const string UpsertReport = """
        INSERT INTO session_reports (session_id, id, kind, title, summary, produced_at, findings, written_by) VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
        ON CONFLICT (session_id, id) DO UPDATE SET
            kind = EXCLUDED.kind, title = EXCLUDED.title, summary = EXCLUDED.summary, produced_at = EXCLUDED.produced_at,
            findings = EXCLUDED.findings, written_by = EXCLUDED.written_by
        """;

    internal const string SaveReportContent = """
        UPDATE session_reports r SET content = $4
        FROM agent_sessions s
        WHERE s.id = r.session_id AND s.machine_id = $1 AND r.session_id = $2 AND r.id = $3
        """;

    internal const string HandoffsSince = """
        SELECT h.session_id, h.id, h.to_session_id, h.summary, h.detail, h.handed_at, h.outcome, h.taken_at
        FROM session_handoffs h
        WHERE h.revision > $2 AND EXISTS (SELECT 1 FROM agent_sessions s WHERE s.machine_id = $1 AND s.id IN (h.session_id, h.to_session_id))
        ORDER BY h.revision
        """;

    internal const string SessionHandoffs = """
        SELECT session_id, id, to_session_id, summary, detail, handed_at, outcome, taken_at
        FROM session_handoffs WHERE session_id = $1 OR to_session_id = $1 ORDER BY handed_at DESC, id
        """;

    internal const string SessionClaims = """
        SELECT id, repository, paths, claimed_at, released_at FROM session_claims WHERE session_id = $1 ORDER BY claimed_at, id
        """;

    internal const string SessionReports = """
        SELECT id, kind, title, summary, produced_at, findings FROM session_reports WHERE session_id = $1 ORDER BY produced_at DESC, id
        """;

    internal const string HeldClaims = """
        SELECT c.session_id, s.machine_id, s.last_seen_at, c.id, c.repository, c.paths, c.claimed_at, c.released_at
        FROM session_claims c JOIN agent_sessions s ON s.id = c.session_id
        WHERE c.released_at IS NULL AND s.ended_at IS NULL AND s.stopped_at IS NULL
        ORDER BY c.repository, c.claimed_at, c.session_id, c.id
        """;

    internal const string Handoffs = """
        SELECT session_id, id, to_session_id, summary, detail, handed_at, outcome, taken_at
        FROM session_handoffs ORDER BY taken_at IS NOT NULL, handed_at DESC, session_id, id LIMIT 200
        """;

    internal const string Reports = """
        SELECT r.session_id, s.machine_id, r.id, r.kind, r.title, r.summary, r.produced_at, r.findings
        FROM session_reports r JOIN agent_sessions s ON s.id = r.session_id
        WHERE $1::text IS NULL OR (r.session_id = $1 AND r.id = $2)
        ORDER BY r.produced_at DESC, r.session_id, r.id LIMIT 200
        """;

    internal const string ReportContent = "SELECT content FROM session_reports WHERE session_id = $1 AND id = $2 AND content IS NOT NULL";
}
