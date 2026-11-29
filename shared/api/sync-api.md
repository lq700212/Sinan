# 司南 · 局域网同步 API 契约（唯一真源）

> 桌面端 `Sinan.App/Services/SyncServer.cs` 与手机端 `mobile/lib/data/sync_client.dart`
> 都按本文件实现，**不各写一份协议**。改协议先改这里，再同时改两端。

## 1. 传输与鉴权

| 项 | 约定 |
|---|---|
| 协议 | HTTP/1.1，JSON UTF-8（附件上传为原始字节） |
| 地址 | `http://<桌面端局域网 IP>:5180`，仅监听局域网，无 TLS |
| 鉴权 | `Authorization: Bearer <token>`；`/api/ping`、`/api/pair`、`/api/auth/register` 除外 |
| token | 配对时一次性下发，手机端存本机；桌面端只存 `SHA-256(token)` |
| 错误 | 统一 `{"ok":false,"error":"<code>","message":"<中文可读>"}` + 4xx/5xx |
| 幂等 | 上行操作带 `clientOpId`，桌面端 `sync_receipts` 去重，重发返回上次结果 |
| 版本 | 所有可同步实体带 `version`；上行必须带 `baseVersion`，不一致即冲突 |

服务端只监听局域网，不做公网穿透、不做 HTTPS。手机端 Android 清单已允许明文 HTTP。

## 2. 端点一览

| 方法 | 路径 | 鉴权 | 用途 |
|---|---|---|---|
| GET | `/api/ping` | 否 | 探测地址、读取服务名与协议版本 |
| POST | `/api/pair` | 否 | 用 6 位配对码换 deviceId + token |
| POST | `/api/auth/register` | 否 | 手机端注册新账号，写入桌面主库 `users` |
| POST | `/api/auth/change-password` | 是 | 修改账号密码（校验旧密码，桌面主库重哈希） |
| POST | `/api/auth/update-name` | 是 | 修改账号昵称（桌面主库为准，随 pull users 下发） |
| GET | `/api/avatars/{userId}` | 是 | 下载头像文件字节（`users.avatar` 指向的文件） |
| POST | `/api/avatars/{employeeNo}` | 是 | 上传头像（≤2 MB，桌面落盘 `avatars/` 并更新 `users.avatar`） |
| POST | `/api/sync/push` | 是 | 上行一批业务操作（新建/阶段/状态/评论） |
| GET | `/api/sync/pull?cursor=N&limit=200` | 是 | 按 `change_log.seq` 拉增量（响应含全量 `users`） |
| POST | `/api/attachments/{issueId}/{attachmentId}` | 是 | 上传一张照片的原始字节 |
| GET | `/api/attachments/{attachmentId}` | 是 | 下载附件字节（当前手机端不下行照片） |

## 3. GET /api/ping

响应 200：

```json
{
  "ok": true,
  "app": "sinan",
  "protocol": 2,
  "serverName": "司南 · 桌面端",
  "desktopVersion": "0.0.11",
  "time": "2026-11-26T09:41:00.000Z"
}
```

手机端用 `app == "sinan"` 与 `protocol == 2` 判断地址是否为本系统服务，
不把任意 HTTP 200 当成"已连接"。

## 4. POST /api/pair

请求：

```json
{
  "code": "824716",
  "deviceName": "Pixel 7",
  "platform": "android",
  "employeeNo": "dev"
}
```

- `code`：桌面端设置页生成的 6 位数字，10 分钟有效、一次性。
- `deviceName`：手机型号或用户可改的设备名，用于桌面端设备列表。
- `employeeNo`：手机端当前登录账号（任意有效账号，如 `admin` / `dev` / 自注册工号），写入设备记录供审计；匹配不到用户时留空，不影响配对。
- `platform`：`android` / `ios`。

成功 200：

```json
{
  "ok": true,
  "deviceId": "DEV-9f2c...",
  "token": "v1_...",
  "serverName": "司南 · 桌面端",
  "protocol": 2,
  "pairedAt": "2026-11-26T09:41:00.000Z"
}
```

失败 400：`pair_code_invalid`（不存在/已用/过期）、`pair_code_expired`。
失败 409：`device_limit`（当前最多 8 台，需在桌面端先移除旧设备）。

