// The councils of state in Chinese: each country's institutions (the bodies that pass or block policies) and its heads
// of state. English → Chinese.

export const COUNCIL: Record<string, string> = {
  // United States
  'The President': '总统', President: '总统', 'Proposes legislation and may veto it; Congress can override with two-thirds of both houses.': '提出立法并可行使否决权；国会两院以三分之二多数可推翻否决。',
  'House of Representatives': '众议院', House: '众议院', 'Elected every two years; all money bills start here.': '每两年选举一次；所有财政法案都由此提出。',
  Senate: '参议院', 'Two senators for every state.': '每州两名参议员。',
  // Britain
  'The Cabinet': '内阁', Cabinet: '内阁', "The Prime Minister and the great officers of state set the government's programme.": '首相和各部大臣制定政府施政纲领。',
  'House of Commons': '下议院', Commons: '下议院', 'The elected house: the government must hold its majority.': '民选议院：政府必须保住多数席位。',
  'House of Lords': '上议院', Lords: '上议院', "The hereditary peers can still reject the Commons' bills.": '世袭贵族仍可否决下议院的法案。',
  'Since the Parliament Act of 1911 the Lords can only delay.': '自1911年《议会法》以来，上议院只能拖延法案。',
  // France
  'Council of Ministers': '部长会议', Ministers: '部长们', 'The Président du Conseil and his ministers.': '总理及其部长们。',
  'Chamber of Deputies': '众议院', Chamber: '众议院', 'Elected by universal male suffrage; governments rise and fall here.': '由男子普选产生；政府在这里上台和倒台。',
  'Chosen by the notables of the départements: cautious, rural, anticlerical.': '由各省显要人士选出：谨慎、乡土、反教权。',
  // Germany, Italy
  'The Führer': '元首', 'The Duce': '领袖', Leader: '领袖', 'Rules by decree.': '以命令统治。', 'Reich Cabinet': '帝国内阁',
  'Grand Council of Fascism': '法西斯大委员会', Council: '委员会', "The party's barons: their resentment breeds intrigue.": '党内大佬：他们的不满滋生阴谋。',
  'Wehrmacht High Command': '国防军最高统帅部', 'Army General Staff': '陆军总参谋部', "The generals' confidence matters.": '将军们的信任至关重要。',
  Reichspräsident: '帝国总统', 'Can dissolve the Reichstag and rule by emergency decree.': '可以解散国会，以紧急命令统治。',
  'Reich Government': '帝国政府', 'The Chancellor and his ministers.': '总理及其部长们。', Reichstag: '帝国议会',
  'Elected by proportional representation: fragile coalitions.': '按比例代表制选举：联合政府脆弱。', Reichsrat: '帝国参议院', "The states' chamber.": '各邦的议院。',
  'The Kaiser': '德皇', Kaiser: '德皇', 'Appoints the Chancellor and commands the armed forces.': '任命首相，统率武装部队。',
  'Chancellor & State Secretaries': '首相与国务秘书', Chancellery: '首相府', 'Answerable to the Kaiser, not to the Reichstag.': '对德皇负责，而非对帝国议会负责。',
  Bundesrat: '联邦议会', "The princes' council; Prussia's votes dominate.": '诸侯议会；普鲁士的票数占主导。',
  'Elected by universal male suffrage; it must vote the budget.': '由男子普选产生；预算须经其表决。',
  // Austria-Hungary
  'The Emperor-King': '皇帝兼国王', Emperor: '皇帝', 'Franz Joseph reigns over both halves of the Monarchy.': '弗朗茨·约瑟夫统治着二元君主国的两半。',
  'Common Ministerial Council': '共同大臣会议', 'The joint ministers of war, finance and foreign affairs.': '共同的陆军、财政和外交大臣。',
  'Reichsrat (Austria)': '帝国议会（奥地利）', 'Paralysed by the quarrels of the nationalities.': '因各民族之间的争吵而陷入瘫痪。',
  'Diet of Hungary': '匈牙利议会', Diet: '议会', "The Magyar gentry guard Hungary's rights jealously.": '马扎尔乡绅小心翼翼地捍卫匈牙利的权利。',
  // Soviet Union, Russia
  'General Secretary': '总书记', Secretary: '书记', 'Controls the party apparatus.': '控制党的机器。', Politburo: '政治局',
  'The small circle that decides everything.': '决定一切的小圈子。', 'Central Committee': '中央委员会', "Ratifies the Politburo's line.": '批准政治局的路线。',
  'The Tsar': '沙皇', Tsar: '沙皇', 'Autocrat of All the Russias.': '全俄罗斯的专制君主。', "Serves at the Tsar's pleasure.": '任凭沙皇差遣。',
  'State Council': '国务会议', 'Half appointed by the Tsar: the conservative upper house.': '半数由沙皇任命：保守的上院。',
  'State Duma': '国家杜马', Duma: '杜马', 'The elected assembly conceded in 1905; the Tsar dissolves it at will.': '1905年被迫设立的民选议会；沙皇可随意解散。',
  // Japan
  'The Emperor': '天皇', 'Sacred and inviolable; decisions are made in his name.': '神圣不可侵犯；一切决定以其名义作出。',
  'Army and Navy ministers can bring it down by resigning.': '陆海军大臣可以通过辞职使其倒台。', 'Genrō (Elder Statesmen)': '元老', 'Privy Council': '枢密院',
  Genrō: '元老', Privy: '枢密院', 'The oligarchs behind the throne.': '王座背后的寡头。', 'Imperial Diet': '帝国议会',
  'House of Representatives and House of Peers.': '众议院和贵族院。', 'Army & Navy General Staffs': '陆海军参谋本部', Staffs: '参谋本部',
  'Answerable to the Emperor alone.': '只对天皇负责。',
  // Italy, Ottomans
  'The King': '国王', King: '国王', 'Appoints and dismisses the Prime Minister.': '任免首相。', 'Government by shifting majorities (trasformismo).': '依靠变动不定的多数执政（“变形主义”）。',
  'Elected on a narrow franchise until 1912.': '1912年以前由有限选举产生。', 'Senate of the Kingdom': '王国参议院', 'Appointed for life by the King.': '由国王终身任命。',
  'The Sultan': '苏丹', Sultan: '苏丹', 'Caliph and Padishah.': '哈里发和帕迪沙阿。', 'Grand Vizier & Divan': '大维齐尔与御前会议', Divan: '御前会议',
  'The Sublime Porte.': '高门。', 'General Assembly': '全体议会', Assembly: '议会', 'Restored by the Young Turk revolution of 1908.': '由1908年青年土耳其党革命恢复。',
  // Qing
  'The Throne': '皇位', Throne: '皇位', 'The Hongxian Emperor, Yuan Shikai.': '洪宪皇帝袁世凯。',
  'The child Xuantong Emperor; his father Prince Chun rules as regent.': '年幼的宣统皇帝；其父醇亲王摄政。',
  'The Guangxu Emperor, a prisoner of the Empress Dowager Cixi since 1898.': '光绪皇帝，自1898年起被慈禧太后幽禁。',
  'Imperial Cabinet': '皇族内阁', 'Grand Council': '军机处', 'The Manchu princes and the senior Han officials.': '满洲亲贵和汉族重臣。',
  'Governors-General': '各省总督', Viceroys: '督抚', 'The great regional viceroys command their own armies and collect their own taxes.': '各地封疆大吏自统军队，自征赋税。',
  'Provincial Assemblies': '各省谘议局', Assemblies: '谘议局', 'Gentry and merchants elected on a narrow franchise; they petition for a parliament.': '由有限选举产生的士绅和商人；他们请愿召开国会。',
  'National Assembly (Zizhengyuan)': '资政院', Zizhengyuan: '资政院', 'Half appointed by the throne, half chosen by the provincial assemblies.': '半数由朝廷钦选，半数由各省谘议局互选。',
  // Republic of China (Peking)
  'Yuan Shikai, with the Beiyang Army behind him.': '袁世凯，背后是北洋军。', 'The premier and the ministers, appointed by the president.': '国务总理和各部总长，由大总统任命。',
  'Elected in the winter of 1912–13; the Kuomintang won the most seats.': '于1912—13年冬选举产生；国民党获得最多席位。', 'Chosen by the provincial assemblies.': '由各省议会选出。',
  'The head of the Peking government — and the general who controls the capital.': '北京政府的首脑——以及控制首都的将军。',
  'Premiers came and went with the warlords who backed them.': '国务总理随其背后的军阀走马灯似地更换。', 'Military Governors': '督军', Dujun: '督军',
  'The provinces\' military governors obey Peking when it suits them.': '各省督军只在对自己有利时才服从北京。',
  // Kuomintang
  'The Leader': '领袖', 'Sun Yat-sen, the Father of the Nation.': '国父孙中山。',
  "Collective leadership after Sun's death; Chiang Kai-shek commands the army.": '孙中山逝世后实行集体领导；蒋介石统率军队。',
  'Chiang Kai-shek, chairman of the National Government and the Military Affairs Commission.': '蒋介石，国民政府主席兼军事委员会委员长。',
  'Central Executive Committee': '中央执行委员会', "The party's governing body under political tutelage.": '训政时期党的领导机构。',
  'Military Affairs Commission': '军事委员会', 'The generals — Whampoa men and the provincial commanders who joined the revolution.': '将领们——黄埔系和加入革命的各省将领。',
  'Legislative Yuan': '立法院', Yuan: '院', "One of the five branches of Sun Yat-sen's constitution; appointed until the 1947 elections.": '孙中山五权宪法中的一院；1947年选举之前由任命产生。',
  'Provincial Party Branches': '各省党部', Branches: '党部', "The party's organisers in the provinces, left and right.": '党在各省的组织者，有左有右。',
  // warlords
  'The Commander': '司令', Marshal: '大帅', 'The general who rules the province and pays the army.': '统治本省、发放军饷的将军。',
  'Staff and Subordinate Generals': '幕僚与部将', Generals: '将领们', 'Divisional commanders whose loyalty must be bought — and can be bought by others.': '各师师长的忠诚须用钱买——别人也买得到。',
  'Provincial Assembly and Gentry': '省议会与士绅', Gentry: '士绅', 'Merchants, landlords and the assembly men who supply the taxes.': '提供税收的商人、地主和议员。',
  // Manchukuo, collaborators
  'Kwantung Army Command': '关东军司令部', 'Kwantung Army': '关东军', "The commander of the Kwantung Army is also Japan's ambassador; his staff decide everything.": '关东军司令官兼任日本大使；他的参谋们决定一切。',
  'Puyi reigns; he does not rule.': '溥仪在位，但不掌权。', 'Chinese ministers with Japanese vice-ministers beside them.': '中国大臣身旁坐着日本次长。',
  'Japanese Advisers': '日本顾问', Advisers: '顾问', 'Nothing is done without the consent of the Japanese military advisers.': '没有日本军事顾问的同意，什么也办不成。',
  'The Government': '政府', Government: '政府', 'Collaborators, idealists and opportunists.': '附敌者、理想主义者和投机分子。',
  // Tibet
  'The Dalai Lama': '达赖喇嘛', 'Dalai Lama': '达赖喇嘛', 'Spiritual and temporal ruler of Tibet.': '西藏的宗教和世俗统治者。', Kashag: '噶厦',
  'The council of ministers, monks and aristocrats.': '由僧俗官员组成的议事机构。', Tsongdu: '民众大会', 'The assembly of the great monasteries and the nobility.': '各大寺院和贵族的会议。',
  // generic
  'The Sovereign': '君主', Sovereign: '君主', 'Rules as well as reigns.': '既在位又掌权。', 'Royal Council': '御前会议', 'Ministers and grandees of the court.': '朝中大臣和权贵。',
  'Army Command': '陆军司令部', "The officers' loyalty holds the throne up.": '军官们的忠诚支撑着王位。', 'The Crown': '王室', Crown: '王室',
  'Reigns but does not rule.': '统而不治。', 'The government of the day.': '当届政府。', Parliament: '议会', 'The elected chamber.': '民选议院。',
  'Upper House': '上院', 'Peers, senators and notables.': '贵族、参议员和显要。', 'Head of state.': '国家元首。', 'National Assembly': '国民议会',
  'The elected legislature.': '民选立法机构。', 'The upper house.': '上院。', 'Party Leader': '党的领袖', 'First among the comrades.': '同志中的第一人。',
  "The party's ruling circle.": '党的统治核心。', 'Ratifies the line.': '批准路线。', 'Party Council': '党务委员会', "The movement's chiefs.": '运动的头目们。',
  "The generals' support is not unconditional.": '将军们的支持并非无条件的。',
  // heads of state
  'Kaiser Wilhelm II': '德皇威廉二世', 'Emperor Franz Joseph I': '弗朗茨·约瑟夫一世皇帝', 'Emperor Karl I': '卡尔一世皇帝', 'Tsar Nicholas II': '沙皇尼古拉二世',
  'Queen Victoria': '维多利亚女王', 'King Edward VII': '爱德华七世国王', 'King George V': '乔治五世国王', 'King George VI': '乔治六世国王',
  'King Victor Emmanuel III': '维托里奥·埃马努埃莱三世国王', 'Emperor Meiji': '明治天皇', 'Emperor Taishō': '大正天皇', 'Emperor Shōwa': '昭和天皇',
  'Sultan Abdul Hamid II': '苏丹阿卜杜勒-哈米德二世', 'Sultan Mehmed V': '苏丹穆罕默德五世', 'Sultan Mehmed VI': '苏丹穆罕默德六世',
  'President Émile Loubet': '卢贝总统', 'President Armand Fallières': '法利埃总统', 'President Raymond Poincaré': '普恩加莱总统',
  'President Gaston Doumergue': '杜梅格总统', 'President Albert Lebrun': '勒布伦总统', 'The Guangxu Emperor': '光绪皇帝', 'The Xuantong Emperor': '宣统皇帝',
  'King Alfonso XIII': '阿方索十三世国王', 'King Oscar II': '奥斯卡二世国王', 'King Gustaf V': '古斯塔夫五世国王', 'Queen Wilhelmina': '威廉明娜女王',
  'King Leopold II': '利奥波德二世国王', 'King Albert I': '阿尔贝一世国王', 'King Christian IX': '克里斯蒂安九世国王', 'King Carlos I': '卡洛斯一世国王',
  'President Yuan Shikai': '袁世凯大总统', 'The Hongxian Emperor': '洪宪皇帝', 'President Li Yuanhong': '黎元洪大总统', 'President Feng Guozhang': '冯国璋代总统',
  'President Xu Shichang': '徐世昌大总统', 'President Cao Kun': '曹锟大总统', 'Chief Executive Duan Qirui': '段祺瑞临时执政', 'Generalissimo Zhang Zuolin': '张作霖大元帅',
  'Emperor Puyi': '溥仪皇帝', 'Emperor Gojong': '高宗皇帝', 'Emperor Sunjong': '纯宗皇帝', 'King Chulalongkorn': '朱拉隆功国王', 'King Vajiravudh': '瓦栖拉兀国王',
  'King Prajadhipok': '巴差提勃国王', 'King Ananda Mahidol': '阿南塔·玛希敦国王', 'The 13th Dalai Lama': '十三世达赖喇嘛', 'The Bogd Khan': '博克多汗',
};
