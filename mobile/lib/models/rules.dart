import 'issue.dart';

/// 纯规则：日期原文解析、阶段状态推导、逾期/倒挂。
/// 与桌面端 `Sinan.Core/Utils/StageRules.cs`、`RawDateParser.cs` 同口径，
/// 双端统计数字必须能对得上，禁止在页面里另写一套判断。
class Rules {
  static final _datePattern =
      RegExp(r'^(\d{1,4})[.\-/年](\d{1,2})(?:[.\-/月](\d{1,2}))?\s*日?$');

  static String normalize(String? text) => (text ?? '').trim();

  static bool isNotApplicable(String? raw) {
    final t = normalize(raw);
    return t == '/' || t == '／' || t == '-' || t == '不适用' || t.toUpperCase() == 'N/A' || t.toUpperCase() == 'NA';
  }

  static bool meansDrawingIssued(String? raw) {
    final t = normalize(raw);
    return t.contains('已下图') || t.contains('下发了');
  }

  /// 解析原表日期文本；`11.5` / `11-5` / `11/5` / `2026.11.5` 都支持。
  /// `/`、`已下图`、空白返回 null（语义上"无计划日期"，不是错误）。
  static DateTime? parseRawDate(String? raw, {int? baseYear}) {
    final text = normalize(raw);
    if (text.isEmpty || isNotApplicable(text) || meansDrawingIssued(text)) {
      return null;
    }
    final m = _datePattern.firstMatch(text);
    if (m == null) return null;

    int year;
    int month;
    int day;
    if (m.group(3) != null) {
      year = int.parse(m.group(1)!);
      month = int.parse(m.group(2)!);
      day = int.parse(m.group(3)!);
      if (year < 100) year += 2000;
    } else {
      year = baseYear ?? DateTime.now().year;
      month = int.parse(m.group(1)!);
      day = int.parse(m.group(2)!);
    }
    if (year < 2000 || year > 2100) return null;
    if (month < 1 || month > 12) return null;
    if (day < 1 || day > _daysInMonth(year, month)) return null;
    return DateTime(year, month, day);
  }

  static int _daysInMonth(int year, int month) =>
      DateTime(year, month + 1, 0).day;

  static String formatRawDate(DateTime? date) =>
      date == null ? '' : '${date.month}.${date.day}';

  /// 时间管理：时间点按本地时区展示成 `yyyy-MM-dd HH:mm`；空值给破折号。
  /// 库内存 UTC，界面一律走这里格式化，页面不各写一套。
  static String formatDateTime(DateTime? value) {
    if (value == null) return '—';
    final local = value.toLocal();
    String two(int n) => n.toString().padLeft(2, '0');
    return '${local.year}-${two(local.month)}-${two(local.day)} '
        '${two(local.hour)}:${two(local.minute)}';
  }

  /// 实际耗时（结束 − 开始），供详情页时间管理卡展示：
  /// - 两边都有：按天/小时/分钟给可读跨度；
  /// - 只有开始且问题未关闭：算到 `now`，前缀"进行中 · 已"；
  /// - 缺开始、或结束早于开始：破折号，不编数字。
  /// 这是纯展示口径，**不参与逾期统计**（逾期只认阶段计划日 due_date）。
  static String durationLabel(DateTime? start, DateTime? end,
      {required bool closed, DateTime? now}) {
    if (start == null) return '—';
    final effectiveEnd = end ?? (closed ? null : (now ?? DateTime.now()));
    if (effectiveEnd == null || effectiveEnd.isBefore(start)) return '—';
    final span = effectiveEnd.difference(start);
    final String text;
    if (span.inDays >= 1) {
      text = '${span.inDays} 天 ${span.inHours % 24} 小时';
    } else if (span.inHours >= 1) {
      text = '${span.inHours} 小时 ${span.inMinutes % 60} 分';
    } else {
      text = '${span.inMinutes < 0 ? 0 : span.inMinutes} 分钟';
    }
    return end == null && !closed ? '进行中 · 已 $text' : text;
  }

