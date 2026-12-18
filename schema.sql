DROP TABLE IF EXISTS code CASCADE;
DROP TABLE IF EXISTS waiting_users CASCADE;
DROP TABLE IF EXISTS moderators CASCADE;
DROP TABLE IF EXISTS users CASCADE;
DROP TABLE IF EXISTS mail CASCADE;
DROP TABLE IF EXISTS keys CASCADE;

CREATE TABLE users (
    id SERIAL PRIMARY KEY,
    token VARCHAR(255) UNIQUE NOT NULL,
    name VARCHAR(200) NOT NULL,
    email VARCHAR(200) UNIQUE NOT NULL,
    password VARCHAR(200) NOT NULL,
    status text NOT NULL CHECK (status IN ('moderator', 'admin')),
    confirmation text NOT NULL CHECK (confirmation IN ('under_consideration', 'not_confirmed', 'confirmed')),
    is_blocked BOOLEAN NOT NULL DEFAULT false
);

CREATE TABLE moderators (
    user_id INTEGER PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    permissions TEXT[] NOT NULL
);

CREATE TABLE mail (
    id SERIAL PRIMARY KEY NOT NULL,
    email VARCHAR(200) NOT NULL,
    name VARCHAR(200) NOT NULL,
    message text NOT NULL,
    created_at timestamptz NOT NULL,
    type text NOT NULL CHECK (type IN ('permission', 'status', 'other', 'update_status')),
    need_permissions text[] NULL
);

CREATE TABLE keys (
    key VARCHAR(255) UNIQUE NOT NULL
);

CREATE TABLE waiting_users (
    token VARCHAR(255) UNIQUE NOT NULL,
    name VARCHAR(200) NOT NULL,
    email VARCHAR(255) UNIQUE NOT NULL,
    password VARCHAR(200) NOT NULL,
    status text NOT NULL CHECK (status IN ('moderator', 'admin'))
);

CREATE TABLE code (
    token VARCHAR(255) NOT NULL UNIQUE REFERENCES waiting_users(token) ON DELETE CASCADE ON UPDATE CASCADE,
    code VARCHAR(255) NOT NULL,
    expires_at timestamptz NOT NULL,
    is_old BOOLEAN NOT NULL
);