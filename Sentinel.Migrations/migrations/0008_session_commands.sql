CREATE TABLE session_commands (
    id UUID PRIMARY KEY,
    machine_id TEXT NOT NULL REFERENCES machines (id),
    session_id TEXT NOT NULL CHECK (length(btrim(session_id)) > 0 AND length(session_id) <= 200),
    action TEXT NOT NULL CHECK (action IN ('start', 'resume', 'stop')),
    message TEXT CHECK (length(btrim(message)) > 0),
    requested_at TIMESTAMPTZ NOT NULL,
    requested_by UUID NOT NULL,
    taken_at TIMESTAMPTZ,
    completed_at TIMESTAMPTZ,
    outcome TEXT CHECK (outcome IN ('done', 'refused', 'failed')),
    detail TEXT,
    CHECK ((action = 'stop') = (message IS NULL)),
    CHECK (num_nonnulls(completed_at, outcome) IN (0, 2)),
    CHECK (completed_at IS NULL OR taken_at IS NOT NULL),
    CHECK (detail IS NULL OR completed_at IS NOT NULL)
);

CREATE UNIQUE INDEX session_commands_unfinished_idx ON session_commands (session_id) WHERE completed_at IS NULL;
CREATE INDEX session_commands_machine_id_idx ON session_commands (machine_id, requested_at) WHERE completed_at IS NULL;
CREATE INDEX session_commands_requested_at_idx ON session_commands (requested_at DESC);
