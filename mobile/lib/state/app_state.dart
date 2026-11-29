import 'dart:convert';
import 'dart:typed_data';

import 'package:crypto/crypto.dart' show sha256;
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../data/attachment_store.dart';
import '../data/issue_repository.dart';
import '../data/local_db.dart';
import '../data/password_hasher.dart';
import '../data/project_repository.dart';
import '../data/sync_client.dart';
import '../data/user_repository.dart';
import '../models/attachment.dart';
import '../models/issue.dart';
import '../models/project.dart';

/// 应用级状态：会话、主题、当前总项目、问题列表与统计。
/// 只做编排，业务规则在 `models/rules.dart`，数据访问在 Repository。
class AppState extends ChangeNotifier {
  AppState(this.repository,
      {ProjectRepository? projects,
      AttachmentStore? attachments,
      SyncClient? syncClient,
      UserRepository? users})
      : projects = projects ?? ProjectRepository(LocalDb.instance),
        attachments = attachments ?? AttachmentStore(),
        syncClient = syncClient ?? SyncClient(),
        usersRepo = users ?? UserRepository(LocalDb.instance);

  final IssueRepository repository;
  final ProjectRepository projects;
  final AttachmentStore attachments;
  final SyncClient syncClient;
  final UserRepository usersRepo;

  ThemeMode _themeMode = ThemeMode.light;
  String? _loadError;

  /// 冷启动恢复会话中：首屏先显示品牌过渡页，避免"闪一下登录页再跳进主壳"。
  /// 本地库通常几百毫秒就绪，这个页面不会长时间停留。
  bool _restoring = true;

  bool _loggedIn = false;
  String _userName = '';
  String _userRole = '';
  String _userAccount = '';
  /// 当前登录用户的 id（本地 users 副本）；改密/改资料按它定位。
  String _userId = '';
  /// 当前用户头像本地缓存路径（空 = 未设置头像，UI 显示首字占位圆）。
  String _userAvatarPath = '';

  List<Issue> _issues = const [];
  IssueStats? _stats;
  int _pendingOutbox = 0;
  int _todayRecorded = 0;

  /// 本机是否已有演示批次数据（设置页「关闭演示数据」入口据此显示）。
  bool _hasDemoData = false;
  bool get hasDemoData => _hasDemoData;

  List<Project> _projectList = const [];
  List<ProjectSummary> _projectSummaries = const [];
  Project? _currentProject;

  bool _syncBusy = false;
  String _syncStatus = '';
  String _syncServerUrl = '';
  String _syncDeviceId = '';
  String _syncDeviceName = '';
  String _syncToken = '';
  int _syncCursor = 0;
  String _syncLastAt = '';
  List<SyncConflict> _syncConflicts = const [];

  ThemeMode get themeMode => _themeMode;
  String? get loadError => _loadError;

  /// 首屏是否还在恢复登录态（true → 显示品牌过渡页）。
  bool get restoring => _restoring;

  bool get loggedIn => _loggedIn;
  String get userName => _userName;
  String get userRole => _userRole;
  String get userAccount => _userAccount;
  String get userId => _userId;
  String get userAvatarPath => _userAvatarPath;
  List<Issue> get issues => _issues;
  IssueStats? get stats => _stats;
  int get pendingOutbox => _pendingOutbox;
  int get todayRecorded => _todayRecorded;

  /// 全部总项目（离线副本）；切换弹层与设置页共用。
  List<Project> get projectList => _projectList;

  /// 切换弹层的实时规模行；`isCurrent` 由当前选择标记。
  List<ProjectSummary> get projectSummaries => _projectSummaries;

  /// 当前总项目：所有列表/统计/新建问题都跟随它。
  Project? get currentProject => _currentProject;
  String? get currentProjectId => _currentProject?.id;

  /// 当前项目号；无项目时退回演示项目号，只用于文案兜底，不用于写库。
  String get projectCode => _currentProject?.code ?? LocalDb.demoProjectCode;

  bool get syncBusy => _syncBusy;
  String get syncStatus => _syncStatus;
  String get syncServerUrl => _syncServerUrl;
  String get syncDeviceId => _syncDeviceId;
  String get syncDeviceName => _syncDeviceName;
  String get syncLastAt => _syncLastAt;
  List<SyncConflict> get syncConflicts => _syncConflicts;
  int get syncConflictCount => _syncConflicts.length;
  bool get syncConfigured =>
      _syncToken.isNotEmpty && _syncServerUrl.isNotEmpty;