### 4.1 二维码配对载荷（桌面端生成 / 手机端扫描）

桌面端在生成 6 位配对码后，把「服务器地址 + 配对码」编码成二维码；手机端
「同步中心 → 扫码配对」扫描后直接调用 `POST /api/pair`，不需要手输地址和数字码。

二维码内容固定为 URI（UTF-8）：

```
sinan://pair?v=1&url=http%3A%2F%2F192.168.0.89%3A5180&code=824716
```

| 参数 | 必填 | 说明 |
|---|---|---|
| `v` | 是 | 载荷版本，当前 `1`；手机端不认识的版本直接提示"桌面端版本不兼容" |
| `url` | 是 | 桌面端监听地址，URL 编码；等价于手机端手输的 `192.168.0.89:5180` |
| `code` | 是 | 6 位一次性配对码，10 分钟有效、只可使用一次 |

约束：

- 二维码只承载**地址与一次性码**，**不含 token**；token 仍只在 `/api/pair` 成功响应里下发。
- 配对码语义、有效期、设备上限与第 4 节完全一致，二维码不是第二套配对机制。
- 手机端扫码后仍先 `GET /api/ping` 校验 `app=sinan` / `protocol=2`，再调用 `/api/pair`。
- 手输地址 + 配对码作为兜底保留，扫码失败时仍可手动完成配对。

## 5. POST /api/auth/register

手机端登录页的注册入口调用；桌面端登录窗注册不走网络（直写本地主库）。
**无鉴权**：局域网内部工具，可注册性即产品语义；服务只监听局域网，不暴露公网。

请求：

```json
{
  "employeeNo": "wangl",
  "name": "王工",
  "password": "sinan123"
}
```

校验（桌面端执行，失败返回对应 4xx）：

| 校验 | 失败码 | 说明 |
|---|---|---|
| 工号格式 | `employee_invalid` | 3–32 位，仅字母/数字/下划线 |
| 工号查重 | `employee_exists` | `COLLATE NOCASE` 不区分大小写，`DEV` 也算占用 `dev` |
| 保留名单 | `employee_reserved` | `dev` / `admin`（含大小写变体）为内置账号，禁止注册 |
| 姓名非空 | `name_invalid` | 去空白后非空 |
| 密码强度 | `password_weak` | ≥ 6 位 |

成功 200：新账号 role 固定 `engineer`（工程师）、`active=1`，返回：

```json
{
  "ok": true,
  "user": {
    "id": "USR-a1b2...",
    "employeeNo": "wangl",
    "name": "王工",
    "role": "engineer",
    "active": 1
  }
}
```

手机端收到成功后把该用户 upsert 进本地 users 表并自动登录；同时该账号会随
下一次 pull 的 `users` 下发到所有设备。

## 6. POST /api/auth/change-password

需设备 token 鉴权（已配对设备才能调用）。账号唯一真源在桌面主库：改密直接改主库，
手机端本地副本随 pull 的 `users` 全量对齐。

请求：

```json
{
  "employeeNo": "wangl",
  "oldPassword": "sinan123",
  "newPassword": "sinan456"
}
```

校验：旧密码 PBKDF2 验证失败 → 401 `password_wrong`；新密码 < 6 位 → 400
`password_weak`；工号不存在 → 404 `user_not_found`。

成功 200：

```json
{
  "ok": true,
  "passwordHash": "pbkdf2$120000$<salt_b64>$<hash_b64>"
}
```

- 返回 `passwordHash` 让发起设备立即更新本地副本（不必等下一次 pull）。
- 其他已配对设备在下一次 pull `users` 后拿到新哈希，旧密码随即失效。

## 6.1 POST /api/auth/update-name

修改账号昵称（`users.name`，即界面各处显示的名字）。需设备 token 鉴权。
昵称规则：去空白后非空、≤32 字符；违规返回 400 `name_invalid`。

请求：

```json
{ "employeeNo": "wangl", "name": "王工" }
```

成功 200：

```json
{ "ok": true }
```

## 6.2 头像（GET / POST /api/avatars）

头像文件统一存桌面端 `avatars/` 目录，`users.avatar` 存文件名（如
`USR-dev.png`，相对 `avatars/`）；`avatar` 为空表示未设置头像（两端显示首字
占位圆）。昵称与头像可随时修改，随 pull `users` 全量对齐。

