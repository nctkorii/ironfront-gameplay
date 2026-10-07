// The interface in Chinese (4): the government and laws, research, occupation, the counters and labels on the map,
// fleets and air wings on the map, loading screens and the performance test.

export const UI4: Record<string, string> = {
  // government
  'Summoning the cabinet…': '正在召集内阁……', Democracy: '民主', 'Governing party:': '执政党：', 'Next general election:': '下次大选：',
  'The voters choose the head of government; ministers come from the governing party. A nation at total war may postpone the vote (the United States never does).': '选民选择政府首脑；部长来自执政党。处于总体战中的国家可以推迟选举（美国从不推迟）。',
  'No elections decide the government here: the head of government is appointed (at a cost in political power).': '这里的政府不由选举决定：政府首脑由任命产生（需要花费政治点数）。',
  Vacant: '空缺', 'No one else is available for this post.': '没有其他人可以担任这个职位。',
  'No general holds a command. Hire one and give him a division: he lends his skill to every division fighting beside it.': '没有将领担任指挥。聘用一名将领并交给他一个师：他的能力会惠及与之并肩作战的每个师。',
  'Commands the': '指挥', 'Awaiting a command — select a division and assign him': '等待指挥任务——选中一个师并任命他', Retire: '退役', Hire: '聘用',
  'Should stability fall below 20% while another ideology is popular, revolution may follow.': '如果稳定度跌破20%而另一种意识形态又深得人心，就可能爆发革命。', 'Nothing out of the ordinary.': '一切如常。',
  'Member of the': '成员：', 'Not possible.': '不可能。', 'The cabinet': '内阁', 'click a post to replace its holder': '点击职位以更换任职者', Generals: '将领', 'Laws & the Nation': '法律与国家',
  'Public opinion': '公众舆论', '✓ In force': '✓ 生效中', 'National situation': '国家状况', 'Alliances & obligations': '同盟与义务', 'No alliance.': '没有同盟。',
  // research
  Researching: '正在研究', Stop: '停止', 'Nothing is being researched — choose a glowing technology.': '没有在研究任何项目——请选择一项发光的技术。', 'Requires nothing': '无前置要求', 'Click to research': '点击研究',
  // occupation and the performance test
  'Reading the reports of the military governors…': '正在阅读军事总督的报告……', 'We occupy no foreign territory.': '我们没有占领任何外国领土。',
  'Occupied Territory': '占领区', 'Control is not ownership: these lands keep their lawful owners until a treaty says otherwise': '控制不等于拥有：在条约另有规定之前，这些土地仍归其合法所有者',
  'Performance test': '性能测试', Finished: '已完成', Waiting: '等待中', Scenario: '场景', Units: '部队', Draws: '绘制调用', Triangles: '三角形',
  'Frame times while the camera flies a fixed path (and the clock runs, where marked). GPU time is shown where the browser exposes timer queries. Results depend on the machine: run the same test on slower computers.':
    '镜头沿固定路径飞行时（以及标注处时钟运行时）的帧时间。浏览器支持计时查询时会显示GPU时间。结果取决于机器：请在较慢的电脑上运行同样的测试。',
  'war (clock running)': '战争（时钟运行）', 'hundreds of divisions': '数百个师', 'fleets & aircraft': '舰队与飞机', 'open negotiations': '进行中的谈判',
  // the map: counters, labels, fleets, aircraft
  Sea: '海上', Rail: '铁路', 'agents (doubtful)': '特工（存疑）', estimate: '估计', 'Out of supply': '断绝补给', 'Industry unknown — reconnaissance needed': '工业未知——需要侦察',
  'Air wings based here': '驻扎于此的航空联队', 'In harbour': '在港', Patrolling: '巡逻中', 'Hunting enemy squadrons': '猎杀敌方分舰队', 'Escorting convoys': '护航船队',
  'Raiding enemy shipping': '袭击敌方航运', 'Bombarding the coast': '炮击海岸', Blockading: '封锁中', 'no ships': '没有舰船', 'On the ground': '在地面', Interception: '拦截',
  'Seen now (our troops or scouts are in contact)': '现在可见（我方部队或侦察兵正在接触）', Eruption: '火山喷发', 'Surveying the world': '测绘世界', 'Charting the frontiers': '绘制边界',
  // postures, states and missions (as the interface names them)
  Idle: '待命', March: '行军', Entrench: '构筑工事', Encamp: '扎营', ForcedMarch: '强行军', Recon: '侦察', Reserve: '预备队', Redeploy: '战略调动', Moving: '移动中', Embarking: '登船中',
  Embarked: '已登船', Disembarking: '登陆中', Garrisoned: '驻防', Entrenched: '据壕', Encamped: '扎营', InCombat: '战斗中', Retreating: '撤退中', Reorganizing: '整编中',
  Queued: '排队中', Active: '进行中', Paused: '已暂停', Blocked: '受阻', Completed: '已完成', Cancelled: '已取消', Failed: '失败', Port: '港口', Patrol: '巡逻', Intercept: '拦截',
  Escort: '护航', Raid: '袭击', Bombard: '炮击', Blockade: '封锁', Superiority: '制空', Bombing: '轰炸', Support: '支援', NavalPatrol: '海上巡逻', Airlift: '空运',
  Attack: '进攻', Garrison: '驻防', Embark: '登船', Follow: '跟随', Reinforce: '增援', Move: '移动', Reserves: '预备役',
  Industry: '工业', Military: '军事', Naval: '海军', Infrastructure: '基础设施', City: '城市',
};

