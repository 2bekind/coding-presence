CREATE TABLE installations (
  id TEXT PRIMARY KEY NOT NULL,
  awards TEXT NOT NULL CHECK (json_valid(awards))
);
