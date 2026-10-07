// Proper names in Chinese: the provinces (period names of the prefectures and cities, 1912–1950), the regions,
// nations (with every name events can give them), adjectives, leaders, railways, straits, fleets, wars and alliances.

export const PROVINCES: Record<string, string> = {
  // 直隶
  Peking: '北京', Tientsin: '天津', Paoting: '保定', Chengting: '正定', Hokien: '河间', Taming: '大名', Shunteh: '顺德', Kwangping: '广平',
  Kaiping: '开平', Shanhaikwan: '山海关', Tsunhwa: '遵化', Yihsien: '易县', Chichow: '冀州', Tingchow: '定州', Kalgan: '张家口', Jehol: '热河',
  Chaoyang: '朝阳',
  // 山东
  Tsinan: '济南', Tungchang: '东昌', Taian: '泰安', Wuting: '武定', Yenchow: '兖州', Ichow: '沂州', Tsaochow: '曹州', Chefoo: '烟台',
  Laichow: '莱州', Tsingchow: '青州', Tsining: '济宁', Lintsing: '临清', Kiaochow: '胶州', Tsingtao: '青岛', Weihaiwei: '威海卫',
  // 山西
  Taiyuan: '太原', Pingyang: '平阳', Puchow: '蒲州', Changchih: '长治', Fenchow: '汾州', Tsechow: '泽州', Tatung: '大同', Ningwu: '宁武',
  Shoping: '朔平', Sinchow: '忻州', Liaochow: '辽州', Pingting: '平定', Kweihwa: '归化', Paotow: '包头',
  // 河南
  Kaifeng: '开封', Kweiteh: '归德', Anyang: '安阳', Weihwei: '卫辉', Hwaiking: '怀庆', Loyang: '洛阳', Nanyang: '南阳', Junning: '汝宁',
  Hwaiyang: '淮阳', Hwangchuan: '潢川', Juchow: '汝州', Hsuchang: '许昌', Shanchow: '陕州', Chengchow: '郑州', Sinyang: '信阳',
  // 江苏
  Nanking: '南京', Soochow: '苏州', Shanghai: '上海', Changchow: '常州', Chinkiang: '镇江', Yangchow: '扬州', Hwaian: '淮安', Hsuchow: '徐州',
  Nantung: '南通', Haichow: '海州', Taitsang: '太仓', Yencheng: '盐城',
  // 安徽
  Anking: '安庆', Hweichow: '徽州', Ningkwo: '宁国', 'Chichow (Anhwei)': '池州', Wuhu: '芜湖', Hofei: '合肥', Fengyang: '凤阳', Yingchow: '颍州',
  Chuhsien: '滁州', Luan: '六安', Szechow: '泗州',
  // 江西
  Nanchang: '南昌', Jaochow: '饶州', Kwangsin: '广信', Nankang: '南康', Kiukiang: '九江', Kienchang: '建昌', Linchwan: '临川', Linkiang: '临江',
  Juichow: '瑞州', Yichun: '宜春', Kian: '吉安', Kanchow: '赣州', Nanan: '南安', Juichin: '瑞金',
  // 浙江
  Hangchow: '杭州', Kiahing: '嘉兴', Huchow: '湖州', Ningpo: '宁波', Shaohing: '绍兴', Taichow: '台州', Kinhwa: '金华', Chuchow: '衢州',
  Kienteh: '建德', Wenchow: '温州', Lishui: '丽水',
  // 福建
  Foochow: '福州', Hinghwa: '兴化', Tsuanchow: '泉州', Amoy: '厦门', Yenping: '延平', Kienning: '建宁', Shaowu: '邵武', 'Tingchow (Fukien)': '汀州',
  Funing: '福宁', Yungchun: '永春', Lungyen: '龙岩',
  // 湖北
  Wuchang: '武昌', Hwangchow: '黄州', Anlu: '安陆', Tehan: '德安', Siangyang: '襄阳', Yunyang: '郧阳', Ichang: '宜昌', Shinan: '施南',
  Kingchow: '荆州', Kingmen: '荆门', Mienyang: '沔阳',
  // 湖南
  Changsha: '长沙', Siangtan: '湘潭', Yochow: '岳州', Paoking: '宝庆', Hengchow: '衡州', Changteh: '常德', Shenchow: '辰州', Yungchow: '永州',
  Chihkiang: '芷江', Yungshun: '永顺', Lichow: '澧州', Chenchow: '郴州',
  // 陕西
  Sian: '西安', Weinan: '渭南', Tungkwan: '潼关', Fengsiang: '凤翔', Hanchung: '汉中', Hingan: '兴安', Yenan: '延安', Yulin: '榆林',
  Shangchow: '商州', Kienchow: '乾州', Pinchow: '邠州', Suiteh: '绥德',
  // 甘肃
  Lanchow: '兰州', Pingliang: '平凉', Kungchang: '巩昌', Kingyang: '庆阳', Ningsia: '宁夏', Kuyuan: '固原', Changyeh: '张掖', Liangchow: '凉州',
  Sining: '西宁', Hochow: '河州', Tsinchow: '秦州', Kiehchow: '阶州', Kiuchuan: '酒泉', Tunhwang: '敦煌',
  // 四川
  Chengtu: '成都', Chungking: '重庆', Paoning: '保宁', Kwangyuan: '广元', Shunking: '顺庆', Suifu: '叙府', Wanhsien: '万县', Fowchow: '涪州',
  Lungan: '龙安', Ningyuan: '宁远', Yachow: '雅州', Kiating: '嘉定', Santai: '三台', Suiting: '绥定', Mienchow: '绵州', Luchow: '泸州',
  Tzechow: '资州', Kiunglai: '邛崃', Meichow: '眉州', Yuyang: '酉阳', Chungchow: '忠州', Tatsienlu: '打箭炉', Kantze: '甘孜', Batang: '巴塘',
  Derge: '德格',
  // 广东
  Canton: '广州', Sunning: '新宁', Shiuchow: '韶州', Waichow: '惠州', Swatow: '汕头', Kayingchow: '嘉应州', Shiuhing: '肇庆', Lienchow: '连州',
  Loting: '罗定', Kochow: '高州', Luichow: '雷州', Limchow: '廉州', Yamchow: '钦州', Kiungchow: '琼州', Yaichow: '崖州', Kwangchowan: '广州湾',
  'Hong Kong': '香港', Macau: '澳门',
  // 广西
  Kweilin: '桂林', Liuchow: '柳州', Kingyuan: '庆远', Wuming: '武鸣', Pingloh: '平乐', Wuchow: '梧州', Sunchow: '浔州', Watlam: '郁林',
  Nanning: '南宁', Lungchow: '龙州', Poseh: '百色',
  // 云南
  Kunming: '昆明', Tali: '大理', Mengtsz: '蒙自', Chuhsiung: '楚雄', Kwangnan: '广南', Shunning: '顺宁', Kutsing: '曲靖', Likiang: '丽江',
  Szemao: '思茅', Kaihwa: '开化', Tungchwan: '东川', Chaotung: '昭通', Yungchang: '永昌', Tengyueh: '腾越',
  // 贵州
  Kweiyang: '贵阳', Anshun: '安顺', Tuyun: '都匀', Chenyuan: '镇远', Szenan: '思南', Tungjen: '铜仁', Liping: '黎平', Tating: '大定',
  Tsunyi: '遵义', Hingi: '兴义',
  // 奉天
  Mukden: '奉天', Kinchow: '锦州', Liaoyang: '辽阳', Newchwang: '营口', Antung: '安东', Hingking: '兴京', Changtu: '昌图', Taonan: '洮南',
  Hailung: '海龙', 'Port Arthur': '旅顺',
  // 吉林
  Kirin: '吉林', Changchun: '长春', Shuangcheng: '双城', Ninguta: '宁古塔', Yenki: '延吉', Sansing: '三姓',
  // 黑龙江
  Tsitsihar: '齐齐哈尔', Harbin: '哈尔滨', Suihwa: '绥化', Aigun: '瑷珲', Mergen: '墨尔根', Huma: '呼玛', Hailar: '海拉尔', Lahasusu: '拉哈苏苏',
  // 内蒙古
  Tongliao: '通辽', Wangyemiao: '王爷庙', Chifeng: '赤峰', Dolonnor: '多伦诺尔', Hsilinhot: '锡林郭勒', Pailingmiao: '百灵庙', Ordos: '鄂尔多斯',
  Alashan: '阿拉善', 'Edsin Gol': '额济纳',
  // 外蒙古
  Urga: '库伦', Maimaicheng: '买卖城', Uliassutai: '乌里雅苏台', Kobdo: '科布多', Tsetserleg: '车车尔勒格', Kherlen: '克鲁伦', Khatgal: '哈特噶勒',
  Ulaangom: '乌兰固木', Altai: '阿尔泰', Gobi: '戈壁', Uriankhai: '唐努乌梁海',
  // 新疆
  Tihwa: '迪化', Kulja: '伊犁', Chuguchak: '塔城', Sharasume: '承化', Kashgar: '喀什噶尔', Yarkand: '莎车', Khotan: '和阗', Aksu: '阿克苏',
  Kucha: '库车', Karashahr: '焉耆', Turfan: '吐鲁番', Hami: '哈密', Cherchen: '且末', Charkhlik: '婼羌',
  // 青海
  Kokonor: '青海', Tsaidam: '柴达木', Yushu: '玉树', Golog: '果洛',
  // 西藏
  Lhasa: '拉萨', Shigatse: '日喀则', Gyantse: '江孜', Tsetang: '泽当', Chamdo: '昌都', Nagchu: '那曲', Kongpo: '工布', Gartok: '噶大克',
  Changtang: '羌塘',
  // 台湾
  Taihoku: '台北', Shinchiku: '新竹', Taichu: '台中', Tainan: '台南', Takao: '高雄', Karenko: '花莲',
  // 朝鲜
  Seoul: '汉城', Haeju: '海州（朝鲜）', Pyongyang: '平壤', Uiju: '义州', Kanggye: '江界', Hamhung: '咸兴', Chongjin: '清津', Chunchon: '春川',
  Chungju: '忠州（朝鲜）', Kongju: '公州', Chonju: '全州', Kwangju: '光州', Taegu: '大邱', Fusan: '釜山', Quelpart: '济州岛',
  // 日本
  Tokyo: '东京', Chiba: '千叶', Mito: '水户', Maebashi: '前桥', Kofu: '甲府', Nagano: '长野', Shizuoka: '静冈', Nagoya: '名古屋',
  Kanazawa: '金泽', Niigata: '新潟', Fukushima: '福岛', Sendai: '仙台', Yamagata: '山形', Morioka: '盛冈', Akita: '秋田', Aomori: '青森',
  Kyoto: '京都', Osaka: '大阪', Himeji: '姬路', Tsu: '津', Wakayama: '和歌山', Okayama: '冈山', Hiroshima: '广岛', Matsue: '松江',
  Yamaguchi: '山口', Takamatsu: '高松', Matsuyama: '松山', Kochi: '高知', Fukuoka: '福冈', Nagasaki: '长崎', Kumamoto: '熊本', Oita: '大分',
  Miyazaki: '宫崎', Kagoshima: '鹿儿岛', Naha: '那霸', Hakodate: '函馆', Sapporo: '札幌', Asahikawa: '旭川', Kushiro: '钏路', Etorofu: '择捉',
  // 库页岛
  Alexandrovsk: '亚历山德罗夫斯克', Korsakov: '大泊',
  // 俄罗斯远东
  Vladivostok: '海参崴', Iman: '伊曼', Khabarovsk: '伯力', Nikolayevsk: '庙街', Blagoveshchensk: '海兰泡', Zeya: '结雅',
  // 西伯利亚
  Chita: '赤塔', Nerchinsk: '尼布楚', Verkhneudinsk: '上乌金斯克', Kyakhta: '恰克图', Irkutsk: '伊尔库茨克', Nizhneudinsk: '下乌金斯克',
  Krasnoyarsk: '克拉斯诺亚尔斯克', Minusinsk: '米努辛斯克', Kuznetsk: '库兹涅茨克', Barnaul: '巴尔瑙尔', Novonikolayevsk: '新尼古拉耶夫斯克',
  Omsk: '鄂木斯克', Petropavlovsk: '彼得罗巴甫洛夫斯克', Akmolinsk: '阿克莫林斯克', Karkaralinsk: '卡尔卡拉林斯克', Semipalatinsk: '塞米巴拉金斯克',
  'Ust-Kamenogorsk': '乌斯季卡缅诺戈尔斯克',
  // 突厥斯坦
  Tashkent: '塔什干', Chimkent: '奇姆肯特', Turkestan: '突厥斯坦', 'Aulie-Ata': '奥利耶阿塔', Pishpek: '皮什佩克', Vernyi: '维尔内',
  Przhevalsk: '普尔热瓦尔斯克', Khodjent: '苦盏', Kokand: '浩罕', Andijan: '安集延', Hissar: '希萨尔', Pamir: '帕米尔',
  // 阿富汗
  Kabul: '喀布尔', Jalalabad: '贾拉拉巴德', Ghazni: '加兹尼', Kunduz: '昆都士', Faizabad: '法扎巴德',
  // 印度
  Calcutta: '加尔各答', Dacca: '达卡', Chittagong: '吉大港', Rajshahi: '拉杰沙希', Darjeeling: '大吉岭', Patna: '巴特那', Gaya: '伽耶',
  Ranchi: '兰契', Cuttack: '克塔克', Shillong: '西隆', Gauhati: '高哈蒂', Dibrugarh: '迪布鲁格尔', Imphal: '英帕尔', Kohima: '科希马',
  Lucknow: '勒克瑙', Allahabad: '阿拉哈巴德', Benares: '贝拿勒斯', Gorakhpur: '戈勒克布尔', Agra: '阿格拉', Meerut: '密拉特', Bareilly: '巴雷利',
  Delhi: '德里', Lahore: '拉合尔', Multan: '木尔坦', Rawalpindi: '拉瓦尔品第', Peshawar: '白沙瓦', Srinagar: '斯利那加', Gilgit: '吉尔吉特',
  Leh: '列城', Sukkur: '苏库尔', 'Hyderabad (Sind)': '海得拉巴（信德）', Bikaner: '比卡内尔', Jodhpur: '焦特布尔', Jaipur: '斋浦尔',
  Udaipur: '乌代布尔', Ahmedabad: '艾哈迈达巴德', Rajkot: '拉杰果德', Baroda: '巴罗达', Bombay: '孟买', Poona: '浦那', Indore: '印多尔',
  Gwalior: '瓜廖尔', Bhopal: '博帕尔', Jabalpur: '贾巴尔普尔', Nagpur: '那格浦尔', Raipur: '赖布尔', Aurangabad: '奥兰加巴德',
  Hyderabad: '海得拉巴', Vizagapatam: '维沙卡帕特南', Masulipatam: '马苏利帕特南', Bellary: '贝拉里', Madras: '马德拉斯', Bangalore: '班加罗尔',
  Mangalore: '芒格洛尔', Calicut: '卡利卡特', Coimbatore: '哥印拜陀', Madura: '马杜赖', Trivandrum: '特里凡得琅', Goa: '果阿', Colombo: '科伦坡',
  Trincomalee: '亭可马里',
  // 喜马拉雅
  Kathmandu: '加德满都', Pokhara: '博卡拉', Biratnagar: '比拉德讷格尔', Punakha: '普那卡',
  // 缅甸
  Rangoon: '仰光', Bassein: '勃生', Prome: '卑谬', Toungoo: '东吁', Magwe: '马圭', Mandalay: '曼德勒', Monywa: '蒙育瓦', Akyab: '实兑',
  Falam: '法兰', Taunggyi: '东枝', Lashio: '腊戍', Bhamo: '八莫', Myitkyina: '密支那', Moulmein: '毛淡棉', Mergui: '丹老',
  // 暹罗
  Bangkok: '曼谷', 'Chiang Mai': '清迈', Phitsanulok: '彭世洛', Korat: '呵叻', Udon: '乌隆', Ubon: '乌汶', Chanthaburi: '尖竹汶',
  Battambang: '马德望', 'Nakhon Si Thammarat': '洛坤', Pattani: '北大年', 'Alor Setar': '亚罗士打', 'Kota Bharu': '哥打巴鲁',
  'Kuala Terengganu': '瓜拉登嘉楼',
  // 印度支那
  Hanoi: '河内', Haiphong: '海防', 'Lang Son': '谅山', 'Cao Bang': '高平', 'Lao Cai': '老街', 'Dien Bien Phu': '奠边府', 'Thanh Hoa': '清化',
  Vinh: '荣市', Hue: '顺化', Tourane: '岘港', 'Qui Nhon': '归仁', 'Nha Trang': '芽庄', Pleiku: '波来古', Saigon: '西贡', 'Can Tho': '芹苴',
  'Phnom Penh': '金边', Kampot: '贡布', Vientiane: '万象', 'Luang Prabang': '琅勃拉邦', Savannakhet: '沙湾拿吉', Pakse: '巴色',
  // 马来亚
  Singapore: '新加坡', Johore: '柔佛', Malacca: '马六甲', 'Kuala Lumpur': '吉隆坡', Ipoh: '怡保', Penang: '槟城', Kuantan: '关丹',
  // 婆罗洲
  Kuching: '古晋', Sibu: '诗巫', Miri: '美里', Brunei: '文莱', Jesselton: '亚庇', Sandakan: '山打根', Pontianak: '坤甸', Sampit: '三比',
  Banjarmasin: '马辰', Balikpapan: '巴厘巴板', Samarinda: '三马林达', Tarakan: '打拉根',
  // 东印度群岛
  Batavia: '巴达维亚', Bandung: '万隆', Cirebon: '井里汶', Semarang: '三宝垄', Jogjakarta: '日惹', Madiun: '茉莉芬', Kediri: '谏义里',
  Surabaya: '泗水', Malang: '玛琅', Banyuwangi: '外南梦', Kutaraja: '哥打拉惹', Medan: '棉兰', Sibolga: '实武牙', Padang: '巴东',
  Pekanbaru: '北干巴鲁', Jambi: '占碑', Palembang: '巨港', Bengkulu: '明古鲁', Lampung: '楠榜', Bangka: '邦加', Denpasar: '登巴萨',
  Mataram: '马塔兰', Bima: '比马', Ende: '恩德', Kupang: '古邦', Dili: '帝力', Makassar: '望加锡', Palu: '帕卢', Kendari: '肯达里',
  Manado: '万鸦老', Ternate: '特尔纳特', Ambon: '安汶', Manokwari: '马诺夸里', Hollandia: '荷兰迪亚', Merauke: '默劳克',
  // 新几内亚与太平洋
  Madang: '马当', Lae: '莱城', 'Port Moresby': '莫尔兹比港', Daru: '达鲁', 'Thursday Island': '星期四岛', Koror: '科罗尔', Saipan: '塞班',
  Guam: '关岛',
  // 菲律宾
  Manila: '马尼拉', Batangas: '八打雁', Tarlac: '打拉', Palanan: '帕拉南', Vigan: '美岸', Baguio: '碧瑶', Tuguegarao: '土格加劳', Naga: '那牙',
  Calapan: '卡拉潘', 'Puerto Princesa': '公主港', Iloilo: '怡朗', Bacolod: '描戈律', Cebu: '宿务', Tacloban: '独鲁万',
  'Cagayan de Oro': '卡加延德奥罗', Zamboanga: '三宝颜', Cotabato: '哥打巴托', Davao: '达沃', Jolo: '和乐',
};