  /// `/` → 不适用；`已下图`/实际完成 → 已完成；责任人与计划都空 → 未开始；否则进行中。
  static StageState inferState(String ownerText, String dueRaw,
      {bool actualDone = false}) {
    if (isNotApplicable(dueRaw)) return StageState.na;
    if (actualDone || meansDrawingIssued(dueRaw)) return StageState.done;
    if (ownerText.trim().isEmpty && dueRaw.trim().isEmpty) {
      return StageState.notStarted;
    }
    return StageState.inProgress;
  }

  /// 新建问题时所选"责任阶段"的初始状态。
  ///
  /// 与 [inferState] 的区别：这里用户已经明确"这条问题现在归这个阶段"，
  /// 即使责任人/日期没填，也必须是"进行中"——否则会出现
  /// "状态=装配中、四个阶段却全是未开始"的自相矛盾。
  /// 只有 `/`（不适用）与 `已下图`（已完成）保留原语义。
  static StageState initialStageState(String ownerText, String dueRaw) {
    final due = normalize(dueRaw);
    if (isNotApplicable(due)) return StageState.na;
    if (meansDrawingIssued(due)) return StageState.done;
    return StageState.inProgress;
  }

  /// 由四阶段推导状态：完成情况有文本或全部适用阶段完成 → 待验证；
  /// 否则取第一个未完成阶段映射状态；第一道工序完全没安排才算待分派。
  static String deriveStatus(List<IssueStage> stages,
      {String? completionText}) {
    if (stages.isEmpty) return IssueStatuses.unassigned;
    if ((completionText ?? '').trim().isNotEmpty) {
      return IssueStatuses.verifying;
    }

    final applicable =
        stages.where((s) => s.state != StageState.na).toList();
    if (applicable.isNotEmpty &&
        applicable.every((s) => s.state == StageState.done)) {
      return IssueStatuses.verifying;
    }

    final ordered = [...stages]..sort(
        (a, b) => StageCodes.index(a.code).compareTo(StageCodes.index(b.code)));
    IssueStage? current;
    for (final s in ordered) {
      if (s.state == StageState.notStarted ||
          s.state == StageState.inProgress) {
        current = s;
        break;
      }
    }
    if (current == null) return IssueStatuses.verifying;

    final earlierHandled = stages.any((s) =>
        StageCodes.index(s.code) < StageCodes.index(current!.code) &&
        (s.state == StageState.done || s.state == StageState.na));
    if (!earlierHandled &&
        !current.hasOwner &&
        !current.hasPlan &&
        current.state == StageState.notStarted) {
      return IssueStatuses.unassigned;
    }
    return IssueStatuses.forStage(current.code);
  }

  /// 计划列是文字但不是"已下图"：例如现场常见的备注性计划。
  /// 这类条目不计入日期分布/逾期，但在台账里要能单独筛出来（设计稿 m-list 的"文本"筛选）。
  static bool hasTextPlan(Issue issue) {
    for (final s in issue.stages) {
      final raw = normalize(s.dueRaw);
      if (raw.isEmpty) continue;
      if (isNotApplicable(raw) || meansDrawingIssued(raw)) continue;
      if (parseRawDate(raw) == null) return true;
    }
    return false;
  }

  /// 计划倒挂：设计下图计划日晚于装配调试计划日。
  static bool isPlanInverted(Issue issue) {
    final design = issue.designStage?.dueDate;
    final assembly = issue.assemblyStage?.dueDate;
    if (design == null || assembly == null) return false;
    return design.isAfter(assembly);
  }

