ALTER TABLE agent_sessions
    ADD COLUMN goal_asked_at TIMESTAMPTZ;

ALTER TABLE session_asks
    ALTER COLUMN asked_by DROP NOT NULL,
    ADD CONSTRAINT session_asks_chat_check CHECK (asked_by IS NOT NULL OR (replied_at IS NOT NULL AND signed IS NULL));
