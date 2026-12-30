CREATE TABLE machines (
    id TEXT PRIMARY KEY CHECK (length(btrim(id)) > 0),
    last_seen_at TIMESTAMPTZ NOT NULL
);

CREATE TABLE operator_changes (
    only_row BOOLEAN PRIMARY KEY DEFAULT TRUE CHECK (only_row),
    revision BIGINT NOT NULL CHECK (revision >= 0)
);

INSERT INTO operator_changes (revision) VALUES (0);

CREATE TABLE agent_sessions (
    id TEXT PRIMARY KEY CHECK (length(btrim(id)) > 0 AND length(id) <= 200),
    machine_id TEXT NOT NULL REFERENCES machines (id),
    goal TEXT CHECK (length(btrim(goal)) > 0),
    started_at TIMESTAMPTZ NOT NULL,
    last_seen_at TIMESTAMPTZ NOT NULL,
    ended_at TIMESTAMPTZ
);

CREATE INDEX agent_sessions_machine_id_idx ON agent_sessions (machine_id);
CREATE INDEX agent_sessions_last_seen_at_idx ON agent_sessions (last_seen_at DESC);

CREATE TABLE session_questions (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    question TEXT NOT NULL CHECK (length(btrim(question)) > 0),
    context TEXT NOT NULL CHECK (length(btrim(context)) > 0),
    recommendation TEXT NOT NULL CHECK (length(btrim(recommendation)) > 0),
    options TEXT[] NOT NULL DEFAULT '{}',
    authority TEXT NOT NULL CHECK (length(btrim(authority)) > 0),
    asked_at TIMESTAMPTZ NOT NULL,
    withdrawn_at TIMESTAMPTZ,
    withdrawn_reason TEXT CHECK (length(btrim(withdrawn_reason)) > 0),
    answer TEXT CHECK (length(btrim(answer)) > 0),
    answered_at TIMESTAMPTZ,
    answered_by UUID,
    revision BIGINT NOT NULL DEFAULT 0,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id),
    CHECK (num_nonnulls(answer, answered_at, answered_by) IN (0, 3)),
    CHECK (num_nonnulls(withdrawn_at, withdrawn_reason) IN (0, 2)),
    CHECK (answered_at IS NULL OR withdrawn_at IS NULL)
);

CREATE INDEX session_questions_open_idx ON session_questions (asked_at) WHERE answered_at IS NULL AND withdrawn_at IS NULL;

CREATE TABLE session_items (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    repository TEXT CHECK (length(btrim(repository)) > 0),
    summary TEXT NOT NULL CHECK (length(btrim(summary)) > 0),
    state TEXT NOT NULL CHECK (state IN ('open', 'done', 'dropped')),
    question_id TEXT,
    detail JSONB NOT NULL,
    updated_at TIMESTAMPTZ NOT NULL,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id),
    FOREIGN KEY (session_id, question_id) REFERENCES session_questions (session_id, id)
);

CREATE TABLE session_asks (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id UUID NOT NULL,
    question TEXT NOT NULL CHECK (length(btrim(question)) > 0),
    asked_at TIMESTAMPTZ NOT NULL,
    asked_by UUID NOT NULL,
    reply TEXT CHECK (length(btrim(reply)) > 0),
    replied_at TIMESTAMPTZ,
    revision BIGINT NOT NULL,
    replied_from TEXT REFERENCES machines (id),
    PRIMARY KEY (session_id, id),
    CHECK (num_nonnulls(reply, replied_at, replied_from) IN (0, 3))
);

CREATE TABLE session_log_entries (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    logged_at TIMESTAMPTZ NOT NULL,
    summary TEXT NOT NULL CHECK (length(btrim(summary)) > 0),
    evidence TEXT NOT NULL CHECK (length(btrim(evidence)) > 0),
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id)
);

CREATE TABLE session_commit_messages (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    repository TEXT NOT NULL CHECK (length(btrim(repository)) > 0),
    message TEXT NOT NULL CHECK (length(btrim(message)) > 0),
    ready BOOLEAN NOT NULL,
    detail JSONB NOT NULL,
    written_at TIMESTAMPTZ NOT NULL,
    landed_at TIMESTAMPTZ,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id)
);
