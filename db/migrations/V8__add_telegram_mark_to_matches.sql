-- Telegram is the second channel next to email (TZ §7). Each channel has its own mark, so one can fail without the other.
ALTER TABLE matches ADD COLUMN telegram_notified_at timestamptz;

-- What was already sent by email must not come again when Telegram is turned on.
UPDATE matches SET telegram_notified_at = notified_at WHERE notified_at IS NOT NULL;

COMMENT ON COLUMN matches.telegram_notified_at IS
    'When the vacancy was sent to Telegram, or skipped because it was sent by email while Telegram was off; NULL means not sent.';
