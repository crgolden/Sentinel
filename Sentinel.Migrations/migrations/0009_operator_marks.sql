ALTER TABLE session_commit_messages
    ADD COLUMN marked_at TIMESTAMPTZ,
    ADD COLUMN marked_by UUID,
    ADD COLUMN mark_revision BIGINT NOT NULL DEFAULT 0,
    ADD CHECK (num_nonnulls(marked_at, marked_by) IN (0, 2));

ALTER TABLE session_asks
    ADD COLUMN read_at TIMESTAMPTZ,
    ADD CHECK (read_at IS NULL OR replied_at IS NOT NULL);
