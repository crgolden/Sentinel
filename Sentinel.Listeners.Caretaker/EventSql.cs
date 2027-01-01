namespace Sentinel.Listeners.Caretaker;

internal static class EventSql
{
    internal const string Add = """
        INSERT INTO caretaker_events (source, source_id, body, session_id, conversation_id, requested_by, due_at, received_at)
        VALUES (
            $1, $2, $3,
            COALESCE((SELECT session_id FROM caretaker_events WHERE conversation_id = $4 ORDER BY id DESC LIMIT 1), gen_random_uuid()),
            $4, $5, $6, $6)
        ON CONFLICT (source, source_id) DO UPDATE SET source_id = EXCLUDED.source_id
        RETURNING id
        """;

    internal const string Find = $"SELECT {Columns} FROM caretaker_events WHERE id = $1";

    internal const string Recent = $"""
        SELECT {Columns}
        FROM caretaker_events
        WHERE finished_at IS NULL OR finished_at > $1
        ORDER BY id DESC
        LIMIT 200
        """;

    internal const string Cancel = """
        UPDATE caretaker_events
        SET state = 'cancelled', finished_at = $2
        WHERE id = $1 AND finished_at IS NULL
        """;

    internal const string TryLead = "SELECT pg_try_advisory_lock(5310002)";

    internal const string VerifyLead = "SELECT 1";

    internal const string StopLeading = "SELECT pg_advisory_unlock(5310002)";

    internal const string Recover = """
        UPDATE caretaker_events
        SET state = CASE WHEN attempts >= $1 THEN 'failed' ELSE 'pending' END,
            finished_at = CASE WHEN attempts >= $1 THEN $2 END,
            failure = $3
        WHERE state = 'running'
        """;

    internal const string Schedule = """
        INSERT INTO caretaker_timers AS timer (name, body, scheduled, every, first_at, due_at)
        VALUES ($1, $2, TRUE, $3, $4, $5)
        ON CONFLICT (name) DO UPDATE
        SET body = EXCLUDED.body,
            scheduled = TRUE,
            every = EXCLUDED.every,
            first_at = EXCLUDED.first_at,
            due_at = CASE
                WHEN timer.scheduled AND timer.due_at IS NOT NULL AND timer.every = EXCLUDED.every AND timer.first_at = EXCLUDED.first_at THEN timer.due_at
                ELSE EXCLUDED.due_at
            END
        """;

    internal const string Unschedule = "UPDATE caretaker_timers SET due_at = NULL WHERE scheduled AND name <> ALL ($1)";

    internal const string FollowUp = """
        INSERT INTO caretaker_timers AS timer (name, body, scheduled, due_at)
        VALUES ($1, $2, FALSE, $3)
        ON CONFLICT (name) DO UPDATE
        SET body = EXCLUDED.body, due_at = EXCLUDED.due_at
        WHERE NOT timer.scheduled
        """;

    internal const string Fire = """
        WITH due AS (
            SELECT name, body, every, due_at FROM caretaker_timers WHERE due_at <= $1 FOR UPDATE
        ), added AS (
            INSERT INTO caretaker_events (source, source_id, body, session_id, due_at, received_at)
            SELECT CASE WHEN every IS NULL THEN $3 ELSE $2 END, name || $4 || to_char(due_at AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'), body, gen_random_uuid(), $1, $1
            FROM due
            ON CONFLICT (source, source_id) DO NOTHING
        )
        UPDATE caretaker_timers AS timer
        SET due_at = due.due_at + make_interval(secs => (extract(epoch FROM due.every) * (floor(extract(epoch FROM $1 - due.due_at) / extract(epoch FROM due.every)) + 1))::double precision)
        FROM due
        WHERE timer.name = due.name
        """;

    internal const string WakeAnswered = """
        UPDATE caretaker_events AS event
        SET state = 'pending'
        FROM session_questions AS question
        WHERE event.state = 'waiting'
            AND question.session_id = event.session_id::text
            AND question.id = event.question_id
            AND (question.answered_at IS NOT NULL OR question.withdrawn_at IS NOT NULL)
        """;

    internal const string LockClaims = "SELECT pg_advisory_xact_lock(5310003)";

    internal const string Claim = $"""
        UPDATE caretaker_events
        SET state = 'running', attempts = attempts + 1, started_at = $1
        WHERE id = (
            SELECT candidate.id
            FROM caretaker_events AS candidate
            WHERE candidate.state = 'pending'
                AND candidate.due_at <= $1
                AND (candidate.source = $2 OR NOT $3)
                AND NOT EXISTS (
                    SELECT 1
                    FROM caretaker_events AS other
                    WHERE other.session_id = candidate.session_id AND other.id <> candidate.id AND other.state IN ('running', 'waiting'))
            ORDER BY candidate.source = $2 DESC, candidate.due_at, candidate.id
            LIMIT 1)
        RETURNING {Columns}
        """;

    internal const string Complete = """
        UPDATE caretaker_events
        SET state = 'completed', reply = $2, failure = NULL, question_id = NULL, finished_at = $3
        WHERE id = $1 AND state = 'running'
        """;

    internal const string Wait = """
        UPDATE caretaker_events
        SET state = 'waiting', question_id = $2, attempts = attempts - 1, due_at = $3
        WHERE id = $1 AND state = 'running'
        """;

    internal const string Retry = """
        UPDATE caretaker_events
        SET state = CASE WHEN attempts >= $4 THEN 'failed' ELSE 'pending' END,
            finished_at = CASE WHEN attempts >= $4 THEN $3 END,
            failure = $2,
            due_at = $3 + $5 * attempts
        WHERE id = $1 AND state = 'running'
        """;

    internal const string Postpone = """
        UPDATE caretaker_events
        SET state = 'pending', failure = $2, attempts = attempts - 1, due_at = $3
        WHERE id = $1 AND state = 'running'
        """;

    private const string Columns = "id, source, source_id, body, session_id, state, attempts, finished_at, question_id, reply, failure, received_at";
}
