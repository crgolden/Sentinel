CREATE TABLE investigations (
    machine_id TEXT NOT NULL REFERENCES machines (id),
    id TEXT NOT NULL CHECK (length(btrim(id)) > 0 AND length(id) <= 200),
    summary TEXT NOT NULL CHECK (length(btrim(summary)) > 0),
    status TEXT NOT NULL,
    application TEXT CHECK (length(btrim(application)) > 0),
    cause TEXT,
    closed_reason TEXT,
    opened_at TIMESTAMPTZ NOT NULL,
    changed_at TIMESTAMPTZ NOT NULL,
    runs JSONB NOT NULL,
    draft JSONB,
    PRIMARY KEY (machine_id, id)
);

CREATE INDEX investigations_by_change ON investigations (changed_at DESC);
