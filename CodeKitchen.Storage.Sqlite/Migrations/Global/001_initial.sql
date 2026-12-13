CREATE TABLE kitchens (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    git_common_dir TEXT NOT NULL UNIQUE,
    repository_root TEXT NOT NULL,
    name           TEXT NOT NULL,
    created_at     INTEGER NOT NULL,
    last_opened_at INTEGER NOT NULL
);

CREATE TABLE app_settings (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