  /// 倒挂天数：设计计划日比装配计划日晚多少天（不倒挂返回 0）。
  /// 详情页只讲一句"设计晚于装配 N 天"，不再让现场读两张日期自己算。
  static int invertedDays(Issue issue) {
    final design = issue.designStage?.dueDate;
    final assembly = issue.assemblyStage?.dueDate;
    if (design == null || assembly == null) return 0;
    final diff = design.difference(assembly).inDays;
    return diff > 0 ? diff : 0;
  }

  /// 逾期天数：未完成/非不适用阶段的计划日早于今天的最长天数。
  /// 已关闭/已取消不算逾期。
  static int overdueDays(Issue issue, {DateTime? today}) {
    if (issue.isClosed) return 0;
    final now = today ?? DateTime.now();
    final base = DateTime(now.year, now.month, now.day);
    var worst = 0;
    for (final s in issue.stages) {
      if (s.state == StageState.done || s.state == StageState.na) continue;
      final due = s.dueDate;
      if (due == null) continue;
      final diff = base.difference(due).inDays;
      if (diff > worst) worst = diff;
    }
    return worst;
  }

  /// 默认演示项目号（与桌面种子一致）。
  /// 多总项目后所有调用都应显式传当前项目号，避免把 P7392 的机台算进 P7391。
  static const defaultProjectCode = 'P7391';

  /// 项目号格式：P + 4 位数字（P7391 / P7392…）。
  static bool isProjectCode(String code) =>
      RegExp(r'^P\d{4}$').hasMatch(code.trim().toUpperCase());

  /// 从机台号取项目号：P7392106 → P7392；不像机台号返回空串。
  static String projectCodeOfMachine(String machineCode) {
    final text = machineCode.trim().toUpperCase();
    if (text.length < 5 || !text.startsWith('P')) return '';
    final candidate = text.substring(0, 5);
    return isProjectCode(candidate) ? candidate : '';
  }

  /// 机台号 → 分项目：{项目号} + 1xx→01、2xx→02、3xx→03；
  /// 位数异常/前缀不属于当前项目返回 null（进"待确认"）。
  static String? resolveSubproject(String machineCode,
      {String projectCode = defaultProjectCode}) {
    if (!isMachineCode(machineCode, projectCode: projectCode)) return null;
    final seq = machineSeq(machineCode, projectCode: projectCode);
    if (seq == null) return null;
    final prefix = projectCode.trim().toUpperCase();
    if (seq >= 100 && seq <= 199) return '$prefix-01';
    if (seq >= 200 && seq <= 299) return '$prefix-02';
    if (seq >= 300 && seq <= 399) return '$prefix-03';
    return null;
  }

  /// 严格机台号：{项目号} + 3 位序号，允许 `-1` 后缀。
  /// `P73913118` 这类笔误不匹配格式，但历史数据仍按原文保留（不静默改正）。
  static bool isMachineCode(String machineCode,
      {String projectCode = defaultProjectCode}) {
    final prefix = projectCode.trim().toUpperCase();
    if (!isProjectCode(prefix)) return false;
    return RegExp('^${RegExp.escape(prefix)}\\d{3}(-\\d+)?' r'$')
        .hasMatch(machineCode.trim().toUpperCase());
  }

  /// 从扫码原文里提取机台号（机台标签的条码/二维码可能带前后缀）。
  ///
  /// 例：`P7391106`、`MACHINE:P7391106`、`http://x/P7391106` 都取 `P7391106`。
  /// 前后加字母数字边界：`P73911061` 不截成 `P7391106`，避免把未知标签
  /// 误认成某台设备；提取不到返回 null，由页面提示"不是机台码"。
  static String? extractMachineCode(String raw,
      {String projectCode = defaultProjectCode}) {
    final prefix = projectCode.trim().toUpperCase();
    if (!isProjectCode(prefix)) return null;
    final text = raw.trim().toUpperCase();
    if (text.isEmpty) return null;
    final pattern = RegExp(
      '(?<![A-Z0-9])${RegExp.escape(prefix)}\\d{3}(?:-\\d+)?(?![0-9])',
    );
    return pattern.firstMatch(text)?.group(0);
  }

