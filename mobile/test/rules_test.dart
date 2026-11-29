import 'package:flutter_test/flutter_test.dart';
import 'package:sinan_mobile/models/issue.dart';
import 'package:sinan_mobile/models/rules.dart';

/// 纯规则回归：这些口径必须与桌面端 `Sinan.Core/Utils` 完全一致，
/// 否则双端统计会对不上。改规则先改这里。
void main() {
  group('parseRawDate', () {
    test('两位月日按基准年补全', () {
      expect(Rules.parseRawDate('11.5', baseYear: 2026), DateTime(2026, 11, 5));
      expect(Rules.parseRawDate('11-25', baseYear: 2026), DateTime(2026, 11, 25));
      expect(Rules.parseRawDate('11/5', baseYear: 2026), DateTime(2026, 11, 5));
    });

    test('完整年月日', () {
      expect(Rules.parseRawDate('2026.11.5'), DateTime(2026, 11, 5));
      expect(Rules.parseRawDate('2026年11月5日'), DateTime(2026, 11, 5));
    });

    test('/ 与已下图不是日期', () {
      expect(Rules.parseRawDate('/'), isNull);
      expect(Rules.parseRawDate('已下图'), isNull);
      expect(Rules.parseRawDate(''), isNull);
    });

    test('非法月日不解析', () {
      expect(Rules.parseRawDate('13.5', baseYear: 2026), isNull);
      expect(Rules.parseRawDate('11.40', baseYear: 2026), isNull);
    });
  });

  group('deriveStatus', () {
    List<IssueStage> stages(Map<String, StageState> states) => [
          for (final code in StageCodes.all)
            IssueStage(
              code: code,
              ownerText: '',
              dueRaw: '',
              state: states[code] ?? StageState.notStarted,
            ),
        ];

    test('全空是待分派', () {
      expect(Rules.deriveStatus(stages({})), IssueStatuses.unassigned);
    });

    test('方案完成后进入设计中', () {
      expect(
        Rules.deriveStatus(stages({StageCodes.plan: StageState.done})),
        IssueStatuses.designing,
      );
    });

    test('前序已处理时不停留在待分派', () {
      expect(
        Rules.deriveStatus(stages({
          StageCodes.plan: StageState.done,
          StageCodes.design: StageState.done,
        })),
        IssueStatuses.material,
      );
    });

    test('全部完成进入待验证', () {
      expect(
        Rules.deriveStatus(stages({
          for (final code in StageCodes.all) code: StageState.done,
        })),
        IssueStatuses.verifying,
      );
    });

    test('有完成说明进入待验证', () {
      expect(
        Rules.deriveStatus(stages({}), completionText: '现场已确认'),
        IssueStatuses.verifying,
      );
    });
  });

  group('resolveSubproject', () {
    test('机台号段归组', () {
      expect(Rules.resolveSubproject('P7391101'), 'P7391-01');
      expect(Rules.resolveSubproject('P7391205'), 'P7391-02');
      expect(Rules.resolveSubproject('P7391309'), 'P7391-03');
    });

    test('位数异常留待确认', () {
      expect(Rules.resolveSubproject('P73913118'), isNull);
    });
  });

  group('机台号与附件路径', () {
    test('格式校验接受三位序号与后缀', () {
      expect(Rules.isMachineCode('P7391101'), isTrue);
      expect(Rules.isMachineCode('p7391101'), isTrue);
      expect(Rules.isMachineCode(' P7391106-2 '), isTrue);
    });

    test('笔误与空值不通过格式校验', () {
      expect(Rules.isMachineCode('P73913118'), isFalse);
      expect(Rules.isMachineCode('P739110'), isFalse);
      expect(Rules.isMachineCode(''), isFalse);
    });

    test('从扫码原文提取机台号', () {
      expect(Rules.extractMachineCode('P7391106'), 'P7391106');
      expect(Rules.extractMachineCode(' p7391106 '), 'P7391106');
      expect(Rules.extractMachineCode('MACHINE:P7391106'), 'P7391106');
      expect(Rules.extractMachineCode('http://x/P7391106-2'), 'P7391106-2');
      expect(Rules.extractMachineCode('P7391106/P7391107'), 'P7391106');
    });

    test('多一位的未知标签不误截', () {
      expect(Rules.extractMachineCode('P73913118'), isNull);
      expect(Rules.extractMachineCode('P73911061'), isNull);
      expect(Rules.extractMachineCode('OTHER-ABC'), isNull);
    });

    test('附件相对路径固定用正斜杠', () {
      expect(
        Rules.attachmentRelativePath('X1', '1700000000abc.jpg'),
        'attachments/X1/1700000000abc.jpg',
      );
    });
  });

  group('新建问题的阶段初始状态', () {
    test('已选责任阶段即进行中，缺责任人/日期不算未开始', () {
      expect(Rules.initialStageState('', ''), StageState.inProgress);
      expect(Rules.initialStageState('王工', ''), StageState.inProgress);
    });

    test('/ 为不适用，已下图为已完成', () {
      expect(Rules.initialStageState('', '/'), StageState.na);
      expect(Rules.initialStageState('', '已下图'), StageState.done);
    });
  });

  group('我的待办与风险排序', () {
    Issue makeIssue({
      required String id,
      required String status,
      required int sourceRow,
      required List<IssueStage> stages,
    }) {
      return Issue(
        id: id,
        seqNo: id,
        machineCode: 'P7391101',
        subprojectCode: 'P7391-01',
        title: '测试问题 $id',
        solution: '',
        status: status,
        stages: stages,
        sourceRow: sourceRow,
      );
    }

    IssueStage stage(String code, String owner, StageState state,
            {DateTime? due}) =>
        IssueStage(
          code: code,
          ownerText: owner,
          dueRaw: '',
          dueDate: due,
          state: state,
        );

    test('只取本人、未完成、未关闭的阶段', () {
      final issues = [
        makeIssue(id: 'A', status: IssueStatuses.designing, sourceRow: 1, stages: [
          stage(StageCodes.plan, '张工', StageState.done),
          stage(StageCodes.design, '张工', StageState.inProgress),
          stage(StageCodes.material, '李工', StageState.inProgress),
        ]),
        makeIssue(id: 'B', status: IssueStatuses.closed, sourceRow: 2, stages: [
          stage(StageCodes.design, '张工', StageState.inProgress),
        ]),
      ];
      final mine = Rules.myStageTasks(issues, '张工');
      expect(mine.length, 1);
      expect(mine.single.issue.id, 'A');
      expect(mine.single.stage.code, StageCodes.design);
    });

    test('空账号不返回任务', () {
      final issues = [
        makeIssue(id: 'A', status: IssueStatuses.designing, sourceRow: 1, stages: [
          stage(StageCodes.design, '张工', StageState.inProgress),
        ]),
      ];
      expect(Rules.myStageTasks(issues, '  '), isEmpty);
    });

    test('倒挂优先，逾期次之，已关闭不参与', () {
      final inverted = makeIssue(
        id: '倒挂',
        status: IssueStatuses.assembling,
        sourceRow: 9,
        stages: [
          stage(StageCodes.design, '', StageState.inProgress,
              due: DateTime(2026, 11, 20)),
          stage(StageCodes.assembly, '', StageState.inProgress,
              due: DateTime(2026, 11, 10)),
        ],
      );
      final overdue = makeIssue(
        id: '逾期',
        status: IssueStatuses.designing,
        sourceRow: 1,
        stages: [
          stage(StageCodes.design, '', StageState.inProgress,
              due: DateTime(2026, 11, 1)),
        ],
      );
      final closed = makeIssue(
        id: '关闭',
        status: IssueStatuses.closed,
        sourceRow: 0,
        stages: [
          stage(StageCodes.design, '', StageState.inProgress,
              due: DateTime(2026, 1, 1)),
        ],
      );
      final ordered = Rules.attentionOrder([overdue, closed, inverted]);
      expect(ordered.map((i) => i.id).toList(), ['倒挂', '逾期']);
    });
  });

  group('风险口径', () {
    Issue issueWith({
      required String status,
      required DateTime designDue,
      required DateTime assemblyDue,
      StageState designState = StageState.inProgress,
    }) {
      return Issue(
        id: 'X1',
        seqNo: '1',
        machineCode: 'P7391101',
        subprojectCode: 'P7391-01',
        title: '测试问题',
        solution: '',
        status: status,
        stages: [
          IssueStage(
            code: StageCodes.plan,
            ownerText: '张工',
            dueRaw: '11.1',
            state: StageState.done,
          ),
          IssueStage(
            code: StageCodes.design,
            ownerText: '李工',
            dueRaw: '',
            dueDate: designDue,
            state: designState,
          ),
          IssueStage(
            code: StageCodes.material,
            ownerText: '王工',
            dueRaw: '',
            state: StageState.notStarted,
          ),
          IssueStage(
            code: StageCodes.assembly,
            ownerText: '赵工',
            dueRaw: '',
            dueDate: assemblyDue,
            state: StageState.inProgress,
          ),
        ],
      );
    }

    test('设计晚于装配即倒挂', () {
      final issue = issueWith(
        status: IssueStatuses.designing,
        designDue: DateTime(2026, 11, 20),
        assemblyDue: DateTime(2026, 11, 10),
      );
      expect(Rules.isPlanInverted(issue), isTrue);
    });

    test('逾期取未完成阶段的最长天数', () {
      final today = DateTime(2026, 11, 24);
      final issue = issueWith(
        status: IssueStatuses.designing,
        designDue: DateTime(2026, 11, 21),
        assemblyDue: DateTime(2026, 11, 17),
      );
      expect(Rules.overdueDays(issue, today: today), 7);
    });

    test('已关闭不计逾期', () {
      final today = DateTime(2026, 11, 24);
      final issue = issueWith(
        status: IssueStatuses.closed,
        designDue: DateTime(2026, 11, 1),
        assemblyDue: DateTime(2026, 11, 2),
      );
      expect(Rules.overdueDays(issue, today: today), 0);
    });
  });

  group('serverVersionsOf', () {
    // pull 型冲突"保留手机"的版本基准提取：桌面端下行快照（camelCase）→
    // 待传操作重发时的 baseVersion。快照字段缺失/非法时不得误写版本号。
    test('问题与各阶段版本分开提取', () {
      final snapshot = Rules.serverVersionsOf({
        'id': 'ISS-0001',
        'version': 5,
        'stages': [
          {'code': 'plan', 'version': 2},
          {'code': 'assembly', 'version': 7},
        ],
      });
      expect(snapshot.issueVersion, 5);
      expect(snapshot.stageVersions['plan'], 2);
      expect(snapshot.stageVersions['assembly'], 7);
    });

    test('快照缺 stages 或字段非法时安全回退为 0', () {
      final empty = Rules.serverVersionsOf({'id': 'ISS-0001'});
      expect(empty.issueVersion, 0);
      expect(empty.stageVersions, isEmpty);

      final broken = Rules.serverVersionsOf({
        'version': 'not-a-number',
        'stages': 'not-a-list',
      });
      expect(broken.issueVersion, 0);
      expect(broken.stageVersions, isEmpty);
    });

    test('阶段缺 version 或非正数提取为 0，调用方按 0 跳过不误写', () {
      final snapshot = Rules.serverVersionsOf({
        'version': 3,
        'stages': [
          {'code': 'plan'},
          {'code': 'design', 'version': 'x'},
          {'code': 'material', 'version': 0},
          {'code': 'assembly', 'version': 4},
        ],
      });
      expect(snapshot.issueVersion, 3);
      // 缺失/非法/非正数一律 0：bump 时 version<=0 跳过该阶段，
      // 保留旧 baseVersion 让服务端继续判冲突，绝不静默覆盖。
      expect(snapshot.stageVersions['plan'], 0);
      expect(snapshot.stageVersions['design'], 0);
      expect(snapshot.stageVersions['material'], 0);
      expect(snapshot.stageVersions['assembly'], 4);
    });
  });

  group('时间管理（开始/结束时间）', () {
    test('formatDateTime 空值给破折号，有值按本地时分展示', () {
      expect(Rules.formatDateTime(null), '—');
      final local = DateTime(2026, 11, 29, 9, 5);
      expect(Rules.formatDateTime(local), '2026-11-29 09:05');
    });

    test('durationLabel 两边都有按跨度算', () {
      final start = DateTime(2026, 11, 29, 9, 0);
      expect(
          Rules.durationLabel(start, DateTime(2026, 11, 29, 11, 30),
              closed: true),
          '2 小时 30 分');
      expect(
          Rules.durationLabel(start, DateTime(2026, 12, 1, 10, 0),
              closed: true),
          '2 天 1 小时');
      expect(
          Rules.durationLabel(start, DateTime(2026, 11, 29, 9, 20),
              closed: true),
          '20 分钟');
    });

    test('durationLabel 只有开始且未关闭：算到 now 并标进行中', () {
      final start = DateTime(2026, 11, 29, 9, 0);
      final now = DateTime(2026, 11, 29, 10, 15);
      expect(
          Rules.durationLabel(start, null, closed: false, now: now),
          '进行中 · 已 1 小时 15 分');
    });

    test('缺开始 / 已关闭但没有结束 / 结束早于开始：破折号，不编数字', () {
      final start = DateTime(2026, 11, 29, 9, 0);
      expect(Rules.durationLabel(null, start, closed: false), '—');
      // 已关闭但结束时间为空：不再用"当前时刻"凑一个假耗时。
      expect(Rules.durationLabel(start, null, closed: true), '—');
      expect(
          Rules.durationLabel(start, DateTime(2026, 11, 29, 8, 0),
              closed: true),
          '—');
    });

    test('Issue.copyWith 能写入与清空开始/结束时间', () {
      final issue = Issue(
        id: 'x',
        seqNo: '001',
        machineCode: 'P7391101',
        subprojectCode: 'P7391-01',
        title: 't',
        solution: '',
        status: IssueStatuses.assembling,
        stages: const [],
      );
      final start = DateTime(2026, 11, 29, 9, 0);
      final withTime = issue.copyWith(startAt: start, endAt: start);
      expect(withTime.startAt, start);
      expect(withTime.endAt, start);
      final cleared = withTime.copyWith(clearEndAt: true);
      expect(cleared.endAt, isNull);
      expect(cleared.startAt, start);
    });
  });
}
