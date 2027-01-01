ALTER TABLE machines
    ADD COLUMN problems TEXT CHECK (length(btrim(problems)) > 0);

ALTER TABLE session_commands
    ADD COLUMN canceled_by UUID,
    DROP CONSTRAINT session_commands_outcome_check,
    DROP CONSTRAINT session_commands_check2,
    ADD CONSTRAINT session_commands_outcome_check CHECK (outcome IN ('done', 'refused', 'failed', 'expired', 'canceled')),
    ADD CONSTRAINT session_commands_taken_check CHECK (completed_at IS NULL OR (taken_at IS NOT NULL) = (outcome IN ('done', 'refused', 'failed'))),
    ADD CONSTRAINT session_commands_canceled_by_check CHECK ((canceled_by IS NOT NULL) = (outcome IS NOT DISTINCT FROM 'canceled'));
