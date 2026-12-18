/* @name selectUserToEmail */
SELECT * FROM users WHERE email = :email!;

/* @name checkUser */
SELECT EXISTS(SELECT 1 FROM users WHERE email = :email!) AS exists;

/* @name addInWaitingAndSendCode */
WITH add_waiting AS (
    INSERT INTO waiting_users (token, name, email, password, status)
    VALUES (:token!, :name!, :email!, :password!, :status!)
    ON CONFLICT (email) DO UPDATE SET
        name = EXCLUDED.name,
        email = EXCLUDED.email,
        password = EXCLUDED.password,
        status = EXCLUDED.status
    RETURNING token
),
add_code AS (
    INSERT INTO code (token, code, expires_at, is_old)
    SELECT token, :code!, now() + interval '2 minutes', false
    FROM add_waiting
    ON CONFLICT (token) DO UPDATE SET
        code = EXCLUDED.code,
        expires_at = EXCLUDED.expires_at,
        is_old = EXCLUDED.is_old
    RETURNING token, expires_at
)
SELECT token, expires_at FROM add_code;

/* @name selectCode */
SELECT * FROM code WHERE token = :token!;

/* @name updateTokenCode */
UPDATE code c
SET
    code = :code!,
    expires_at = now() + interval '2 minutes',
    is_old = false
FROM waiting_users w
WHERE c.token = :token!
  AND w.token = c.token
RETURNING w.email;

/* @name deleteWaiting */
DELETE FROM waiting_users WHERE email = :email! RETURNING email;

/* @name updatePasswordAndDeleteWaiting */
WITH candidate AS (
    SELECT w.token, w.password
    FROM waiting_users w
    WHERE w.token = :token!
),
update_pass AS (
    UPDATE users u
    SET password = c.password
    FROM candidate c
    WHERE u.token = c.token
    RETURNING u.token
),
delete_waiting AS (
    DELETE FROM waiting_users w
    USING candidate c
    WHERE w.token = c.token
    RETURNING w.token
)
SELECT token FROM update_pass;

/* @name confirmAndRegisterUserWithApplication */
WITH candidate AS (
    SELECT w.token, w.name, w.email, w.password, w.status
    FROM waiting_users w
    WHERE w.token = :token!
      AND NOT EXISTS (
          SELECT 1 FROM users u WHERE u.email = w.email
      )
),
deleted_waiting AS (
    DELETE FROM waiting_users w
    USING candidate c
    WHERE w.token = c.token
    RETURNING c.token, c.name, c.email, c.password, c.status
),
inserted_user AS (
    INSERT INTO users (token, name, email, password, status, confirmation)
    SELECT
        d.token,
        d.name,
        d.email,
        d.password,
        d.status,
        'under_consideration'
    FROM deleted_waiting d
    ON CONFLICT (email) DO NOTHING
    RETURNING id, email, name, status
),
inserted_mail AS (
    INSERT INTO mail (email, name, message, created_at, type)
    SELECT
        u.email,
        u.name,
        :message!,
        now(),
        'status'
    FROM inserted_user u
    RETURNING id
)
SELECT id, status FROM inserted_user;

/* @name deleteFromWaitingToToken */
DELETE FROM waiting_users WHERE token = :token!
RETURNING token;

/* @name updateTokenOld */
UPDATE code SET is_old = true
WHERE expires_at <= now() AND is_old = false;
 