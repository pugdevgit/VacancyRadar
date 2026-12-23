-- When the sites were last read (TZ §5): a restarted Collector must not read them again too early.
CREATE TABLE last_collection (
    -- The only possible key is true, so there is at most one row.
    id         boolean     NOT NULL DEFAULT true,
    started_at timestamptz NOT NULL,

    CONSTRAINT pk_last_collection PRIMARY KEY (id),
    CONSTRAINT ck_last_collection_one_row CHECK (id)
);
