CREATE TABLE run_results (
    machine_id TEXT NOT NULL REFERENCES machines (id),
    checkout TEXT NOT NULL CHECK (length(btrim(checkout)) > 0),
    started_at TIMESTAMPTZ NOT NULL,
    repository TEXT NOT NULL CHECK (length(btrim(repository)) > 0),
    session_id TEXT CHECK (length(btrim(session_id)) > 0 AND length(session_id) <= 200),
    completed_at TIMESTAMPTZ,
    verdict TEXT NOT NULL,
    is_current BOOLEAN NOT NULL,
    outdated_by TEXT[] NOT NULL,
    steps JSONB NOT NULL,
    is_listed BOOLEAN NOT NULL,
    PRIMARY KEY (machine_id, checkout, started_at),
    CHECK (is_listed OR NOT is_current)
);

CREATE INDEX run_results_by_repository ON run_results (repository, started_at DESC);
