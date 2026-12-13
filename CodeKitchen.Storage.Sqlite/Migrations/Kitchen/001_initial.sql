CREATE TABLE kitchen (
    id                  INTEGER PRIMARY KEY,
    default_base_ref    TEXT NOT NULL,
    setup_script        TEXT NOT NULL DEFAULT '',
    bench_root          TEXT,
    bench_warning_limit INTEGER NOT NULL DEFAULT 15,
    bench_max_limit     INTEGER NOT NULL DEFAULT 20,
    created_at          INTEGER NOT NULL,
    updated_at          INTEGER NOT NULL,
    CHECK (bench_warning_limit > 0),
    CHECK (bench_max_limit >= bench_warning_limit)
);

CREATE TABLE orders (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    title       TEXT NOT NULL CHECK (length(trim(title)) > 0),
    status      TEXT NOT NULL
                CHECK (status IN ('Planned', 'Active', 'Paused', 'Served', 'Abandoned')),
    branch_name TEXT,
    base_ref    TEXT,
    created_at  INTEGER NOT NULL,
    updated_at  INTEGER NOT NULL,
    started_at  INTEGER,
    finished_at INTEGER,
    CHECK ((branch_name IS NULL) = (base_ref IS NULL)),
    CHECK (status NOT IN ('Active', 'Paused')
           OR (branch_name IS NOT NULL AND base_ref IS NOT NULL)),
    CHECK (status NOT IN ('Active', 'Paused') OR started_at IS NOT NULL),
    CHECK (status NOT IN ('Served', 'Abandoned') OR finished_at IS NOT NULL)
);

CREATE UNIQUE INDEX ux_orders_branch
    ON orders(branch_name)
    WHERE branch_name IS NOT NULL;

CREATE INDEX ix_orders_status ON orders(status, updated_at);

CREATE TABLE benches (
    id                INTEGER PRIMARY KEY AUTOINCREMENT,
    path              TEXT NOT NULL UNIQUE,
    state             TEXT NOT NULL
                      CHECK (state IN ('Available', 'Preparing', 'Ready', 'Occupied')),
    health            TEXT NOT NULL DEFAULT 'Ok'
                      CHECK (health IN ('Ok', 'Dirty', 'Missing', 'Broken')),
    assigned_order_id INTEGER UNIQUE REFERENCES orders(id) ON DELETE RESTRICT,
    created_at        INTEGER NOT NULL,
    last_prepared_at  INTEGER,
    last_used_at      INTEGER,
    diagnostic        TEXT,
    CHECK (
        (state = 'Available' AND assigned_order_id IS NULL)
        OR (state IN ('Preparing', 'Ready', 'Occupied')
            AND assigned_order_id IS NOT NULL)
    )
);

CREATE INDEX ix_benches_assignment ON benches(assigned_order_id);

CREATE TABLE operations (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    kind           TEXT NOT NULL,
    order_id       INTEGER REFERENCES orders(id) ON DELETE SET NULL,
    bench_id       INTEGER REFERENCES benches(id) ON DELETE SET NULL,
    state          TEXT NOT NULL
                   CHECK (state IN ('Running', 'Succeeded', 'Failed', 'Interrupted')),
    started_at     INTEGER NOT NULL,
    finished_at    INTEGER,
    log_path       TEXT NOT NULL,
    log_tail       TEXT,
    error_code     TEXT,
    error_message  TEXT,
    recovery_json  TEXT
);

CREATE INDEX ix_operations_running
    ON operations(state)
    WHERE state = 'Running';

CREATE INDEX ix_operations_order ON operations(order_id);
CREATE INDEX ix_operations_bench ON operations(bench_id);
