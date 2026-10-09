// The title screens: loading, the main menu (a recruiting poster), choosing a nation (its service file), and the
// field manual.
import { useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { continueGame, hasSave, newGame, previewNation, toMenu, toSelect } from '../app/controller';
import type { NationDetail } from '../types';
import { flagURL } from './flags';
import { fmtDay, men, money } from './fmt';
import { Icon } from './icons';
import { useCall } from './common';
import { lang, setLang, zh, type Lang } from '../i18n';

/** English or Chinese (the page reloads in the other language). The names stand in their own languages. */
export function LangSwitch() {
  return (
    <div class="seg lang-switch" data-notr>
      {([['en', 'English'], ['zh', '简体中文']] as [Lang, string][]).map(([l, name]) => (
        <button class={`segb ${lang === l ? 'on' : ''}`} onClick={() => setLang(l)}>{name}</button>
      ))}
    </div>
  );
}

function Title() {
  return (
    <div class="poster-title">
      <div class="pt-kicker">A Grand Strategy of the Chinese Republic</div>
      <h1 class="pt-name">IRON FRONT</h1>
      <div class="pt-rule"><span>1912 — 1950</span></div>
    </div>
  );
}

export function Loading() {
  const s = useStore();
  return (
    <div class="loading">
      <Title />
      <div class="loading-stage">{s.ui.error ? <span class="alarm">{s.ui.error}</span> : <><span class="spinner" /> {s.ui.loadingStage}…</>}</div>
    </div>
  );
}

export function MainMenu() {
  const meta = hasSave();
  const [help, setHelp] = useState(false);
  return (
    <div class="menu-screen">
      <div class="poster">
        <Title />
        <p class="poster-blurb">
          13 February 1912. Yesterday the last emperor of the Qing gave up the throne; two thousand years of empire are over.
          Yuan Shikai rules the Republic from Peking, the revolutionaries hold the south, the generals keep their own armies, and Japan and Russia
          wait in Manchuria. Build an army, lay the railways, choose your allies — and decide who will rule China.
        </p>
        <div class="poster-buttons">
          <button class="btn primary big" onClick={() => toSelect()}>
            <Icon name="flag" /> New Campaign — 1912
          </button>
          {meta && (
            <button class="btn big" onClick={async () => { if (!(await continueGame())) store.toast('The saved game could not be read.', 'bad'); }}>
              <Icon name="save" /> Continue — {meta.name}, {fmtDay(meta.date)}
            </button>
          )}
          <button class="btn big ghost" onClick={() => setHelp(true)}>
            <Icon name="help" /> Field Manual
          </button>
        </div>
        <LangSwitch />
        <div class="poster-foot">The rules engine runs in WebAssembly, in its own thread</div>
      </div>
      {help && <HelpModal onClose={() => setHelp(false)} />}
    </div>
  );
}

const DIFFICULTY: Record<string, [string, string]> = {
  CHI: ['Hard', 'hard'], KMT: ['Very hard', 'vhard'], JAP: ['Normal', 'normal'], RUS: ['Hard', 'hard'], GBR: ['Normal', 'normal'],
  FRA: ['Normal', 'normal'], GER: ['Very hard', 'vhard'], USA: ['Easy', 'easy'],
};
/** The order of the great powers on the selection list: China's two governments first. */
const ORDER = ['CHI', 'KMT', 'JAP', 'RUS', 'GBR', 'FRA', 'GER', 'USA'];

export function NationSelect() {
  const s = useStore();
  const [historical, setHistorical] = useState(true);
  const tag = s.ui.pickNation ?? 'CHI';
  const v = s.v!;
  const n = v.nations[tag];
  // the great powers as they stand at the start (their names and flags of 1912, not of the static data)
  const majors = Object.values(v.nations).filter((x) => x.alive && x.major).sort((a, b) => (ORDER.indexOf(a.tag) + 99) % 99 - (ORDER.indexOf(b.tag) + 99) % 99);
  const d = useCall<NationDetail>(n ? 'nation' : null, { tag }, [tag]);
  const diff = DIFFICULTY[tag] ?? ['Minor power', 'hard'];
  return (
    <div class="select-screen">
      <div class="select-list">
        <div class="sl-title">Choose your nation</div>
        <div class="sl-sub">China and the powers in Asia — or click any country on the map</div>
        {majors.map((m) => (
          <button class={`nation-row ${m.tag === tag ? 'on' : ''}`} onClick={() => previewNation(m.tag)}>
            <img class="flag" src={flagURL(m.flag)} alt="" />
            <span class="nr-name">{m.name}</span>
            <span class={`diff ${DIFFICULTY[m.tag]?.[1]}`}>{DIFFICULTY[m.tag]?.[0]}</span>
          </button>
        ))}
        <button class="btn ghost" onClick={() => toMenu()}>
          ← Back
        </button>
      </div>
      {n && (
        <div class="select-detail document">
          <div class="sd-stamp">{diff[0]}</div>
          <div class="sd-head">
            <img class="flag big" src={flagURL(n.flag, 90, 60)} alt="" />
            <div>
              <div class="sd-name">{n.name}</div>
              <div class="sd-gov">{s.cat!.govNames[n.gov]}</div>
            </div>
          </div>
          <p class="sd-desc">{d?.desc || `A ${n.major ? 'great' : 'minor'} power at the dawn of the twentieth century. Survive, grow and choose your friends wisely.`}</p>
          {d && (
            <div class="sd-stats">
              <SdStat label="Provinces" value={d.provinces} />
              <SdStat label="Factories" value={d.factories} />
              <SdStat label="GDP / year" value={money(d.gdp)} />
              <SdStat label="Revenue / month" value={money(d.revenue)} />
              <SdStat label="Divisions" value={d.divisions} />
              <SdStat label="Men under arms" value={men(d.men)} />
            </div>
          )}
          <label class="check">
            <input type="checkbox" checked={historical} onChange={(ev) => setHistorical((ev.target as HTMLInputElement).checked)} />
            <span>Historical AI — other nations tend to follow the course of history (a sandbox either way: nothing happens without cause)</span>
          </label>
          <button class="btn primary big wide" disabled={s.ui.processing} onClick={() => newGame(tag, historical)}>
            <Icon name="flag" /> {s.ui.processing ? 'Mobilising…' : `Lead ${n.name}`}
          </button>
        </div>
      )}
    </div>
  );
}

function SdStat({ label, value }: { label: string; value: string | number }) {
  return (
    <div class="sd-stat">
      <div class="sd-v">{value}</div>
      <div class="sd-l">{label}</div>
    </div>
  );
}

export function HelpModal({ onClose }: { onClose: () => void }) {
  return (
    <div class="modal-back" onClick={onClose}>
      <div class="modal document help-modal" onClick={(e) => e.stopPropagation()}>
        <div class="doc-head">Field Manual</div>
        {zh ? <HelpBodyZh /> : <div class="help-body">
          <h3><Icon name="play" size={16} /> Time</h3>
          <p>
            The world moves a day at a time. Press <b>Space</b> or the play button to let the days run and choose one of five speeds (<b>+</b>/<b>−</b>);
            pause at any moment to give orders, or press <b>Enter</b> (the arrow beside the globe) to pass a whole month. The clock stops by itself when a decision awaits you. The economy, politics and diplomacy settle on the
            first of each month; armies march, fight and assemble day by day. The game goes on after 1945.
          </p>
          <h3><Icon name="globe" size={16} /> The map</h3>
          <p>Drag the map (or use WASD, or push the cursor to the screen edge) to pan; scroll to zoom — the camera tilts down to the land as it comes close and stops at the edges of the map. Keys 1–5 set the speed and Shift+1–6 switch map modes; O opens the roads and railways, H returns to the capital.</p>
          <h3><Icon name="politics" size={16} /> The command bar</h3>
          <p>
            The flag (or <b>Tab</b>) opens the nation's full report. The six round seals beneath it are the departments: Council <b>C</b>, Research <b>R</b>,
            Laws <b>L</b>, Intelligence <b>I</b>, Treasury &amp; Governance <b>T</b> and Diplomacy <b>P</b> (or F1–F6). Around the globe: Factions <b>F</b>,
            land <b>G</b>, sea <b>N</b> and air <b>V</b> forces, Wars <b>X</b> and map Modes <b>M</b>. Dispatches wait as seals on the left: left-click to read
            one, right-click to put it away.
          </p>
          <h3><Icon name="army" size={16} /> Armies</h3>
          <p>
            Click a counter or the soldiers themselves to select a formation; <b>ctrl-click</b> adds or removes one, <b>shift-drag</b> draws a box
            round several. With troops selected the cursor tells you what a <b>right-click</b> will do — march, attack, enter or storm a town, embark,
            land — and a card shows the route, the days and anything to know, or why it cannot be done. Orders stand until done: an offensive fights
            on through the enemy's provinces, a march goes on day after day. <b>Shift+right-click</b> adds a waypoint; <b>Z</b> stops at once.
            Right-click another of our formations to follow it, support it, merge with it or exchange divisions. Nothing merges unless you ask.
          </p>
          <p>
            Postures change how a force moves and fights: <b>forced march</b> (faster, tiring), <b>entrench</b> (digs in), <b>encamp</b> (rest and refit),
            <b>reconnaissance</b> (sees two provinces out), <b>reserve</b> (moves up to battles nearby) and <b>strategic redeployment</b> (fast by rail
            through friendly land, unready on arrival). Enemy troops watch the provinces around them: you cannot slip past them, and moving among
            them is slow.
          </p>
          <h3><Icon name="battle" size={16} /> Battles</h3>
          <p>
            Attacking a defended province starts a battle fought hour by hour, as in Hearts of Iron IV, from where your troops stand: each side spends
            its attacks against the other's defense (breakthrough for the attacker), and a division whose organisation is gone falls back — or is
            destroyed, if it is surrounded. Win, and your troops march in; lose, and they stay where they were. Organisation only comes back out of
            battle. Throw in more divisions, pull some out, or call off the attack whenever you like; the bar shows how far the attack has broken in.
            Hover over an enemy province with divisions selected to see the odds; right-click an enemy force to attack it wherever it goes.
          </p>
          <h3><Icon name="target" size={16} /> Battle plans</h3>
          <p>
            Select a corps or an army and press <b>K</b> (or the target button in its panel) to draw a plan. <b>Click</b> enemy provinces along the
            border — they are lit amber — to make the front (<b>shift-drag</b> paints), <b>right-click</b> the province to take as the objective, and
            press <b>Enter</b>. The divisions take up their places along the line; while they wait there, supplied, <b>readiness</b> builds up to an attack
            bonus of +10% — more with the right doctrine and a good general, faster with telephones and radio — which wears off as the offensive goes
            forward (half of it counts on defence). <b>Execute</b> and the plan gives every division its orders day by day: the divisions
            facing a province attack it together once they are fit (supplied, organisation 50% or more), walk into ground left open, and move on as the
            front moves. The plan warns you when it judges an attack risky, but makes it; it never attacks out of supply, with exhausted divisions, or into
            a neutral's land. The plan panel says what every division is doing and why. <b>Stop</b> takes one division under your own orders (as does any
            order you give it); <b>Return</b> gives it back. Pause, edit, assign more divisions or cancel at any time; plans are saved with the game.
          </p>
          <p>
            A plan can do more. <b>Shift+right-click</b> adds objectives in turn: when one falls, the offensive goes on to the next. <b>Whole border</b>
            makes the front the entire border with one nation, following it as it moves (each division keeps to its own theatre). <b>Landing</b> takes
            a stretch of enemy coast from the sea: the divisions embark at a harbour of ours (troopships needed) and go on overland from the beachhead.
            Draw a <b>fallback line</b> through provinces of ours; <b>Fall back</b> calls off the attacks and the divisions dig in on it, <b>Back to the
            front</b> prepares the plan again. The panel shows the dangers to the line (divisions cut off, salients), the supply to expect along the
            axis, the engine's odds at the spearhead (also on the map) and how every division's last battle ended, and why. <b>Shift+7</b> shows the
            supply map. Railways taken change hands damaged: no trains for 5 days on your own land, 10 after a conquest. The enemy plans its offensives
            against you the same way.
          </p>
          <h3><Icon name="rail" size={16} /> Roads & railways</h3>
          <p>
            Open Roads (O) to see the network in colour. To build, pick a type, then either click two towns (the engineers survey the way) or draw the line
            yourself — with curves on, each stretch bends on smoothly from the last towards the mouse.
          </p>
          <h3><Icon name="money" size={16} /> Economy & trade</h3>
          <p>
            All money is in real dollars of the day. Prices rise with the years and with war; print money and inflation follows. Oil fuels tanks, ships and
            aircraft; coal and iron feed industry. Sign contracts in the Trade department to buy what you lack or sell what you have to spare. Each
            province can hold only so many factory levels — raise its development to lift the ceiling.
          </p>
          <h3><Icon name="cabinet" size={16} /> Government</h3>
          <p>Appoint ministers and hire generals with political power. In democracies the voters choose the government at elections held on the nation's own calendar.</p>
          <h3><Icon name="construct" size={16} /> Build mode</h3>
          <p>
            Press <b>B</b> (or the hammer seal) to put the interface away and build. Click one of your provinces, choose a building from the tray, and place
            it anywhere inside that province — not on water or mountains. <b>R</b> turns it, right-click puts it down; right-click a standing building to
            pull it down. Town works (districts, harbours) are raised by clicking the town, which grows as they are finished.
          </p>
          <h3><Icon name="locate" size={16} /> Intelligence</h3>
          <p>You see foreign troops only on your own soil and, at war, where they face your armies. Allies may agree to share their troop positions (Diplomacy).</p>
        </div>}
        <button class="btn primary" onClick={onClose}>
          Understood
        </button>
      </div>
    </div>
  );
}