  /// 按项目号取机台序号：P7392106 → 106。
  /// 多一位的笔误（P73913118 → 3118）照样取数，供"待确认"排序；
  /// 是否合法由 [isMachineCode] 单独判定，不混在序号提取里。
  static int? machineSeq(String machineCode,
      {String projectCode = defaultProjectCode}) {
    final text = machineCode.trim().toUpperCase();
    final prefix = projectCode.trim().toUpperCase();
    if (prefix.isEmpty || text.length <= prefix.length) return null;
    if (!text.startsWith(prefix)) return null;
    final rest = text.substring(prefix.length).split('-').first;
    return int.tryParse(rest);
  }

  /// 附件相对路径：`attachments/{issueId}/{storedName}`。
  /// 数据库只存这个相对路径，换机/迁移目录时不失效；安卓与桌面端统一用 `/`。
  static String attachmentRelativePath(String issueId, String storedName) =>
      'attachments/$issueId/$storedName';

  /// 我的阶段任务：当前账号是责任人、阶段未完成/非不适用、问题未闭环。
  /// 现场首屏只显示这些，避免把 36 条全量台账一股脑推给用户。
  static List<({Issue issue, IssueStage stage})> myStageTasks(
      Iterable<Issue> issues, String userName) {
    final name = userName.trim();
    if (name.isEmpty) return const [];
    return [
      for (final issue in issues)
        if (!issue.isClosed)
          for (final stage in issue.stages)
            if (stage.ownerText.contains(name) &&
                stage.state != StageState.done &&
                stage.state != StageState.na)
              (issue: issue, stage: stage),
    ];
  }

  /// 风险排序：倒挂优先 → 逾期最久 → 原表行序。
  /// 台账、待办、总览共用同一套顺序，禁止各页面自己写 comparator。
  static List<Issue> attentionOrder(Iterable<Issue> issues) {
    final list = issues.where((i) => !i.isClosed).toList();
    list.sort((a, b) {
      final ai = isPlanInverted(a) ? 1 : 0;
      final bi = isPlanInverted(b) ? 1 : 0;
      if (ai != bi) return bi.compareTo(ai);
      final ao = overdueDays(a);
      final bo = overdueDays(b);
      if (ao != bo) return bo.compareTo(ao);
      return (a.sourceRow ?? 9999).compareTo(b.sourceRow ?? 9999);
    });
    return list;
  }

  /// pull 型冲突"保留手机"的版本基准：从桌面端下行的问题快照（camelCase JSON）
  /// 里提取各实体的最新版本号，作为待传操作重发时的 baseVersion
  /// （协议 `shared/api/sync-api.md` 第 5 节口径：保留手机 = 用 serverVersion
  /// 作为新的 baseVersion 重发）。阶段与问题的版本号互相独立，分开返回。
  /// 快照缺字段 / 字段类型不对 / 版本非正数时对应值为 0，调用方按 0 跳过该实体、
  /// 保留旧 baseVersion 让服务端继续判冲突，绝不静默覆盖。
  static ({int issueVersion, Map<String, int> stageVersions}) serverVersionsOf(
      Map<String, dynamic> serverIssue) {
    final rawStages = serverIssue['stages'];
    return (
      issueVersion: _intOf(serverIssue['version']),
      stageVersions: {
        for (final raw in (rawStages is List ? rawStages : const []))
          if (raw is Map && raw['code'] is String)
            raw['code'] as String: _intOf(raw['version']),
      },
    );
  }

  /// 同步快照数值字段的安全提取：桌面端正常下发 int，但协议演进/手改数据时
  /// 可能出现字符串或 null，`as num?` 会直接抛 TypeError，这里统一转 0。
  static int _intOf(Object? value) {
    if (value is num) return value.toInt();
    if (value is String) return int.tryParse(value) ?? 0;
    return 0;
  }
}
