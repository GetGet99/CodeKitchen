ALTER TABLE app_settings ADD COLUMN present INTEGER NOT NULL DEFAULT 1;

UPDATE app_settings SET present = 0 WHERE value = '';
