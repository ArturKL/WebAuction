-- Core Tables
CREATE TABLE IF NOT EXISTS users
(
    id            SERIAL PRIMARY KEY,
    name          VARCHAR(100)        NOT NULL,
    email         VARCHAR(255) UNIQUE NOT NULL,
    password_hash VARCHAR(255)        NOT NULL,
    salt          VARCHAR(127)        NOT NULL,
    role          VARCHAR(20)         NOT NULL DEFAULT 'user',
    balance       NUMERIC(15, 2)      NOT NULL DEFAULT 0.00,
    created_at    TIMESTAMPTZ                  DEFAULT CURRENT_TIMESTAMP,
    CHECK (balance >= 0)
);

CREATE TABLE IF NOT EXISTS listings
(
    id             SERIAL PRIMARY KEY,
    seller_id      INTEGER        NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    title          VARCHAR(100)   NOT NULL,
    description    TEXT           NOT NULL,
    starting_price NUMERIC(12, 2) NOT NULL CHECK (starting_price > 0),
    end_time       TIMESTAMPTZ    NOT NULL,
    status         VARCHAR(20)    NOT NULL CHECK (status IN ('active', 'closed', 'cancelled')),
    created_at     TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP,
    views_count    INTEGER     DEFAULT 0,
    winner_id      INTEGER        REFERENCES users (id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS bids
(
    id         SERIAL PRIMARY KEY,
    listing_id INTEGER        NOT NULL REFERENCES listings (id) ON DELETE CASCADE,
    bidder_id  INTEGER        NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    amount     NUMERIC(12, 2) NOT NULL CHECK (amount > 0),
    bid_time   TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (listing_id, amount) -- Prevent duplicate bid amounts per listing
);

CREATE TABLE IF NOT EXISTS categories
(
    id        SERIAL PRIMARY KEY,
    name      VARCHAR(50) UNIQUE NOT NULL,
    parent_id INTEGER REFERENCES categories (id) -- For hierarchical categories
);

CREATE TABLE IF NOT EXISTS listing_categories
(
    listing_id  INTEGER NOT NULL REFERENCES listings (id) ON DELETE CASCADE,
    category_id INTEGER NOT NULL REFERENCES categories (id) ON DELETE CASCADE,
    PRIMARY KEY (listing_id, category_id)
);

CREATE TABLE IF NOT EXISTS watchlist
(
    user_id    INTEGER NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    listing_id INTEGER NOT NULL REFERENCES listings (id) ON DELETE CASCADE,
    added_at   TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (user_id, listing_id)
);

CREATE TABLE IF NOT EXISTS images
(
    id           SERIAL PRIMARY KEY,
    listing_id   INTEGER NOT NULL REFERENCES listings (id) ON DELETE CASCADE,
    url          TEXT    NOT NULL,
    is_primary   BOOLEAN DEFAULT false,
    upload_order INTEGER DEFAULT 0
);

CREATE TABLE IF NOT EXISTS notifications
(
    id              SERIAL PRIMARY KEY,
    user_id         INTEGER     NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    type            VARCHAR(20) NOT NULL CHECK (type IN ('bid', 'outbid', 'win', 'end_soon', 'message')),
    content         TEXT        NOT NULL,
    related_listing INTEGER REFERENCES listings (id),
    is_read         BOOLEAN     DEFAULT false,
    created_at      TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS balance_transactions
(
    id              SERIAL PRIMARY KEY,
    user_id         INTEGER        NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    amount          NUMERIC(15, 2) NOT NULL, -- Positive = credit, Negative = debit
    running_balance NUMERIC(15, 2) NOT NULL,
    type            VARCHAR(30)    NOT NULL CHECK (
        type IN (
                 'deposit', 'withdrawal', 'bid_place', 'bid_refund',
                 'auction_win', 'auction_fee', 'admin_adjustment', 'auction_sale'
            )
        ),
    related_bid     INTEGER        REFERENCES bids (id) ON DELETE SET NULL,
    status          VARCHAR(20) CHECK (
        status IN ('pending', 'completed', 'failed', 'refunded')
        )                       DEFAULT 'completed',
    created_at      TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP,
    note            TEXT
);

CREATE TABLE IF NOT EXISTS refresh_tokens
(
    id                   SERIAL PRIMARY KEY,
    user_id              INT       NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    hash                 TEXT      NOT NULL,
    created_at           TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at           TIMESTAMP NOT NULL,
    revoked_at           TIMESTAMP,
    replaced_by_token_id SERIAL REFERENCES refresh_tokens (id)
);

-- Recursively revokes all tokens desendant from start_token
CREATE OR REPLACE PROCEDURE revoke_token_chain(start_token_id INT)
    LANGUAGE plpgsql
AS
$$
BEGIN
    WITH RECURSIVE token_chain AS (SELECT id
                                   FROM refresh_tokens
                                   WHERE id = start_token_id
                                   UNION ALL
                                   SELECT rt.id
                                   FROM refresh_tokens rt
                                            INNER JOIN token_chain tc ON rt.replaced_by_token_id = tc.id)
    UPDATE refresh_tokens
    SET revoked_at = NOW()
    WHERE id IN (SELECT id FROM token_chain);
END;
$$;

-- Find the biggest bid of a listing
CREATE OR REPLACE FUNCTION get_highest_bid(p_listing_id int)
    RETURNS TABLE
            (
                bid_id    int,
                bidder_id int,
                amount    numeric,
                bid_time  timestamptz
            )
AS
$$
BEGIN
    -- Return the highest bid for the listing
    RETURN QUERY
        SELECT b.id, b.bidder_id, b.amount, b.bid_time
        FROM bids b
        WHERE b.listing_id = p_listing_id
        ORDER BY b.amount DESC, b.id DESC
        LIMIT 1;

    -- If no rows returned by the above SELECT, the function returns NULL record.
END;
$$ LANGUAGE plpgsql STABLE;

CREATE OR REPLACE FUNCTION get_current_price(listing_id int) RETURNS numeric AS
$$
DECLARE
    current_price numeric;
BEGIN
    SELECT COALESCE((SELECT MAX(amount) FROM bids WHERE bids.listing_id = get_current_price.listing_id),
                    (SELECT starting_price FROM listings WHERE id = get_current_price.listing_id))
    INTO current_price;
    RETURN current_price;
END;
$$ LANGUAGE plpgsql STABLE;
