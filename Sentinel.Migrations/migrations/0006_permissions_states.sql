CREATE TABLE session_permissions (
    session_id TEXT NOT NULL REFERENCES agent_sessions (id) ON DELETE CASCADE,
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0),
    tool TEXT NOT NULL CHECK (length(btrim(tool)) > 0),
    detail TEXT NOT NULL CHECK (length(btrim(detail)) > 0),
    requested_at TIMESTAMPTZ NOT NULL,
    closed_at TIMESTAMPTZ,
    decision TEXT CHECK (decision IN ('allow', 'deny')),
    decided_at TIMESTAMPTZ,
    decided_by UUID,
    revision BIGINT NOT NULL DEFAULT 0,
    written_by TEXT NOT NULL REFERENCES machines (id),
    PRIMARY KEY (session_id, id),
    CHECK (num_nonnulls(decision, decided_at, decided_by) IN (0, 3))
);

CREATE INDEX session_permissions_open_idx ON session_permissions (session_id) WHERE decided_at IS NULL AND closed_at IS NULL;

ALTER TABLE agent_sessions
    ADD COLUMN stopped_at TIMESTAMPTZ,
    ADD COLUMN timeline JSONB NOT NULL DEFAULT '[]';
