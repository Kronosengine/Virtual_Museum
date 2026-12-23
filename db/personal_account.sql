/* @name selectPermissions */
SELECT m.permissions
FROM moderators m
JOIN users u ON m.user_id = u.id
WHERE u.token = :token!;

/* @name getAllKeys */
SELECT * FROM keys;

/* @name sendMessageFromUser */
WITH get_user AS (
    SELECT u.name, u.email
    FROM users u
    WHERE u.token = :token!
),
send_message AS (
    INSERT INTO mail (name, email, message, created_at, type, need_permissions)
    SELECT u.name, u.email, :message!, now(), 'permission', :permissions!
    FROM get_user u
    RETURNING id
)
SELECT id FROM send_message;

/* @name getModerators */
SELECT u.name, u.email, m.permissions, u.is_blocked FROM users u JOIN moderators m ON u.id = m.user_id WHERE status = 'moderator';

/* @name updatePermissions */
UPDATE moderators m
SET permissions = :permissions!
FROM users u
WHERE m.user_id = u.id
AND u.email = :email!
RETURNING m.permissions, u.email;

/* @name notConfirmPermissions */
DELETE FROM mail m WHERE m.id = :id!
RETURNING m.email;

/* @name getMail */
SELECT * FROM mail;

/* @name confirmStatus */
WITH delete_mail AS (
    DELETE FROM mail m
    WHERE m.id = :id!
    RETURNING m.email
),
update_confirm AS (
    UPDATE users u
    SET confirmation = :confirmation!
    FROM delete_mail d
    WHERE u.email = d.email
    RETURNING u.email, u.status, u.id
)
SELECT up.email, up.status, up.id FROM update_confirm up;

/* @name addPermissions */
WITH delete_mail AS (
    DELETE FROM mail m
    WHERE m.id = :id!
    RETURNING m.email
),
update_permissions AS (
    UPDATE moderators m
    SET permissions = :permissions!
    FROM users u, delete_mail d
    WHERE m.user_id = u.id
      AND u.email = d.email
    RETURNING u.email, m.permissions
)
SELECT up.email, up.permissions FROM update_permissions up;

/* @name sendToUpdateStatus */
WITH get_user AS (
    SELECT u.name, u.email
    FROM users u
    WHERE u.token = :token!
),
send_message AS (
    INSERT INTO mail (name, email, message, created_at, type, need_permissions)
    SELECT u.name, u.email, :message!, now(), 'update_status', NULL
    FROM get_user u
    RETURNING id
)
SELECT id FROM send_message;

/* @name deleteMail */
DELETE FROM mail WHERE id = :id! RETURNING email;

/* @name updateStatusToAdmin */
WITH delete_mail AS (
    DELETE FROM mail m
    WHERE m.id = :id!
    RETURNING m.email
),
update_confirm AS (
    UPDATE users u
    SET status = 'admin'
    FROM delete_mail d
    WHERE u.email = d.email
    RETURNING u.id, u.email
),
delete_moder AS (
    DELETE FROM moderators m
    USING update_confirm up
    WHERE m.user_id = up.id
    RETURNING m.user_id
)
SELECT dm.user_id, uc.email
FROM delete_moder dm
JOIN update_confirm uc ON uc.id = dm.user_id;

/* @name userBan */
UPDATE users SET is_blocked = :is_blocked! WHERE email = :email! RETURNING is_blocked;

/* @name addToModerators */
INSERT INTO moderators (user_id, permissions) VALUES (:user_id!, '{}') 
ON CONFLICT (user_id) DO UPDATE SET user_id = EXCLUDED.user_id, permissions = '{}'
RETURNING user_id;