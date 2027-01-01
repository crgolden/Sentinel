namespace Sentinel.Sessions;

internal static class SessionSql
{
    internal const string TouchMachine = """
        INSERT INTO machines (id, last_seen_at) VALUES ($1, $2)
        ON CONFLICT (id) DO UPDATE SET last_seen_at = EXCLUDED.last_seen_at
        """;

    internal const string SendAgainAfterAMove = """
        WITH moved AS (SELECT id FROM agent_sessions WHERE id = $1 AND machine_id <> $2),
            next AS (UPDATE operator_changes SET revision = revision + 1 WHERE EXISTS (SELECT 1 FROM moved) RETURNING revision),
            questions AS (UPDATE session_questions SET revision = next.revision FROM next WHERE session_id = $1 AND answered_at IS NOT NULL),
            commits AS (UPDATE session_commit_messages c SET
                revision = CASE WHEN c.landed_at IS NULL THEN c.revision ELSE next.revision END,
                mark_revision = CASE WHEN c.marked_at IS NULL THEN c.mark_revision ELSE next.revision END
                FROM next WHERE c.session_id = $1),
            handoffs AS (UPDATE session_handoffs SET revision = next.revision FROM next WHERE session_id = $1 OR to_session_id = $1)
        UPDATE session_asks SET revision = next.revision FROM next WHERE session_id = $1
        """;

    internal const string Move = "UPDATE agent_sessions SET machine_id = $2 WHERE id = $1 AND machine_id <> $2";

    internal const string UpsertSession = """
        INSERT INTO agent_sessions (id, machine_id, goal, started_at, last_seen_at, ended_at, goal_asked_at) VALUES ($1, $2, $3, $4, $5, $6, $7)
        ON CONFLICT (id) DO UPDATE SET
            machine_id = EXCLUDED.machine_id, goal = EXCLUDED.goal, last_seen_at = EXCLUDED.last_seen_at, ended_at = EXCLUDED.ended_at,
            goal_asked_at = EXCLUDED.goal_asked_at
        """;

    internal const string ReportState = """
        UPDATE agent_sessions SET stopped_at = $3, timeline = $4
        WHERE machine_id = $1 AND id = $2 AND (stopped_at IS DISTINCT FROM $3 OR timeline <> $4)
        """;

    internal const string Timeline = "SELECT timeline FROM agent_sessions WHERE id = $1";

    internal const string UpsertQuestion = """
        INSERT INTO session_questions
            (session_id, id, question, context, recommendation, options, authority, asked_at, withdrawn_at, withdrawn_reason, written_by)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)
        ON CONFLICT (session_id, id) DO UPDATE SET
            question = EXCLUDED.question, context = EXCLUDED.context, recommendation = EXCLUDED.recommendation, options = EXCLUDED.options,
            authority = EXCLUDED.authority, withdrawn_at = EXCLUDED.withdrawn_at, withdrawn_reason = EXCLUDED.withdrawn_reason,
            written_by = EXCLUDED.written_by
        WHERE session_questions.answered_at IS NULL
        """;

    internal const string UpsertItem = """
        INSERT INTO session_items (session_id, id, repository, summary, state, question_id, detail, updated_at, written_by)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
        ON CONFLICT (session_id, id) DO UPDATE SET
            repository = EXCLUDED.repository, summary = EXCLUDED.summary, state = EXCLUDED.state, question_id = EXCLUDED.question_id,
            detail = EXCLUDED.detail, updated_at = EXCLUDED.updated_at, written_by = EXCLUDED.written_by
        """;

    internal const string ReplyToAsk = """
        UPDATE session_asks SET reply = $3, replied_at = $4, replied_from = $5
        WHERE session_id = $1 AND id = $2 AND replied_at IS NULL
        """;

    internal const string UpsertChatAsk = """
        INSERT INTO session_asks (session_id, id, question, asked_at, reply, replied_at, replied_from, revision)
        VALUES ($1, $2, $3, $4, $5, $6, $7, 0)
        ON CONFLICT (session_id, id) DO NOTHING
        """;

    internal const string UpsertLogEntry = """
        INSERT INTO session_log_entries (session_id, id, logged_at, summary, evidence, written_by) VALUES ($1, $2, $3, $4, $5, $6)
        ON CONFLICT (session_id, id) DO UPDATE SET
            logged_at = EXCLUDED.logged_at, summary = EXCLUDED.summary, evidence = EXCLUDED.evidence, written_by = EXCLUDED.written_by
        """;

    internal const string UpsertCommitMessage = """
        INSERT INTO session_commit_messages (session_id, id, repository, message, ready, detail, written_at, landed_at, written_by)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
        ON CONFLICT (session_id, id) DO UPDATE SET
            repository = EXCLUDED.repository, message = EXCLUDED.message, ready = EXCLUDED.ready, detail = EXCLUDED.detail,
            written_at = EXCLUDED.written_at, written_by = EXCLUDED.written_by,
            landed_at = COALESCE(EXCLUDED.landed_at, CASE WHEN (session_commit_messages.written_at, session_commit_messages.message) = (EXCLUDED.written_at, EXCLUDED.message) THEN session_commit_messages.landed_at END),
            marked_at = CASE WHEN (session_commit_messages.written_at, session_commit_messages.message) = (EXCLUDED.written_at, EXCLUDED.message) THEN session_commit_messages.marked_at END,
            marked_by = CASE WHEN (session_commit_messages.written_at, session_commit_messages.message) = (EXCLUDED.written_at, EXCLUDED.message) THEN session_commit_messages.marked_by END,
            mark_revision = CASE WHEN (session_commit_messages.written_at, session_commit_messages.message) = (EXCLUDED.written_at, EXCLUDED.message) THEN session_commit_messages.mark_revision ELSE 0 END
        """;