export const REGIONS: Record<string, string> = {
  Zhili: '直隶', Shandong: '山东', Shanxi: '山西', Henan: '河南', Jiangsu: '江苏', Anhui: '安徽', Jiangxi: '江西', Zhejiang: '浙江',
  Fujian: '福建', Hubei: '湖北', Hunan: '湖南', Shaanxi: '陕西', Gansu: '甘肃', Sichuan: '四川', Guangdong: '广东', Guangxi: '广西',
  Yunnan: '云南', Guizhou: '贵州', Fengtian: '奉天', Jilin: '吉林', Heilongjiang: '黑龙江', 'Inner Mongolia': '内蒙古', 'Outer Mongolia': '外蒙古',
  Xinjiang: '新疆', Qinghai: '青海', Tibet: '西藏', Taiwan: '台湾', Korea: '朝鲜', Japan: '日本', Sakhalin: '库页岛',
  'Russian Far East': '俄罗斯远东', Siberia: '西伯利亚', Afghanistan: '阿富汗', India: '印度', Himalaya: '喜马拉雅', Burma: '缅甸',
  Siam: '暹罗', Indochina: '印度支那', Malaya: '马来亚', Borneo: '婆罗洲', 'East Indies': '东印度群岛', 'New Guinea and the Pacific': '新几内亚与太平洋',
  Philippines: '菲律宾', Manchuria: '满洲', China: '中国', Mongolia: '蒙古', Asia: '亚洲', Europe: '欧洲',
};

