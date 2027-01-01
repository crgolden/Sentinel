ALTER TABLE session_questions
    ADD COLUMN signed TEXT,
    ADD COLUMN signature TEXT,
    ADD CHECK (num_nonnulls(signed, signature) IN (0, 2)),
    ADD CHECK (signed IS NULL OR answered_at IS NOT NULL);

ALTER TABLE session_asks
    ADD COLUMN signed TEXT,
    ADD COLUMN signature TEXT,
    ADD CHECK (num_nonnulls(signed, signature) IN (0, 2));

ALTER TABLE session_permissions
    ADD COLUMN signed TEXT,
    ADD COLUMN signature TEXT,
    ADD CHECK (num_nonnulls(signed, signature) IN (0, 2)),
    ADD CHECK (signed IS NULL OR decided_at IS NOT NULL);