export const UI4_T: [string, string][] = [
  ['{0} · {1} political power', '{0} · {1}政治点数'], ['In service {0}–{1}', '在任{0}—{1}'], ['In service {0}–{1} {2}', '在任{0}—{1} {2}'], ['Appoint for {0} political power', '花费{0}政治点数任命'],
  ['{0} of {1} commands · hire for {2} PP', '{0}/{1}个指挥职位 · 聘用需{2}政治点数'], ['{0} political power', '{0}政治点数'], ['for {0} more years', '还有{0}年'],
  ['Effects: {0}', '效果：{0}'], ['Unlocks: {0}', '解锁：{0}'], ['Makes possible: {0}', '使之成为可能：{0}'], ['Requires: {0}', '需要：{0}'], ['Leads to: {0}', '通向：{0}'],
  ['Cost {0} · about {1} months', '费用{0} · 约{1}个月'], ['Cost {0}{1} · about {2} months', '费用{0}{1} · 约{2}个月'], ['+{0} a month · {1} of {2} known', '每月 +{0} · 已掌握{1}/{2}'],
  ['{0} ({1} provinces)', '{0}（{1}个省）'], ['{0} in the occupied lands of {1}.', '{1}被占领土上的{0}。'], ['Extraction {0}% of output · resistance ×{1}', '榨取产出的{0}% · 抵抗 ×{1}'],
  ['Resistance {0}% · compliance {1}%', '抵抗{0}% · 顺从{1}%'], ['We take {0}% of its output', '我方获取其产出的{0}%'], ['Garrison: 1 division', '守军：1个师'], ['Garrison: {0} divisions', '守军：{0}个师'],
  ['Running: {0}…', '运行中：{0}……'], ['{0}: {1} {2} division ({3})', '{0}：{1}{2}师（{3}）'], ['{0}: {1} {2} divisions ({3})', '{0}：{1}{2}师（{3}）'],
  ['day {0}, odds {1}×, progress {2}%', '第{0}天，优势{1}×，进展{2}%'], ['Estimated strength: {0}–{1} men (1 division)', '估计兵力：{0}—{1}人（1个师）'], ['Estimated strength: {0}–{1} men ({2} divisions)', '估计兵力：{0}—{1}人（{2}个师）'],
  ['Commander: {0}', '指挥官：{0}'], ['Order abandoned: {0}', '命令已放弃：{0}'], ['1 division · strength {0}% · cohesion {1}% · supply {2}%', '1个师 · 兵力{0}% · 组织度{1}% · 补给{2}%'],
  ['{0} divisions · strength {1}% · cohesion {2}% · supply {3}%', '{0}个师 · 兵力{1}% · 组织度{2}% · 补给{3}%'], ['Click to select · ctrl-click to add or remove · right-click with troops selected: orders', '点击选中 · Ctrl+点击添加或移除 · 选中部队后右键：命令'],
  ['{0} ({1}% · org {2}%)', '{0}（{1}% · 组织度{2}%）'], ['{0} ({1} mo)', '{0}（{1}个月）'], ['Factory level {0}', '工厂等级{0}'], ['Fortifications level {0}', '要塞等级{0}'], ['Airfield level {0}', '机场等级{0}'],
  ['Development {0}', '发展度{0}'], ['1 division garrisoned in the town', '1个师驻防城内'], ['{0} divisions garrisoned in the town', '{0}个师驻防城内'], ['Building {0}', '正在建设{0}'],
  ['Condition {0}% · readiness {1}%', '状况{0}% · 战备{1}%'], ['Airfield — 1 wing ({0} aircraft)', '机场——1个联队（{0}架飞机）'], ['Airfield — {0} wings ({1} aircraft)', '机场——{0}个联队（{1}架飞机）'],
  ['Could not load {0} ({1})', '无法加载{0}（{1}）'], ['{0}d', '{0}天'], ['{0} div.', '{0}个师'],
];