/** Every name a nation can carry. */
export const NATIONS: Record<string, string> = {
  'Qing China': '大清', 'Empire of Japan': '大日本帝国', 'Russian Empire': '俄罗斯帝国', 'British Empire': '大英帝国', France: '法国',
  'German Empire': '德意志帝国', 'United States': '美国', 'Korean Empire': '大韩帝国', Siam: '暹罗', Netherlands: '荷兰', Portugal: '葡萄牙',
  Afghanistan: '阿富汗', Nepal: '尼泊尔', Bhutan: '不丹', 'Philippine Republic': '菲律宾共和国', Mongolia: '蒙古', Tibet: '西藏',
  'Nationalist China': '国民党中国', 'Chinese Communist Party': '中国共产党', 'Anhui Clique': '皖系', 'Zhili Clique': '直系',
  'Fengtian Clique': '奉系', 'Shanxi Clique': '晋系', 'Guangxi Clique': '桂系', 'Yunnan Clique': '滇系', 'Sichuan Clique': '川系',
  Guominjun: '国民军', 'Ma Clique': '马家军', Xinjiang: '新疆', Manchukuo: '满洲国', Mengjiang: '蒙疆', 'Reorganized National Government': '汪精卫国民政府',
  'East Turkestan Republic': '东突厥斯坦共和国', 'Tannu Tuva': '唐努图瓦', Vietnam: '越南', India: '印度', Burma: '缅甸', Indonesia: '印度尼西亚',
  'North Korea': '朝鲜', 'South Korea': '韩国',
  // renamed by events and changes of government
  'Republic of China': '中华民国', 'Empire of China': '中华帝国', 'Kuomintang': '中国国民党', 'Hubei Military Government': '湖北军政府',
  'Provisional Government of China': '中华民国临时政府', 'Military Government at Canton': '广州军政府', 'Nationalist Government': '国民政府',
  'Chinese Soviet Republic': '中华苏维埃共和国', "People's Republic of China": '中华人民共和国', "Chinese People's Republic": '中华人民共和国',
  'Soviet Union': '苏联', 'Russian Republic': '俄罗斯共和国', 'German Reich': '德意志国', 'Weimar Republic': '魏玛共和国',
  'German Soviet Republic': '德国苏维埃共和国',
};

/** Adjectives as they stand on their own ("Chinese" → 中国). */
export const ADJ: Record<string, string> = {
  Chinese: '中国', Japanese: '日本', Russian: '俄国', British: '英国', French: '法国', German: '德国', American: '美国', Korean: '朝鲜',
  Siamese: '暹罗', Dutch: '荷兰', Portuguese: '葡萄牙', Afghan: '阿富汗', Nepalese: '尼泊尔', Bhutanese: '不丹', Filipino: '菲律宾',
  Mongolian: '蒙古', Tibetan: '西藏', Nationalist: '国民党', Communist: '共产党', Anhui: '皖系', Zhili: '直系', Fengtian: '奉系',
  Shanxi: '晋系', Guangxi: '桂系', Yunnan: '滇系', Sichuan: '川系', Guominjun: '国民军', Hui: '马家军', Xinjiang: '新疆', Manchukuo: '满洲国',
  Mengjiang: '蒙疆', Nanking: '汪政权', Uyghur: '维吾尔', Tuvan: '图瓦', Vietnamese: '越南', Indian: '印度', Burmese: '缅甸',
  Indonesian: '印度尼西亚', Soviet: '苏联',
};

/** The short forms used in compound names ("Japanese–Chinese War" → 日中战争). */
export const ADJ_SHORT: Record<string, string> = {
  Chinese: '中', Japanese: '日', Russian: '俄', British: '英', French: '法', German: '德', American: '美', Korean: '朝', Siamese: '暹',
  Dutch: '荷', Portuguese: '葡', Afghan: '阿', Nepalese: '尼', Bhutanese: '不丹', Filipino: '菲', Mongolian: '蒙', Tibetan: '藏',
  Nationalist: '国民党', Communist: '共产党', Anhui: '皖', Zhili: '直', Fengtian: '奉', Shanxi: '晋', Guangxi: '桂', Yunnan: '滇',
  Sichuan: '川', Guominjun: '国民军', Hui: '马家军', Xinjiang: '新疆', Manchukuo: '满洲国', Mengjiang: '蒙疆', Nanking: '汪政权',
  Uyghur: '东突', Tuvan: '图瓦', Vietnamese: '越', Indian: '印', Burmese: '缅', Indonesian: '印尼', Soviet: '苏',
};

