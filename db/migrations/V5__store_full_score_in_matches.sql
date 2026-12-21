-- The whole result of scoring (TZ §7): points alone do not tell whether a vacancy passed,
-- because an unsuitable work format or city rejects it whatever its score.
-- No defaults: the table is still empty, scoring starts writing to it together with this migration.
ALTER TABLE matches
    ADD COLUMN passed            boolean     NOT NULL,
    ADD COLUMN requirements      jsonb       NOT NULL,
    ADD COLUMN filter_updated_at timestamptz NOT NULL,
    ADD CONSTRAINT ck_matches_requirements_array CHECK (jsonb_typeof(requirements) = 'array');

COMMENT ON COLUMN matches.passed IS 'Whether the vacancy suits the user and may be sent by email.';
COMMENT ON COLUMN matches.requirements IS 'How the vacancy fits the format, city, English level and experience, as a JSON array.';
COMMENT ON COLUMN matches.filter_updated_at IS 'filters.updated_at at the moment of scoring; a different value means the score is out of date.';
