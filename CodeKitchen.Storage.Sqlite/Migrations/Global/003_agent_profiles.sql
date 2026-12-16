CREATE TABLE agent_profiles (
    id              TEXT PRIMARY KEY CHECK (length(trim(id)) > 0),
    display_name    TEXT NOT NULL CHECK (length(trim(display_name)) > 0),
    executable_path TEXT NOT NULL CHECK (length(trim(executable_path)) > 0),
    arguments_json  TEXT NOT NULL,
    sort_order      INTEGER NOT NULL UNIQUE
);