export const LEADERS: Record<string, string> = {
  // 中国
  'Cao Kun': '曹锟', 'Cao Rulin': '曹汝霖', 'Dong Fuxiang': '董福祥', 'Duan Qirui': '段祺瑞', 'Duan Zhigui': '段芝贵', 'Feng Guozhang': '冯国璋',
  'Li Hongzhang': '李鸿章', 'Li Yuanhong': '黎元洪', 'Liang Qichao': '梁启超', 'Liang Shiyi': '梁士诒', 'Lu Zhengxiang': '陆征祥', 'Ma Yukun': '马玉昆',
  'Nie Shicheng': '聂士成', 'Prince Chun': '醇亲王载沣', 'Prince Qing': '庆亲王奕劻', Ronglu: '荣禄', 'Sa Zhenbing': '萨镇冰', 'Sheng Xuanhuai': '盛宣怀',
  'Song Qing': '宋庆', 'Sun Chuanfang': '孙传芳', Tieliang: '铁良', 'Wellington Koo': '顾维钧', 'Wu Peifu': '吴佩孚', 'Xu Shichang': '徐世昌',
  'Xu Shuzheng': '徐树铮', Yinchang: '荫昌', 'Yuan Shikai': '袁世凯', Zaixun: '载洵', Zaize: '载泽', 'Zhang Xun': '张勋', 'Zhang Zhidong': '张之洞',
  'Zhang Zongchang': '张宗昌', 'Zhang Zuolin': '张作霖', 'Zhao Bingjun': '赵秉钧', 'Zhou Xuexi': '周学熙',
  'Bai Chongxi': '白崇禧', 'Cai E': '蔡锷', 'Chen Cheng': '陈诚', 'Chen Jiongming': '陈炯明', 'Chen Lifu': '陈立夫', 'Chen Qimei': '陈其美',
  'Chen Shaokuan': '陈绍宽', 'Chiang Kai-shek': '蒋介石', 'Dai Li': '戴笠', 'Du Yuming': '杜聿明', 'Eugene Chen': '陈友仁', 'Fu Zuoyi': '傅作义',
  'Gu Zhutong': '顾祝同', 'Gui Yongqing': '桂永清', 'He Yingqin': '何应钦', 'Hu Hanmin': '胡汉民', 'Hu Zongnan': '胡宗南', 'Huang Xing': '黄兴',
  'Kong Xiangxi': '孔祥熙', 'Li Zongren': '李宗仁', 'Liao Zhongkai': '廖仲恺', 'Lin Sen': '林森', 'Song Jiaoren': '宋教仁', 'Song Ziwen': '宋子文',
  'Sun Fo': '孙科', 'Sun Liren': '孙立人', 'Sun Yat-sen': '孙中山', 'Tang Enbo': '汤恩伯', 'Wang Chonghui': '王宠惠', 'Wang Jingwei': '汪精卫',
  'Wang Shijie': '王世杰', 'Wang Zhengting': '王正廷', 'Wei Lihuang': '卫立煌', 'Weng Wenhao': '翁文灏', 'Xu Chongzhi': '许崇智', 'Xue Yue': '薛岳',
  'Yu Hongjun': '俞鸿钧', 'Zhang Fakui': '张发奎', 'Zhang Zizhong': '张自忠',
  'Bo Gu': '博古', 'Chen Duxiu': '陈独秀', 'Chen Yi': '陈毅', 'Chen Yun': '陈云', 'Deng Fa': '邓发', 'He Long': '贺龙', 'Kang Sheng': '康生',
  'Li Lisan': '李立三', 'Lin Biao': '林彪', 'Liu Bocheng': '刘伯承', 'Mao Zedong': '毛泽东', 'Mao Zemin': '毛泽民', 'Nie Rongzhen': '聂荣臻',
  'Peng Dehuai': '彭德怀', 'Qu Qiubai': '瞿秋白', 'Su Yu': '粟裕', 'Xu Xiangqian': '徐向前', 'Ye Ting': '叶挺', 'Zhang Guotao': '张国焘',
  'Zhang Wentian': '张闻天', 'Zhou Enlai': '周恩来', 'Zhu De': '朱德',
  'Guo Songling': '郭松龄', 'Wan Fulin': '万福麟', 'Yang Yuting': '杨宇霆', 'Zhang Xueliang': '张学良', 'Zhang Zuoxiang': '张作相',
  'Qi Xieyuan': '齐燮元', 'Xiao Yaonan': '萧耀南', 'Lu Yongxiang': '卢永祥', 'Shang Zhen': '商震', 'Xu Yongchang': '徐永昌', 'Yan Xishan': '阎锡山',
  'Huang Shaohong': '黄绍竑', 'Lu Rongting': '陆荣廷', 'Long Yun': '龙云', 'Lu Han': '卢汉', 'Tang Jiyao': '唐继尧', 'Deng Xihou': '邓锡侯',
  'Liu Wenhui': '刘文辉', 'Liu Xiang': '刘湘', 'Yang Sen': '杨森', 'Feng Yuxiang': '冯玉祥', 'Han Fuju': '韩复榘', 'Song Zheyuan': '宋哲元',
  'Sun Lianzhong': '孙连仲', 'Ma Bufang': '马步芳', 'Ma Hongkui': '马鸿逵', 'Ma Qi': '马麒', 'Ma Zhongying': '马仲英', 'Jin Shuren': '金树仁',
  'Sheng Shicai': '盛世才', 'Yang Zengxin': '杨增新', 'Xi Qia': '熙洽', 'Zhang Jinghui': '张景惠', 'Zheng Xiaoxu': '郑孝胥', 'Li Shouxin': '李守信',
  'Prince De': '德王', 'Chen Gongbo': '陈公博', 'Zhou Fohai': '周佛海', 'Puyi': '溥仪',
  // 新疆、蒙古、西藏、朝鲜
  'Ehmetjan Qasimi': '阿合买提江·哈斯木', 'Elihan Tore': '艾力汗·吐烈', 'Khoja Niyaz': '和加尼牙孜', 'Bogd Khan': '博克多汗',
  'Damdin Sukhbaatar': '苏赫巴托尔', 'Khatanbaatar Magsarjav': '马克思尔扎布', 'Khorloogiin Choibalsan': '乔巴山', '13th Dalai Lama': '十三世达赖喇嘛',
  'Reting Rinpoche': '热振活佛', 'Tsarong Dzasa': '擦绒·达桑占堆', 'Emperor Gojong': '高宗皇帝', 'Yi Wan-yong': '李完用',
  // 日本
  'Araki Sadao': '荒木贞夫', 'Doihara Kenji': '土肥原贤二', 'Fumimaro Konoe': '近卫文麿', 'Hamaguchi Osachi': '滨口雄幸', 'Hara Takashi': '原敬',
  'Hata Shunroku': '畑俊六', 'Hideki Tōjō': '东条英机', 'Hiranuma Kiichirō': '平沼骐一郎', 'Hirota Kōki': '广田弘毅', 'Hisaichi Terauchi': '寺内寿一',
  'Inoue Junnosuke': '井上准之助', 'Inukai Tsuyoshi': '犬养毅', 'Ishiwara Kanji': '石原莞尔', 'Isoroku Yamamoto': '山本五十六',
  'Itagaki Seishiro': '板垣征四郎', 'Itō Hirobumi': '伊藤博文', 'Kamio Mitsuomi': '神尾光臣', 'Kantarō Suzuki': '铃木贯太郎', 'Katsura Tarō': '桂太郎',
  'Katō Takaaki': '加藤高明', 'Katō Tomosaburō': '加藤友三郎', 'Kijūrō Shidehara': '币原喜重郎', 'Kodama Gentaro': '儿玉源太郎',
  'Komura Jutarō': '小村寿太郎', 'Kuniaki Koiso': '小矶国昭', 'Kuroki Tamemoto': '黑木为桢', 'Masaharu Homma': '本间雅晴', 'Matsui Iwane': '松井石根',
  'Matsukata Masayoshi': '松方正义', 'Nogi Maresuke': '乃木希典', 'Nozu Michitsura': '野津道贯', 'Okada Keisuke': '冈田启介', 'Oku Yasukata': '奥保巩',
  'Osami Nagano': '永野修身', 'Saionji Kinmochi': '西园寺公望', 'Saitō Makoto': '斋藤实', 'Shigenori Tōgō': '东乡茂德', 'Sone Arasuke': '曾祢荒助',
  'Sugiyama Hajime': '杉山元', 'Takahashi Korekiyo': '高桥是清', 'Tanaka Giichi': '田中义一', 'Terauchi Masatake': '寺内正毅',
  'Tomoyuki Yamashita': '山下奉文', 'Tōgō Heihachirō': '东乡平八郎', 'Ugaki Kazushige': '宇垣一成', 'Umezu Yoshijiro': '梅津美治郎',
  'Yamagata Aritomo': '山县有朋', 'Yamamoto Gonnohyōe': '山本权兵卫', 'Yasuji Okamura': '冈村宁次', 'Yōsuke Matsuoka': '松冈洋右',
  'Ōkuma Shigenobu': '大隈重信', 'Ōyama Iwao': '大山岩',
  // 美国
  'A. Mitchell Palmer': '米切尔·帕尔默', 'Al Smith': '阿尔·史密斯', 'Alf Landon': '阿尔夫·兰登', 'Alton B. Parker': '奥尔顿·帕克',
  'Andrew Mellon': '安德鲁·梅隆', 'Arthur MacArthur': '亚瑟·麦克阿瑟', 'Calvin Coolidge': '卡尔文·柯立芝', 'Carter Glass': '卡特·格拉斯',
  'Charles Evans Hughes': '查尔斯·埃文斯·休斯', 'Charles J. Bonaparte': '查尔斯·波拿巴', 'Chester W. Nimitz': '切斯特·尼米兹', 'Claire Chennault': '陈纳德',
  'Cordell Hull': '科德尔·赫尔', 'Douglas MacArthur': '道格拉斯·麦克阿瑟', 'Dwight D. Eisenhower': '德怀特·艾森豪威尔', 'Elihu Root': '伊莱休·鲁特',
  'Ernest J. King': '欧内斯特·金', 'Eugene V. Debs': '尤金·德布斯', 'Francis Biddle': '弗朗西斯·比德尔', 'Frank B. Kellogg': '弗兰克·凯洛格',
  'Franklin D. Roosevelt': '富兰克林·罗斯福', 'Frederick Funston': '弗雷德里克·芬斯顿', 'George C. Marshall': '乔治·马歇尔',
  'George Cortelyou': '乔治·科特柳', 'George Dewey': '乔治·杜威', 'George S. Patton': '乔治·巴顿', 'Harold R. Stark': '哈罗德·斯塔克',
  'Harry S. Truman': '哈里·杜鲁门', 'Henry L. Stimson': '亨利·史汀生', 'Henry Morgenthau Jr.': '小亨利·摩根索', 'Herbert Hoover': '赫伯特·胡佛',
  'Hunter Liggett': '亨特·利格特', 'J. Edgar Hoover': '埃德加·胡佛', 'J. Franklin Bell': '富兰克林·贝尔', 'James F. Byrnes': '詹姆斯·贝尔纳斯',
  'James M. Cox': '詹姆斯·考克斯', 'John Hay': '约翰·海', 'John J. Pershing': '约翰·潘兴', 'John W. Davis': '约翰·戴维斯',
  'John W. Griggs': '约翰·格里格斯', 'Joseph W. Stilwell': '约瑟夫·史迪威', 'Leonard Wood': '伦纳德·伍德', 'Leslie M. Shaw': '莱斯利·肖',
  'Lyman Gage': '莱曼·盖奇', 'Mark W. Clark': '马克·克拉克', 'Nelson A. Miles': '纳尔逊·迈尔斯', 'Norman Thomas': '诺曼·托马斯',
  'Omar N. Bradley': '奥马尔·布拉德利', 'Peyton C. March': '佩顿·马奇', 'Philander Knox': '菲兰德·诺克斯', 'Robert Lansing': '罗伯特·蓝辛',
  'Theodore Roosevelt': '西奥多·罗斯福', 'Thomas E. Dewey': '托马斯·杜威', 'Walter Krueger': '沃尔特·克鲁格', 'Warren G. Harding': '沃伦·哈定',
  'Wendell Willkie': '温德尔·威尔基', 'William D. Leahy': '威廉·莱希', 'William G. McAdoo': '威廉·麦卡杜', 'William Howard Taft': '威廉·霍华德·塔夫脱',
  'William Jennings Bryan': '威廉·詹宁斯·布赖恩', 'William McKinley': '威廉·麦金莱', 'William S. Benson': '威廉·本森', 'Woodrow Wilson': '伍德罗·威尔逊',
  // 英国
  'Alan Brooke': '艾伦·布鲁克', 'Alfred Gaselee': '阿尔弗雷德·盖斯利', 'Andrew Cunningham': '安德鲁·坎宁安', 'Anthony Eden': '安东尼·艾登',
  'Archibald Wavell': '阿奇博尔德·韦维尔', 'Aretas Akers-Douglas': '阿雷塔斯·阿克斯-道格拉斯', 'Arthur Balfour': '亚瑟·贝尔福',
  'Arthur Henderson': '亚瑟·亨德森', 'Austen Chamberlain': '奥斯丁·张伯伦', 'Bernard Montgomery': '伯纳德·蒙哥马利', 'Bonar Law': '博纳·劳',
  'Claude Auchinleck': '克劳德·奥金莱克', 'Clement Attlee': '克莱门特·艾德礼', 'David Beatty': '戴维·贝蒂', 'David Lloyd George': '戴维·劳合·乔治',
  'Douglas Haig': '道格拉斯·黑格', 'Dudley Pound': '达德利·庞德', 'Edmund Allenby': '埃德蒙·艾伦比', 'Edmund Ironside': '埃德蒙·艾恩赛德',
  'Ernest Bevin': '欧内斯特·贝文', 'H. H. Asquith': '赫伯特·阿斯奎斯', 'Harold Alexander': '哈罗德·亚历山大',
  'Henry Campbell-Bannerman': '亨利·坎贝尔-班纳曼', 'Henry Rawlinson': '亨利·罗林森', 'Henry Wilson': '亨利·威尔逊',
  'Herbert Gladstone': '赫伯特·格莱斯顿', 'Herbert Morrison': '赫伯特·莫里森', 'Herbert Plumer': '赫伯特·普卢默',
  'Horace Smith-Dorrien': '霍勒斯·史密斯-多里恩', 'Hugh Dalton': '休·道尔顿', 'John Fisher': '约翰·费希尔', 'John Jellicoe': '约翰·杰利科',
  'Julian Byng': '朱利安·宾', 'Keir Hardie': '基尔·哈迪', 'Kingsley Wood': '金斯利·伍德', 'Lord Curzon': '寇松勋爵', 'Lord Halifax': '哈利法克斯勋爵',
  'Lord Kitchener': '基钦纳勋爵', 'Lord Lansdowne': '兰斯当勋爵', 'Lord Roberts': '罗伯茨勋爵', 'Lord Salisbury': '索尔兹伯里勋爵',
  'Matthew White Ridley': '马修·怀特·里德利', 'Michael Hicks Beach': '迈克尔·希克斯·比奇', 'Neville Chamberlain': '内维尔·张伯伦',
  'Orde Wingate': '奥德·温盖特', 'Philip Snowden': '菲利普·斯诺登', 'Prince Louis of Battenberg': '巴腾堡的路易亲王',
  'Ramsay MacDonald': '拉姆齐·麦克唐纳', 'Reginald McKenna': '雷金纳德·麦克纳', "Richard O'Connor": '理查德·奥康纳', 'Sir Edward Grey': '爱德华·格雷爵士',
  'Sir John Simon': '约翰·西蒙爵士', 'Stanley Baldwin': '斯坦利·鲍德温', 'William Joynson-Hicks': '威廉·乔因森-希克斯',
  'William Nicholson': '威廉·尼科尔森', 'William Robertson': '威廉·罗伯逊', 'William Slim': '威廉·斯利姆', 'Winston Churchill': '温斯顿·丘吉尔',
  // 法国
  'Albert Sarraut': '阿尔贝·萨罗', 'Alexandre Millerand': '亚历山大·米勒兰', 'Alphonse Juin': '阿尔方斯·朱安', 'André Tardieu': '安德烈·塔迪厄',
  'Aristide Briand': '阿里斯蒂德·白里安', 'Augustin Boué de Lapeyrère': '奥古斯丁·布埃·德拉佩雷尔', 'Charles Mangin': '夏尔·芒然',
  'Charles de Gaulle': '夏尔·戴高乐', 'Ferdinand Foch': '斐迪南·福煦', 'François Darlan': '弗朗索瓦·达尔朗', 'Georges Bidault': '乔治·皮杜尔',
  'Georges Bonnet': '乔治·博内', 'Georges Clemenceau': '乔治·克列孟梭', 'Georges Mandel': '乔治·曼德尔', 'Henri Giraud': '亨利·吉罗',
  'Jean Jaurès': '让·饶勒斯', 'Jean de Lattre de Tassigny': '让·德拉特尔·德塔西尼', 'Joseph Caillaux': '约瑟夫·卡约', 'Joseph Gallieni': '约瑟夫·加利埃尼',
  'Joseph Joffre': '约瑟夫·霞飞', 'Louis Barthou': '路易·巴尔都', "Louis Franchet d'Espèrey": '路易·弗朗谢·德斯佩雷', 'Louis Malvy': '路易·马尔维',
  'Louis-Lucien Klotz': '路易-吕西安·克洛茨', 'Léon Blum': '莱昂·布鲁姆', 'Maurice Gamelin': '莫里斯·甘末林', 'Maurice Rouvier': '莫里斯·鲁维埃',
  'Maxime Weygand': '马克西姆·魏刚', 'Paul Reynaud': '保罗·雷诺', 'Philippe Leclerc': '菲利普·勒克莱尔', 'Philippe Pétain': '菲利普·贝当',
  'Pierre Laval': '皮埃尔·赖伐尔', 'Pierre Waldeck-Rousseau': '皮埃尔·瓦尔德克-卢梭', 'Raymond Poincaré': '雷蒙·普恩加莱', 'René Viviani': '勒内·维维亚尼',
  'Robert Nivelle': '罗贝尔·尼韦勒', 'Stéphen Pichon': '斯特凡·皮雄', 'Théophile Delcassé': '泰奥菲勒·德尔卡塞', 'Vincent Auriol': '樊尚·奥里奥尔',
  'Yvon Delbos': '伊冯·德尔博斯', 'Édouard Daladier': '爱德华·达拉第', 'Édouard Herriot': '爱德华·赫里欧', 'Émile Combes': '埃米尔·孔布',
  // 德国
  'Adolf Hitler': '阿道夫·希特勒', 'Adolf Wermuth': '阿道夫·韦尔穆特', 'Albert Kesselring': '阿尔贝特·凯塞林', 'Albert Speer': '阿尔伯特·施佩尔',
  'Alexander von Kluck': '亚历山大·冯·克卢克', 'Alfred von Kiderlen-Wächter': '阿尔弗雷德·冯·基德伦-韦希特尔', 'Alfred von Schlieffen': '阿尔弗雷德·冯·施里芬',
  'Alfred von Tirpitz': '阿尔弗雷德·冯·提尔皮茨', 'Arthur Zimmermann': '阿图尔·齐默尔曼', 'Arthur von Posadowsky-Wehner': '阿图尔·冯·波萨多夫斯基-韦纳',
  'August von Mackensen': '奥古斯特·冯·马肯森', 'Bernhard von Bülow': '伯恩哈德·冯·比洛', 'Carl Severing': '卡尔·塞韦林',
  'Chlodwig zu Hohenlohe': '克洛德维希·楚·霍恩洛厄', 'Clemens von Delbrück': '克莱门斯·冯·德尔布吕克', 'Erich Ludendorff': '埃里希·鲁登道夫',
  'Erich Raeder': '埃里希·雷德尔', 'Erich von Falkenhayn': '埃里希·冯·法金汉', 'Erich von Manstein': '埃里希·冯·曼施坦因', 'Ernst Thälmann': '恩斯特·台尔曼',
  'Erwin Rommel': '埃尔温·隆美尔', 'Fedor von Bock': '费多尔·冯·博克', 'Franz Halder': '弗朗茨·哈尔德', 'Franz von Papen': '弗朗茨·冯·巴本',
  'Friedrich Ebert': '弗里德里希·艾伯特', 'Georg von Hertling': '格奥尔格·冯·赫特林', 'Gerd von Rundstedt': '格特·冯·伦德施泰特',
  'Gottlieb von Jagow': '戈特利布·冯·雅戈', 'Gustav Stresemann': '古斯塔夫·施特雷泽曼', 'Hans von Seeckt': '汉斯·冯·塞克特',
  'Heinrich Brüning': '海因里希·布吕宁', 'Heinrich Himmler': '海因里希·希姆莱', 'Heinz Guderian': '海因茨·古德里安', 'Helmuth von Moltke': '赫尔穆特·冯·毛奇',
  'Hermann Kühn': '赫尔曼·屈恩', 'Hermann Müller': '赫尔曼·米勒', 'Hermann von Stengel': '赫尔曼·冯·施滕格尔', 'Hjalmar Schacht': '亚尔马·沙赫特',
  'Joachim von Ribbentrop': '约阿希姆·冯·里宾特洛甫', 'Joseph Wirth': '约瑟夫·维尔特', 'Karl Dönitz': '卡尔·邓尼茨', 'Karl Helfferich': '卡尔·黑尔费里希',
  'Karl Jarres': '卡尔·雅雷斯', 'Karl von Bülow': '卡尔·冯·比洛', 'Konstantin von Neurath': '康斯坦丁·冯·诺伊拉特', 'Matthias Erzberger': '马蒂亚斯·埃茨贝格尔',
  'Max von Baden': '巴登亲王马克斯', 'Max von Thielmann': '马克斯·冯·蒂尔曼', 'Oskar von Hutier': '奥斯卡·冯·胡蒂尔',
  'Oswald von Richthofen': '奥斯瓦尔德·冯·里希特霍芬', 'Paul von Hindenburg': '保罗·冯·兴登堡', 'Paul von Lettow-Vorbeck': '保罗·冯·莱托-福尔贝克',
  'Philipp Scheidemann': '菲利普·谢德曼', 'Reinhard Scheer': '赖因哈德·舍尔', 'Reinhold Sydow': '赖因霍尔德·西多', 'Richard von Kühlmann': '理查德·冯·屈尔曼',
  'Theobald von Bethmann Hollweg': '特奥巴尔德·冯·贝特曼-霍尔韦格', 'Walter Model': '瓦尔特·莫德尔', 'Walther Funk': '瓦尔特·丰克',
  'Walther Rathenau': '瓦尔特·拉特瑙', 'Walther von Brauchitsch': '瓦尔特·冯·布劳希奇', 'Werner von Fritsch': '维尔纳·冯·弗里奇', 'Wilhelm Cuno': '威廉·库诺',
  'Wilhelm Frick': '威廉·弗里克', 'Wilhelm Groener': '威廉·格勒纳', 'Wilhelm Marx': '威廉·马克斯',
  // 俄国、苏联
  'Aleksandr Vasilevsky': '亚历山大·华西列夫斯基', 'Alexander Izvolsky': '亚历山大·伊兹沃利斯基', 'Alexander Kerensky': '亚历山大·克伦斯基',
  'Alexei Brusilov': '阿列克谢·布鲁西洛夫', 'Alexei Kuropatkin': '阿列克谢·库罗帕特金', 'Alexei Rykov': '阿列克谢·李可夫', 'Anatoly Stessel': '阿纳托利·斯特塞尔',
  'Boris Shaposhnikov': '鲍里斯·沙波什尼科夫', 'Dmitry Sipyagin': '德米特里·西皮亚金', 'Felix Dzerzhinsky': '费利克斯·捷尔任斯基', 'Genrikh Yagoda': '根里希·亚戈达',
  'Georgy Chicherin': '格奥尔基·契切林', 'Georgy Lvov': '格奥尔基·李沃夫', 'Georgy Zhukov': '格奥尔基·朱可夫', 'Grigory Sokolnikov': '格里戈里·索科利尼科夫',
  'Ivan Goremykin': '伊万·哥列梅金', 'Ivan Grigorovich': '伊万·格里戈罗维奇', 'Ivan Konev': '伊万·科涅夫', 'Joseph Stalin': '约瑟夫·斯大林',
  'Kliment Voroshilov': '克利缅特·伏罗希洛夫', 'Konstantin Rokossovsky': '康斯坦丁·罗科索夫斯基', 'Lavr Kornilov': '拉夫尔·科尔尼洛夫',
  'Lavrentiy Beria': '拉夫连季·贝利亚', 'Leon Trotsky': '列夫·托洛茨基', 'Maxim Litvinov': '马克西姆·李维诺夫', 'Mikhail Alekseyev': '米哈伊尔·阿列克谢耶夫',
  'Mikhail Tukhachevsky': '米哈伊尔·图哈切夫斯基', 'Nikolai Kuznetsov': '尼古拉·库兹涅佐夫', 'Nikolai Linevich': '尼古拉·利涅维奇',
  'Nikolai Voznesensky': '尼古拉·沃兹涅先斯基', 'Nikolai Yudenich': '尼古拉·尤登尼奇', 'Pavel Milyukov': '帕维尔·米留可夫', 'Pyotr Bark': '彼得·巴尔克',
  'Pyotr Durnovo': '彼得·杜尔诺沃', 'Pyotr Stolypin': '彼得·斯托雷平', 'Rodion Malinovsky': '罗季翁·马利诺夫斯基', 'Roman Kondratenko': '罗曼·孔德拉坚科',
  'Semyon Budyonny': '谢苗·布琼尼', 'Sergei Sazonov': '谢尔盖·萨宗诺夫', 'Sergei Witte': '谢尔盖·维特', 'Stepan Makarov': '斯捷潘·马卡罗夫',
  'Valerian Kuibyshev': '瓦列里安·古比雪夫', 'Vasily Blyukher': '瓦西里·布柳赫尔', 'Vasily Chuikov': '瓦西里·崔可夫', 'Vladimir Kokovtsov': '弗拉基米尔·科科夫佐夫',
  'Vladimir Lamsdorf': '弗拉基米尔·拉姆斯多夫', 'Vladimir Lenin': '弗拉基米尔·列宁', 'Vladimir Sukhomlinov': '弗拉基米尔·苏霍姆林诺夫',
  'Vyacheslav Molotov': '维亚切斯拉夫·莫洛托夫', 'Vyacheslav von Plehve': '维亚切斯拉夫·冯·普列韦', 'Yevgeni Alekseyev': '叶夫根尼·阿列克谢耶夫',
};

