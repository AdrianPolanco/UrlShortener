-- Keyspace and tables for operational persistence (Shortening + Redirect services).
-- Applied once by the scylla-init container after Scylla reports healthy.

CREATE KEYSPACE IF NOT EXISTS urlshortener
  WITH replication = {'class': 'SimpleStrategy', 'replication_factor': 1};

CREATE TABLE IF NOT EXISTS urlshortener.short_urls (
    short_code   text PRIMARY KEY,
    original_url text,
    created_at   timestamp,
    expires_at   timestamp,
    created_by   uuid
);
