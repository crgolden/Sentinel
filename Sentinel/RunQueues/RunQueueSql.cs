namespace Sentinel.RunQueues;

internal static class RunQueueSql
{
    internal const string LockMachine = """
        INSERT INTO machines (id, last_seen_at) VALUES ($1, $2) ON CONFLICT (id) DO UPDATE SET last_seen_at = machines.last_seen_at
        """;

    internal const string MachineIds = """
        SELECT machine_id AS id FROM run_queue_entries WHERE place IS NOT NULL
        UNION
        SELECT machine_id FROM active_runs WHERE finished_at IS NULL
        ORDER BY id
        """;

    internal const string Join = """
        INSERT INTO run_queue_entries AS e (machine_id, session_id, repository, place, joined_at)
        SELECT $1, $2, $3, COALESCE(max(place), 0) + 1, $4 FROM run_queue_entries WHERE machine_id = $1
        ON CONFLICT (machine_id, session_id) DO UPDATE SET
            repository = EXCLUDED.repository,
            place = COALESCE(e.place, EXCLUDED.place),
            joined_at = CASE WHEN e.place IS NULL THEN EXCLUDED.joined_at ELSE e.joined_at END
        """;

    internal const string Leave = """
        UPDATE run_queue_entries SET place = NULL, head_since = NULL WHERE machine_id = $1 AND session_id = $2
        """;

    internal const string Expire = """
        UPDATE run_queue_entries SET place = NULL, head_since = NULL WHERE machine_id = $1 AND session_id = $2 AND head_since = $3
        """;

    internal const string Start = """
        INSERT INTO active_runs (machine_id, session_id, repository, started_at) VALUES ($1, $2, $3, $4)
        ON CONFLICT (machine_id) DO UPDATE SET
            session_id = EXCLUDED.session_id, repository = EXCLUDED.repository, started_at = EXCLUDED.started_at, finished_at = NULL
        """;

    internal const string Finish = "UPDATE active_runs SET finished_at = $2 WHERE machine_id = $1 AND finished_at IS NULL";

    internal const string Arrange = """
        UPDATE run_queue_entries e SET
            place = o.place,
            head_since = CASE
                WHEN o.place = 1 AND NOT EXISTS (SELECT 1 FROM active_runs a WHERE a.machine_id = $1 AND a.finished_at IS NULL)
                THEN COALESCE(e.head_since, $3)
            END
        FROM unnest($2) WITH ORDINALITY AS o (session_id, place)
        WHERE e.machine_id = $1 AND e.session_id = o.session_id
        """;

    internal const string Waiting = """
        SELECT session_id, repository, joined_at, head_since FROM run_queue_entries
        WHERE machine_id = $1 AND place IS NOT NULL ORDER BY place
        """;

    internal const string Active = """
        SELECT session_id, repository, started_at FROM active_runs WHERE machine_id = $1 AND finished_at IS NULL
        """;
}