  /// 首次启动与“重试”共用：读主题、建库、灌种子、拉统计。
  /// 首屏先显示品牌过渡页（restoring=true），恢复登录态与数据期间不闪登录页；
  /// 任何一步失败都不留空白，错误交给 `loadError` 由 UI 展示。
  Future<void> init() async {
    _loadError = null;
    notifyListeners();
    try {
      final prefs = await SharedPreferences.getInstance();
      _themeMode =
          prefs.getString('theme') == 'dark' ? ThemeMode.dark : ThemeMode.light;
      // 先恢复上次登录态，再读业务数据：主壳首帧就有当前用户。
      await _restoreSession(prefs);
      await _loadSyncConfig();
      await _loadProjects();
      await refresh();
      await _refreshConflicts();
    } catch (e) {
      _loadError = e.toString();
    } finally {
      _restoring = false;
    }
    notifyListeners();
  }

  /// 上次登录成功的工号：登录页默认回填（手机绝大多数时候走自动登录，
  /// 只有主动退出或会话失效才会看到登录页，账号不用再手输）。
  String _lastAccount = '';
  String get lastAccount => _lastAccount;

  // ---- 自动登录：本地会话（SharedPreferences，App 私有目录）----
  // 只存用户 id 与密码哈希指纹，不存密码、不存密码哈希原文。
  static const String _kSessionUserId = 'session_user_id';
  static const String _kSessionFingerprint = 'session_fingerprint';
  static const String _kSessionSavedAt = 'session_saved_at';
  static const String _kLastAccount = 'last_employee_no';

  /// 恢复上次登录会话（自动登录）。
  ///
  /// 主流现场 App 的登录规则（微信 / 钉钉 / 企业微信同款）：
  /// 登录一次后长期保持，只有主动退出、改密、账号被停用/删除才回登录页，
  /// **密码本身不保存**。这里存用户 id + 指纹：
  /// 指纹 = sha256(userId:passwordHash)；改密后主库哈希变了指纹就对不上，
  /// 会话立即失效并强制重新登录（不存明文密码，也不存密码哈希原文）。
  ///
  /// 会话在 App 私有 SharedPreferences 里，其它应用（未 root）读不到；
  /// 手机被他人拿到时由系统锁屏保护——与主流 App 的自动登录边界一致。
  Future<void> _restoreSession(SharedPreferences prefs) async {
    // 上次登录的工号与是否有会话无关：退出登录/会话失效后登录页照样回填。
    _lastAccount = prefs.getString(_kLastAccount) ?? '';

    final userId = prefs.getString(_kSessionUserId) ?? '';
    if (userId.isEmpty) return;

    final user = await usersRepo.byId(userId);
    final fingerprint = prefs.getString(_kSessionFingerprint) ?? '';
    if (user == null ||
        !user.active ||
        fingerprint.isEmpty ||
        fingerprint != _sessionFingerprint(user.id, user.passwordHash)) {
      await _clearSession();
      return;
    }

    _applyUser(user);
    _loggedIn = true;
    // DB 里 avatar 存的是文件名，界面要用本地缓存文件的绝对路径。
    _userAvatarPath = await usersRepo.localAvatarPath(user.avatar) ?? '';
  }

