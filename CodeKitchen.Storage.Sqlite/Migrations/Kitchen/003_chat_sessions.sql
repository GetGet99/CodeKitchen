CREATE TABLE chat_sessions (
    id                  TEXT PRIMARY KEY,
    order_id            INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    agent_profile_id    TEXT NOT NULL,
    agent_profile_name  TEXT NOT NULL,
    external_session_id TEXT,
    title               TEXT NOT NULL,
    status              TEXT NOT NULL
                        CHECK (status IN (
                            'Creating', 'Idle', 'Working', 'NeedsPermission', 'NeedsQuestion',
                            'Failed', 'Interrupted', 'Unavailable', 'Closed'
                        )),
    capabilities        INTEGER NOT NULL DEFAULT 0,
    last_turn_completed INTEGER NOT NULL DEFAULT 0 CHECK (last_turn_completed IN (0, 1)),
    created_at          INTEGER NOT NULL,
    updated_at          INTEGER NOT NULL
);

CREATE UNIQUE INDEX ux_chat_sessions_external
    ON chat_sessions(agent_profile_id, external_session_id)
    WHERE external_session_id IS NOT NULL;

CREATE INDEX ix_chat_sessions_order
    ON chat_sessions(order_id, updated_at);
