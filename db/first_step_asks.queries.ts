/** Types generated for queries found in "db/first_step_asks.sql" */
import { PreparedQuery } from '@pgtyped/runtime';

/** 'SelectUserToEmail' parameters type */
export interface ISelectUserToEmailParams {
  email: string;
}

/** 'SelectUserToEmail' return type */
export interface ISelectUserToEmailResult {
  confirmation: string;
  email: string;
  id: number;
  is_blocked: boolean;
  name: string;
  password: string;
  status: string;
  token: string;
}

/** 'SelectUserToEmail' query type */
export interface ISelectUserToEmailQuery {
  params: ISelectUserToEmailParams;
  result: ISelectUserToEmailResult;
}

const selectUserToEmailIR: any = {"usedParamSet":{"email":true},"params":[{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":34,"b":40}]}],"statement":"SELECT * FROM users WHERE email = :email!"};

/**
 * Query generated from SQL:
 * ```
 * SELECT * FROM users WHERE email = :email!
 * ```
 */
export const selectUserToEmail = new PreparedQuery<ISelectUserToEmailParams,ISelectUserToEmailResult>(selectUserToEmailIR);


/** 'CheckUser' parameters type */
export interface ICheckUserParams {
  email: string;
}

/** 'CheckUser' return type */
export interface ICheckUserResult {
  exists: boolean | null;
}

/** 'CheckUser' query type */
export interface ICheckUserQuery {
  params: ICheckUserParams;
  result: ICheckUserResult;
}

const checkUserIR: any = {"usedParamSet":{"email":true},"params":[{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":48,"b":54}]}],"statement":"SELECT EXISTS(SELECT 1 FROM users WHERE email = :email!) AS exists"};

/**
 * Query generated from SQL:
 * ```
 * SELECT EXISTS(SELECT 1 FROM users WHERE email = :email!) AS exists
 * ```
 */
export const checkUser = new PreparedQuery<ICheckUserParams,ICheckUserResult>(checkUserIR);


/** 'AddInWaitingAndSendCode' parameters type */
export interface IAddInWaitingAndSendCodeParams {
  code: string;
  email: string;
  name: string;
  password: string;
  status: string;
  token: string;
}

/** 'AddInWaitingAndSendCode' return type */
export interface IAddInWaitingAndSendCodeResult {
  expires_at: Date;
  token: string;
}

/** 'AddInWaitingAndSendCode' query type */
export interface IAddInWaitingAndSendCodeQuery {
  params: IAddInWaitingAndSendCodeParams;
  result: IAddInWaitingAndSendCodeResult;
}

const addInWaitingAndSendCodeIR: any = {"usedParamSet":{"token":true,"name":true,"email":true,"password":true,"status":true,"code":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":103,"b":109}]},{"name":"name","required":true,"transform":{"type":"scalar"},"locs":[{"a":112,"b":117}]},{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":120,"b":126}]},{"name":"password","required":true,"transform":{"type":"scalar"},"locs":[{"a":129,"b":138}]},{"name":"status","required":true,"transform":{"type":"scalar"},"locs":[{"a":141,"b":148}]},{"name":"code","required":true,"transform":{"type":"scalar"},"locs":[{"a":432,"b":437}]}],"statement":"WITH add_waiting AS (\n    INSERT INTO waiting_users (token, name, email, password, status)\n    VALUES (:token!, :name!, :email!, :password!, :status!)\n    ON CONFLICT (email) DO UPDATE SET\n        name = EXCLUDED.name,\n        email = EXCLUDED.email,\n        password = EXCLUDED.password,\n        status = EXCLUDED.status\n    RETURNING token\n),\nadd_code AS (\n    INSERT INTO code (token, code, expires_at, is_old)\n    SELECT token, :code!, now() + interval '2 minutes', false\n    FROM add_waiting\n    ON CONFLICT (token) DO UPDATE SET\n        code = EXCLUDED.code,\n        expires_at = EXCLUDED.expires_at,\n        is_old = EXCLUDED.is_old\n    RETURNING token, expires_at\n)\nSELECT token, expires_at FROM add_code"};

/**
 * Query generated from SQL:
 * ```
 * WITH add_waiting AS (
 *     INSERT INTO waiting_users (token, name, email, password, status)
 *     VALUES (:token!, :name!, :email!, :password!, :status!)
 *     ON CONFLICT (email) DO UPDATE SET
 *         name = EXCLUDED.name,
 *         email = EXCLUDED.email,
 *         password = EXCLUDED.password,
 *         status = EXCLUDED.status
 *     RETURNING token
 * ),
 * add_code AS (
 *     INSERT INTO code (token, code, expires_at, is_old)
 *     SELECT token, :code!, now() + interval '2 minutes', false
 *     FROM add_waiting
 *     ON CONFLICT (token) DO UPDATE SET
 *         code = EXCLUDED.code,
 *         expires_at = EXCLUDED.expires_at,
 *         is_old = EXCLUDED.is_old
 *     RETURNING token, expires_at
 * )
 * SELECT token, expires_at FROM add_code
 * ```
 */
export const addInWaitingAndSendCode = new PreparedQuery<IAddInWaitingAndSendCodeParams,IAddInWaitingAndSendCodeResult>(addInWaitingAndSendCodeIR);


/** 'SelectCode' parameters type */
export interface ISelectCodeParams {
  token: string;
}

/** 'SelectCode' return type */
export interface ISelectCodeResult {
  code: string;
  expires_at: Date;
  is_old: boolean;
  token: string;
}

/** 'SelectCode' query type */
export interface ISelectCodeQuery {
  params: ISelectCodeParams;
  result: ISelectCodeResult;
}

const selectCodeIR: any = {"usedParamSet":{"token":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":33,"b":39}]}],"statement":"SELECT * FROM code WHERE token = :token!"};

/**
 * Query generated from SQL:
 * ```
 * SELECT * FROM code WHERE token = :token!
 * ```
 */
export const selectCode = new PreparedQuery<ISelectCodeParams,ISelectCodeResult>(selectCodeIR);


/** 'UpdateTokenCode' parameters type */
export interface IUpdateTokenCodeParams {
  code: string;
  token: string;
}

/** 'UpdateTokenCode' return type */
export interface IUpdateTokenCodeResult {
  email: string;
}

/** 'UpdateTokenCode' query type */
export interface IUpdateTokenCodeQuery {
  params: IUpdateTokenCodeParams;
  result: IUpdateTokenCodeResult;
}

const updateTokenCodeIR: any = {"usedParamSet":{"code":true,"token":true},"params":[{"name":"code","required":true,"transform":{"type":"scalar"},"locs":[{"a":29,"b":34}]},{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":140,"b":146}]}],"statement":"UPDATE code c\nSET\n    code = :code!,\n    expires_at = now() + interval '2 minutes',\n    is_old = false\nFROM waiting_users w\nWHERE c.token = :token!\n  AND w.token = c.token\nRETURNING w.email"};

/**
 * Query generated from SQL:
 * ```
 * UPDATE code c
 * SET
 *     code = :code!,
 *     expires_at = now() + interval '2 minutes',
 *     is_old = false
 * FROM waiting_users w
 * WHERE c.token = :token!
 *   AND w.token = c.token
 * RETURNING w.email
 * ```
 */
export const updateTokenCode = new PreparedQuery<IUpdateTokenCodeParams,IUpdateTokenCodeResult>(updateTokenCodeIR);


/** 'DeleteWaiting' parameters type */
export interface IDeleteWaitingParams {
  email: string;
}

/** 'DeleteWaiting' return type */
export interface IDeleteWaitingResult {
  email: string;
}

/** 'DeleteWaiting' query type */
export interface IDeleteWaitingQuery {
  params: IDeleteWaitingParams;
  result: IDeleteWaitingResult;
}

const deleteWaitingIR: any = {"usedParamSet":{"email":true},"params":[{"name":"email","required":true,"transform":{"type":"scalar"},"locs":[{"a":40,"b":46}]}],"statement":"DELETE FROM waiting_users WHERE email = :email! RETURNING email"};

/**
 * Query generated from SQL:
 * ```
 * DELETE FROM waiting_users WHERE email = :email! RETURNING email
 * ```
 */
export const deleteWaiting = new PreparedQuery<IDeleteWaitingParams,IDeleteWaitingResult>(deleteWaitingIR);


/** 'UpdatePasswordAndDeleteWaiting' parameters type */
export interface IUpdatePasswordAndDeleteWaitingParams {
  token: string;
}

/** 'UpdatePasswordAndDeleteWaiting' return type */
export interface IUpdatePasswordAndDeleteWaitingResult {
  token: string;
}

/** 'UpdatePasswordAndDeleteWaiting' query type */
export interface IUpdatePasswordAndDeleteWaitingQuery {
  params: IUpdatePasswordAndDeleteWaitingParams;
  result: IUpdatePasswordAndDeleteWaitingResult;
}

const updatePasswordAndDeleteWaitingIR: any = {"usedParamSet":{"token":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":96,"b":102}]}],"statement":"WITH candidate AS (\n    SELECT w.token, w.password\n    FROM waiting_users w\n    WHERE w.token = :token!\n),\nupdate_pass AS (\n    UPDATE users u\n    SET password = c.password\n    FROM candidate c\n    WHERE u.token = c.token\n    RETURNING u.token\n),\ndelete_waiting AS (\n    DELETE FROM waiting_users w\n    USING candidate c\n    WHERE w.token = c.token\n    RETURNING w.token\n)\nSELECT token FROM update_pass"};

/**
 * Query generated from SQL:
 * ```
 * WITH candidate AS (
 *     SELECT w.token, w.password
 *     FROM waiting_users w
 *     WHERE w.token = :token!
 * ),
 * update_pass AS (
 *     UPDATE users u
 *     SET password = c.password
 *     FROM candidate c
 *     WHERE u.token = c.token
 *     RETURNING u.token
 * ),
 * delete_waiting AS (
 *     DELETE FROM waiting_users w
 *     USING candidate c
 *     WHERE w.token = c.token
 *     RETURNING w.token
 * )
 * SELECT token FROM update_pass
 * ```
 */
export const updatePasswordAndDeleteWaiting = new PreparedQuery<IUpdatePasswordAndDeleteWaitingParams,IUpdatePasswordAndDeleteWaitingResult>(updatePasswordAndDeleteWaitingIR);


/** 'ConfirmAndRegisterUserWithApplication' parameters type */
export interface IConfirmAndRegisterUserWithApplicationParams {
  message: string;
  token: string;
}

/** 'ConfirmAndRegisterUserWithApplication' return type */
export interface IConfirmAndRegisterUserWithApplicationResult {
  id: number;
  status: string;
}

/** 'ConfirmAndRegisterUserWithApplication' query type */
export interface IConfirmAndRegisterUserWithApplicationQuery {
  params: IConfirmAndRegisterUserWithApplicationParams;
  result: IConfirmAndRegisterUserWithApplicationResult;
}

const confirmAndRegisterUserWithApplicationIR: any = {"usedParamSet":{"token":true,"message":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":123,"b":129}]},{"name":"message","required":true,"transform":{"type":"scalar"},"locs":[{"a":847,"b":855}]}],"statement":"WITH candidate AS (\n    SELECT w.token, w.name, w.email, w.password, w.status\n    FROM waiting_users w\n    WHERE w.token = :token!\n      AND NOT EXISTS (\n          SELECT 1 FROM users u WHERE u.email = w.email\n      )\n),\ndeleted_waiting AS (\n    DELETE FROM waiting_users w\n    USING candidate c\n    WHERE w.token = c.token\n    RETURNING c.token, c.name, c.email, c.password, c.status\n),\ninserted_user AS (\n    INSERT INTO users (token, name, email, password, status, confirmation)\n    SELECT\n        d.token,\n        d.name,\n        d.email,\n        d.password,\n        d.status,\n        'under_consideration'\n    FROM deleted_waiting d\n    ON CONFLICT (email) DO NOTHING\n    RETURNING id, email, name, status\n),\ninserted_mail AS (\n    INSERT INTO mail (email, name, message, created_at, type)\n    SELECT\n        u.email,\n        u.name,\n        :message!,\n        now(),\n        'status'\n    FROM inserted_user u\n    RETURNING id\n)\nSELECT id, status FROM inserted_user"};

/**
 * Query generated from SQL:
 * ```
 * WITH candidate AS (
 *     SELECT w.token, w.name, w.email, w.password, w.status
 *     FROM waiting_users w
 *     WHERE w.token = :token!
 *       AND NOT EXISTS (
 *           SELECT 1 FROM users u WHERE u.email = w.email
 *       )
 * ),
 * deleted_waiting AS (
 *     DELETE FROM waiting_users w
 *     USING candidate c
 *     WHERE w.token = c.token
 *     RETURNING c.token, c.name, c.email, c.password, c.status
 * ),
 * inserted_user AS (
 *     INSERT INTO users (token, name, email, password, status, confirmation)
 *     SELECT
 *         d.token,
 *         d.name,
 *         d.email,
 *         d.password,
 *         d.status,
 *         'under_consideration'
 *     FROM deleted_waiting d
 *     ON CONFLICT (email) DO NOTHING
 *     RETURNING id, email, name, status
 * ),
 * inserted_mail AS (
 *     INSERT INTO mail (email, name, message, created_at, type)
 *     SELECT
 *         u.email,
 *         u.name,
 *         :message!,
 *         now(),
 *         'status'
 *     FROM inserted_user u
 *     RETURNING id
 * )
 * SELECT id, status FROM inserted_user
 * ```
 */
export const confirmAndRegisterUserWithApplication = new PreparedQuery<IConfirmAndRegisterUserWithApplicationParams,IConfirmAndRegisterUserWithApplicationResult>(confirmAndRegisterUserWithApplicationIR);


/** 'DeleteFromWaitingToToken' parameters type */
export interface IDeleteFromWaitingToTokenParams {
  token: string;
}

/** 'DeleteFromWaitingToToken' return type */
export interface IDeleteFromWaitingToTokenResult {
  token: string;
}

/** 'DeleteFromWaitingToToken' query type */
export interface IDeleteFromWaitingToTokenQuery {
  params: IDeleteFromWaitingToTokenParams;
  result: IDeleteFromWaitingToTokenResult;
}

const deleteFromWaitingToTokenIR: any = {"usedParamSet":{"token":true},"params":[{"name":"token","required":true,"transform":{"type":"scalar"},"locs":[{"a":40,"b":46}]}],"statement":"DELETE FROM waiting_users WHERE token = :token!\nRETURNING token"};

/**
 * Query generated from SQL:
 * ```
 * DELETE FROM waiting_users WHERE token = :token!
 * RETURNING token
 * ```
 */
export const deleteFromWaitingToToken = new PreparedQuery<IDeleteFromWaitingToTokenParams,IDeleteFromWaitingToTokenResult>(deleteFromWaitingToTokenIR);


/** 'UpdateTokenOld' parameters type */
export type IUpdateTokenOldParams = void;

/** 'UpdateTokenOld' return type */
export type IUpdateTokenOldResult = void;

/** 'UpdateTokenOld' query type */
export interface IUpdateTokenOldQuery {
  params: IUpdateTokenOldParams;
  result: IUpdateTokenOldResult;
}

const updateTokenOldIR: any = {"usedParamSet":{},"params":[],"statement":"UPDATE code SET is_old = true\nWHERE expires_at <= now() AND is_old = false"};

/**
 * Query generated from SQL:
 * ```
 * UPDATE code SET is_old = true
 * WHERE expires_at <= now() AND is_old = false
 * ```
 */
export const updateTokenOld = new PreparedQuery<IUpdateTokenOldParams,IUpdateTokenOldResult>(updateTokenOldIR);


