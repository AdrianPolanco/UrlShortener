-- Analytics storage for click events consumed from Redpanda.
-- Auto-executed by the ClickHouse entrypoint on first startup.

CREATE DATABASE IF NOT EXISTS analytics;

-- ReplacingMergeTree tolerates duplicate delivery from the at-least-once
-- Redpanda consumer. event_id is the
-- dedupe key; ORDER BY drives both dedupe and query performance.
CREATE TABLE IF NOT EXISTS analytics.click_events (
    event_id    UUID,
    short_code  String,
    clicked_at  DateTime64(3),
    ip_address  String,
    user_agent  String,
    referrer    String,
    ingested_at DateTime64(3) DEFAULT now64(3)
)
ENGINE = ReplacingMergeTree(ingested_at)
ORDER BY (short_code, clicked_at, event_id);