    internal const string Answer = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        UPDATE session_questions SET answer = $3, answered_at = $4, answered_by = $5, signed = $6, signature = $7, revision = next.revision
        FROM next
        WHERE session_id = $1 AND id = $2 AND answered_at IS NULL AND withdrawn_at IS NULL
            AND question = $8 AND context = $9 AND recommendation = $10 AND options = $11
        """;

    internal const string Ask = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        INSERT INTO session_asks (session_id, id, question, asked_at, asked_by, signed, signature, revision)
        SELECT $1, $2, $3, $4, $5, $6, $7, next.revision FROM next
        ON CONFLICT (session_id, id) DO NOTHING
        """;

    internal const string Land = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        UPDATE session_commit_messages c SET landed_at = $4, revision = next.revision
        FROM next, agent_sessions s
        WHERE s.id = c.session_id AND s.machine_id = $1 AND c.session_id = $2 AND c.id = $3 AND c.landed_at IS NULL
        """;

    internal const string MarkCommitted = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        UPDATE session_commit_messages SET marked_at = $4, marked_by = $5, mark_revision = next.revision
        FROM next
        WHERE session_id = $1 AND id = $2 AND message = $3 AND landed_at IS NULL AND marked_at IS NULL
        """;

    internal const string TakeBackMark = """
        WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision)
        UPDATE session_commit_messages SET marked_at = NULL, marked_by = NULL, mark_revision = next.revision
        FROM next
        WHERE session_id = $1 AND id = $2 AND message = $3 AND landed_at IS NULL AND marked_at IS NOT NULL
        """;

    internal const string MarkRead = """
        UPDATE session_asks SET read_at = $3
        WHERE session_id = $1 AND id = $2 AND replied_at IS NOT NULL AND read_at IS NULL
        """;

    internal const string Revision = "SELECT revision FROM operator_changes";

    internal const string MachineSessionIds = "SELECT id FROM agent_sessions WHERE machine_id = $1 ORDER BY id";

    internal const string CommittedSince = """
        SELECT c.session_id, c.id, c.written_at, c.landed_at
        FROM session_commit_messages c JOIN agent_sessions s ON s.id = c.session_id
        WHERE s.machine_id = $1 AND c.landed_at IS NOT NULL AND c.revision > $2 ORDER BY c.revision
        """;

    internal const string MarkedSince = """
        SELECT c.session_id, c.id, c.written_at, c.marked_at
        FROM session_commit_messages c JOIN agent_sessions s ON s.id = c.session_id
        WHERE s.machine_id = $1 AND c.mark_revision > $2 ORDER BY c.mark_revision
        """;

    internal const string AnsweredSince = """
        SELECT q.session_id, q.id, q.question, q.context, q.recommendation, q.options, q.authority, q.asked_at,
            q.withdrawn_at, q.withdrawn_reason, q.answer, q.answered_at, q.signed, q.signature
        FROM session_questions q JOIN agent_sessions s ON s.id = q.session_id
        WHERE s.machine_id = $1 AND q.revision > $2 ORDER BY q.revision
        """;

    internal const string AskedSince = """
        SELECT a.session_id, a.id, a.question, a.asked_at, a.reply, a.replied_at, a.signed, a.signature
        FROM session_asks a JOIN agent_sessions s ON s.id = a.session_id
        WHERE s.machine_id = $1 AND a.asked_by IS NOT NULL AND a.revision > $2 ORDER BY a.revision
        """;

    internal const string Summaries = """
        SELECT s.id, s.machine_id, s.goal, s.goal_asked_at, s.started_at, s.last_seen_at, s.ended_at, s.stopped_at,
            m.last_seen_at AS machine_last_seen_at, m.problems AS machine_problems,
            (SELECT count(*) FROM session_items i WHERE i.session_id = s.id AND i.state = 'open') AS open_items,
            (SELECT count(*) FROM session_questions q WHERE q.session_id = s.id AND q.answered_at IS NULL AND q.withdrawn_at IS NULL) AS open_questions,
            (SELECT count(*) FROM session_permissions p WHERE p.session_id = s.id AND p.decided_at IS NULL AND p.closed_at IS NULL AND s.stopped_at IS NULL) AS open_permissions
        FROM agent_sessions s JOIN machines m ON m.id = s.machine_id
        WHERE $1::text IS NULL OR s.id = $1
        ORDER BY s.last_seen_at DESC
        """;

    internal const string Questions = """
        SELECT session_id, id, question, context, recommendation, options, authority, asked_at,
            withdrawn_at, withdrawn_reason, answer, answered_at, signed, signature
        FROM session_questions WHERE session_id = $1 ORDER BY asked_at, id
        """;

    internal const string Items = """
        SELECT id, repository, summary, state, question_id, detail, updated_at
        FROM session_items WHERE session_id = $1 ORDER BY updated_at, id
        """;

    internal const string Asks = """
        SELECT session_id, id, question, asked_at, reply, replied_at, read_at, signed, signature, asked_by IS NULL AS asked_in_chat
        FROM session_asks WHERE session_id = $1 ORDER BY asked_at, id
        """;

    internal const string LogEntries = """
        SELECT id, logged_at, summary, evidence FROM session_log_entries WHERE session_id = $1 ORDER BY logged_at, id
        """;

    internal const string CommitMessages = """
        SELECT id, repository, message, ready, detail, written_at, landed_at, marked_at
        FROM session_commit_messages WHERE session_id = $1 ORDER BY written_at DESC, id
        """;
}