/** Generated office-holders (the smaller nations' cabinets and generals): their names piece by piece. */
export const NAME_TOKENS: Record<string, { first: Record<string, string>; last: Record<string, string>; order: 'given-family' | 'family-given' | 'western' }> = {
  zh: {
    first: { Wang: '王', Li: '李', Zhang: '张', Liu: '刘', Chen: '陈', Yang: '杨', Zhao: '赵', Huang: '黄', Zhou: '周', Wu: '吴' },
    last: { Shiqi: '士琦', Tingfang: '廷芳', Zhijiang: '之江', Yuanhong: '元洪', Qichao: '启超', Kunshan: '坤山', Jingwei: '精卫', Zhongkai: '仲恺', Hanmin: '汉民', Yixian: '逸仙' },
    order: 'family-given',
  },
  ko: {
    first: { Kim: '金', Yi: '李', Pak: '朴', Choe: '崔', Chong: '郑', Kang: '姜', Cho: '赵', Yun: '尹', Chang: '张', Im: '林' },
    last: { 'Ok-gyun': '玉均', 'Wan-yong': '完用', 'Chae-pil': '在弼', 'Chang-ho': '昌浩', 'Kyu-sik': '奎植', 'Sung-man': '承晚', Ku: '九', 'Chun-yong': '春永', 'Pong-chang': '奉昌', 'Il-sung': '日成' },
    order: 'family-given',
  },
  jp: {
    first: { Hiroshi: '宏', Takeshi: '武', Kenji: '健二', Masao: '正雄', 'Ichirō': '一郎', 'Saburō': '三郎', Shigeru: '茂', Tadashi: '正', Yoshio: '义雄', 'Kōichi': '浩一' },
    last: { Tanaka: '田中', Suzuki: '铃木', Watanabe: '渡边', Yamada: '山田', Nakamura: '中村', Kobayashi: '小林', 'Katō': '加藤', Yoshida: '吉田', Matsumoto: '松本', Inoue: '井上', Kimura: '木村', Hayashi: '林' },
    order: 'given-family',
  },
  mn: {
    first: { Damdin: '丹丁', Tserendorj: '车臣多尔济', Bodoo: '鲍道', Dogsom: '多克松', Genden: '根敦', Amar: '阿玛尔', Dashi: '达希', Jamyang: '嘉木样', Togtokh: '陶克陶', Sonom: '索诺木' },
    last: { Bavuu: '巴布', Namnansuren: '那木囊苏伦', Sanjaa: '桑加', 'Bat-Ochir': '巴特敖其尔', Dorj: '多尔济', Gombo: '衮布', Tseveen: '策旺', Luvsan: '罗布桑', Batbayar: '巴特巴雅尔', Choijil: '乔吉勒' },
    order: 'western',
  },
  en: {
    first: { John: '约翰', William: '威廉', Robert: '罗伯特', James: '詹姆斯', Arthur: '亚瑟', Edward: '爱德华', Thomas: '托马斯', George: '乔治', Henry: '亨利', Charles: '查尔斯' },
    last: { Macdonald: '麦克唐纳', Bennett: '贝内特', Fraser: '弗雷泽', Hughes: '休斯', Ward: '沃德', Scullin: '斯卡林', Lyons: '莱昂斯', Menzies: '孟席斯', Curtin: '柯廷', Smuts: '史末资', Hertzog: '赫尔佐格', Cosgrave: '科斯格雷夫', Laurier: '劳里埃', Borden: '博登', King: '金' },
    order: 'western',
  },
  ger: {
    first: { Hendrik: '亨德里克', Pieter: '彼得', Johan: '约翰', Karl: '卡尔', Gustaf: '古斯塔夫', Hjalmar: '雅尔马', Thorvald: '托瓦尔', Frederik: '弗雷德里克', Emil: '埃米尔', Jan: '扬' },
    last: { 'de Vries': '德弗里斯', Colijn: '科莱恩', Ruys: '勒伊斯', Branting: '布兰廷', Hansson: '汉森', Stauning: '斯陶宁', Nygaardsvold: '尼高斯沃尔', Michelsen: '米克尔森', Motta: '莫塔', Musy: '米西', Kuyper: '凯伯', Lindman: '林德曼', Zahle: '扎勒', Madsen: '马德森' },
    order: 'western',
  },
  rom: {
    first: { 'José': '若泽', Juan: '胡安', Manuel: '曼努埃尔', Carlos: '卡洛斯', 'António': '安东尼奥', Afonso: '阿丰索', Luis: '路易斯', Julio: '胡利奥', 'Hipólito': '伊波利托', 'Getúlio': '热图利奥' },
    last: { Batlle: '巴特列', Yrigoyen: '伊里戈延', Alessandri: '亚历山德里', Vargas: '瓦加斯', Salazar: '萨拉查', Costa: '科斯塔', Madero: '马德罗', Carranza: '卡兰萨', 'Obregón': '奥夫雷贡', 'Cárdenas': '卡德纳斯', 'Leguía': '莱吉亚', Justo: '胡斯托', 'Ibáñez': '伊瓦涅斯', 'Gómez': '戈麦斯' },
    order: 'western',
  },
  de: {
    first: { Karl: '卡尔', Friedrich: '弗里德里希', Wilhelm: '威廉', Otto: '奥托', Ernst: '恩斯特', Heinrich: '海因里希', Hans: '汉斯', Georg: '格奥尔格', Hermann: '赫尔曼', Ludwig: '路德维希' },
    last: { 'von Berg': '冯·贝格', Richter: '里希特', 'von Arnim': '冯·阿尼姆', Schulze: '舒尔策', 'von Kessel': '冯·克塞尔', Hoffmann: '霍夫曼', 'von Stein': '冯·施泰因', Becker: '贝克尔', 'von Loebell': '冯·勒贝尔', Wagner: '瓦格纳', 'von Rheinbaben': '冯·莱茵巴本', Keller: '凯勒' },
    order: 'western',
  },
  fr: {
    first: { Louis: '路易', Pierre: '皮埃尔', Henri: '亨利', Georges: '乔治', Jules: '朱尔', Paul: '保罗', Maurice: '莫里斯', 'Émile': '埃米尔', Joseph: '约瑟夫', 'André': '安德烈' },
    last: { Dubois: '杜布瓦', 'Lefèvre': '勒菲弗', Moreau: '莫罗', Laurent: '洛朗', Girard: '吉拉尔', Bonnet: '博内', Rousseau: '卢梭', Mercier: '梅西耶', Fontaine: '方丹', Chevalier: '舍瓦利耶', Garnier: '加尼耶', Perrin: '佩兰' },
    order: 'western',
  },
  ru: {
    first: { Nikolai: '尼古拉', Sergei: '谢尔盖', Pyotr: '彼得', Alexei: '阿列克谢', Ivan: '伊万', Dmitry: '德米特里', Vladimir: '弗拉基米尔', Mikhail: '米哈伊尔', Grigory: '格里戈里', Andrei: '安德烈' },
    last: { Ivanov: '伊万诺夫', Petrov: '彼得罗夫', Sokolov: '索科洛夫', Volkov: '沃尔科夫', Orlov: '奥尔洛夫', Kuznetsov: '库兹涅佐夫', Lebedev: '列别杰夫', Morozov: '莫罗佐夫', Pavlov: '巴甫洛夫', Semyonov: '谢苗诺夫', Golitsyn: '戈利岑', Obolensky: '奥博连斯基' },
    order: 'western',
  },
  asi: {
    first: { Chao: '昭', Prince: '亲王', Phraya: '披耶', Reza: '礼萨', Ahmad: '艾哈迈德', Mohammed: '穆罕默德', Abdul: '阿卜杜勒', Haile: '海尔', Faisal: '费萨尔', Ali: '阿里' },
    last: { Phahon: '帕风', Pibulsonggram: '銮披汶', Pahlavi: '巴列维', Qavam: '卡瓦姆', Pasha: '帕夏', Selassie: '塞拉西', 'al-Said': '赛义德', Khan: '汗', Rashid: '拉希德', Zaghloul: '扎格卢勒', Sidqi: '西德基' },
    order: 'western',
  },
};

