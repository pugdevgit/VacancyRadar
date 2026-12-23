-- Messages are saved here in the same transaction as the data they are about (TZ §4) and deleted
-- after RabbitMQ has confirmed them, so the table is normally empty.
CREATE TABLE outbox (
    id         bigint      GENERATED ALWAYS AS IDENTITY,
    type       text        NOT NULL,
    payload    jsonb       NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_outbox PRIMARY KEY (id)
);

COMMENT ON COLUMN outbox.type IS 'The routing key of the message in RabbitMQ.';