- `POST /api/avatars/{employeeNo}`：Body 原始字节（PNG/JPEG，≤2 MB），token 鉴权；
  桌面端写 `avatars/{userId}{ext}`（按 Content-Type 定扩展名）、更新 `users.avatar`，
  返回 `{ "ok": true, "avatar": "USR-xxx.png" }`。错误：`avatar_too_large` /
  `user_not_found`。
- `GET /api/avatars/{userId}`：返回文件字节（token 鉴权）；未设置返回 404 `not_found`。
- 手机端 pull `users` 后，对比本地缓存的 avatar 文件名：变化了才下载（幂等，避免
  每次 pull 都拉头像）。

pull `users` 的行字段增加 `avatar`（文件名，空串 = 未设置）。

## 7. POST /api/sync/push

请求：

```json
{
  "operations": [
    {
      "clientOpId": 123,
      "entity": "issue",
      "entityId": "local-1732600000000000",
      "op": "create",
      "baseVersion": 0,
      "clientTime": "2026-11-26T09:38:00.000Z",
      "payload": {
        "seq_no": "L001",
        "machine_code": "P7391106",
        "title": "夹爪等待超时",
        "solution": "",
        "status": "装配中",
        "stage_code": "assembly",
        "owner_text": "张工",
        "due_raw": "11.28",
        "start_at": "2026-11-26T09:30:00.000Z",
        "end_at": ""
      }
    }
  ]
}
```

支持的操作：

| entity | op | payload | 说明 |
|---|---|---|---|
| `issue` | `create` | 见上 | 手机新建问题；桌面端重编 `seq_no`（L001 占位作废）。`start_at` / `end_at` 为 UTC ISO（可空串），桌面端原样落库，不做时区换算 |
| `issue_stage` | `upsert` | `owner_text` / `due_raw` / `due_date` / `state` / `actual_date` / `remark` | `entityId` 形如 `<issueId>:<stageCode>` |
| `issue` | `status` | `{"status":"设计中"}` | 人工覆盖状态 |
| `issue` | `comment` | `{"author":"张工","body":"...","created_at":"2026-11-29T08:30:00.000"}` | 追加现场评论；`created_at` 是手机端本地时间，桌面端**沿用该时间落库**——下行快照里这条评论与手机本地行 (author, body, created_at) 指纹一致，手机端按指纹去重，同一条评论不会显示两遍。缺省时桌面端用服务器时间 |
| `attachment` | `upload` | — | **不放进 push**，由手机端单独走附件端点 |

响应 200：

```json
{
  "ok": true,
  "results": [
    {
      "clientOpId": 123,
      "status": "applied",
      "serverId": "local-1732600000000000",
      "serverVersion": 1,
      "seqNo": "037",
      "message": ""
    },
    {
      "clientOpId": 124,
      "status": "conflict",
      "serverVersion": 4,
      "serverPayload": { "owner_text": "李工", "due_raw": "11.30", "version": 4 },
      "message": "阶段已被桌面端修改"
    }
  ]
}
```

`status`：

- `applied`：已写入，`serverVersion` 是最新版本；手机端更新本地 version。
- `conflict`：`baseVersion` 落后，`serverPayload` 是桌面端当前值；**手机端必须人工选一边**，
  不得静默覆盖。
- `rejected`：数据不合法（问题不存在、机台号为空等），`message` 说明原因，操作留在队列。
- `duplicate`：同一 `clientOpId` **已 applied** 的操作重发，返回上次 applied 结果。

**回执语义**：只有 `applied` 写幂等回执。`conflict` 与 `rejected` 不写——重发同一
`clientOpId` 会重新评估：conflict 重发仍返回 conflict（桌面端若已再变更，则返回新的
桌面值），保证"响应在网络中丢失后重放"的场景不会把冲突打包成 duplicate 而被手机端
静默结算；rejected 重发给用户修正数据的机会。

冲突语义：同一问题两端都改 → 只有手机端会收到 `conflict`（桌面端是主库，先写先赢）；
手机端展示"保留手机 / 保留桌面"：
- 保留手机：用 `serverVersion` 作为新的 `baseVersion` 重发；
- 保留桌面：用 `serverPayload` 覆盖本地，操作标记已结算。

