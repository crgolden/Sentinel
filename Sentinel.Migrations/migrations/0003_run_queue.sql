CREATE TABLE run_queue_entries (
    machine_id TEXT NOT NULL REFERENCES machines (id),
    session_id TEXT NOT NULL CHECK (length(btrim(session_id)) > 0 AND length(session_id) <= 200),
    repository TEXT NOT NULL CHECK (length(btrim(repository)) > 0),
    place BIGINT,
    joined_at TIMESTAMPTZ NOT NULL,
    head_since TIMESTAMPTZ,
    PRIMARY KEY (machine_id, session_id),
    CHECK (place IS NOT NULL OR head_since IS NULL)
);

CREATE TABLE active_runs (
    machine_id TEXT PRIMARY KEY REFERENCES machines (id),
    session_id TEXT CHECK (length(btrim(session_id)) > 0 AND length(session_id) <= 200),
    repository TEXT NOT NULL CHECK (length(btrim(repository)) > 0),
    started_at TIMESTAMPTZ NOT NULL,
    finished_at TIMESTAMPTZ
);
