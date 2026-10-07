# Iron Front: China, 1900–1950 — research and makeover plan

The game moves from a global great-power sandbox to one region and one country: China's passage from the last
dynasty to the republic, the warlord cliques, nationalism and communism, and the war with Japan.

**Ground rules (from the brief)**

- Every mechanic stays as it is: economy, politics, laws, council, research, diplomacy and negotiation, espionage,
  formations, supply, naval and air, occupation, intel, weather, roads and railways, build mode, saves.
- What changes is data: the map and provinces, the nations, the historical timeline (events), leaders, council
  institutions, railways, disasters and start-of-game tables.
- Code is touched only where the map's extent forces it (projection bounds, no horizontal wrap, sea grid, camera
  limits) and where systems hard-code tags of nations that leave the game (guards, not rewrites).
- Other nations may stay with their mechanics; China is the focus.

**Prerequisite.** This plan must be built on the latest game (the cloud build at ironfront-gameplay.pages.dev).
The local checkout predates it (no build mode, no department seals, no new HUD), so implementation waits until those
changes are pulled here.

---

## 1. Frame

| | Proposal |
|---|---|
| Start | **1 January 1900** (kept: prices, CPI and calibration all start in 1900). The Boxer movement is spreading in Shandong and Zhili; the Philippine–American War and the Second Boer War are under way elsewhere. |
| Eras | Late Qing and New Policies (1900–1911) · Revolution and Yuan Shikai (1911–1916) · Warlord era (1916–1928) · Nanjing decade (1928–1937) · War of Resistance (1937–1945) · Civil war (1945–1949) · the game continues (no forced end). |
| Map | East Asia regional: **68°E–150°E, 11°S–56°N** — Tashkent and Kashgar to Hokkaido and Sakhalin, Lake Baikal to Java. Equirectangular with a standard parallel at 30°N (x scaled by cos 30°) to cut the high-latitude stretch; about 3,300 × 2,700 px (≈ 2.8 km per pixel at the equator, about 3.5× finer than the world map). **No horizontal wrap.** |
| Provinces | About 550: ~330 in Qing territory (prefecture level in China proper), ~220 in the neighbours. The deployed world map has 906 provinces worldwide but only 56 for Qing China. |
| Names | Period postal romanisation on the map (Peking, Tientsin, Canton, Mukden, Tsingtao, Chungking), with pinyin and characters in tooltips. The deployed build mixes both (Tientsin next to Yinchuan and Xi'an). |
| Money | Kept in dollars of the day (a mechanic). China stayed on silver until the fabi reform of November 1935; the tael and silver price swings can enter as events and modifiers. |

## 2. Nations at the start (1900)

| Tag | Nation | In the region | Notes |
|---|---|---|---|
| QNG | **Qing Empire** (playable) | 18 provinces of China proper, Manchuria, Xinjiang (province since 1884); Outer and Inner Mongolia, Qinghai and Tibet as dependencies | Absolute monarchy; Cixi rules for the Guangxu Emperor. Becomes the Republic of China (same nation, change of government) in 1912. |
| JAP | Empire of Japan | Home islands, **Taiwan** (ceded 1895), Pescadores, Ryukyu | Playable; 13 divisions in 1900. |
| KOR | Korean Empire | 13 provinces | Japanese protectorate 1905, annexed 1910. |
| RUS | Russian Empire | Siberia east of the Yenisei, Amur, Primorye, Russian Turkestan; **Kwantung lease** (Port Arthur, Dalny) and the Chinese Eastern Railway zone | Playable; occupies Manchuria in 1900. Becomes the Soviet Union in 1917–22. |
| GBR | United Kingdom | **Hong Kong** with the New Territories, **Weihaiwei**, Burma, Malaya, Straits Settlements, North Borneo, the Indian frontier (Assam, Bengal edge, Punjab edge) | Home off-map (see §7, decision 2). |
| FRA | France | **Indochina** (Tonkin, Annam, Cochinchina, Laos, Cambodia), **Kwangchowan** lease | Home off-map. |
| GER | German Empire | **Kiautschou** (Tsingtao) lease | Home off-map; lost to Japan in November 1914. |
| USA | United States | Philippines | At war with the First Philippine Republic in 1900 (the Philippine–American War, 1899–1902): keep as a start war, like the Boer War. |
| PHI | First Philippine Republic | Parts of Luzon | Starts at war with the USA. |
| POR | Portugal | Macau | Home off-map. |
| HOL | Netherlands | Dutch East Indies (Sumatra, Java, Borneo) | Home off-map. |
| SIA | Siam | Siam | |
| NEP, BHU, AFG | Nepal, Bhutan, Afghanistan | Frontier states | Afghanistan only partly on the map. |

Tibet and Mongolia start as Qing territory administered by ambans; they are released by events (Mongolia in December
1911, Tibet in 1912–13). Using the existing subject mechanics, Tibet could start as an *autonomous* subject of the Qing.

## 3. Factions that emerge (existing mechanics: release, subjects, civil wars, change of government)

| Tag | Faction | Emerges | Leaders | Seat | Core lands |
|---|---|---|---|---|---|
| ROC | Republic of China (Beiyang government) | Qing government change, Feb 1912 | Yuan Shikai, Li Yuanhong, Duan Qirui, Xu Shichang, Cao Kun | Peking | Nominally all China |
| TMH | Revolutionary/Provisional Government (Tongmenghui, KMT) | Wuchang, Oct 1911; Nanjing, Jan 1912 | Sun Yat-sen, Huang Xing, Li Yuanhong | Wuchang, then Nanking | Southern provinces that seceded |
| MON | Bogd Khanate, then Mongolian People's Republic | Dec 1911; MPR Nov 1924 | Bogd Khan; Sükhbaatar, Choibalsan | Urga | Outer Mongolia |
| TIB | Tibet (Ganden Phodrang) | 1912–13 | 13th Dalai Lama | Lhasa | Ü-Tsang, western Kham |
| ANH | Anhui clique | 1916 (control of Peking) | Duan Qirui, Xu Shuzheng, Lu Yongxiang | Peking / Hofei | Anhui, Shandong, Zhejiang, Fujian, Shaanxi |
| ZHI | Zhili clique | 1916–17 | Feng Guozhang, Cao Kun, Wu Peifu, Sun Chuanfang | Paoting / Loyang | Zhili, Henan, Hubei, Jiangsu, Jiangxi |
| FNG | Fengtian clique | 1916–18 | Zhang Zuolin, Zhang Xueliang | Mukden | The three eastern provinces, Jehol |
| SHX | Shanxi clique | 1911 onward (de facto) | Yan Xishan | Taiyuan | Shanxi, later Suiyuan |
| GXI | Old, then New Guangxi clique | 1916; 1925 | Lu Rongting; Li Zongren, Bai Chongxi, Huang Shaohong | Nanning / Kweilin | Guangxi |
| YUN | Yunnan clique | Dec 1915 (National Protection War) | Cai E, Tang Jiyao, Long Yun | Kunming | Yunnan, at times Guizhou |
| SZC | Sichuan cliques | 1916 | Liu Xiang, Liu Wenhui, Yang Sen | Chungking / Chengtu | Sichuan |
| KMT | Nationalist government | Canton military government Sep 1917; National Government Jul 1925 | Sun Yat-sen, Chiang Kai-shek, Wang Jingwei, Hu Hanmin | Canton, Nanking (1927), Chungking (1937–46) | Guangdong, then all China after 1928 |
| GMJ | Guominjun | Beijing coup, Oct 1924 | Feng Yuxiang | Kalgan / Sian | Chahar, Suiyuan, Gansu, Shaanxi |
| MAC | Ma clique | 1910s–20s | Ma Qi, Ma Lin, Ma Bufang, Ma Hongkui | Sining / Ningsia | Qinghai, Ningxia, western Gansu |
| XNJ | Xinjiang | 1912 (de facto) | Yang Zengxin, Jin Shuren, Sheng Shicai | Tihwa (Urumqi) | Xinjiang |
| CCP | Chinese Communist Party, Chinese Soviet Republic, Shaan-Gan-Ning | Founded Jul 1921; armed from Aug 1927; Soviet Republic Nov 1931; Yan'an Oct 1935 | Chen Duxiu, Mao Zedong, Zhu De, Zhou Enlai, Peng Dehuai | Juichin, then Yenan | Jiangxi–Fujian soviets, then the northwest base areas |
| MAN | Manchukuo | Mar 1932 | Puyi, Zheng Xiaoxu | Hsinking (Changchun) | Manchuria, Jehol (1933) |
| MNG | Mengjiang | May 1936 (Mongol Military Government) | Prince De (Demchugdongrub) | Kalgan / Kweihwa | Chahar, Suiyuan |
| RNG | Reorganised National Government | Mar 1940 | Wang Jingwei | Nanking | Occupied central China |
| ETR | East Turkestan Republic | Nov 1933 (Kashgar); Nov 1944 (Ili) | Khoja Niyaz; Elihan Tore | Kashgar; Kulja | Southwest, then northern Xinjiang |
| PRC | People's Republic of China | 1 Oct 1949 | Mao Zedong | Peking | — |

Short-lived regimes worth an event rather than a nation: Chen Jiongming in Guangdong (1922–25), the East Hebei
Autonomous Council (1935–38), the Provisional Government in Peking (1937) and the Reformed Government in Nanking
(1938), which merge into Wang Jingwei's regime in 1940, and the Fujian People's Government (Nov 1933 – Jan 1934).

## 4. Timeline (events to script; dates checked against standard references)

Each line gives the date, the event and how it maps onto existing mechanics.

### 1900–1901: Boxers and the Eight Nations
- **May–Jun 1900** Boxers spread from Shandong into Zhili; railway and missions attacked → unrest and resistance in the provinces.
- **20 Jun – 14 Aug 1900** Siege of the Peking legations. **21 Jun** the court declares war on the powers → war Qing vs JAP, RUS, GBR, GER, FRA, USA (and ITA/AUH as off-map participants); WarGoal: Peking; expeditionary units by event (as already done for the Boxer War).
- **26 Jun 1900** Southeast Mutual Protection: Li Hongzhang, Zhang Zhidong, Liu Kunyi and Yuan Shikai refuse the declaration → the southern and Shandong provinces stay out of the war (Qing choice event; provinces flagged non-belligerent).
- **Jul 1900** Blagoveshchensk massacre; Russia invades Manchuria (all of it by October) → RUS war and occupation of the three provinces.
- **14 Aug 1900** Peking relieved; the court flees to Xi'an (capital moves; returns Jan 1902).
- **8 Oct 1900** Huizhou uprising (Sun Yat-sen, Revive China Society) → small revolutionary rising.
- **29 Jan 1901** New Policies edict → reform event chain (laws, research).
- **7 Sep 1901** Boxer Protocol: indemnity of 450 million taels over 39 years (about $333 million), legation quarter, foreign garrisons from Peking to Shanhaiguan, Taku forts razed → existing reparations mechanic plus demilitarised zones and occupation clauses.
- **7 Nov 1901** Li Hongzhang dies; Yuan Shikai becomes Viceroy of Zhili and Minister of Beiyang.

### 1902–1910: New Policies, New Army, constitutionalism
- **30 Jan 1902** Anglo-Japanese Alliance. **8 Apr 1902** Russia agrees to leave Manchuria in three stages; it stops after the first (Apr 1903).
- **Dec 1903 – Sep 1904** Younghusband expedition to Lhasa; Treaty of Lhasa (7 Sep 1904) → British war with Tibet as a Qing dependency.
- **8 Feb 1904 – 5 Sep 1905** Russo-Japanese War fought in Manchuria, China neutral → keep the existing war (goal: Port Arthur); Treaty of Portsmouth gives Japan Kwantung and the South Manchuria Railway; Treaty of Peking (22 Dec 1905) confirms it.
- **20 Aug 1905** Tongmenghui founded in Tokyo. **2 Sep 1905** the imperial examinations abolished (society law). Beiyang Army: six divisions complete; plan for 36 New Army divisions (conscription law, units).
- **1 Sep 1906** Edict preparing for constitutional government. Dec 1906: Pingxiang–Liuyang–Liling uprising.
- **20 Apr 1907** Fengtian, Jilin and Heilongjiang become provinces. 1907 revolutionary risings (Huanggang, Zhennanguan; Qiu Jin executed 15 Jul 1907). Anglo-Russian Convention (31 Aug 1907) on Tibet.
- **27 Aug 1908** Outline of the Imperial Constitution (nine-year plan). **14–15 Nov 1908** Guangxu Emperor and Cixi die; Puyi enthroned (2 Dec), Prince Chun regent → leader change, stability shock.
- **2 Jan 1909** Yuan Shikai dismissed (a general lost; his Beiyang network remains). **14 Oct 1909** provincial assemblies meet (council institution). Peking–Kalgan railway completed (Zhan Tianyou).
- **12 Feb 1910** Qing troops enter Lhasa; the 13th Dalai Lama flees to India. **3 Oct 1910** National Assembly (Zizhengyuan) opens. **Oct 1910 – Apr 1911** Manchurian plague, about 60,000 dead (disaster).

### 1911–1916: Revolution and Yuan Shikai
- **27 Apr 1911** Huanghuagang (Canton) uprising fails. **8 May 1911** the "royal cabinet" (7 of 13 ministers Manchu). **9 May 1911** railway nationalisation → Railway Protection Movement in Sichuan; Chengdu massacre (7 Sep).
- **10 Oct 1911** **Wuchang Uprising** → release a revolutionary government at Wuchang; over the following weeks 15 provinces declare independence (event chain releasing or flipping provinces); Qing–revolution civil war.
- **1 Nov 1911** Yuan Shikai recalled as Prime Minister (leader event). **2 Dec 1911** revolutionaries take Nanking. **1 Dec 1911** Outer Mongolia declares independence (Bogd Khan enthroned 29 Dec) → release MON. **29 Dec 1911** Sun Yat-sen elected provisional president.
- **1 Jan 1912** Republic of China proclaimed in Nanking. **12 Feb 1912** **Puyi abdicates** → Qing becomes the Republic (change of government, as with the Weimar Republic); the southern government merges. **10 Mar 1912** Yuan inaugurated in Peking. 1912–13: Tibet expels Qing troops → release TIB. **25 Aug 1912** KMT founded.
- **20 Mar 1913** Song Jiaoren shot. **26 Apr 1913** £25 million Reorganisation Loan (existing loan and debt mechanics). **12 Jul – 1 Sep 1913** **Second Revolution** (KMT provinces revolt; crushed). **6 Oct 1913** Yuan elected president; KMT banned (4 Nov), parliament dissolved (10 Jan 1914). Simla conference 1913–14 (China does not sign).
- **Aug–Nov 1914** Japan declares war on Germany and takes Tsingtao (7 Nov) → Kiautschou to Japan.
- **18 Jan 1915** **Twenty-One Demands**; ultimatum 7 May, accepted 9 May ("National Humiliation Day") → negotiation with JAP, sphere and concession clauses. **7 Jun 1915** Kyakhta treaty: Mongolian autonomy under Chinese suzerainty.
- **12 Dec 1915** Yuan accepts the throne (Hongxian Emperor) → government change to monarchy. **25 Dec 1915** Yunnan revolts (Cai E, Tang Jiyao): **National Protection War**; Guizhou, Guangxi, Guangdong, Zhejiang, Shaanxi, Sichuan and Hunan follow.
- **22 Mar 1916** monarchy abandoned. **6 Jun 1916** Yuan dies → **warlord era**: release the cliques over 1916–18; Li Yuanhong president, Duan Qirui premier.

### 1916–1928: Warlords, May Fourth, the Northern Expedition
- **1–12 Jul 1917** Zhang Xun restores Puyi for twelve days (Qing government change and reversal). **14 Aug 1917** China declares war on Germany and Austria-Hungary (Chinese Labour Corps to France). **10 Sep 1917** Sun's military government in Canton (Constitutional Protection Movement) → KMT appears.
- 1917–18 Nishihara loans (about ¥145 million) and the Sino-Japanese military agreements → Anhui clique financed by Japan.
- **4 May 1919** **May Fourth Movement** after Shandong is given to Japan at Paris; China refuses to sign Versailles (28 Jun) → nationalism and stability events, ideology drift. **Oct–Nov 1919** Xu Shuzheng occupies Urga and ends Mongolian autonomy.
- **14–23 Jul 1920** **Zhili–Anhui War** (Zhili and Fengtian win). 1920–21 North China famine, about 500,000 dead.
- **4 Feb 1921** Ungern-Sternberg takes Urga; **6 Jul 1921** Soviet and Mongolian forces take it → MON as a Soviet client. **23 Jul 1921** **CCP founded** in Shanghai. Washington Conference (Nov 1921 – Feb 1922): Nine-Power Treaty; Shandong returned (4 Feb 1922).
- **28 Apr – 5 May 1922** **First Zhili–Fengtian War** (Zhili wins; Fengtian autonomous). **16 Jun 1922** Chen Jiongming turns on Sun in Canton.
- **26 Jan 1923** Sun–Joffe Manifesto; Soviet advisers (Borodin, Oct 1923). **5 Oct 1923** Cao Kun buys the presidency.
- **20–30 Jan 1924** First KMT Congress and **First United Front** (CCP members join the KMT). **16 Jun 1924** Whampoa Military Academy. **15 Sep – 3 Nov 1924** **Second Zhili–Fengtian War**; **23 Oct 1924** Feng Yuxiang's Peking coup → GMJ; Puyi expelled from the Forbidden City (5 Nov); MPR proclaimed (26 Nov).
- **12 Mar 1925** Sun Yat-sen dies (leader event). **30 May 1925** May Thirtieth Movement; Canton–Hong Kong strike (Jun 1925 – Oct 1926) → trade boycott. **1 Jul 1925** National Government in Canton. Nov–Dec 1925: Guo Songling's revolt against Zhang Zuolin.
- **20 Mar 1926** Zhongshan Warship Incident. **9 Jul 1926** **Northern Expedition** → KMT war against the Zhili clique (Wu Peifu, Sun Chuanfang) and then Fengtian; WarGoal: Wuhan, Nanking, Shanghai, Peking. Wuchang falls 10 Oct 1926.
- **22 Mar 1927** Shanghai taken; **24 Mar** Nanking Incident; **12 Apr 1927** **Shanghai purge** → end of the United Front; KMT–CCP war. **18 Apr** Nanking government (Wuhan government splits off until July). **1 Aug 1927** **Nanchang Uprising** → CCP armed (Red Army). Autumn Harvest Uprising (Sep), Canton Commune (11–13 Dec).
- **3 May 1928** Jinan Incident (clash with Japanese troops). **4 Jun 1928** Zhang Zuolin killed at Huanggutun by the Kwantung Army. **8 Jun 1928** NRA enters Peking (renamed Peiping). **29 Dec 1928** Northeast Flag Replacement: Zhang Xueliang accepts Nanking → nominal reunification (FNG becomes an autonomous subject of the KMT government).

### 1928–1937: The Nanjing decade
- 1929 Chiang–Guangxi War (Mar–Jun). **Jul–Dec 1929** Sino-Soviet conflict over the Chinese Eastern Railway (Soviets win; Khabarovsk Protocol 22 Dec).
- **May–Nov 1930** **Central Plains War**: Chiang against Yan Xishan, Feng Yuxiang and Wang Jingwei; Zhang Xueliang sides with Chiang. **Dec 1930** first encirclement campaign against the Jiangxi Soviet.
- **Jul–Aug 1931** Central China floods (existing historical disaster). **18 Sep 1931** **Mukden Incident**: the Kwantung Army takes Manchuria by Feb 1932 → keep the existing "Manchurian Incident" war. **7 Nov 1931** Chinese Soviet Republic at Juichin → CCP nation.
- **28 Jan – 3 Mar 1932** Shanghai Incident (truce 5 May). **1 Mar 1932** Manchukuo (MAN) as a Japanese puppet. Lytton Report (2 Oct 1932); Japan leaves the League (27 Mar 1933).
- **Feb–May 1933** Jehol invaded, Great Wall battles; **31 May 1933** Tanggu Truce (demilitarised zone south of the Wall — existing DMZ clause). Nov 1933 – Jan 1934 Fujian Rebellion. Nov 1933 First East Turkestan Republic at Kashgar. Jan 1934 Soviet intervention in Xinjiang for Sheng Shicai.
- **1 Mar 1934** Puyi Emperor of Manchukuo. 19 Feb 1934 New Life Movement. **16 Oct 1934** **Long March** begins (CCP loses its soviet; relocation by event and march).
- **15–17 Jan 1935** Zunyi Conference (Mao rises). Jun 1935 He–Umezu and Chin–Doihara agreements. **19 Oct 1935** Long March reaches northern Shaanxi. **4 Nov 1935** fabi currency reform. **25 Nov 1935** East Hebei Autonomous Council. 9 Dec 1935 student movement.
- **12 May 1936** Mongol Military Government (MNG). Jun–Sep 1936 Liang–Guang Incident. **Nov 1936** Suiyuan campaign (Fu Zuoyi wins at Bailingmiao, 24 Nov). **12–25 Dec 1936** **Xi'an Incident**: Chiang detained by Zhang Xueliang and Yang Hucheng → truce with the CCP.

### 1937–1945: The War of Resistance
- **7 Jul 1937** **Marco Polo Bridge** → Japan–China total war (existing "Second Sino-Japanese War", extended to 1945). Peiping falls 29 Jul, Tientsin 30 Jul. **21 Aug** Sino-Soviet Non-Aggression Pact (Soviet aid and volunteers). **13 Aug – 26 Nov** Battle of Shanghai. **22–23 Sep** Second United Front (CCP armies become the Eighth Route and New Fourth Armies). **25 Sep** Pingxingguan. **8 Nov** Taiyuan falls. **13 Dec 1937** Nanking falls; the massacre → stability and war-support events. 14 Dec Provisional Government in Peking.
- **24 Mar – 7 Apr 1938** Taierzhuang. **19 May** Xuzhou falls. **9 Jun 1938** Yellow River dikes breached at Huayuankou (existing flood mechanics; slows the Japanese, hundreds of thousands dead). **11 Jun – 27 Oct** Battle of Wuhan. **21 Oct** Canton falls. 13 Nov Changsha fire. Capital to **Chungking**. Jul–Aug Lake Khasan. Dec: Wang Jingwei defects.
- 1938–43 bombing of Chungking (air mechanics). **May–Sep 1939** Khalkhin Gol (Nomonhan): Soviet–Japanese border war. Sep–Oct 1939 First Changsha. Winter Offensive (Dec 1939 – Mar 1940).
- **30 Mar 1940** Wang Jingwei's government (RNG). May–Jun 1940 Zaoyang–Yichang (Yichang falls 12 Jun; Zhang Zizhong killed). 18 Jul – 18 Oct 1940 Burma Road closed (supply lines). **20 Aug – 5 Dec 1940** Hundred Regiments Offensive. 22 Sep 1940 Japan enters northern Indochina.
- **7–13 Jan 1941** New Fourth Army Incident (United Front breaks in all but name). 13 Apr 1941 Soviet–Japanese Neutrality Pact. **8 Dec 1941** Pearl Harbor and Malaya → the Pacific War; **9 Dec** China formally declares war on Japan, Germany and Italy; Hong Kong falls 25 Dec.
- **Jan–May 1942** Burma campaign; Burma Road cut (Lashio, 29 Apr); the Hump airlift (air supply). May–Sep 1942 Zhejiang–Jiangxi campaign. 1942–43 Henan famine (about 2–3 million dead). Yan'an Rectification.
- **11 Jan 1943** extraterritoriality abolished by the US and Britain. Nov 1943 Cairo Conference; Changde.
- **17 Apr – Dec 1944** **Operation Ichi-Go** (Luoyang, Changsha, Hengyang besieged 22 Jun – 8 Aug, Kweilin and Liuchow in November). May–Sep 1944 Salween and Myitkyina offensives. Oct 1944 Stilwell recalled. **12 Nov 1944** Second East Turkestan Republic at Ili.
- Jan–Feb 1945 Ledo Road opens. **9 Apr – 7 Jun 1945** West Hunan (Zhijiang). **9 Aug 1945** Soviet invasion of Manchuria. **14 Aug** Sino-Soviet Treaty (Outer Mongolia's independence recognised). **15 Aug** Japan surrenders (China theatre ceremony at Nanking, 9 Sep). **25 Oct 1945** Taiwan returned to China.

### 1945–1950: Civil war
- 28 Aug – 10 Oct 1945 Chungking negotiations (Double Tenth Agreement). Dec 1945 – Jan 1947 Marshall Mission (ceasefire 10 Jan 1946). Apr–May 1946 Siping. **26 Jun 1946** full civil war (KMT vs CCP; existing civil-war, armistice and negotiation mechanics).
- 28 Feb 1947 February 28 Incident in Taiwan. 19 Mar 1947 Yan'an taken. Aug 1947 Liu–Deng armies into the Dabie Mountains. 25 Dec 1947 constitution in force.
- **19 Aug 1948** gold yuan currency (collapses within months: existing printing-money inflation). **12 Sep – 2 Nov 1948** Liaoshen. **6 Nov 1948 – 10 Jan 1949** Huaihai. **29 Nov 1948 – 31 Jan 1949** Pingjin (Peiping handed over).
- **20–21 Apr 1949** Yangtze crossing; Nanking 23 Apr; Shanghai 27 May. **1 Oct 1949** **People's Republic of China** (CCP becomes PRC). 25–27 Oct Guningtou. Dec 1949 ROC government to Taipei.
- 1950 Hainan (Mar–May); Chamdo (Oct) → Tibet; **Oct 1950** Chinese People's Volunteers enter Korea. The game continues afterwards.

## 5. Map and provinces

### Granularity
Qing China c. 1908 had 22 provinces, about 185 prefectures (*fu*), about 70 independent departments (*zhilizhou*) and a
few independent sub-prefectures (*zhiliting*). Using the prefectures and the larger departments gives about 260
provinces for China proper — enough for front lines along the Yangtze, the Grand Canal and the railways.

| Region | Map provinces | Seats (prefectures; zl = independent department) |
|---|---|---|
| Zhili | 16 | Shuntian (Peking), Tientsin, Paoting, Chengting, Hokien, Taming, Shunte, Kwangping, Yungping, Siuanhwa, Chengteh (Jehol), Chaoyang; zl Tsunhwa, Ichow, Chichow, Tingchow |
| Shandong | 13 | Tsinan, Tungchang, Taian, Wuting, Yenchow, Ichow, Tsaochow, Tengchow, Laichow, Tsingchow; zl Tsining, Lintsing; Kiaochow (German lease) |
| Shanxi | 12 | Taiyuan, Pingyang, Puchow, Luan, Fenchow, Tsechow, Tatung, Ningwu, Shoping; zl Liaochow, Sinchow, Kweihwa (Guisui, Inner Mongolian frontier) |
| Henan | 14 | Kaifeng, Kweiteh, Changteh, Weihwei, Hwaiking, Honan (Loyang), Nanyang, Junning, Chenchow, Kwangchow, Juchow, Hsuchow (Hsuchang), Shanchow, Chengchow |
| Jiangsu | 12 | Kiangning (Nanking), Soochow, Sungkiang (Shanghai), Changchow, Chinkiang, Hwaian, Yangchow, Suchow (Hsuchow); zl Tungchow (Nantung), Haichow, Taitsang, Haimen |
| Anhui | 11 | Anking, Hweichow, Ningkwo, Chichow, Taiping, Luchow (Hofei), Fengyang, Yingchow; zl Chuchow, Luan, Szechow |
| Jiangxi | 13 | Nanchang, Jaochow, Kwangsin, Nankang, Kiukiang, Kienchang, Fuchow, Linkiang, Juichow, Yuanchow, Kian, Kanchow, Nanan |
| Zhejiang | 11 | Hangchow, Kiahing, Huchow, Ningpo, Shaohing, Taichow, Kinhwa, Chuchow (Kü), Yenchow, Wenchow, Chuchow (Lishui) |
| Fujian | 11 | Foochow, Hinghwa, Tsuanchow, Changchow (Amoy), Yenping, Kienning, Shaowu, Tingchow, Funing; zl Yungchun, Lungyen |
| Hubei | 11 | Wuchang (with Hankow and Hanyang), Hwangchow, Anlu, Tehan, Siangyang, Yunyang, Ichang, Shinan, Kingchow; zl Kingmen |
| Hunan | 12 | Changsha, Yochow, Paoking, Hengchow, Changteh, Shenchow, Yungchow, Yuanchow, Yungshun; zl Lichow, Chenchow, Tsingchow |
| Shaanxi | 11 | Sian, Tungchow, Fengsiang, Hanchung, Hingan, Yenan, Yulin; zl Shangchow, Kienchow, Pinchow, Suiteh |
| Gansu (with Ningxia, Xining) | 13 | Lanchow, Pingliang, Kungchang, Kingyang, Ningsia, Kanchow, Liangchow, Sining, Tsinchow, Kiehchow, Suchow, Anhsi, Kuyuan |
| Sichuan | 22 | Chengtu, Chungking, Paoning, Shunking, Suchow (Süchow), Kweichow, Lungan, Ningyuan, Yachow, Kiating, Tungchuan, Suiting; zl Mienchow, Luchow, Tzechow, Kiungchow, Meichow, Yuyang, Chungchow; Tatsienlu, Batang, Litang (Kham, later Sikang) |
| Guangdong | 15 | Canton, Shiuchow, Waichow, Chaochow (Swatow), Shiuhing, Kaochow, Luichow, Limchow, Kiungchow (Hainan north), Yaichow (Hainan south); zl Kayin, Lienchow, Loting, Namhung, Yamchow |
| Guangxi | 12 | Kweilin, Liuchow, Kingyuan, Szeen, Pingloh, Wuchow, Sunchow, Nanning, Taiping, Chenan, Szecheng, Poseh |
| Yunnan | 14 | Yunnan-fu (Kunming), Tali, Linan, Chuhsiung, Chengkiang, Kwangnan, Shunning, Kütsing, Likiang, Puerh, Kaihwa, Tungchwan, Chaotung, Yungchang (Tengyueh) |
| Guizhou | 11 | Kweiyang, Anshun, Tuyun, Chenyuan, Szenan, Shihtsien, Szechow, Tungjen, Liping, Tating, Tsunyi, Hingi |
| Fengtian | 10 | Mukden, Kinchow, Hsingking, Changtu, Taonan, Hailung, Antung, Liaoyang, Yingkow (Newchwang), Port Arthur/Dalny (Kwantung lease) |
| Jilin | 7 | Kirin, Changchun, Pinchow, Yenki (Chientao), Ninguta, Ilan (Sansing), Shuangcheng |
| Heilongjiang | 7 | Tsitsihar, Harbin, Hulan, Suihwa, Aigun (Heiho), Hailar (Hulunbuir), Mergen |
| Xinjiang | 14 | Tihwa (Urumqi), Ili (Kulja), Tacheng, Shara Sume (Altai), Kashgar, Yarkand, Khotan, Aksu, Kucha, Karashahr, Turfan, Hami, Barkol, Cherchen |
| Outer Mongolia | 10 | Urga, Uliassutai, Kobdo, Khatgal, Tsetserleg, Sain Noyon, Choibalsan (Sanbeise), Altai, Ulaangom, Dalanzadgad (Gobi) |
| Inner Mongolia | 9 | Hulunbuir, Jirim, Josotu, Juu Uda, Xilingol, Chahar (Kalgan), Ulanqab, Ordos (Ikh Juu), Alashan |
| Qinghai | 5 | Sining (with the Xining zl in Gansu above), Tsaidam, Yushu, Golog, Koko Nor |
| Tibet | 8 | Lhasa, Shigatse, Gyantse, Chamdo, Nagchu, Gartok (Ngari), Kongpo, Lhoka (Tsetang) |
| Taiwan (Japanese) | 6 | Taihoku (Taipei), Shinchiku, Taichu, Tainan, Takao, Karenko/Taito |

**Neighbours (~190):** Japan ~25 (prefectures grouped), Korea 13 (the 1896 provinces), Russian Far East and Siberia
~22, Russian Turkestan ~10, French Indochina ~14, Burma ~12, Siam ~8, Malaya and the Straits ~6, the Philippines ~12,
the Dutch East Indies ~18 (Sumatra, Java, Borneo), British North Borneo and Sarawak 3, the Indian frontier ~10
(Assam, Bengal, Bihar, the United Provinces and the Punjab edge), Nepal, Bhutan, Sikkim and Afghanistan (edge) ~5,
Hong Kong and Macau 2.

### Population targets (c. 1910, millions; provisional calibration, to check against Perkins 1969 and Rockhill 1912)
Zhili 29 · Shandong 30 · Henan 30 · Shanxi 11 · Shaanxi 9 · Gansu 5 · Jiangsu 32 · Anhui 20 · Zhejiang 21 · Jiangxi 24 ·
Hubei 26 · Hunan 27 · Sichuan 49 · Fujian 14 · Guangdong 31 · Guangxi 11 · Yunnan 10 · Guizhou 11 · Fengtian 11 ·
Jilin 5.5 · Heilongjiang 2 · Xinjiang 2 · Mongolia 0.8 · Tibet 1 · Qinghai 0.4 → about 410 million (Maddison gives
400 million for 1900; the official 1910–12 counts gave 342–348 million, and most historians treat them as low).
Neighbours: Japan 44 (1900), Taiwan 3.0 (1905), Korea 12–13, the Philippines 7.6 (1903), Burma 10.5 (1901),
Indochina ~16, Siam ~7.

The deployed Qing has $21.7M of revenue a month (about $260M a year), roughly three times the central government's
real 1900 income (about 100 million taels, ~$75M, much of it retained by the provinces and pledged to indemnities and
the Maritime Customs). Recalibrate with the existing calibration step rather than changing the economy.

### Geography to get right
- Rivers as barriers and crossings: Yellow River (1900 course, north of Shandong, since 1855), Yangtze, Huai, Han,
  Wei, Fen, Xiang, Gan, Min, Pearl (Xi, Bei, Dong), Liao, Sungari, Amur, Ussuri, Yalu, Tumen, Red River, Mekong,
  Salween and Irrawaddy. The Grand Canal (silted north of the Yellow River by 1900).
- Ranges and passes: Great Wall passes (Shanhaiguan, Juyongguan, Xifengkou, Gubeikou), Taihang (Niangziguan),
  Qinling, Daba, Dabie, Nanling, Wuyi, Hengduan, Tianshan, Kunlun and the Himalaya; Tong Pass and Jianmen.
- Railways by opening date: Peking–Tientsin (1897), Chinese Eastern (1903) and South Manchuria lines, Kiaochow–Tsinan
  (1904), Peking–Hankow (1905), Chengting–Taiyuan (1907), Shanghai–Nanking (1908), Peking–Kalgan (1909),
  Yunnan–Haiphong (1910), Kowloon–Canton (1911), Tientsin–Pukow (1912), Longhai (in stages, 1905–1945),
  Canton–Hankow (1936), Chekiang–Kiangsi (1937), the Burma Road (a road, 1938).
- Seas and straits for the sea lanes: Bohai, Yellow Sea, Korea and Tsushima straits, Taiwan Strait, Qiongzhou
  Strait, Luzon Strait, Malacca, the Tsugaru and La Pérouse straits, the Tatar Strait; drop the global passages (Suez,
  Panama, Gibraltar).

## 6. Data versus code (keeping mechanics intact)

**Replaced or rewritten (data):** province seeds; nation definitions; start tables (units, relations, laws, wars at
start); per-capita GDP for 1900; historical events (the 1900–1950 China chain above, keeping the global events only
where they touch the region — the Russo-Japanese War, WWI in Asia, the Pacific War); leaders and generals; council
institutions (the Grand Council and the 1911 cabinet, the provincial assemblies and the National Assembly; the
Republic's parliament; the KMT's Central Executive Committee and Military Affairs Commission; the CCP's Politburo;
Japan's Genrō, Diet and Privy Council); railways; historical disasters (Yellow River floods, 1920–21 and 1928–30
famines, 1910–11 plague, Haiyuan earthquake 1920, Kantō 1923, 1931 floods, 1938 dike breach, 1942–43 Henan famine);
naval bases and fleets; sea-grid passages.

**Code that must change because of the map, not the rules:** projection bounds and the standard parallel; turning off
the horizontal wrap (client camera, picking, routes, the minimap globe); sea-grid dimensions; camera limits and the
minimap.

**Code that needs guards:** systems with hard-coded tags of nations that leave or lose their homeland (the British
naval race, the Versailles cap on Germany, the Weimar and Soviet events, scripted Great War and Second World War
logic). These should go dormant when the nation is absent or off-map, not be rewritten.

## 7. Decisions (answered 2026-10-04)

1. **Start:** a single campaign from 1 January 1900 (superseded on 2026-10-06: see §8).
2. **Off-map powers** (Britain, France, the USA, Germany, Portugal, the Netherlands): their regional colonies and
   leases, scripted expeditionary forces (as for the Boxer War), and a monthly metropolitan subsidy through the
   existing payment mechanic.
3. **Fragmentation: the player continues as the KMT.** The player starts as the Qing. When China splits, the player is
   carried over to the revolutionary/Nationalist side, and the old government becomes an AI nation:
   - Oct 1911 (Wuchang): the seceding provinces form the revolutionary government (tag KMT, named for the period:
     Hubei Military Government, then the Provisional Government at Nanking). The player moves to it; the Qing in
     Peking becomes AI.
   - Feb 1912 (abdication): the Qing becomes the Beiyang Republic (AI). Instead of the player's nation dissolving
     into it, the southern government enters an uneasy union as an autonomous subject of Peking (existing subject
     mechanics), the KMT winning the 1912–13 elections.
   - Jul 1913 (Second Revolution): the union breaks — war with Yuan Shikai; then Canton (1917), the National
     Government (1925), the Northern Expedition (1926–28), Nanking (1928), Chungking (1937–46), Taipei (1949).
   - If the player would otherwise be left without a nation, the same rule applies: continue as the KMT.
4. **Names:** period postal romanisation on the map; pinyin and characters in tooltips.
5. **Map:** 68°E–150°E, 11°S–56°N.

## 8. Revised 2026-10-06: the campaign opens on 13 February 1912

The user asked to begin right after the Qing rather than at the Boxers.

- **Start:** 13 February 1912, the day after the Edict of Abdication (and the day Sun Yat-sen resigned in Yuan
  Shikai's favour). The 1900 world is still built from the data, then `EventsHistorical.ReplayTo` plays 1900–1912
  forward: every historical event's AI-preferred option is applied on its date in order, the wars of those years are
  settled as they were (Boxer Protocol, Aguinaldo's surrender, Portsmouth, the abdication), timed modifiers and
  reparations are aged, and the events are marked as fired. Then the setup places the armies, fleets, railways and
  cabinets of February 1912 (`Setup.Armies1912`, `Garrisons1912`, `Navies1912`, `Relations1912`,
  `Roads.LayLinesUpTo`).
- **Opening state:** the Republic of China (Yuan Shikai, Peking) with the Beiyang army; the Kuomintang's fifteen
  southern provinces as an autonomous subject; independent Mongolia; Korea Japanese; the Philippines American.
  Peking lives on loans (a $30M advance and a "Yuan Shikai's Government" revenue modifier until 1916).
- **The player chooses** among China's two governments and the powers; the "continue as the KMT" rule still applies
  if the player leads the Beiyang Republic when it falls in 1928.
- **Balancing added (events only):** Zhang Zuolin withdraws from Peking in June 1928; surviving northern cliques go
  over to Nanking with Peking; the War of Resistance (no coup in Chungking, +30 war support while it lasts, a
  recurring rally when it sags); the China Quagmire after Wuhan (Japan's offensive power and supply cut until
  Ichi-Go, China's interior defence stronger); Japan's surrender winds up every client regime on Chinese soil; the
  1948–49 campaigns (Liaoshen, Huaihai, Pingjin, the Yangtze crossing, the last campaigns) take the Nationalists'
  and their client generals' provinces and garrisons over to the Communists, and the war then freezes at the Taiwan
  Strait; the People's Republic is proclaimed in October 1949. The Anglo-Japanese Alliance lapses at the Washington
  Conference.
- **Roads:** neighbouring prefectural seats in settled country (both over 250,000 people) are joined by at least a
  dirt track (the imperial post roads); ferries follow the water; bridges are drawn where roads cross rivers.
- **Checked:** ten simulation seeds from 1912 to 1953 reach the Second Revolution (1913), the fall of the Beiyang
  government (1928), Marco Polo Bridge (1937), Japan's defeat (1944–45) and the People's Republic (1949).

## 9. Language: Simplified Chinese (2026-10-06)

The user asked for a complete Mandarin translation: cities, interface, every action. The game is now offered in
English and 简体中文 (switch on the main menu and in Settings; the first visit follows the browser's language; the
choice is kept in `localStorage['iron-front:lang']` and the page reloads).

- **No rule changes.** The engine keeps speaking English and its data stays as it is; the browser translates what it
  shows (`iron-front/src/i18n`): a watcher translates every text node and tooltip (`data-tip`, `data-tipx`, `title`)
  as it appears, the realm names on the map call `tr()` directly, and `ui/fmt.ts` writes dates (1912年2月13日),
  spans and amounts (万, 亿) the Chinese way.
- **What is translated:** all 616 provinces in their period names (Peking 北京, Tsingtao 青岛, Kirin 吉林…), regions,
  nations and their renames, 490 historical leaders and the generated ones piece by piece, railways, fleets, wars,
  all 161 events (titles, texts, choices and their effects), the catalog (technologies, laws, policies, units,
  buildings, traits, agents and missions), the councils and heads of state, every engine message (about 330
  templates: battles, treaties, espionage, disasters, elections), and the interface. The Field Manual has its own
  Chinese text.
- **How:** a dictionary of whole phrases (`zh/*.ts`), then rules for text built at run time (dates, counts,
  divisions as 步兵第8师, corps as 第1军, Japanese divisions as 第14师团, wars between two nations as 中日战争), then
  templates (`{0} declares war on {1}!` → `{0}向{1}宣战！`), each part translated in turn; a template is rejected
  when a part would stay in English (other than a name). Events and long engine texts are keyed by id through the
  generated `en.gen.ts` (`IronFront.Sim.dll i18n`, then `python3 tools/i18n/gen_en.py`).
- **Finding gaps:** in the DEV build `window.__i18n.missing` collects every text shown without a translation;
  `tools/i18n/extract.py cs|ts` lists the literal strings in the engine and client.

## Sources

- Administrative divisions of the Qing dynasty — https://en.wikipedia.org/wiki/Administrative_divisions_of_the_Qing_dynasty
- W. W. Rockhill, *The 1910 Census of the Population of China* (1912) — https://catalog.hathitrust.org/Record/102108820
- Population history of China — https://en.wikipedia.org/wiki/Population_history_of_China
- 清朝人口 (zh.wikipedia) — https://zh.wikipedia.org/zh-hans/%E6%B8%85%E6%9C%9D%E4%BA%BA%E5%8F%A3
- Dwight Perkins, *Agricultural Development in China, 1368–1968* (1969), appendix A (provincial population estimates; to consult)
- Dates in §4 follow the standard chronologies (Spence, *The Search for Modern China*; Fairbank and Twitchett, eds.,
  *The Cambridge History of China*, vols. 11–13) and should be spot-checked as each event is scripted.