## 8. GET /api/sync/pull

请求：`GET /api/sync/pull?cursor=0&limit=200`（`cursor` 是上次响应里的 `cursor`）。

响应 200：

```json
{
  "ok": true,
  "cursor": 128,
  "hasMore": false,
  "users": [
    {
      "id": "USR-admin",
      "employeeNo": "admin",
      "name": "管理员",
      "passwordHash": "pbkdf2$120000$<salt_b64>$<hash_b64>",
      "role": "admin",
      "avatar": "",
      "dept": "信息部",
      "phone": "",
      "active": 1,
      "updatedAt": "2026-11-26T09:41:00.000Z"
    }
  ],
  "changes": [
    {
      "seq": 127,
      "entity": "issue",
      "entityId": "ISS-0001",
      "op": "upsert",
      "createdAt": "2026-11-26T09:40:00.000Z",
      "payload": {
        "id": "ISS-0001",
        "seqNo": "001",
        "machineCode": "P7391101",
        "title": "……",
        "status": "设计中",
        "version": 5,
        "stages": [ { "code": "plan", "ownerText": "张工", "dueRaw": "11.20", "state": "done", "version": 2 } ]
      }
    }
  ]
}
```

- `payload` 是桌面端 `Issue` 的 camelCase JSON（含 `stages`、`attachments` 元数据）。
  `startAt` / `endAt` 是问题级"实际开始/结束时间"（UTC ISO，可空）；桌面端把问题状态
  改为 `已关闭` 且 `endAt` 为空时，会自动补成关闭时刻（手机端收到快照后以桌面值为准）。
- `op = delete` 时 `payload` 只含 `id` 与 `deletedAt`。
- `users` 是**每次 pull 全量下发**的账号快照（不参与 cursor 增量），手机端按 `id` 幂等
  upsert 本地副本，用于离线登录校验。含 `passwordHash`（PBKDF2 串）：手机端拿它做
  本地密码验证；前提是服务只监听局域网、无 TLS（见第 1 节），哈希泄露风险与整个
  局域网明文 HTTP 模型一致。`developer` 角色的后门账号同样下发（手机端可用 dev 登录）。
- 服务端排除本设备自己推送产生的变更，避免回声。
- 手机端按 `cursor` 持久化；断网重来不丢增量。
- 手机端本地存在同一实体的未同步操作时，不直接覆盖，写本地 `conflicts` 表等人工选择。

## 9. 附件

### 9.1 上传

`POST /api/attachments/{issueId}/{attachmentId}?fileName=IMG_2841.jpg&sha256=<hex>`

- Body：原始 JPEG/PNG 字节（`Content-Type: image/jpeg`），单张上限 8 MB。
- `attachmentId` 由手机端生成（`att-<微秒>`），桌面端按此幂等：重复上传返回第一次结果。
- 桌面端落盘 `attachments/{issueId}/{attachmentId}.jpg`，登记 `attachments` 表并写
  `change_log`（entity=`attachment`），供其他设备更新照片计数。

成功 200：

```json
{ "ok": true, "attachmentId": "att-...", "storedPath": "<issueId>/att-....jpg", "size": 823145 }
```

失败：`attachment_too_large` / `issue_not_found` / `sha256_mismatch`。

### 9.2 下载（预留）

`GET /api/attachments/{attachmentId}` 返回文件字节。当前手机端不主动下行照片：
桌面端是主库，现场照片以手机上传为主；后续做"换机恢复"时再接。

## 10. 桌面端监听与防火墙

- 默认端口 `5180`，可在设置页看到实际监听地址；端口被占用时服务不启动并如实提示。
- Windows 首次监听会弹防火墙授权；拒绝后手机连不上，设置页会显示"服务未运行"，
  不伪造在线状态。
- 服务只绑定局域网 IPv4，不监听公网；外网访问不属于 MVP。

## 11. 版本演进

`protocol` 目前为 `2`（v2 新增：`/api/auth/register`、`/api/auth/change-password`、
pull 响应顶层 `users` 快照）。破坏性变更（字段语义、鉴权方式）必须升 `protocol`，
手机端在配对与 ping 时校验，不匹配就明确提示"桌面端版本过旧/过新"，不尝试兼容。
