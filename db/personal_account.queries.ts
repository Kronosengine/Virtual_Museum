/** Types generated for queries found in "db/personal_account.sql" */
import { PreparedQuery } from '@pgtyped/runtime';

export type stringArray = (string)[];

/** 'SelectPermissions' parameters type */
export interface ISelectPermissionsParams {
  token: string;
}

/** 'SelectPermissions' return type */
export interface ISelectPermissionsResult {
  permissions: stringArray;
}

/** 'SelectPermissions' query type */
export interface ISelectPermissionsQuery {
  params: ISelectPermissionsParams;
  result: ISelectPermissionsResult;
}

const selectPermissionsIR: any = {"usedParamSet":{"token":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":88,"b":94}]}],"statement":"SELECT m.permissions\nFROM moderators m\nJOIN users u ON m.user_id = u.id\nWHERE u.token = :token!"};

/**
 * Query generated from SQL:
 * ```
 * SELECT m.permissions
 * FROM moderators m
 * JOIN users u ON m.user_id = u.id
 * WHERE u.token = :token!
 * ```
 */
export const selectPermissions = new PreparedQuery<ISelectPermissionsParams,ISelectPermissionsResult>(selectPermissionsIR);


/** 'GetAllKeys' parameters type */
export type IGetAllKeysParams = void;

/** 'GetAllKeys' return type */
export interface IGetAllKeysResult {
  key: string;
}

/** 'GetAllKeys' query type */
export interface IGetAllKeysQuery {
  params: IGetAllKeysParams;
  result: IGetAllKeysResult;
}

const getAllKeysIR: any = {"usedParamSet":{},"params":[],"statement":"SELECT * FROM keys"};

/**
 * Query generated from SQL:
 * ```
 * SELECT * FROM keys
 * ```
 */
export const getAllKeys = new PreparedQuery<IGetAllKeysParams,IGetAllKeysResult>(getAllKeysIR);


/** 'SendMessageFromUser' parameters type */
export interface ISendMessageFromUserParams {
  message: string;
  permissions: stringArray;
  token: string;
}

/** 'SendMessageFromUser' return type */
export interface ISendMessageFromUserResult {
  id: number;
}

/** 'SendMessageFromUser' query type */
export interface ISendMessageFromUserQuery {
  params: ISendMessageFromUserParams;
  result: ISendMessageFromUserResult;
}

const sendMessageFromUserIR: any = {"usedParamSet":{"token":true,"message":true,"permissions":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":83,"b":89}]},{"name":"message","required":true,"transform":{"type":"scalar"},"locs":[{"a":220,"b":228}]},{"name":"permissions","required":true,"transform":{"type":"scalar"},"locs":[{"a":252,"b":264}]}],"statement":"WITH get_user AS (\n    SELECT u.name, u.email\n    FROM users u\n    WHERE u.token = :token!\n),\nsend_message AS (\n    INSERT INTO mail (name, email, message, created_at, type, need_permissions)\n    SELECT u.name, u.email, :message!, now(), 'permission', :permissions!\n    FROM get_user u\n    RETURNING id\n)\nSELECT id FROM send_message"};

/**
 * Query generated from SQL:
 * ```
 * WITH get_user AS (
 *     SELECT u.name, u.email
 *     FROM users u
 *     WHERE u.token = :token!
 * ),
 * send_message AS (
 *     INSERT INTO mail (name, email, message, created_at, type, need_permissions)
 *     SELECT u.name, u.email, :message!, now(), 'permission', :permissions!
 *     FROM get_user u
 *     RETURNING id
 * )
 * SELECT id FROM send_message
 * ```
 */
export const sendMessageFromUser = new PreparedQuery<ISendMessageFromUserParams,ISendMessageFromUserResult>(sendMessageFromUserIR);


/** 'GetModerators' parameters type */
export type IGetModeratorsParams = void;

/** 'GetModerators' return type */
export interface IGetModeratorsResult {
  email: string;
  is_blocked: boolean;
  name: string;
  permissions: stringArray;
}

/** 'GetModerators' query type */
export interface IGetModeratorsQuery {
  params: IGetModeratorsParams;
  result: IGetModeratorsResult;
}

const getModeratorsIR: any = {"usedParamSet":{},"params":[],"statement":"SELECT u.name, u.email, m.permissions, u.is_blocked FROM users u JOIN moderators m ON u.id = m.user_id WHERE status = 'moderator'"};

/**
 * Query generated from SQL:
 * ```
 * SELECT u.name, u.email, m.permissions, u.is_blocked FROM users u JOIN moderators m ON u.id = m.user_id WHERE status = 'moderator'
 * ```
 */
export const getModerators = new PreparedQuery<IGetModeratorsParams,IGetModeratorsResult>(getModeratorsIR);


/** 'UpdatePermissions' parameters type */
export interface IUpdatePermissionsParams {
  email: string;
  permissions: stringArray;
}

/** 'UpdatePermissions' return type */
export interface IUpdatePermissionsResult {
  email: string;
  permissions: stringArray;
}

/** 'UpdatePermissions' query type */
export interface IUpdatePermissionsQuery {
  params: IUpdatePermissionsParams;
  result: IUpdatePermissionsResult;
}

const updatePermissionsIR: any = {"usedParamSet":{"permissions":true,"email":true},"params":[{"name":"permissions","required":true,"transform":{"type":"scalar"},"locs":[{"a":38,"b":50}]},{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":102,"b":108}]}],"statement":"UPDATE moderators m\nSET permissions = :permissions!\nFROM users u\nWHERE m.user_id = u.id\nAND u.email = :email!\nRETURNING m.permissions, u.email"};

/**
 * Query generated from SQL:
 * ```
 * UPDATE moderators m
 * SET permissions = :permissions!
 * FROM users u
 * WHERE m.user_id = u.id
 * AND u.email = :email!
 * RETURNING m.permissions, u.email
 * ```
 */
export const updatePermissions = new PreparedQuery<IUpdatePermissionsParams,IUpdatePermissionsResult>(updatePermissionsIR);


/** 'NotConfirmPermissions' parameters type */
export interface INotConfirmPermissionsParams {
  id: number;
}

/** 'NotConfirmPermissions' return type */
export interface INotConfirmPermissionsResult {
  email: string;
}

/** 'NotConfirmPermissions' query type */
export interface INotConfirmPermissionsQuery {
  params: INotConfirmPermissionsParams;
  result: INotConfirmPermissionsResult;
}

const notConfirmPermissionsIR: any = {"usedParamSet":{"id":true},"params":[{"name":"id","required":true,"transform":{"type":"scalar"},"locs":[{"a":32,"b":35}]}],"statement":"DELETE FROM mail m WHERE m.id = :id!\nRETURNING m.email"};

/**
 * Query generated from SQL:
 * ```
 * DELETE FROM mail m WHERE m.id = :id!
 * RETURNING m.email
 * ```
 */
export const notConfirmPermissions = new PreparedQuery<INotConfirmPermissionsParams,INotConfirmPermissionsResult>(notConfirmPermissionsIR);


/** 'GetMail' parameters type */
export type IGetMailParams = void;

/** 'GetMail' return type */
export interface IGetMailResult {
  created_at: Date;
  email: string;
  id: number;
  message: string;
  name: string;
  need_permissions: stringArray | null;
  type: string;
}

/** 'GetMail' query type */
export interface IGetMailQuery {
  params: IGetMailParams;
  result: IGetMailResult;
}

const getMailIR: any = {"usedParamSet":{},"params":[],"statement":"SELECT * FROM mail"};

/**
 * Query generated from SQL:
 * ```
 * SELECT * FROM mail
 * ```
 */
export const getMail = new PreparedQuery<IGetMailParams,IGetMailResult>(getMailIR);


/** 'ConfirmStatus' parameters type */
export interface IConfirmStatusParams {
  confirmation: string;
  id: number;
}

/** 'ConfirmStatus' return type */
export interface IConfirmStatusResult {
  email: string;
  id: number;
  status: string;
}

/** 'ConfirmStatus' query type */
export interface IConfirmStatusQuery {
  params: IConfirmStatusParams;
  result: IConfirmStatusResult;
}

const confirmStatusIR: any = {"usedParamSet":{"id":true,"confirmation":true},"params":[{"name":"id","required":true,"transform":{"type":"scalar"},"locs":[{"a":62,"b":65}]},{"name":"confirmation","required":true,"transform":{"type":"scalar"},"locs":[{"a":154,"b":167}]}],"statement":"WITH delete_mail AS (\n    DELETE FROM mail m\n    WHERE m.id = :id!\n    RETURNING m.email\n),\nupdate_confirm AS (\n    UPDATE users u\n    SET confirmation = :confirmation!\n    FROM delete_mail d\n    WHERE u.email = d.email\n    RETURNING u.email, u.status, u.id\n)\nSELECT up.email, up.status, up.id FROM update_confirm up"};

/**
 * Query generated from SQL:
 * ```
 * WITH delete_mail AS (
 *     DELETE FROM mail m
 *     WHERE m.id = :id!
 *     RETURNING m.email
 * ),
 * update_confirm AS (
 *     UPDATE users u
 *     SET confirmation = :confirmation!
 *     FROM delete_mail d
 *     WHERE u.email = d.email
 *     RETURNING u.email, u.status, u.id
 * )
 * SELECT up.email, up.status, up.id FROM update_confirm up
 * ```
 */
export const confirmStatus = new PreparedQuery<IConfirmStatusParams,IConfirmStatusResult>(confirmStatusIR);


/** 'AddPermissions' parameters type */
export interface IAddPermissionsParams {
  id: number;
  permissions: stringArray;
}

/** 'AddPermissions' return type */
export interface IAddPermissionsResult {
  email: string;
  permissions: stringArray;
}

/** 'AddPermissions' query type */
export interface IAddPermissionsQuery {
  params: IAddPermissionsParams;
  result: IAddPermissionsResult;
}

const addPermissionsIR: any = {"usedParamSet":{"id":true,"permissions":true},"params":[{"name":"id","required":true,"transform":{"type":"scalar"},"locs":[{"a":62,"b":65}]},{"name":"permissions","required":true,"transform":{"type":"scalar"},"locs":[{"a":162,"b":174}]}],"statement":"WITH delete_mail AS (\n    DELETE FROM mail m\n    WHERE m.id = :id!\n    RETURNING m.email\n),\nupdate_permissions AS (\n    UPDATE moderators m\n    SET permissions = :permissions!\n    FROM users u, delete_mail d\n    WHERE m.user_id = u.id\n      AND u.email = d.email\n    RETURNING u.email, m.permissions\n)\nSELECT up.email, up.permissions FROM update_permissions up"};

/**
 * Query generated from SQL:
 * ```
 * WITH delete_mail AS (
 *     DELETE FROM mail m
 *     WHERE m.id = :id!
 *     RETURNING m.email
 * ),
 * update_permissions AS (
 *     UPDATE moderators m
 *     SET permissions = :permissions!
 *     FROM users u, delete_mail d
 *     WHERE m.user_id = u.id
 *       AND u.email = d.email
 *     RETURNING u.email, m.permissions
 * )
 * SELECT up.email, up.permissions FROM update_permissions up
 * ```
 */
export const addPermissions = new PreparedQuery<IAddPermissionsParams,IAddPermissionsResult>(addPermissionsIR);


/** 'SendToUpdateStatus' parameters type */
export interface ISendToUpdateStatusParams {
  message: string;
  token: string;
}

/** 'SendToUpdateStatus' return type */
export interface ISendToUpdateStatusResult {
  id: number;
}

/** 'SendToUpdateStatus' query type */
export interface ISendToUpdateStatusQuery {
  params: ISendToUpdateStatusParams;
  result: ISendToUpdateStatusResult;
}

const sendToUpdateStatusIR: any = {"usedParamSet":{"token":true,"message":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":83,"b":89}]},{"name":"message","required":true,"transform":{"type":"scalar"},"locs":[{"a":220,"b":228}]}],"statement":"WITH get_user AS (\n    SELECT u.name, u.email\n    FROM users u\n    WHERE u.token = :token!\n),\nsend_message AS (\n    INSERT INTO mail (name, email, message, created_at, type, need_permissions)\n    SELECT u.name, u.email, :message!, now(), 'update_status', NULL\n    FROM get_user u\n    RETURNING id\n)\nSELECT id FROM send_message"};

/**
 * Query generated from SQL:
 * ```
 * WITH get_user AS (
 *     SELECT u.name, u.email
 *     FROM users u
 *     WHERE u.token = :token!
 * ),
 * send_message AS (
 *     INSERT INTO mail (name, email, message, created_at, type, need_permissions)
 *     SELECT u.name, u.email, :message!, now(), 'update_status', NULL
 *     FROM get_user u
 *     RETURNING id
 * )
 * SELECT id FROM send_message
 * ```
 */
export const sendToUpdateStatus = new PreparedQuery<ISendToUpdateStatusParams,ISendToUpdateStatusResult>(sendToUpdateStatusIR);


/** 'DeleteMail' parameters type */
export interface IDeleteMailParams {
  id: number;
}

/** 'DeleteMail' return type */
export interface IDeleteMailResult {
  email: string;
}

/** 'DeleteMail' query type */
export interface IDeleteMailQuery {
  params: IDeleteMailParams;
  result: IDeleteMailResult;
}

const deleteMailIR: any = {"usedParamSet":{"id":true},"params":[{"name":"id","required":true,"transform":{"type":"scalar"},"locs":[{"a":28,"b":31}]}],"statement":"DELETE FROM mail WHERE id = :id! RETURNING email"};

/**
 * Query generated from SQL:
 * ```
 * DELETE FROM mail WHERE id = :id! RETURNING email
 * ```
 */
export const deleteMail = new PreparedQuery<IDeleteMailParams,IDeleteMailResult>(deleteMailIR);


/** 'UpdateStatusToAdmin' parameters type */
export interface IUpdateStatusToAdminParams {
  id: number;
}

/** 'UpdateStatusToAdmin' return type */
export interface IUpdateStatusToAdminResult {
  email: string;
  user_id: number;
}

/** 'UpdateStatusToAdmin' query type */
export interface IUpdateStatusToAdminQuery {
  params: IUpdateStatusToAdminParams;
  result: IUpdateStatusToAdminResult;
}

const updateStatusToAdminIR: any = {"usedParamSet":{"id":true},"params":[{"name":"id","required":true,"transform":{"type":"scalar"},"locs":[{"a":62,"b":65}]}],"statement":"WITH delete_mail AS (\n    DELETE FROM mail m\n    WHERE m.id = :id!\n    RETURNING m.email\n),\nupdate_confirm AS (\n    UPDATE users u\n    SET status = 'admin'\n    FROM delete_mail d\n    WHERE u.email = d.email\n    RETURNING u.id, u.email\n),\ndelete_moder AS (\n    DELETE FROM moderators m\n    USING update_confirm up\n    WHERE m.user_id = up.id\n    RETURNING m.user_id\n)\nSELECT dm.user_id, uc.email\nFROM delete_moder dm\nJOIN update_confirm uc ON uc.id = dm.user_id"};

/**
 * Query generated from SQL:
 * ```
 * WITH delete_mail AS (
 *     DELETE FROM mail m
 *     WHERE m.id = :id!
 *     RETURNING m.email
 * ),
 * update_confirm AS (
 *     UPDATE users u
 *     SET status = 'admin'
 *     FROM delete_mail d
 *     WHERE u.email = d.email
 *     RETURNING u.id, u.email
 * ),
 * delete_moder AS (
 *     DELETE FROM moderators m
 *     USING update_confirm up
 *     WHERE m.user_id = up.id
 *     RETURNING m.user_id
 * )
 * SELECT dm.user_id, uc.email
 * FROM delete_moder dm
 * JOIN update_confirm uc ON uc.id = dm.user_id
 * ```
 */
export const updateStatusToAdmin = new PreparedQuery<IUpdateStatusToAdminParams,IUpdateStatusToAdminResult>(updateStatusToAdminIR);


/** 'UserBan' parameters type */
export interface IUserBanParams {
  email: string;
  is_blocked: boolean;
}

/** 'UserBan' return type */
export interface IUserBanResult {
  is_blocked: boolean;
}

/** 'UserBan' query type */
export interface IUserBanQuery {
  params: IUserBanParams;
  result: IUserBanResult;
}

const userBanIR: any = {"usedParamSet":{"is_blocked":true,"email":true},"params":[{"name":"is_blocked","required":true,"transform":{"type":"scalar"},"locs":[{"a":30,"b":41}]},{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":57,"b":63}]}],"statement":"UPDATE users SET is_blocked = :is_blocked! WHERE email = :email! RETURNING is_blocked"};

/**
 * Query generated from SQL:
 * ```
 * UPDATE users SET is_blocked = :is_blocked! WHERE email = :email! RETURNING is_blocked
 * ```
 */
export const userBan = new PreparedQuery<IUserBanParams,IUserBanResult>(userBanIR);


/** 'AddToModerators' parameters type */
export interface IAddToModeratorsParams {
  user_id: number;
}

/** 'AddToModerators' return type */
export interface IAddToModeratorsResult {
  user_id: number;
}

/** 'AddToModerators' query type */
export interface IAddToModeratorsQuery {
  params: IAddToModeratorsParams;
  result: IAddToModeratorsResult;
}

const addToModeratorsIR: any = {"usedParamSet":{"user_id":true},"params":[{"name":"user_id","required":true,"transform":{"type":"scalar"},"locs":[{"a":54,"b":62}]}],"statement":"INSERT INTO moderators (user_id, permissions) VALUES (:user_id!, '{}') \nON CONFLICT (user_id) DO UPDATE SET user_id = EXCLUDED.user_id, permissions = '{}'\nRETURNING user_id"};

/**
 * Query generated from SQL:
 * ```
 * INSERT INTO moderators (user_id, permissions) VALUES (:user_id!, '{}') 
 * ON CONFLICT (user_id) DO UPDATE SET user_id = EXCLUDED.user_id, permissions = '{}'
 * RETURNING user_id
 * ```
 */
export const addToModerators = new PreparedQuery<IAddToModeratorsParams,IAddToModeratorsResult>(addToModeratorsIR);