  /// 登录/注册成功后写入会话（下次冷启动直接进主壳）。
  Future<void> _saveSession({
    required String userId,
    required String passwordHash,
    required String account,
  }) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_kSessionUserId, userId);
    await prefs.setString(
        _kSessionFingerprint, _sessionFingerprint(userId, passwordHash));
    await prefs.setString(_kSessionSavedAt, DateTime.now().toIso8601String());
    // 工号总是记住：自动登录失效/主动退出后，登录页还能直接回填。
    await prefs.setString(_kLastAccount, account);
    _lastAccount = account;
  }

  /// 清除本地会话（主动退出、账号停用/删除、指纹不匹配时调用）。
  Future<void> _clearSession() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove(_kSessionUserId);
    await prefs.remove(_kSessionFingerprint);
    await prefs.remove(_kSessionSavedAt);
  }

  /// 会话指纹：用户 id + 当前密码哈希的 SHA-256，改密后自动失效。
  static String _sessionFingerprint(String userId, String passwordHash) =>
      sha256.convert(utf8.encode('$userId:$passwordHash')).toString();

  Future<void> refresh() async {
    final projectId = _currentProject?.id;
    // 没有项目就不展示全库：多项目后"全库"不等于任何人的当前工作。
    _issues = projectId == null
        ? const []
        : await repository.all(projectId: projectId);
    _stats =
        projectId == null ? null : await repository.stats(projectId: projectId);
    _pendingOutbox = await repository.pendingOutbox();
    _todayRecorded = await repository.todayOutboxCount();
    _hasDemoData = await LocalDb.instance.hasDemoData();
    _projectSummaries =
        await projects.summaries(currentId: _currentProject?.id);
    notifyListeners();
  }

  /// 加载项目字典并恢复上次选择。
  /// 选择持久化在 `sync_meta.current_project_id`，重启回到上次项目；
  /// 若记录的项目已不存在（例如桌面端归档），退回项目号最小的一个。
  Future<void> _loadProjects() async {
    _projectList = await projects.all();
    final saved = await repository.readMeta('current_project_id') ?? '';
    Project? selected;
    for (final project in _projectList) {
      if (project.id == saved) {
        selected = project;
        break;
      }
    }
    _currentProject =
        selected ?? (_projectList.isEmpty ? null : _projectList.first);
    if (_currentProject != null) {
      await repository.writeMeta('current_project_id', _currentProject!.id);
    }
    _projectSummaries =
        await projects.summaries(currentId: _currentProject?.id);
  }

  /// 切换总项目：写持久化选择 → 重查列表与统计 → 通知所有页面重建。
  /// 切换后各页面只保留当前项目数据，避免 P7392 页面还挂着 P7391 的缓存。
  Future<void> switchProject(Project project) async {
    if (_currentProject?.id == project.id) return;
    _currentProject = project;
    await repository.writeMeta('current_project_id', project.id);
    await refresh();
  }

  /// 登录：查本地 users 副本（PBKDF2 校验，与桌面端同格式互验）。
  /// 内置账号（admin / dev）与注册账号、pull 下发的账号一律走同一张表。
  /// 返回 null 表示成功；非 null 是给登录页展示的错误文案——"账号不存在 /
  /// 密码错误 / 已停用"三分开（与桌面登录窗同口径），现场排障不用猜。
  Future<String?> login(String account, String password) async {
    final attempt = await usersRepo.authenticateDetailed(account, password);
    if (attempt.error != null) {
      return switch (attempt.error) {
        'account_not_found' => '账号不存在。若刚注册过，先在「同步」页连一次桌面端拉取账号。',
        'password_wrong' => '密码错误，请重新输入（区分大小写）。',
        'user_disabled' => '该账号已停用，请联系管理员。',
        _ => '工号或密码不正确。',
      };
    }
    _applyUser(attempt.user!);
    _loggedIn = true;
    // 自动登录：写入会话（只存 id + 密码哈希指纹，不存密码）。
    await _saveSession(
      userId: attempt.user!.id,
      passwordHash: attempt.user!.passwordHash,
      account: attempt.user!.employeeNo,
    );
    notifyListeners();
    return null;
  }

  void _applyUser(SinanUser user) {
    _userId = user.id;
    _userAccount = user.employeeNo;
    _userName = user.name;
    _userRole = _roleDisplay(user.role);
    _userAvatarPath = user.avatar;
  }

  /// 角色显示名（与桌面端 RoleNames.Display 对齐）。
  static String _roleDisplay(String role) => switch (role) {
        'developer' => '开发者',
        'admin' => '管理员',
        'viewer' => '只读',
        _ => '工程师',
      };

  /// 注册（需已配对桌面端）：写桌面主库 → 本地 upsert → 自动登录。
  /// 返回 null 表示成功；非 null 是给登录页展示的错误文案。
  Future<String?> register({
    required String employeeNo,
    required String name,
    required String password,
  }) async {
    if (!syncConfigured) {
      return '注册需要先与桌面端配对：请在「同步」页完成配对后再注册。';
    }
    try {
      final result = await syncClient.register(
        baseUrl: _syncServerUrl,
        employeeNo: employeeNo,
        name: name,
        password: password,
      );
      await usersRepo.upsertLocal(
        id: result.id,
        employeeNo: result.employeeNo,
        name: result.name,
        role: result.role,
        passwordHash: PasswordHasher.hash(password),
      );
      final user = await usersRepo.authenticate(result.employeeNo, password);
      if (user != null) {
        _applyUser(user);
        _loggedIn = true;
        // 注册成功同样建立自动登录会话，下次打开不用再输。
        await _saveSession(
          userId: user.id,
          passwordHash: user.passwordHash,
          account: user.employeeNo,
        );
        notifyListeners();
      }
      return null;
    } on SyncException catch (e) {
      return _registerErrorText(e.code, e.message);
    } catch (e) {
      return '注册失败：$e';
    }
  }

  static String _registerErrorText(String code, String message) => switch (code) {
        'employee_invalid' => '工号需为 3–32 位字母、数字或下划线。',
        'employee_reserved' => '该工号是系统内置账号，不能用于注册。',
        'employee_exists' => '该工号已存在，返回登录直接使用即可。',
        'name_invalid' => '请填写昵称。',
        'password_weak' => '密码至少 6 位。',
        _ => message.isEmpty ? '注册失败' : message,
      };

  /// 修改密码（需在线）：桌面主库重哈希 → 本地副本即时更新新哈希。
  Future<bool> changePassword({
    required String oldPassword,
    required String newPassword,
  }) async {
    if (!syncConfigured) {
      _syncStatus = '修改密码需要连接桌面端：请先配对或检查网络。';
      notifyListeners();
      return false;
    }
    try {
      final hash = await syncClient.changePassword(
        baseUrl: _syncServerUrl,
        token: _syncToken,
        employeeNo: _userAccount,
        oldPassword: oldPassword,
        newPassword: newPassword,
      );
      if (hash.isNotEmpty) {
        await usersRepo.updatePasswordHash(_userId, hash);
        // 当前设备保持登录：指纹同步成新哈希；其它设备下次启动会因指纹不符回到登录页。
        await _saveSession(
          userId: _userId,
          passwordHash: hash,
          account: _userAccount,
        );
      }
      _syncStatus = '密码已修改。';
      notifyListeners();
      return true;
    } on SyncException catch (e) {
      _syncStatus = e.code == 'password_wrong' ? '旧密码不正确。' : e.message;
      notifyListeners();
      return false;
    } catch (e) {
      _syncStatus = '修改密码失败：$e';
      notifyListeners();
      return false;
    }
  }

  /// 编辑资料（昵称 / 头像，均可单独改，需在线）：
  /// 昵称走 update-name；头像字节走 /api/avatars 上传后本地也存一份即时显示。
  /// [avatarBytes] 为 null 表示只改昵称；[avatarMime] 是所选图片的类型。
  Future<bool> updateProfile({
    String? name,
    Uint8List? avatarBytes,
    String avatarMime = 'image/png',
  }) async {
    if (!syncConfigured) {
      _syncStatus = '修改资料需要连接桌面端：请先配对或检查网络。';
      notifyListeners();
      return false;
    }
    try {
      if (name != null && name.trim().isNotEmpty && name.trim() != _userName) {
        await syncClient.updateName(
          baseUrl: _syncServerUrl,
          token: _syncToken,
          employeeNo: _userAccount,
          name: name,
        );
        await usersRepo.updateName(_userId, name.trim());
        _userName = name.trim();
      }
      if (avatarBytes != null) {
        final avatarFile = await syncClient.uploadAvatar(
          baseUrl: _syncServerUrl,
          token: _syncToken,
          employeeNo: _userAccount,
          bytes: avatarBytes,
          mimeType: avatarMime,
        );
        if (avatarFile.isNotEmpty) {
          _userAvatarPath = await usersRepo.saveAvatar(avatarFile, avatarBytes);
        }
      }
      _syncStatus = '资料已更新。';
      notifyListeners();
      return true;
    } on SyncException catch (e) {
      _syncStatus = e.message;
      notifyListeners();
      return false;
    } catch (e) {
      _syncStatus = '修改资料失败：$e';
      notifyListeners();
      return false;
    }
  }

  /// 手动注入演示数据（设置页按钮）：只追加/恢复 seed 批次，不检查库里有没有现场
  /// 数据（mock 与真实台账互不影响）。注入会新建（或已有）演示项目 P7391，必须
  /// 重新加载项目字典并切到它，再 refresh 让列表/统计/环形图当场更新，不用重启（热更）。
  /// 返回本次新增条数（0 = 演示数据已完整存在）。
  Future<int> injectDemoData() async {
    final injected = await LocalDb.instance.seedDemoData();
    await _loadProjects();
    Project? demo;
    for (final project in _projectList) {
      if (project.id == LocalDb.demoProjectId) {
        demo = project;
        break;
      }
    }
    if (demo != null && _currentProject?.id != demo.id) {
      await switchProject(demo);
    } else {
      await refresh();
    }
    return injected;
  }

  /// 关闭演示数据（设置页按钮）：物理删除本机种子批次；写完立即 refresh（热更）。
  /// 返回删除的问题条数（0 = 本机没有演示数据）。
  Future<int> clearDemoData() async {
    final removed = await LocalDb.instance.clearDemoData();
    await refresh();
    return removed;
  }

  /// 同步状态文案直接写入（设置页"演示数据注入"等一次性操作的结果展示）。
  void setSyncStatus(String text) {
    _syncStatus = text;
    notifyListeners();
  }

  /// 退出登录：清内存会话并删除自动登录标记，下次打开回到登录页。
  Future<void> logout() async {
    _loggedIn = false;
    _userId = '';
    _userAccount = '';
    _userName = '';
    _userRole = '';
    _userAvatarPath = '';
    notifyListeners();
    await _clearSession();
  }

  Future<void> setThemeMode(ThemeMode mode) async {
    if (_themeMode == mode) return;
    _themeMode = mode;
    notifyListeners();
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('theme', mode == ThemeMode.dark ? 'dark' : 'light');
  }

  Future<Issue> saveStage({
    required Issue issue,
    required String code,
    required String ownerText,
    required String dueRaw,
    required StageState state,
    required String actualDate,
    required String remark,
  }) async {
    final updated = await repository.saveStage(
      issue: issue,
      code: code,
      ownerText: ownerText,
      dueRaw: dueRaw,
      state: state,
      actualDate: actualDate,
      remark: remark,
    );
    await refresh();
    return updated;
  }

  Future<Issue> updateStatus(Issue issue, String status) async {
    final updated = await repository.updateStatus(issue, status);
    await refresh();
    return updated;
  }

  Future<void> addComment(String issueId, String body) async {
    await repository.addComment(issueId, _userName, body);
    notifyListeners();
  }

  /// 现场新建问题（不拍照也可先存），返回带四个阶段的新问题。
  Future<Issue> createIssue({
    required String machineCode,
    required String title,
    String solution = '',
    String stageCode = StageCodes.assembly,
    String ownerText = '',
    String dueRaw = '',
    String? status,
    DateTime? startAt,
    DateTime? endAt,
  }) async {
    final project = _currentProject;
    if (project == null) {
      throw StateError('当前没有总项目，请先在桌面端新建并同步到手机。');
    }
    final issue = await repository.createIssue(
      projectId: project.id,
      projectCode: project.code,
      machineCode: machineCode,
      title: title,
      solution: solution,
      stageCode: stageCode,
      ownerText: ownerText,
      dueRaw: dueRaw,
      status: status,
      startAt: startAt,
      endAt: endAt,
    );
    await refresh();
    return issue;
  }

  /// 拍照 / 从相册选一张并挂到问题；用户取消返回 null。
  /// 先落文件再入库：入库失败时文件成为孤儿，但绝不出现"库里有一条指向不存在文件"的记录。
  Future<IssueAttachment?> addPhoto(String issueId,
      {bool fromCamera = true}) async {
    final picked =
        await attachments.pick(issueId: issueId, fromCamera: fromCamera);
    if (picked == null) return null;
    final saved = await repository.addAttachment(issueId: issueId, picked: picked);
    await refresh();
    return saved;
  }

  /// 新建页先拍照、后保存：保存问题时才把系统缓存图复制进应用目录。
  Future<IssueAttachment> addPhotoFromPath(
      String issueId, String sourcePath) async {
    final picked =
        await attachments.persist(sourcePath, issueId: issueId);
    final saved = await repository.addAttachment(issueId: issueId, picked: picked);
    await refresh();
    return saved;
  }

  // ---------------------------------------------------------------------
  // 局域网同步
  // ---------------------------------------------------------------------

  Future<void> _loadSyncConfig() async {
    _syncServerUrl = await repository.readMeta('server_url') ?? '';
    _syncDeviceId = await repository.readMeta('device_id') ?? '';
    _syncDeviceName = await repository.readMeta('device_name') ?? '';
    _syncToken = await repository.readMeta('token') ?? '';
    _syncCursor = int.tryParse(await repository.readMeta('cursor') ?? '') ?? 0;
    _syncLastAt = await repository.readMeta('last_sync_at') ?? '';
  }

  Future<void> _refreshConflicts() async {
    _syncConflicts = await repository.listConflicts();
  }

  /// 配对：先 ping 确认是司南服务，再用一次性 6 位码换 token。
  /// 成功即保存地址/令牌并立刻跑一次同步；失败把可读原因写进 syncStatus。
  Future<bool> pair({required String serverUrl, required String code}) async {
    if (_syncBusy) return false;
    final baseUrl = SyncClient.normalizeBaseUrl(serverUrl);
    if (baseUrl.isEmpty) {
      _syncStatus = '请填写桌面端地址，例如 192.168.1.26:5180';
      notifyListeners();
      return false;
    }
    if (code.trim().length != 6) {
      _syncStatus = '配对码是桌面端生成的 6 位数字。';
      notifyListeners();
      return false;
    }

    _syncBusy = true;
    _syncStatus = '正在连接 $baseUrl …';
    notifyListeners();
    try {
      final ping = await syncClient.ping(baseUrl);
      final deviceName = _syncDeviceName.isEmpty
          ? '${_userName.isEmpty ? '现场' : _userName}的 Android'
          : _syncDeviceName;
      final result = await syncClient.pair(
        baseUrl: baseUrl,
        code: code,
        deviceName: deviceName,
        model: '',
        employeeNo: _userAccount,
      );

      await repository.writeMeta('server_url', baseUrl);
      await repository.writeMeta('device_id', result.deviceId);
      await repository.writeMeta('device_name', deviceName);
      await repository.writeMeta('token', result.token);
      await repository.writeMeta('cursor', '0');
      _syncServerUrl = baseUrl;
      _syncDeviceId = result.deviceId;
      _syncDeviceName = deviceName;
      _syncToken = result.token;
      _syncCursor = 0;
      _syncStatus = '已配对 · ${ping.serverName}';
      notifyListeners();

      _syncBusy = false;
      await syncNow();
      return true;
    } on SyncException catch (e) {
      _syncStatus = '配对失败：${e.message}';
      return false;
    } catch (e) {
      _syncStatus = '配对失败：$e';
      return false;
    } finally {
      _syncBusy = false;
      notifyListeners();
    }
  }

  /// 全量同步：先上行（业务操作 → 照片），再按游标下行。
  /// 冲突不静默覆盖：写 conflicts 表，等用户在同步页选"保留手机 / 保留桌面"。
  Future<bool> syncNow() async {
    if (!syncConfigured) {
      _syncStatus = '尚未配对：请先在桌面端生成配对码。';
      notifyListeners();
      return false;
    }
    if (_syncBusy) return false;

    _syncBusy = true;
    _syncStatus = '正在同步…';
    notifyListeners();

    var uploaded = 0;
    var downloaded = 0;
    var failed = 0;
    var conflicts = 0;
    final errors = <String>[];

    try {
      final entries = await repository.pendingOutboxEntries();
      // payload 是写库时 jsonEncode 进去的，解析失败只可能是本机库损坏：
      // 这类操作绝不能以空 payload 上行——服务端会把阶段/状态字段清成默认值，
      // 桌面数据被静默污染。跳过并计入失败，留在队列里等人工检查。
      final corrupted = <OutboxEntry>[];
      final decodedBusiness = <(OutboxEntry, Map<String, dynamic>)>[];
      for (final entry in entries) {
        if (entry.entity == 'attachment') continue;
        final payload = _decodeObject(entry.payload);
        if (payload.isEmpty) {
          corrupted.add(entry);
        } else {
          decodedBusiness.add((entry, payload));
        }
      }
      final business = decodedBusiness.map((e) => e.$1).toList();
      final photos = entries.where((e) => e.entity == 'attachment').toList();
      if (corrupted.isNotEmpty) {
        failed += corrupted.length;
        errors.add('${corrupted.length} 条队列操作数据损坏已跳过');
      }

      if (business.isNotEmpty) {
        final results = await syncClient.push(
          baseUrl: _syncServerUrl,
          token: _syncToken,
          entries: business,
        );
        final settled = <int>[];
        for (final result in results) {
          OutboxEntry? entry;
          for (final item in business) {
            if (item.id == result.clientOpId) {
              entry = item;
              break;
            }
          }
          if (entry == null) continue;

          switch (result.status) {
            case 'applied':
            case 'duplicate':
              settled.add(entry.id);
              uploaded++;
              break;
            case 'conflict':
              await repository.addConflict(
                entity: entry.entity,
                entityId: entry.entityId,
                op: entry.op,
                payload: entry.payload,
                serverVersion: result.serverVersion,
                serverPayload: jsonEncode(result.serverPayload ?? const {}),
                message: result.message.isEmpty
                    ? '桌面端也修改了这条记录，请选择保留哪一边。'
                    : result.message,
              );
              settled.add(entry.id);
              conflicts++;
              break;
            default:
              failed++;
              if (result.message.isNotEmpty) errors.add(result.message);
              break;
          }
        }
        await repository.markOutboxSynced(settled);
      }

      for (final entry in photos) {
        final payload = _decodeObject(entry.payload);
        final issueId = payload['issue_id'] as String? ?? '';
        final storedPath = payload['stored_path'] as String? ?? '';
        final fileName = payload['file_name'] as String? ?? 'IMG.jpg';
        if (issueId.isEmpty || storedPath.isEmpty) {
          failed++;
          continue;
        }
        final path = await attachments.absolutePath(storedPath);
        if (path == null) {
          failed++;
          errors.add('照片文件已丢失：$storedPath');
          continue;
        }
        final result = await syncClient.uploadAttachment(
          baseUrl: _syncServerUrl,
          token: _syncToken,
          issueId: issueId,
          attachmentId: entry.entityId,
          fileName: fileName,
          filePath: path,
        );
        if (result.ok) {
          await repository.markOutboxSynced([entry.id]);
          await repository.markAttachmentSynced(entry.entityId);
          uploaded++;
        } else {
          failed++;
          if (result.message.isNotEmpty) errors.add(result.message);
        }
      }

      var cursor = _syncCursor;
      var hasMore = true;
      while (hasMore) {
        final pull = await syncClient.pull(
          baseUrl: _syncServerUrl,
          token: _syncToken,
          cursor: cursor,
        );

        // 账号快照：每次全量 upsert（桌面主库为准），头像文件只在文件名变化时下载。
        for (final map in pull.users) {
          final id = map['id'] as String? ?? '';
          final before = id.isEmpty ? null : await usersRepo.byId(id);
          final cachedAvatar = before?.avatar ?? '';
          await usersRepo.applyServerUser(map);
          final avatar = map['avatar'] as String? ?? '';
          if (avatar.isNotEmpty && avatar != cachedAvatar) {
            try {
              final bytes = await syncClient.downloadAvatar(
                baseUrl: _syncServerUrl,
                token: _syncToken,
                userId: id,
              );
              if (bytes != null) await usersRepo.saveAvatar(avatar, bytes);
            } catch (_) {
              // 头像下载失败不阻断同步：本地无缓存时显示首字占位，下次 pull 重试。
            }
          }
        }
        await _refreshCurrentUserFromRepo();

        for (final change in pull.changes) {
          final map = change.payload is Map
              ? (change.payload as Map).cast<String, dynamic>()
              : const <String, dynamic>{};
          if (map.isEmpty) continue;

          // 项目字典先落库：桌面端新建总项目会发 project + subproject 两类变更，
          // 手机端拿到后即可在项目页切换，不需要重新配对或全量重灌。
          if (change.entity == 'project') {
            await projects.applyServerProject(map);
            downloaded++;
            continue;
          }
          if (change.entity == 'subproject') {
            await projects.applyServerSubproject(map);
            downloaded++;
            continue;
          }
          if (change.entity != 'issue') continue;

          if (await repository.hasPendingFor(change.entityId)) {
            // 本机还有未结算操作：不覆盖，交人工选择。
            await repository.addConflict(
              entity: 'issue',
              entityId: change.entityId,
              op: 'pull',
              payload: '{}',
              serverVersion: (map['version'] as num?)?.toInt() ?? 0,
              serverPayload: jsonEncode(map),
              message: '桌面端更新了这条问题，本机仍有待传操作。',
            );
            conflicts++;
          } else {
            await repository.applyServerIssue(map);
            downloaded++;
          }
        }
        cursor = pull.cursor;
        hasMore = pull.hasMore;
        if (pull.changes.isEmpty) break;
      }

      await repository.writeMeta('cursor', cursor.toString());
      _syncCursor = cursor;
      final now = DateTime.now().toIso8601String();
      await repository.writeMeta('last_sync_at', now);
      _syncLastAt = now;

      if (failed == 0) {
        _syncStatus = '同步完成：上行 $uploaded 条 · 下行 $downloaded 条'
            '${conflicts > 0 ? ' · 冲突 $conflicts 条' : ''}';
      } else {
        final reason = errors.isEmpty ? '' : '：${errors.first}';
        _syncStatus = '部分完成：上行 $uploaded 条 · 失败 $failed 条'
            '${conflicts > 0 ? ' · 冲突 $conflicts 条' : ''}$reason';
      }
      // 新项目/新问题都可能在下行里出现：先重载项目字典再刷新台账，
      // 否则项目页看不到刚同步下来的 P7392。
      await _loadProjects();
      await refresh();
      await _refreshConflicts();
      return failed == 0;
    } on SyncException catch (e) {
      _syncStatus = '同步失败：${e.message}';
      return false;
    } catch (e) {
      _syncStatus = '同步失败：$e';
      return false;
    } finally {
      _syncBusy = false;
      notifyListeners();
    }
  }

  /// pull users 后刷新当前登录用户的昵称/头像（主库为准）。
  /// 桌面端把当前账号停用时（active=0）强制登出，不留"幽灵会话"。
  Future<void> _refreshCurrentUserFromRepo() async {
    if (!_loggedIn || _userId.isEmpty) return;
    final fresh = await usersRepo.byId(_userId);
    if (fresh == null || !fresh.active) {
      _loggedIn = false;
      _userId = '';
      _userAccount = '';
      _userName = '';
      _userRole = '';
      _userAvatarPath = '';
      _syncStatus = '当前账号已在桌面端停用，请用其他账号登录。';
      notifyListeners();
      // 账号被停用：自动登录标记一并作废，下次启动回登录页。
      await _clearSession();
      return;
    }
    if (fresh.name != _userName) _userName = fresh.name;
    final localPath = await usersRepo.localAvatarPath(fresh.avatar);
    if (localPath != _userAvatarPath) {
      _userAvatarPath = localPath ?? '';
    }
  }

  /// 冲突处置。两类冲突走不同路径：
  ///
  /// **push 型**（op 是真实操作）：上行时桌面端判 baseVersion 落后。
  /// 保留手机 = 用桌面最新版本号重发本机操作（新 opId，避免命中旧回执）；
  /// 保留桌面 = 用 serverPayload 覆盖本机对应字段。操作已在上行时结算。
  ///
  /// **pull 型**（op == 'pull'，payload 无意义）：下行时发现桌面改了同一问题、
  /// 而本机仍有未传操作。保留手机 = 不新增操作，把待传操作的 base_version
  /// 提升为桌面最新版本（协议 5 节口径），下次同步自然覆盖；
  /// 保留桌面 = 服务器快照覆盖本机，并结算本机未传的业务操作
  /// （照片除外），否则旧 baseVersion 下次必然再撞冲突，条目永远收不掉。
  Future<void> resolveConflict(SyncConflict conflict,
      {required bool keepMobile}) async {
    try {
      if (conflict.op == 'pull') {
        final map = _decodeObject(conflict.serverPayload);
        if (keepMobile) {
          await repository.bumpOutboxBaseVersions(conflict.entityId, map);
        } else {
          if (conflict.entity == 'issue') {
            await repository.applyServerIssue(map);
          }
          await repository.settleOutboxFor(conflict.entityId);
        }
      } else if (keepMobile) {
        await repository.requeueOperation(
          entity: conflict.entity,
          entityId: conflict.entityId,
          op: conflict.op,
          payload: conflict.payload,
          baseVersion: conflict.serverVersion,
        );
      } else {
        final map = _decodeObject(conflict.serverPayload);
        if (conflict.entity == 'issue_stage') {
          final parts = conflict.entityId.split(':');
          if (parts.length == 2) {
            await repository.applyServerStage(parts[0], parts[1], map);
          }
        } else if (conflict.entity == 'issue') {
          await repository.applyServerIssue(map);
        }
      }
      await repository.deleteConflict(conflict.id);
      await _refreshConflicts();
      notifyListeners();

      if (keepMobile) {
        await syncNow();
      } else {
        await refresh();
      }
    } catch (e) {
      _syncStatus = '处理冲突失败：$e';
      notifyListeners();
    }
  }

  /// 解除配对：清掉令牌与游标，本机队列保留，重新配对后可继续补传。
  Future<void> resetPairing() async {
    await repository.clearSyncMeta();
    _syncServerUrl = '';
    _syncDeviceId = '';
    _syncDeviceName = '';
    _syncToken = '';
    _syncCursor = 0;
    _syncLastAt = '';
    _syncStatus = '已解除配对。本机待传队列仍保留。';
    notifyListeners();
  }

  static Map<String, dynamic> _decodeObject(String text) {
    try {
      final decoded = jsonDecode(text);
      return decoded is Map ? decoded.cast<String, dynamic>() : const {};
    } catch (_) {
      return const {};
    }
  }
}