export const RAILWAYS: Record<string, string> = {
  'Imperial Northern Railway': '关内外铁路', 'Trans-Siberian Railway': '西伯利亚大铁路', 'Transbaikal Railway': '外贝加尔铁路', 'Ussuri Railway': '乌苏里铁路',
  'Central Asian Railway': '中亚铁路', 'Tokaido and Sanyo Lines': '东海道、山阳本线', 'Tohoku Main Line': '东北本线', 'Hokuriku Line': '北陆本线',
  'Kyushu Railway': '九州铁道', 'Nagasaki Line': '长崎本线', 'Hokkaido Railways': '北海道铁道', 'Taiwan Railway': '台湾铁路', 'East Indian Railway': '东印度铁路',
  'North-Western Railway': '西北铁路', 'Indus Valley Railway': '印度河谷铁路', 'Great Indian Peninsula Railway': '大印度半岛铁路', 'Bombay–Madras Line': '孟买—马德拉斯线',
  'Bengal Nagpur Railway': '孟加拉—那格浦尔铁路', 'Rajputana–Malwa Railway': '拉杰普塔纳—马尔瓦铁路', 'Eastern Bengal Railway': '东孟加拉铁路',
  'Madras Railway': '马德拉斯铁路', 'South Indian Railway': '南印度铁路', 'Burma Railways': '缅甸铁路', 'Rangoon–Prome Line': '仰光—卑谬线',
  'Federated Malay States Railways': '马来联邦铁路', 'Java State Railways': '爪哇国有铁路', 'Manila Railroad': '马尼拉铁路',
  'Transbaikal Railway (Lake Baikal)': '外贝加尔铁路（环贝加尔湖段）', 'Chinese Eastern Railway': '中东铁路', 'South Manchuria Railway': '南满铁路',
  'Bangkok–Korat Railway': '曼谷—呵叻铁路', 'Haiphong–Lang Son Railway': '海防—谅山铁路', 'Burma Railways (Lashio branch)': '缅甸铁路（腊戍支线）',
  'Assam Bengal Railway': '阿萨姆—孟加拉铁路', 'Kiaochow–Tsinan Railway': '胶济铁路', 'Peking–Hankow Railway': '京汉铁路', 'Seoul–Fusan Railway': '京釜铁路',
  'Seoul–Uiju Railway': '京义铁路', 'Tashkent Railway': '塔什干铁路', 'Chengting–Taiyuan Railway': '正太铁路', 'Peking–Mukden Railway': '京奉铁路',
  'Rangoon–Moulmein Line': '仰光—毛淡棉线', 'Shanghai–Nanking Railway': '沪宁铁路', 'Taiwan West Line': '台湾纵贯线', 'Peking–Kalgan Railway': '京张铁路',
  'Shanghai–Hangchow Railway': '沪杭铁路', 'Kaifeng–Loyang Railway': '汴洛铁路', 'Kyushu Main Line': '九州本线', 'Johore Railway': '柔佛铁路',
  'Yunnan Railway': '滇越铁路', 'Kowloon–Canton Railway': '广九铁路', 'Antung–Mukden Railway': '安奉铁路', 'Yalu Bridge': '鸭绿江铁桥',
  'Tientsin–Pukow Railway': '津浦铁路', 'Kirin–Changchun Railway': '吉长铁路', "Shin'etsu Line": '信越本线', 'Honam Line': '湖南线',
  'Seoul–Wonsan Railway': '京元铁路', 'Longhai Railway (east)': '陇海铁路（东段）', 'Altai Railway': '阿尔泰铁路', 'Kiukiang–Nanchang Railway': '南浔铁路',
  'Amur Railway': '阿穆尔铁路', 'Southern Siamese Line': '暹罗南线', 'Northern Siamese Line': '暹罗北线', 'Peking–Suiyuan Railway': '京绥铁路',
  'Longhai Railway (to the sea)': '陇海铁路（至海州）', 'Taonan–Tsitsihar Railway': '洮昂铁路', 'Hamgyong Line': '咸镜线', 'Shenyang–Hailung Railway': '沈海铁路',
  'Turkestan–Siberia Railway': '土西铁路', 'Korat–Ubon Line': '呵叻—乌汶线', 'Longhai Railway (Tungkwan)': '陇海铁路（潼关段）', 'Kirin–Tumen Railway': '吉图铁路',
  'Longhai Railway (Sian)': '陇海铁路（西安段）', 'Nanking–Wuhu Railway': '京芜铁路', 'Canton–Hankow Railway': '粤汉铁路', 'Huainan Railway': '淮南铁路',
  'Longhai Railway (Paoki)': '陇海铁路（宝鸡段）', 'Trans-Indochinese Railway': '印度支那纵贯铁路', 'Chekiang–Kiangsi Railway': '浙赣铁路',
  'Hangchow–Ningpo Railway': '杭甬铁路', 'Tatung–Puchow Railway': '同蒲铁路', 'Hunan–Kwangsi Railway': '湘桂铁路', 'Longhai Railway (Tienshui)': '陇海铁路（天水段）',
  'Trans-Mongolian Railway': '蒙古纵贯铁路',
};

