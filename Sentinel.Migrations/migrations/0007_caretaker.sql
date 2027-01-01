CREATE TABLE caretaker_events (
    id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    source TEXT NOT NULL CHECK (length(btrim(source)) > 0),
    source_id TEXT NOT NULL CHECK (length(btrim(source_id)) > 0),
    body TEXT NOT NULL CHECK (length(btrim(body)) > 0),
    session_id UUID NOT NULL,
    conversation_id TEXT CHECK (length(btrim(conversation_id)) > 0),
    requested_by UUID,
    state TEXT NOT NULL DEFAULT 'pending' CHECK (state IN ('pending', 'running', 'waiting', 'completed', 'failed', 'cancelled')),
    attempts INTEGER NOT NULL DEFAULT 0 CHECK (attempts >= 0),
    due_at TIMESTAMPTZ NOT NULL,
    received_at TIMESTAMPTZ NOT NULL,
    started_at TIMESTAMPTZ,
    finished_at TIMESTAMPTZ,
    question_id TEXT CHECK (length(btrim(question_id)) > 0),
    reply TEXT,
    failure TEXT,
    UNIQUE (source, source_id),
    CHECK (state <> 'waiting' OR question_id IS NOT NULL),
    CHECK ((state IN ('completed', 'failed', 'cancelled')) = (finished_at IS NOT NULL))
);

CREATE INDEX caretaker_events_state_due_at_idx ON caretaker_events (state, due_at);
CREATE INDEX caretaker_events_session_id_idx ON caretaker_events (session_id);
CREATE INDEX caretaker_events_conversation_id_idx ON caretaker_events (conversation_id) WHERE conversation_id IS NOT NULL;
CREATE INDEX caretaker_events_finished_at_idx ON caretaker_events (finished_at);

CREATE TABLE caretaker_timers (
    name TEXT PRIMARY KEY CHECK (length(btrim(name)) > 0),
    body TEXT NOT NULL CHECK (length(btrim(body)) > 0),
    scheduled BOOLEAN NOT NULL,
    every INTERVAL CHECK (every > INTERVAL '0'),
    first_at TIME,
    due_at TIMESTAMPTZ,
    CHECK (scheduled = (every IS NOT NULL)),
    CHECK (scheduled = (first_at IS NOT NULL))
);

CREATE INDEX caretaker_timers_due_at_idx ON caretaker_timers (due_at) WHERE due_at IS NOT NULL;
