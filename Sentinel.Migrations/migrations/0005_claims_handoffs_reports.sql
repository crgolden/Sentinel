CREATE TABLE session_claims (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    repository TEXT NOT NULL CHECK (length(btrim(repository)) > 0),
    paths TEXT[] NOT NULL,
    claimed_at TIMESTAMPTZ NOT NULL,
    released_at TIMESTAMPTZ,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id)
);

CREATE INDEX session_claims_held_idx ON session_claims (repository) WHERE released_at IS NULL;

CREATE TABLE session_handoffs (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    to_session_id TEXT NOT NULL CHECK (length(btrim(to_session_id)) > 0 AND length(to_session_id) <= 200),
    summary TEXT NOT NULL CHECK (length(btrim(summary)) > 0),
    detail TEXT NOT NULL CHECK (length(btrim(detail)) > 0),
    handed_at TIMESTAMPTZ NOT NULL,
    outcome TEXT CHECK (length(btrim(outcome)) > 0),
    taken_at TIMESTAMPTZ,
    taken_from TEXT REFERENCES machines (id),
    revision BIGINT NOT NULL,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id),
    CHECK (num_nonnulls(outcome, taken_at, taken_from) IN (0, 3))
);

CREATE INDEX session_handoffs_to_session_id_idx ON session_handoffs (to_session_id);

CREATE TABLE session_reports (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    kind TEXT NOT NULL CHECK (length(btrim(kind)) > 0),
    title TEXT NOT NULL CHECK (length(btrim(title)) > 0),
    summary TEXT NOT NULL CHECK (length(btrim(summary)) > 0),
    produced_at TIMESTAMPTZ NOT NULL,
    findings JSONB NOT NULL,
    content TEXT,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id)
);

CREATE INDEX session_reports_produced_at_idx ON session_reports (produced_at DESC);
