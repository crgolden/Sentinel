namespace Sentinel.Sessions;

internal static class CommandSql
{
    internal const string Machines = "SELECT id, last_seen_at, problems FROM machines ORDER BY id";

    internal const string CheckIn = """
        INSERT INTO machines (id, last_seen_at, problems) VALUES ($1, $2, $3)
        ON CONFLICT (id) DO UPDATE SET last_seen_at = EXCLUDED.last_seen_at, problems = EXCLUDED.problems
        """;

    internal const string Start = """
        INSERT INTO session_commands (id, machine_id, session_id, action, message, requested_at, requested_by)
        VALUES ($1, $2, $3, 'start', $4, $5, $6)
        """;

    internal const string Direct = """
        INSERT INTO session_commands (id, machine_id, session_id, action, message, requested_at, requested_by)
        SELECT $1, machine_id, id, $3, $4, $5, $6 FROM agent_sessions
        WHERE id = $2 AND (COALESCE(stopped_at, ended_at) IS NULL) = ($3 = 'stop')
        ON CONFLICT (session_id) WHERE completed_at IS NULL DO NOTHING
        """;

    internal const string Take = """
        WITH next AS (
            SELECT id, taken_at FROM session_commands
            WHERE machine_id = $1 AND completed_at IS NULL AND (taken_at IS NOT NULL OR requested_at > $3)
            ORDER BY requested_at, id LIMIT 1 FOR UPDATE)
        UPDATE session_commands c SET taken_at = COALESCE(c.taken_at, $2)
        FROM next WHERE c.id = next.id
        RETURNING c.id, c.session_id, c.action, c.message, next.taken_at IS NOT NULL AS interrupted
        """;

    internal const string Complete = """
        UPDATE session_commands SET completed_at = $3, outcome = $4, detail = $5
        WHERE machine_id = $1 AND id = $2 AND taken_at IS NOT NULL AND completed_at IS NULL
        RETURNING session_id AS id
        """;

    internal const string Expire = """
        UPDATE session_commands SET completed_at = $1, outcome = 'expired'
        WHERE taken_at IS NULL AND completed_at IS NULL AND requested_at <= $2
        RETURNING session_id AS id
        """;

    internal const string Cancel = """
        UPDATE session_commands SET completed_at = $2, outcome = 'canceled', canceled_by = $3
        WHERE id = $1 AND taken_at IS NULL AND completed_at IS NULL
        RETURNING session_id AS id
        """;

    internal const string Latest = """
        SELECT id, machine_id, session_id, action, message, requested_at, taken_at, completed_at, outcome, detail
        FROM session_commands WHERE $1 IS NULL OR session_id = $1 ORDER BY requested_at DESC, id LIMIT 20
        """;
}