export const PLACES: Record<string, string> = {
  'Tsugaru Strait': '津轻海峡', 'Kanmon Strait': '关门海峡', 'Uraga Channel': '浦贺水道', 'Lower Yangtze': '长江下游', 'Bungo Channel': '丰后水道',
  'La Pérouse Strait': '宗谷海峡', 'Strait of Tartary': '鞑靼海峡', 'Qiongzhou Strait': '琼州海峡', 'San Bernardino Strait': '圣贝纳迪诺海峡',
  'Surigao Strait': '苏里高海峡', 'Singapore Strait': '新加坡海峡', 'Sunda Strait': '巽他海峡', 'Lombok Strait': '龙目海峡', 'Palk Strait': '保克海峡',
  'Torres Strait': '托雷斯海峡', 'Yellow River': '黄河', Yangtze: '长江', 'Pearl River': '珠江', 'Great Wall': '长城',
};

export const FLEETS: Record<string, string> = {
  'Beiyang Fleet': '北洋舰队', 'Nanyang Fleet': '南洋舰队', 'Combined Fleet': '联合舰队', 'Standing Fleet': '常备舰队', 'Pacific Squadron': '太平洋分舰队',
  'Baltic Fleet': '波罗的海舰队', 'Black Sea Fleet': '黑海舰队', 'China Station': '中国舰队', "Division navale d'Extrême-Orient": '远东海军分舰队',
  Ostasiengeschwader: '东亚分舰队', 'Asiatic Squadron': '亚洲分舰队', 'North Atlantic Squadron': '北大西洋分舰队', 'Dutch Fleet': '荷兰舰队',
  'Nationalist Navy': '国民政府海军', 'Home Fleet': '本土舰队', 'Asiatic Fleet': '亚洲舰队', 'Pacific Fleet': '太平洋舰队',
};