/** The field manual in Chinese (its English runs around the keys and cannot be translated piece by piece). */
function HelpBodyZh() {
  return (
    <div class="help-body">
      <h3><Icon name="play" size={16} /> 时间</h3>
      <p>
        世界一天一天地向前推进。按<b>空格键</b>或播放按钮让时间流动，并在五档速度中选择一档（<b>+</b>/<b>−</b>）；随时可以暂停下达命令，或按<b>回车键</b>
        （地球仪旁的箭头）跳过整整一个月。有决定等待你作出时，时钟会自动停止。经济、政治和外交在每月1日结算；军队则逐日行军、作战和集结。1945年之后游戏仍将继续。
      </p>
      <h3><Icon name="globe" size={16} /> 地图</h3>
      <p>拖动地图（或使用WASD，或把光标推到屏幕边缘）进行平移；滚动鼠标滚轮缩放——镜头靠近时会向地面倾斜，并在地图边缘停止。数字键1—5设置速度，Shift+1—6切换地图模式；O打开道路和铁路，H返回首都。</p>
      <h3><Icon name="politics" size={16} /> 指挥栏</h3>
      <p>
        国旗（或<b>Tab</b>）打开国家的完整报告。其下方的六枚圆形印章是各个部门：议会<b>C</b>、科研<b>R</b>、法律<b>L</b>、情报<b>I</b>、国库与施政<b>T</b>和外交<b>P</b>
        （或F1—F6）。地球仪周围：阵营<b>F</b>、陆军<b>G</b>、海军<b>N</b>和空军<b>V</b>、战争<b>X</b>以及地图模式<b>M</b>。电报以印章的形式排在左侧：左键阅读，右键收起。
      </p>
      <h3><Icon name="army" size={16} /> 军队</h3>
      <p>
        点击部队标牌或士兵本身即可选中一个编队；<b>Ctrl+点击</b>添加或移除，<b>Shift+拖动</b>框选多个。选中部队后，光标会告诉你<b>右键</b>将做什么——行军、进攻、进入或强攻城镇、登船、登陆——
        并有卡片显示路线、天数和需要注意的事项，或者说明为何无法执行。命令会一直执行到完成：攻势会穿过敌方省份一路打下去，行军会日复一日地继续。<b>Shift+右键</b>添加路径点；<b>Z</b>立即停止。
        右键点击我方另一个编队，可以跟随它、支援它、与之合并或交换师。除非你要求，否则什么都不会合并。
      </p>
      <p>
        姿态会改变部队的行军和作战方式：<b>强行军</b>（更快，但疲劳）、<b>构筑工事</b>（据壕坚守）、<b>扎营</b>（休整补充）、<b>侦察</b>（可看到两个省之外）、<b>预备队</b>（增援附近的战斗）
        和<b>战略调动</b>（经友方领土乘火车快速转移，抵达时尚未准备就绪）。敌军会监视其周围的省份：你无法从他们身边溜过去，在他们之间行进也很缓慢。
      </p>
      <h3><Icon name="battle" size={16} /> 战斗</h3>
      <p>
        进攻有守军的省份会开始一场逐小时进行的战斗（与《钢铁雄心4》相同），部队在原地作战：双方都把攻击投向对方的防御（进攻方则面对突破），组织度耗尽的师会后撤——如果被包围就会被歼灭。获胜后部队开入该省；失败则留在原地。组织度只有在战斗之外才会恢复。
        你可以随时投入更多的师、撤出一部分，或取消进攻；进度条显示进攻突入防线的程度。选中师后把鼠标悬停在敌方省份上即可看到胜算；右键点击敌方部队，可以无论其去向都对其发起进攻。
      </p>
      <h3><Icon name="target" size={16} /> 作战计划</h3>
      <p>
        选中一个军或集团军，按<b>K</b>（或其面板中的目标按钮）绘制计划。<b>点击</b>边界沿线以琥珀色高亮的敌方省份组成战线（按住<b>Shift拖动</b>可连续涂选），<b>右键</b>点击要夺取的省份作为目标，然后按<b>Enter</b>。
        各师在战线上就位；在补给充足的情况下就位等待期间，<b>准备度</b>逐渐提高，提供+10%的攻击加成——合适的学说和优秀的将领可使其更高，野战电话和电台可使其更快——并随攻势推进而消退（防御时计入一半）。<b>执行</b>后，计划每天向每个师下达命令：面对同一省份的各师在状态允许时（有补给、组织度不低于50%）一同进攻，开入无人防守的地区，并随战线推进。
        计划判断进攻风险过高时会发出警告，但仍会执行；它绝不会在补给中断时、以精疲力竭的师或向中立国领土发起进攻。计划面板会说明每个师正在做什么以及原因。<b>停止</b>可由你亲自指挥某个师（你给它下达任何命令也是如此）；<b>归还计划</b>则将其交还。可随时暂停、编辑、编入更多的师或取消；计划随存档保存。
      </p>
      <p>
        计划还能做得更多。<b>Shift+右键</b>可依次追加目标：一个目标陷落后，攻势继续向下一个推进。<b>整条边界</b>以与某国的整条边界为战线，并随边界变化（每个师留在其所在的战区）。<b>登陆</b>从海上夺取一段敌方海岸：各师在我方港口登船（需要运输船），夺取滩头后经陆路继续推进。
        在我方省份上绘制<b>后撤线</b>；<b>后撤</b>取消进攻，各师撤到后撤线上构筑工事，<b>返回前线</b>则重新准备计划。计划面板显示战线面临的危险（被切断的师、突出部）、进攻轴线上预计的补给、引擎对主攻方向的胜算评估（地图上也有显示），以及每个师上一场战斗的结果和原因。<b>Shift+7</b>显示补给地图。
        夺取的铁路易手时会受损：在本国领土上5天内不能通车，征服之地则需10天。敌人也会以同样的方式针对你筹划攻势。
      </p>
      <h3><Icon name="rail" size={16} /> 道路与铁路</h3>
      <p>打开道路（O）可以看到彩色显示的交通网。要修建时，先选择类型，然后点击两个城镇（工程师会勘测路线），或者自己绘制线路——开启曲线时，每一段都会从上一段朝鼠标方向平滑弯曲。</p>
      <h3><Icon name="money" size={16} /> 经济与贸易</h3>
      <p>
        所有金额都以当时的实际美元计算。物价随着年代和战争上涨；印钞就会带来通货膨胀。石油为坦克、舰船和飞机提供燃料；煤炭和钢铁供养工业。在贸易部门签订合同，购买你缺少的东西或出售你富余的东西。
        每个省份能容纳的工厂等级有限——提高其发展度可以提升上限。
      </p>
      <h3><Icon name="cabinet" size={16} /> 政府</h3>
      <p>用政治点数任命部长、聘用将领。在民主国家，选民按照本国的选举日程选出政府。</p>
      <h3><Icon name="construct" size={16} /> 建设模式</h3>
      <p>
        按<b>B</b>（或锤子印章）收起界面进行建设。点击你的一个省份，从托盘中选择建筑，然后把它放在该省内的任何地方——不能在水上或山地。<b>R</b>旋转，右键取消；右键点击已有的建筑可将其拆除。
        城镇工程（城区、港口）通过点击城镇来修建，城镇会随着工程完工而扩大。
      </p>
      <h3><Icon name="locate" size={16} /> 情报</h3>
      <p>你只能在本国领土上看到外国部队，战时还能看到与你的军队对阵的敌军。盟友可以同意共享其部队位置（外交）。</p>
    </div>
  );
}