export const WARS: Record<string, string> = {
  'Boxer Rebellion': '庚子事变', 'Central Plains War': '中原大战', 'Chinese Civil War': '国共内战', 'Defence of the Great Wall': '长城抗战',
  'Encirclement Campaigns': '围剿战役', 'First Indochina War': '第一次印度支那战争', 'First Zhili–Fengtian War': '第一次直奉战争',
  'Indonesian National Revolution': '印度尼西亚独立战争', 'Khalkhin Gol': '诺门罕战役', 'Korean War': '朝鲜战争', 'Manchurian Incident': '九一八事变',
  'National Protection War': '护国战争', 'Northern Expedition (1928)': '第二次北伐', 'Northern Expedition': '北伐战争', 'Russo-Japanese War': '日俄战争',
  'Second Revolution': '二次革命', 'Second Sino-Japanese War': '抗日战争', 'Siege of Tsingtao': '青岛战役', 'Sino-Soviet Conflict': '中东路事件',
  'Xinhai Revolution': '辛亥革命', 'Zhili–Anhui War': '直皖战争', 'Philippine–American War': '美菲战争', 'The Great War': '第一次世界大战',
  'The War of Resistance': '抗日战争', 'Loyalty to the Throne': '忠君报国', 'The Great Patriotic War': '伟大卫国战争', 'Holy war': '圣战',
  'Communist–Shanxi War': '共产党—晋系战争',
};

export const FACTIONS: Record<string, string> = {
  'Franco-Russian Alliance': '法俄同盟', 'Anglo-Japanese Alliance': '英日同盟', 'National Pacification Army': '安国军', 'Triple Entente': '三国协约',
  'Allies': '同盟国', 'Axis': '轴心国', 'Comintern': '共产国际',
};
