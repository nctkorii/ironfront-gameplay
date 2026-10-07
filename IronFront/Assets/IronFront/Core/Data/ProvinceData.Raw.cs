// Province seeds for January 1900: East Asia, 68°E–150°E, 11°S–56°N.
// China proper is divided at the level of the Qing prefectures (fu) and the larger independent departments (zhilizhou);
// names are the period's postal romanisations. The section header is the province's region (its Qing province, or the
// country or colony beyond China).
// name | lat | lon | owner | terrain | pop (millions) | development 1-10 | factories | resource[:year] | victory points | flags
// terrain: P plains, F forest, H hills, M mountains, D desert, J jungle, S marsh, T tundra
// flags: cap = capital, col = colony, +TAG = extra core, ~TAG = claim
namespace IronFront.Core.Data
{
    public static partial class ProvinceData
    {
        public const string Raw = @"
# ---- Zhili ----
Peking|39.90|116.40|CHI|P|3.36|4|1||20|cap
Tientsin|39.13|117.20|CHI|P|3.14|5|2||8|
Paoting|38.87|115.46|CHI|P|3.58|3|0||5|
Chengting|38.15|114.57|CHI|P|3.14|2|0||2|
Hokien|38.44|116.10|CHI|P|2.91|2|0||1|
Taming|36.28|115.15|CHI|P|2.46|2|0||1|
Shunteh|37.07|114.50|CHI|P|1.79|2|0||1|
Kwangping|36.68|114.49|CHI|P|1.79|2|0|iron|1|
Kaiping|39.70|118.40|CHI|H|1.57|3|0|coal:1878|3|
Shanhaikwan|40.00|119.75|CHI|H|0.34|2|0||3|
Tsunhwa|40.19|117.96|CHI|H|0.78|2|0||1|
Yihsien|39.35|115.50|CHI|M|0.56|2|0||1|
Chichow|37.56|115.57|CHI|P|1.34|2|0||1|
Tingchow|38.52|114.99|CHI|P|1.23|2|0||1|
Kalgan|40.81|114.88|CHI|M|1.01|2|0||3|
Jehol|40.97|117.94|CHI|M|0.9|1|0||2|
Chaoyang|41.57|120.45|CHI|H|0.56|1|0||1|
# ---- Shandong ----
Tsinan|36.67|117.00|CHI|P|3.81|3|0||6|
Tungchang|36.45|115.98|CHI|P|2.69|2|0||1|
Taian|36.20|117.09|CHI|H|2.46|2|0||2|
Wuting|37.48|117.53|CHI|P|2.46|2|0||1|
Yenchow|35.55|116.83|CHI|P|3.14|2|0||2|
Ichow|35.10|118.35|CHI|H|3.36|1|0||1|
Tsaochow|35.25|115.44|CHI|P|3.14|1|0||1|
Chefoo|37.54|121.39|CHI|H|1.79|3|0||3|
Laichow|37.18|119.94|CHI|H|2.24|2|0|gold|1|
Tsingchow|36.70|118.48|CHI|H|2.91|2|0|coal:1904|2|
Tsining|35.41|116.59|CHI|P|1.68|2|0||1|
Lintsing|36.84|115.70|CHI|P|1.01|2|0||1|
Kiaochow|36.29|119.99|CHI|P|0.67|2|0||1|
Tsingtao|36.07|120.38|GER|H|0.1|4|1||4|col,+CHI
Weihaiwei|37.51|122.12|GBR|H|0.12|3|0||2|col,+CHI
# ---- Shanxi ----
Taiyuan|37.87|112.55|CHI|H|1.57|3|0|coal|5|
Pingyang|36.09|111.52|CHI|H|1.79|2|0||2|
Puchow|34.87|110.45|CHI|H|1.34|2|0||1|
Changchih|36.19|113.12|CHI|M|1.12|2|0|iron|1|
Fenchow|37.27|111.79|CHI|H|1.12|2|0||1|
Tsechow|35.49|112.85|CHI|M|1.01|2|0|coal|1|
Tatung|40.08|113.30|CHI|H|0.9|2|0|coal|3|
Ningwu|39.00|112.30|CHI|M|0.45|1|0||1|
Shoping|39.99|112.47|CHI|H|0.34|1|0||0|
Sinchow|38.42|112.73|CHI|H|0.9|2|0||1|
Liaochow|37.07|113.37|CHI|M|0.45|1|0||0|
Pingting|37.86|113.58|CHI|M|0.67|2|0|coal|2|
Kweihwa|40.84|111.75|CHI|P|0.67|1|0||2|
Paotow|40.66|109.84|CHI|D|0.22|1|0||1|
# ---- Henan ----
Kaifeng|34.80|114.35|CHI|P|3.36|3|0||6|
Kweiteh|34.41|115.66|CHI|P|2.91|2|0||1|
Anyang|36.10|114.39|CHI|P|2.13|2|0||2|
Weihwei|35.40|114.07|CHI|P|1.79|2|0||1|
Hwaiking|35.09|112.95|CHI|P|1.79|2|0|coal:1902|1|
Loyang|34.62|112.45|CHI|H|2.24|2|0||4|
Nanyang|33.00|112.53|CHI|H|2.91|2|0||2|
Junning|33.01|114.36|CHI|P|2.91|1|0||1|
Hwaiyang|33.73|114.88|CHI|P|2.69|1|0||1|
Hwangchuan|32.13|115.05|CHI|H|2.24|1|0||1|
Juchow|34.17|112.85|CHI|H|1.34|1|0|coal|1|
Hsuchang|34.03|113.82|CHI|P|2.02|2|0||1|
Shanchow|34.77|111.20|CHI|M|0.9|1|0||1|
Chengchow|34.75|113.65|CHI|P|1.57|2|0||2|
Sinyang|32.13|114.07|CHI|H|1.01|1|0||1|
# ---- Jiangsu ----
Nanking|32.06|118.80|CHI|H|2.91|4|2||10|
Soochow|31.30|120.62|CHI|P|4.03|5|0||4|
Shanghai|31.23|121.47|CHI|P|2.69|6|4||12|
Changchow|31.81|119.97|CHI|P|3.14|4|0||2|
Chinkiang|32.19|119.43|CHI|H|1.79|3|0||3|
Yangchow|32.39|119.42|CHI|P|3.58|3|0||2|
Hwaian|33.50|119.15|CHI|P|3.36|2|0||1|
Hsuchow|34.26|117.18|CHI|P|2.91|2|0||4|
Nantung|32.00|120.86|CHI|P|2.02|3|0||1|
Haichow|34.60|119.17|CHI|P|1.01|2|0||1|
Taitsang|31.45|121.10|CHI|P|1.12|4|0||1|
Yencheng|33.35|120.16|CHI|S|1.57|2|0||1|
# ---- Anhui ----
Anking|30.53|117.05|CHI|H|1.79|3|0||4|
Hweichow|29.87|118.43|CHI|M|1.34|3|0||1|
Ningkwo|30.95|118.75|CHI|H|1.34|2|0||1|
Chichow (Anhwei)|30.66|117.49|CHI|H|1.01|2|0||1|
Wuhu|31.33|118.38|CHI|P|1.34|3|0|iron:1917|2|
Hofei|31.82|117.23|CHI|P|3.14|2|0||2|
Fengyang|32.87|117.56|CHI|P|2.91|1|0||2|
Yingchow|32.89|115.81|CHI|P|3.36|1|0||1|
Chuhsien|32.30|118.31|CHI|H|0.9|2|0||0|
Luan|31.73|116.52|CHI|M|1.79|1|0||1|
Szechow|33.48|117.89|CHI|P|0.9|1|0||0|
# ---- Jiangxi ----
Nanchang|28.68|115.86|CHI|P|3.36|3|0||5|
Jaochow|29.00|116.68|CHI|S|2.24|2|0||1|
Kwangsin|28.45|117.97|CHI|H|2.24|2|0||1|
Nankang|29.45|116.04|CHI|H|0.67|2|0||0|
Kiukiang|29.71|116.00|CHI|H|1.12|3|0||3|
Kienchang|27.55|116.64|CHI|H|1.12|2|0||0|
Linchwan|27.95|116.36|CHI|H|1.79|2|0||1|
Linkiang|28.07|115.55|CHI|P|1.23|2|0||0|
Juichow|28.42|115.37|CHI|H|1.23|2|0||0|
Yichun|27.80|114.38|CHI|H|1.12|2|0|coal:1898|1|
Kian|27.11|114.99|CHI|H|3.14|2|0||1|
Kanchow|25.83|114.93|CHI|M|2.69|2|0||2|
Nanan|25.40|114.36|CHI|M|0.67|1|0||0|
Juichin|25.89|116.03|CHI|M|0.9|1|0||1|
# ---- Zhejiang ----
Hangchow|30.27|120.16|CHI|H|3.14|5|1||6|
Kiahing|30.75|120.76|CHI|P|2.24|4|0||1|
Huchow|30.87|120.09|CHI|P|1.79|4|0||1|
Ningpo|29.87|121.55|CHI|H|3.14|5|0||4|
Shaohing|30.00|120.58|CHI|H|3.14|4|0||2|
Taichow|28.85|121.14|CHI|M|1.79|3|0||1|
Kinhwa|29.08|119.65|CHI|H|1.79|3|0||1|
Chuchow|28.97|118.87|CHI|H|1.12|2|0||1|
Kienteh|29.48|119.28|CHI|M|0.78|2|0||0|
Wenchow|28.00|120.67|CHI|H|2.02|3|0||2|
Lishui|28.45|119.92|CHI|M|1.01|2|0||0|
# ---- Fujian ----
Foochow|26.07|119.30|CHI|H|2.24|4|1||6|
Hinghwa|25.43|119.01|CHI|H|1.12|3|0||1|
Tsuanchow|24.91|118.59|CHI|H|2.02|3|0||2|
Amoy|24.48|118.09|CHI|H|2.02|4|0||4|
Yenping|26.64|118.17|CHI|M|1.12|2|0||1|
Kienning|27.05|118.32|CHI|M|1.12|2|0||0|
Shaowu|27.34|117.48|CHI|M|0.67|1|0||0|
Tingchow (Fukien)|25.84|116.36|CHI|M|1.12|1|0||1|
Funing|26.88|120.00|CHI|M|0.9|2|0||0|
Yungchun|25.32|118.29|CHI|M|0.56|2|0||0|
Lungyen|25.08|117.02|CHI|M|0.67|1|0||0|
# ---- Hubei ----
Wuchang|30.59|114.31|CHI|P|3.36|5|3|iron:1890|10|
Hwangchow|30.45|114.87|CHI|H|3.58|2|0||1|
Anlu|31.17|112.58|CHI|P|2.46|2|0||1|
Tehan|31.25|113.68|CHI|P|2.46|2|0||1|
Siangyang|32.01|112.12|CHI|H|2.02|2|0||3|
Yunyang|32.83|110.81|CHI|M|1.12|1|0||0|
Ichang|30.69|111.29|CHI|M|1.34|2|0||3|
Shinan|30.27|109.49|CHI|M|1.01|1|0||0|
Kingchow|30.35|112.19|CHI|P|3.14|3|0||2|
Kingmen|31.03|112.20|CHI|H|1.12|2|0||0|
Mienyang|30.36|113.45|CHI|S|1.57|2|0||0|
# ---- Hunan ----
Changsha|28.23|112.94|CHI|H|4.03|3|0||6|
Siangtan|27.83|112.94|CHI|H|2.46|3|0||1|
Yochow|29.37|113.13|CHI|H|1.57|2|0||2|
Paoking|27.24|111.47|CHI|H|3.36|2|0||1|
Hengchow|26.89|112.57|CHI|H|3.36|2|0||2|
Changteh|29.03|111.70|CHI|P|2.91|2|0||2|
Shenchow|28.45|110.40|CHI|M|0.9|1|0||0|
Yungchow|26.42|111.61|CHI|H|2.46|2|0||1|
Chihkiang|27.44|109.68|CHI|M|0.9|1|0||1|
Yungshun|29.00|109.85|CHI|M|0.56|1|0||0|
Lichow|29.63|111.76|CHI|P|1.12|2|0||0|
Chenchow|25.77|113.02|CHI|M|1.57|1|0||1|
# ---- Shaanxi ----
Sian|34.34|108.94|CHI|P|2.02|3|0||6|
Weinan|34.50|109.51|CHI|P|1.12|2|0||1|
Tungkwan|34.54|110.25|CHI|M|0.22|2|0||2|
Fengsiang|34.52|107.39|CHI|P|1.12|2|0||1|
Hanchung|33.07|107.03|CHI|H|1.12|2|0||2|
Hingan|32.69|109.03|CHI|M|0.78|1|0||0|
Yenan|36.59|109.49|CHI|H|0.45|1|0||1|
Yulin|38.29|109.73|CHI|D|0.34|1|0||1|
Shangchow|33.87|109.94|CHI|M|0.56|1|0||0|
Kienchow|34.53|108.23|CHI|P|0.67|2|0||0|
Pinchow|35.04|108.08|CHI|H|0.56|1|0||0|
Suiteh|37.50|110.26|CHI|H|0.56|1|0||0|
# ---- Gansu ----
Lanchow|36.06|103.83|CHI|M|0.9|2|1||4|
Pingliang|35.54|106.67|CHI|H|0.56|1|0||1|
Kungchang|35.00|104.64|CHI|M|0.56|1|0||0|
Kingyang|35.71|107.64|CHI|H|0.34|1|0||0|
Ningsia|38.49|106.23|CHI|D|0.56|1|0||2|
Kuyuan|36.01|106.25|CHI|H|0.34|1|0||0|
Changyeh|38.93|100.45|CHI|D|0.34|1|0||1|
Liangchow|37.93|102.64|CHI|D|0.45|1|0||1|
Sining|36.62|101.78|CHI|M|0.45|1|0||2|
Hochow|35.60|103.21|CHI|M|0.45|1|0||1|
Tsinchow|34.58|105.72|CHI|M|0.67|2|0||1|
Kiehchow|33.39|104.92|CHI|M|0.34|1|0||0|
Kiuchuan|39.73|98.49|CHI|D|0.17|1|0|oil:1939|1|
Tunhwang|40.14|94.66|CHI|D|0.06|1|0||0|
# ---- Sichuan ----
Chengtu|30.57|104.07|CHI|P|5.6|3|1||8|
Chungking|29.56|106.55|CHI|H|4.93|3|0||8|
Paoning|31.58|105.97|CHI|H|2.46|2|0||1|
Kwangyuan|32.44|105.84|CHI|M|0.67|1|0||1|
Shunking|30.80|106.08|CHI|H|4.03|2|0||1|
Suifu|28.77|104.63|CHI|H|3.58|2|0||2|
Wanhsien|30.81|108.39|CHI|M|2.24|2|0||2|
Fowchow|29.70|107.39|CHI|H|1.57|2|0||0|
Lungan|32.41|104.53|CHI|M|0.45|1|0||0|
Ningyuan|27.89|102.26|CHI|M|0.9|1|0||1|
Yachow|29.98|103.01|CHI|M|0.78|1|0||1|
Kiating|29.55|103.77|CHI|H|2.46|2|0||1|
Santai|31.10|105.09|CHI|H|2.91|2|0||0|
Suiting|31.21|107.47|CHI|H|2.91|1|0||0|
Mienchow|31.47|104.68|CHI|P|1.57|2|0||0|
Luchow|28.87|105.44|CHI|H|2.02|2|0||1|
Tzechow|29.77|104.85|CHI|H|2.46|2|0||0|
Kiunglai|30.42|103.46|CHI|P|1.01|2|0||0|
Meichow|30.05|103.83|CHI|P|1.01|2|0||0|
Yuyang|28.84|108.77|CHI|M|0.56|1|0||0|
Chungchow|30.30|108.04|CHI|H|1.01|1|0||0|
Tatsienlu|30.05|101.96|CHI|M|0.34|1|0||1|~TIB
Kantze|31.62|99.99|CHI|M|0.11|1|0||0|~TIB
Batang|30.00|99.11|CHI|M|0.11|1|0||0|~TIB
Derge|31.80|98.58|CHI|M|0.06|1|0||0|~TIB
# ---- Guangdong ----
Canton|23.13|113.26|CHI|P|6.16|5|2||12|
Sunning|22.25|112.79|CHI|H|1.34|3|0||0|
Shiuchow|24.81|113.60|CHI|M|1.34|2|0||1|
Waichow|23.11|114.42|CHI|H|2.46|3|0||1|
Swatow|23.35|116.68|CHI|H|3.36|4|0||3|
Kayingchow|24.29|116.12|CHI|M|2.24|3|0||1|
Shiuhing|23.05|112.47|CHI|H|3.14|3|0||1|
Lienchow|24.78|112.38|CHI|M|0.45|1|0||0|
Loting|22.77|111.57|CHI|H|0.67|2|0||0|
Kochow|21.66|110.92|CHI|H|2.02|2|0||0|
Luichow|20.91|110.08|CHI|P|0.78|2|0||0|
Limchow|21.48|109.12|CHI|H|1.01|2|0||1|
Yamchow|21.95|108.62|CHI|H|0.67|1|0||0|
Kiungchow|20.03|110.33|CHI|J|1.34|2|0||2|
Yaichow|18.25|109.50|CHI|J|0.67|1|0||0|
Kwangchowan|21.27|110.36|FRA|P|0.2|2|0||1|col,+CHI
Hong Kong|22.30|114.17|GBR|H|0.35|7|2||8|col,+CHI
Macau|22.19|113.54|POR|P|0.07|5|0||2|cap,col,+CHI
# ---- Guangxi ----
Kweilin|25.27|110.29|CHI|M|1.34|2|0||4|
Liuchow|24.33|109.41|CHI|H|1.12|2|0||2|
Kingyuan|24.49|108.64|CHI|M|0.67|1|0||0|
Wuming|23.16|108.27|CHI|H|0.67|1|0||0|
Pingloh|24.63|110.64|CHI|M|0.67|1|0||0|
Wuchow|23.48|111.28|CHI|H|1.34|3|0||2|
Sunchow|23.39|110.08|CHI|H|1.34|2|0||1|
Watlam|22.63|110.15|CHI|H|1.12|2|0||0|
Nanning|22.82|108.32|CHI|H|1.12|2|0||2|
Lungchow|22.35|106.85|CHI|M|0.56|1|0||1|
Poseh|23.90|106.62|CHI|M|0.56|1|0||1|
# ---- Yunnan ----
Kunming|25.04|102.71|CHI|M|1.79|2|1||5|
Tali|25.61|100.27|CHI|M|1.12|2|0||2|
Mengtsz|23.37|103.40|CHI|M|1.01|2|0||2|
Chuhsiung|25.03|101.55|CHI|M|0.67|1|0||0|
Kwangnan|24.05|105.06|CHI|M|0.45|1|0||0|
Shunning|24.58|99.92|CHI|M|0.34|1|0||0|
Kutsing|25.49|103.80|CHI|M|0.9|1|0||1|
Likiang|26.86|100.23|CHI|M|0.45|1|0||1|
Szemao|22.79|100.98|CHI|J|0.45|1|0||0|
Kaihwa|23.37|104.25|CHI|M|0.56|1|0||0|
Tungchwan|26.09|103.18|CHI|M|0.34|1|0||0|
Chaotung|27.34|103.72|CHI|M|0.78|1|0||1|
Yungchang|25.12|99.17|CHI|M|0.56|1|0||1|
Tengyueh|25.02|98.49|CHI|M|0.34|1|0||1|
# ---- Guizhou ----
Kweiyang|26.65|106.63|CHI|M|2.02|2|0||4|
Anshun|26.25|105.93|CHI|M|1.46|1|0||1|
Tuyun|26.26|107.52|CHI|M|0.9|1|0||1|
Chenyuan|27.05|108.42|CHI|M|0.67|1|0||0|
Szenan|27.94|108.25|CHI|M|0.67|1|0||0|
Tungjen|27.72|109.19|CHI|M|0.67|1|0||0|
Liping|26.23|109.14|CHI|M|0.56|1|0||0|
Tating|27.14|105.61|CHI|M|0.9|1|0|coal|0|
Tsunyi|27.73|106.93|CHI|M|2.02|2|0||2|
Hingi|25.09|104.90|CHI|M|0.78|1|0||0|
# ---- Fengtian ----
Mukden|41.80|123.43|CHI|P|2.0|3|1|coal:1901|8|
Kinchow|41.10|121.13|CHI|P|1.0|2|0||2|
Liaoyang|41.27|123.17|CHI|P|1.4|2|0|iron:1916|3|
Newchwang|40.67|122.24|CHI|P|0.6|3|0||3|
Antung|40.13|124.39|CHI|H|0.5|2|0||2|
Hingking|41.73|125.04|CHI|M|0.4|1|0||1|
Changtu|42.78|124.10|CHI|P|0.6|1|0||1|
Taonan|45.33|122.80|CHI|P|0.2|1|0||0|
Hailung|42.53|125.70|CHI|H|0.4|1|0||0|
Port Arthur|38.81|121.25|RUS|H|0.25|3|1||6|col,+CHI
# ---- Jilin ----
Kirin|43.84|126.55|CHI|F|0.8|2|0||4|
Changchun|43.88|125.32|CHI|P|0.6|2|0||3|
Shuangcheng|45.38|126.31|CHI|P|0.3|1|0||0|
Ninguta|44.34|129.46|CHI|F|0.2|1|0||1|
Yenki|42.89|129.51|CHI|H|0.2|1|0||1|~KOR
Sansing|46.32|129.55|CHI|F|0.1|1|0||0|
# ---- Heilongjiang ----
Tsitsihar|47.35|123.92|CHI|P|0.3|1|0||3|
Harbin|45.75|126.65|CHI|P|0.5|2|0||4|
Suihwa|46.64|126.99|CHI|P|0.3|1|0||0|
Aigun|50.25|127.49|CHI|F|0.05|1|0||1|
Mergen|49.18|125.22|CHI|F|0.05|1|0||0|
Huma|51.73|126.65|CHI|F|0.01|1|0|gold|0|
Hailar|49.21|119.74|CHI|P|0.05|1|0||1|
Lahasusu|47.65|132.51|CHI|F|0.03|1|0||0|
# ---- Inner Mongolia ----
Tongliao|43.62|122.27|CHI|P|0.2|1|0||0|
Wangyemiao|46.08|122.07|CHI|P|0.05|1|0||0|
Chifeng|42.27|118.96|CHI|H|0.3|1|0||1|
Dolonnor|42.20|116.47|CHI|P|0.05|1|0||1|
Hsilinhot|43.93|116.07|CHI|P|0.05|1|0||0|
Pailingmiao|41.70|110.43|CHI|D|0.02|1|0||1|
Ordos|39.82|109.98|CHI|D|0.1|1|0||0|
Alashan|38.84|105.67|CHI|D|0.03|1|0||0|
Edsin Gol|41.96|101.07|CHI|D|0.005|1|0||0|
# ---- Outer Mongolia ----
Urga|47.92|106.92|CHI|P|0.05|1|0||3|col,+MON
Maimaicheng|50.32|106.50|CHI|P|0.02|1|0||1|col,+MON
Uliassutai|47.74|96.84|CHI|M|0.03|1|0||1|col,+MON
Kobdo|48.01|91.64|CHI|M|0.03|1|0||1|col,+MON
Tsetserleg|47.47|101.45|CHI|H|0.04|1|0||0|col,+MON
Kherlen|48.07|114.54|CHI|P|0.03|1|0||0|col,+MON
Khatgal|50.44|100.16|CHI|F|0.01|1|0||0|col,+MON
Ulaangom|49.98|92.07|CHI|D|0.01|1|0||0|col,+MON
Altai|46.37|96.26|CHI|D|0.01|1|0||0|col,+MON
Gobi|43.57|104.42|CHI|D|0.01|1|0||0|col,+MON
Uriankhai|51.72|94.45|CHI|M|0.05|1|0||0|col,~RUS
# ---- Xinjiang ----
Tihwa|43.83|87.62|CHI|D|0.15|1|0|oil:1937|4|
Kulja|43.91|81.32|CHI|P|0.15|1|0||2|
Chuguchak|46.75|82.98|CHI|P|0.05|1|0||1|
Sharasume|47.85|88.13|CHI|M|0.03|1|0||0|
Kashgar|39.47|75.99|CHI|D|0.4|1|0||3|
Yarkand|38.42|77.24|CHI|D|0.3|1|0||1|
Khotan|37.11|79.93|CHI|D|0.25|1|0||1|
Aksu|41.17|80.26|CHI|D|0.2|1|0||1|
Kucha|41.72|82.96|CHI|D|0.1|1|0||0|
Karashahr|42.06|86.57|CHI|D|0.05|1|0||0|
Turfan|42.95|89.19|CHI|D|0.1|1|0||1|
Hami|42.83|93.51|CHI|D|0.05|1|0||1|
Cherchen|38.13|85.53|CHI|D|0.02|1|0||0|
Charkhlik|39.02|88.17|CHI|D|0.01|1|0||0|
# ---- Qinghai ----
Kokonor|36.27|100.62|CHI|P|0.05|1|0||0|col
Tsaidam|36.40|95.00|CHI|D|0.02|1|0||0|col
Yushu|33.00|97.01|CHI|M|0.03|1|0||1|col,~TIB
Golog|34.48|100.24|CHI|M|0.03|1|0||0|col
# ---- Tibet ----
Lhasa|29.65|91.14|CHI|M|0.2|1|0||4|col,+TIB
Shigatse|29.27|88.88|CHI|M|0.1|1|0||2|col,+TIB
Gyantse|28.92|89.60|CHI|M|0.05|1|0||1|col,+TIB
Tsetang|29.25|91.77|CHI|M|0.05|1|0||0|col,+TIB
Chamdo|31.14|97.17|CHI|M|0.1|1|0||1|col,+TIB
Nagchu|31.48|92.05|CHI|M|0.03|1|0||0|col,+TIB
Kongpo|29.65|94.36|CHI|F|0.05|1|0||0|col,+TIB
Gartok|31.75|80.36|CHI|M|0.02|1|0||0|col,+TIB
Changtang|33.00|88.00|CHI|M|0.01|1|0||0|col,+TIB
# ---- Taiwan ----
Taihoku|25.04|121.56|JAP|H|0.6|3|0|coal|4|col,~CHI
Shinchiku|24.80|120.97|JAP|H|0.4|2|0||1|col,~CHI
Taichu|24.15|120.67|JAP|P|0.7|2|0||1|col,~CHI
Tainan|22.99|120.21|JAP|P|0.7|3|0||2|col,~CHI
Takao|22.62|120.30|JAP|P|0.4|2|0||1|col,~CHI
Karenko|23.98|121.60|JAP|M|0.1|1|0||0|col,~CHI
# ---- Korea ----
Seoul|37.57|126.98|KOR|H|1.4|3|1||8|cap
Haeju|38.04|125.71|KOR|H|1.0|2|0||1|
Pyongyang|39.02|125.75|KOR|P|1.0|2|0|coal|4|
Uiju|40.10|124.40|KOR|H|0.8|1|0|gold|2|
Kanggye|40.97|126.60|KOR|M|0.3|1|0||0|
Hamhung|39.92|127.54|KOR|M|0.8|1|0||1|
Chongjin|41.80|129.78|KOR|M|0.5|1|0||1|
Chunchon|37.88|127.73|KOR|M|0.8|1|0||1|
Chungju|36.99|127.93|KOR|M|0.8|2|0||0|
Kongju|36.46|127.12|KOR|H|1.0|2|0||1|
Chonju|35.82|127.15|KOR|P|1.1|2|0||1|
Kwangju|35.16|126.85|KOR|P|1.2|2|0||1|
Taegu|35.87|128.60|KOR|H|1.3|2|0||2|
Fusan|35.18|129.08|KOR|H|1.2|2|0||3|
Quelpart|33.50|126.53|KOR|H|0.2|1|0||0|
# ---- Japan ----
Tokyo|35.68|139.69|JAP|P|2.8|9|6||30|cap
Chiba|35.61|140.12|JAP|P|1.3|4|0||0|
Mito|36.37|140.47|JAP|P|2.0|4|0||1|
Maebashi|36.39|139.06|JAP|H|1.0|4|0||0|
Kofu|35.66|138.57|JAP|M|0.5|3|0||0|
Nagano|36.65|138.18|JAP|M|1.3|3|0||0|
Shizuoka|34.98|138.38|JAP|H|1.1|4|0||1|
Nagoya|35.18|136.91|JAP|P|1.8|6|3||6|
Kanazawa|36.56|136.66|JAP|H|2.0|4|0||2|
Niigata|37.92|139.04|JAP|P|1.8|4|0|oil|2|
Fukushima|37.75|140.47|JAP|M|1.1|3|0||0|
Sendai|38.27|140.87|JAP|P|0.9|4|0||3|
Yamagata|38.24|140.36|JAP|M|0.8|3|0||0|
Morioka|39.70|141.15|JAP|M|0.7|3|0|iron|0|
Akita|39.72|140.10|JAP|H|0.8|3|0||0|
Aomori|40.82|140.74|JAP|H|0.6|3|0||1|
Kyoto|35.01|135.77|JAP|H|1.4|6|2||6|
Osaka|34.69|135.50|JAP|P|2.4|8|6||12|
Himeji|34.82|134.69|JAP|H|1.2|4|0||1|
Tsu|34.72|136.51|JAP|H|1.0|4|0||1|
Wakayama|34.23|135.17|JAP|M|0.7|3|0||0|
Okayama|34.66|133.93|JAP|P|1.2|4|0||1|
Hiroshima|34.39|132.46|JAP|H|1.5|5|2||4|
Matsue|35.47|133.05|JAP|M|1.0|3|0||0|
Yamaguchi|34.18|131.47|JAP|H|1.0|4|0||2|
Takamatsu|34.34|134.05|JAP|H|1.4|4|0||0|
Matsuyama|33.84|132.77|JAP|H|1.0|3|0||0|
Kochi|33.56|133.53|JAP|M|0.6|3|0||0|
Fukuoka|33.59|130.40|JAP|P|1.6|5|2|coal|4|
Nagasaki|32.75|129.88|JAP|H|1.0|5|2||4|
Kumamoto|32.80|130.71|JAP|H|1.2|4|0||2|
Oita|33.24|131.61|JAP|H|0.8|3|0||0|
Miyazaki|31.91|131.42|JAP|M|0.5|3|0||0|
Kagoshima|31.60|130.56|JAP|H|1.1|4|0||2|
Naha|26.21|127.68|JAP|H|0.45|2|0||2|
Hakodate|41.77|140.73|JAP|H|0.3|3|0||2|
Sapporo|43.06|141.35|JAP|F|0.6|3|0|coal|2|
Asahikawa|43.77|142.37|JAP|F|0.15|2|0||0|
Kushiro|42.98|144.38|JAP|F|0.1|2|0||0|
Etorofu|45.10|147.80|JAP|T|0.005|1|0||0|
# ---- Sakhalin ----
Alexandrovsk|50.90|142.16|RUS|F|0.02|1|0|oil:1928|1|
Korsakov|46.64|142.78|RUS|F|0.01|1|0||1|~JAP
# ---- Russian Far East ----
Vladivostok|43.12|131.89|RUS|H|0.15|3|1||6|
Iman|45.93|133.73|RUS|F|0.03|1|0||0|
Khabarovsk|48.48|135.08|RUS|F|0.06|2|0||4|
Nikolayevsk|53.15|140.73|RUS|F|0.02|1|0||1|
Blagoveshchensk|50.26|127.53|RUS|P|0.1|2|0||2|
Zeya|53.73|127.27|RUS|F|0.02|1|0|gold|0|
# ---- Siberia ----
Chita|52.03|113.50|RUS|H|0.3|2|0||3|
Nerchinsk|51.98|116.58|RUS|H|0.2|1|0|gold|1|
Verkhneudinsk|51.83|107.58|RUS|P|0.15|2|0||1|
Kyakhta|50.36|106.45|RUS|P|0.02|1|0||1|
Irkutsk|52.29|104.30|RUS|H|0.35|3|1||5|cap
Nizhneudinsk|54.90|99.03|RUS|F|0.1|1|0||0|
Krasnoyarsk|55.95|92.87|RUS|F|0.3|2|0||2|
Minusinsk|53.71|91.69|RUS|P|0.2|1|0||0|
Kuznetsk|53.76|87.11|RUS|H|0.2|1|0|coal|0|
Barnaul|53.35|83.78|RUS|P|0.6|2|0||1|
Novonikolayevsk|55.03|82.92|RUS|P|0.3|1|0||1|
Omsk|54.99|73.37|RUS|P|0.3|2|0||2|
Petropavlovsk|54.87|69.15|RUS|P|0.25|1|0||0|
Akmolinsk|51.17|71.45|RUS|P|0.25|1|0||0|
Karkaralinsk|49.41|75.48|RUS|D|0.15|1|0|coal:1931|0|
Semipalatinsk|50.41|80.25|RUS|D|0.35|1|0||1|
Ust-Kamenogorsk|49.95|82.62|RUS|H|0.2|1|0||0|
# ---- Turkestan ----
Tashkent|41.30|69.24|RUS|P|0.5|2|0||4|col
Chimkent|42.32|69.60|RUS|D|0.25|1|0||0|col
Turkestan|43.30|68.27|RUS|D|0.15|1|0||0|col
Aulie-Ata|42.90|71.37|RUS|D|0.25|1|0||0|col
Pishpek|42.87|74.59|RUS|H|0.2|1|0||0|col
Vernyi|43.24|76.95|RUS|H|0.35|1|0||2|col
Przhevalsk|42.49|78.39|RUS|M|0.15|1|0||0|col
Khodjent|40.28|69.62|RUS|P|0.25|1|0||0|col
Kokand|40.53|70.94|RUS|P|0.6|2|0||1|col
Andijan|40.78|72.34|RUS|P|0.7|2|0||1|col
Hissar|38.53|68.55|RUS|M|0.2|1|0||0|col
Pamir|37.49|71.55|RUS|M|0.03|1|0||0|col
# ---- Afghanistan ----
Kabul|34.53|69.17|AFG|M|0.3|1|0||3|cap
Jalalabad|34.43|70.45|AFG|M|0.1|1|0||0|
Ghazni|33.55|68.42|AFG|M|0.1|1|0||0|
Kunduz|36.73|68.86|AFG|P|0.1|1|0||0|
Faizabad|37.12|70.58|AFG|M|0.05|1|0||0|
# ---- India ----
Calcutta|22.57|88.36|GBR|P|8.0|4|4||15|cap,col
Dacca|23.81|90.41|GBR|P|12.0|2|0||2|col
Chittagong|22.36|91.78|GBR|H|4.0|2|0||2|col
Rajshahi|24.37|88.60|GBR|P|9.0|2|0||1|col
Darjeeling|27.04|88.26|GBR|M|0.3|2|0||1|col
Patna|25.59|85.14|GBR|P|12.0|2|0||3|col
Gaya|24.79|85.00|GBR|P|6.0|2|0||1|col
Ranchi|23.34|85.31|GBR|F|5.0|2|0|coal:1894|1|col
Cuttack|20.46|85.88|GBR|P|5.0|2|0|iron:1911|1|col
Shillong|25.58|91.89|GBR|H|2.0|2|0||1|col
Gauhati|26.14|91.74|GBR|P|2.0|2|0||1|col
Dibrugarh|27.47|94.91|GBR|F|1.0|2|0|oil:1901|1|col
Imphal|24.82|93.94|GBR|H|0.3|1|0||1|col
Kohima|25.67|94.11|GBR|M|0.1|1|0||1|col
Lucknow|26.85|80.95|GBR|P|12.0|2|0||4|col
Allahabad|25.44|81.85|GBR|P|10.0|2|0||2|col
Benares|25.32|82.97|GBR|P|8.0|2|0||2|col
Gorakhpur|26.76|83.37|GBR|P|7.0|2|0||0|col
Agra|27.18|78.01|GBR|P|8.0|2|0||2|col
Meerut|28.98|77.71|GBR|P|8.0|2|0||1|col
Bareilly|28.37|79.43|GBR|P|6.0|2|0||1|col
Delhi|28.61|77.21|GBR|P|3.0|3|1||6|col
Lahore|31.55|74.34|GBR|P|6.0|3|1||4|col
Multan|30.20|71.47|GBR|D|2.5|2|0||1|col
Rawalpindi|33.60|73.05|GBR|H|2.0|2|0||2|col
Peshawar|34.01|71.58|GBR|M|2.0|2|0||2|col
Srinagar|34.08|74.80|GBR|M|1.5|1|0||2|col
Gilgit|35.92|74.31|GBR|M|0.1|1|0||0|col
Leh|34.16|77.58|GBR|M|0.1|1|0||0|col
Sukkur|27.70|68.86|GBR|D|1.0|1|0||0|col
Hyderabad (Sind)|25.40|68.37|GBR|D|1.5|2|0||1|col
Bikaner|28.02|73.31|GBR|D|0.8|1|0||0|col
Jodhpur|26.24|73.02|GBR|D|3.0|1|0||1|col
Jaipur|26.91|75.79|GBR|D|4.0|2|0||2|col
Udaipur|24.58|73.71|GBR|H|2.0|1|0||1|col
Ahmedabad|23.02|72.57|GBR|P|3.0|3|1||3|col
Rajkot|22.30|70.80|GBR|P|2.5|2|0||1|col
Baroda|22.31|73.18|GBR|P|2.0|2|0||1|col
Bombay|19.08|72.88|GBR|P|4.0|4|3||10|col
Poona|18.52|73.86|GBR|H|3.0|2|0||2|col
Indore|22.72|75.86|GBR|H|3.0|2|0||1|col
Gwalior|26.22|78.18|GBR|H|2.5|1|0||1|col
Bhopal|23.26|77.41|GBR|H|1.5|1|0||1|col
Jabalpur|23.18|79.95|GBR|H|3.0|2|0||1|col
Nagpur|21.15|79.09|GBR|P|5.0|2|0||2|col
Raipur|21.25|81.63|GBR|P|3.0|1|0||0|col
Aurangabad|19.88|75.34|GBR|H|3.0|1|0||1|col
Hyderabad|17.39|78.49|GBR|P|8.0|2|0||4|col
Vizagapatam|17.69|83.22|GBR|H|6.0|2|0||1|col
Masulipatam|16.31|80.44|GBR|P|6.0|2|0||1|col
Bellary|15.14|76.92|GBR|D|3.0|1|0||0|col
Madras|13.08|80.27|GBR|P|10.0|3|2||8|col
Bangalore|12.97|77.59|GBR|H|5.0|2|0|gold|2|col
Mangalore|12.91|74.86|GBR|H|2.0|2|0||0|col
Calicut|11.26|75.78|GBR|H|4.0|2|0||1|col
Coimbatore|11.02|76.96|GBR|H|4.0|2|0||0|col
Madura|9.93|78.12|GBR|P|8.0|2|0||1|col
Trivandrum|8.52|76.94|GBR|H|3.0|2|0||1|col
Goa|15.50|73.83|POR|H|0.5|2|0||1|col
Colombo|6.93|79.86|GBR|H|2.5|3|0||3|col
Trincomalee|8.59|81.21|GBR|H|0.5|2|0||2|col
# ---- Himalaya ----
Kathmandu|27.72|85.32|NEP|M|3.0|1|0||3|cap
Pokhara|28.21|83.99|NEP|M|1.0|1|0||0|
Biratnagar|26.45|87.27|NEP|P|1.0|1|0||0|
Punakha|27.58|89.86|BHU|M|0.25|1|0||1|cap
# ---- Burma ----
Rangoon|16.84|96.17|GBR|P|1.5|3|1||6|col
Bassein|16.78|94.73|GBR|S|1.0|2|0||0|col
Prome|18.82|95.22|GBR|P|0.8|2|0||1|col
Toungoo|18.94|96.43|GBR|P|0.5|2|0||1|col
Magwe|20.15|94.93|GBR|D|0.6|2|0|oil|1|col
Mandalay|21.96|96.08|GBR|P|1.5|2|0||4|col
Monywa|22.11|95.13|GBR|D|0.8|1|0||0|col
Akyab|20.15|92.90|GBR|H|0.5|2|0||1|col
Falam|22.91|93.68|GBR|M|0.1|1|0||0|col
Taunggyi|20.78|97.04|GBR|M|0.5|1|0||1|col
Lashio|22.93|97.75|GBR|M|0.3|1|0||1|col
Bhamo|24.27|97.23|GBR|F|0.2|1|0||1|col
Myitkyina|25.38|97.40|GBR|F|0.1|1|0||1|col
Moulmein|16.49|97.63|GBR|H|0.6|2|0||1|col
Mergui|12.44|98.60|GBR|J|0.15|1|0||0|col
# ---- Siam ----
Bangkok|13.76|100.50|SIA|P|1.5|2|0||8|cap
Chiang Mai|18.79|98.98|SIA|M|0.6|1|0||2|
Phitsanulok|16.82|100.26|SIA|P|0.6|1|0||1|
Korat|14.97|102.10|SIA|P|1.2|1|0||2|
Udon|17.41|102.79|SIA|P|0.8|1|0||0|
Ubon|15.24|104.85|SIA|P|0.8|1|0||1|
Chanthaburi|12.61|102.10|SIA|J|0.2|1|0||0|
Battambang|13.10|103.20|SIA|P|0.3|1|0||1|~FRA
Nakhon Si Thammarat|8.43|99.96|SIA|J|0.6|1|0||1|
Pattani|6.87|101.25|SIA|J|0.3|1|0||0|
Alor Setar|6.12|100.37|SIA|J|0.2|1|0||0|~GBR
Kota Bharu|6.13|102.24|SIA|J|0.2|1|0||0|~GBR
Kuala Terengganu|5.33|103.14|SIA|J|0.1|1|0||0|~GBR
# ---- Indochina ----
Hanoi|21.03|105.85|FRA|P|1.5|3|0||8|cap,col
Haiphong|20.84|106.69|FRA|P|0.6|3|1|coal|4|col
Lang Son|21.85|106.76|FRA|M|0.2|1|0||2|col
Cao Bang|22.67|106.26|FRA|M|0.1|1|0||0|col
Lao Cai|22.48|103.97|FRA|M|0.1|1|0||1|col
Dien Bien Phu|21.39|103.02|FRA|M|0.03|1|0||1|col
Thanh Hoa|19.81|105.78|FRA|P|1.0|2|0||1|col
Vinh|18.68|105.68|FRA|P|1.0|2|0||1|col
Hue|16.46|107.59|FRA|H|0.8|2|0||4|col
Tourane|16.05|108.20|FRA|H|0.4|2|0||1|col
Qui Nhon|13.78|109.22|FRA|H|0.8|2|0||0|col
Nha Trang|12.24|109.19|FRA|H|0.3|1|0||0|col
Pleiku|13.98|108.00|FRA|J|0.05|1|0||0|col
Saigon|10.82|106.63|FRA|P|1.0|4|1||6|col
Can Tho|10.03|105.79|FRA|S|1.5|2|0||1|col
Phnom Penh|11.56|104.93|FRA|P|0.8|2|0||3|col
Kampot|10.61|104.18|FRA|J|0.2|1|0||0|col
Vientiane|17.97|102.63|FRA|J|0.15|1|0||1|col
Luang Prabang|19.89|102.13|FRA|M|0.1|1|0||1|col
Savannakhet|16.55|104.75|FRA|J|0.1|1|0||0|col
Pakse|15.12|105.80|FRA|J|0.1|1|0||0|col
# ---- Malaya ----
Singapore|1.29|103.85|GBR|P|0.23|5|1||8|col
Johore|1.75|103.50|GBR|J|0.2|2|0||1|col
Malacca|2.19|102.25|GBR|P|0.1|3|0||1|col
Kuala Lumpur|3.14|101.69|GBR|J|0.3|3|0||3|col
Ipoh|4.60|101.08|GBR|J|0.35|2|0||1|col
Penang|5.41|100.33|GBR|P|0.25|4|0||2|col
Kuantan|3.81|103.33|GBR|J|0.1|1|0||0|col
# ---- Borneo ----
Kuching|1.55|110.36|GBR|J|0.3|2|0||2|col
Sibu|2.29|111.83|GBR|J|0.1|1|0||0|col
Miri|4.39|113.99|GBR|J|0.01|1|0|oil:1910|0|col
Brunei|4.89|114.94|GBR|J|0.03|1|0|oil:1929|1|col
Jesselton|5.98|116.07|GBR|J|0.05|1|0||0|col
Sandakan|5.84|118.12|GBR|J|0.1|1|0||1|col
Pontianak|-0.03|109.33|HOL|J|0.3|1|0||1|col
Sampit|-2.53|112.95|HOL|J|0.1|1|0||0|col
Banjarmasin|-3.32|114.59|HOL|J|0.5|2|0||1|col
Balikpapan|-1.27|116.83|HOL|J|0.05|1|0|oil:1897|2|col
Samarinda|-0.50|117.15|HOL|J|0.1|1|0||0|col
Tarakan|3.30|117.63|HOL|J|0.01|1|0|oil:1906|1|col
# ---- East Indies ----
Batavia|-6.21|106.85|HOL|P|2.5|3|1||8|cap,col
Bandung|-6.92|107.62|HOL|M|3.0|2|0||1|col
Cirebon|-6.71|108.56|HOL|P|2.5|2|0||0|col
Semarang|-6.97|110.42|HOL|P|4.0|2|0||2|col
Jogjakarta|-7.80|110.36|HOL|P|2.5|2|0||1|col
Madiun|-7.63|111.52|HOL|P|2.5|2|0||0|col
Kediri|-7.82|112.01|HOL|P|2.0|2|0||0|col
Surabaya|-7.25|112.75|HOL|P|4.0|3|1||4|col
Malang|-7.98|112.63|HOL|M|2.0|2|0||0|col
Banyuwangi|-8.22|114.37|HOL|H|1.5|2|0||0|col
Kutaraja|5.55|95.32|HOL|J|0.4|1|0||1|col
Medan|3.59|98.67|HOL|J|0.4|2|0|oil:1892|2|col
Sibolga|1.74|98.78|HOL|M|0.3|1|0||0|col
Padang|-0.95|100.35|HOL|M|0.8|2|0|coal:1892|1|col
Pekanbaru|0.51|101.45|HOL|J|0.1|1|0||0|col
Jambi|-1.61|103.61|HOL|J|0.2|1|0||0|col
Palembang|-2.99|104.76|HOL|J|0.8|2|0|oil:1900|2|col
Bengkulu|-3.80|102.27|HOL|J|0.2|1|0||0|col
Lampung|-5.43|105.26|HOL|J|0.2|1|0||0|col
Bangka|-2.07|106.06|HOL|J|0.1|1|0||0|col
Denpasar|-8.65|115.22|HOL|H|0.6|1|0||1|col
Mataram|-8.58|116.12|HOL|H|0.5|1|0||0|col
Bima|-8.46|118.73|HOL|H|0.2|1|0||0|col
Ende|-8.84|121.66|HOL|M|0.2|1|0||0|col
Kupang|-10.17|123.61|HOL|H|0.1|1|0||0|col
Dili|-8.56|125.58|POR|M|0.3|1|0||1|col
Makassar|-5.15|119.43|HOL|H|0.5|2|0||2|col
Palu|-0.90|119.87|HOL|M|0.1|1|0||0|col
Kendari|-3.99|122.51|HOL|J|0.05|1|0||0|col
Manado|1.47|124.84|HOL|H|0.3|2|0||1|col
Ternate|0.79|127.38|HOL|H|0.05|1|0||0|col
Ambon|-3.70|128.18|HOL|H|0.1|2|0||1|col
Manokwari|-0.86|134.08|HOL|J|0.05|1|0||0|col
Hollandia|-2.53|140.72|HOL|J|0.01|1|0||0|col
Merauke|-8.47|140.33|HOL|S|0.01|1|0||0|col
# ---- New Guinea and the Pacific ----
Madang|-5.22|145.79|GER|J|0.05|1|0||1|col
Lae|-6.73|147.00|GER|J|0.03|1|0||0|col
Port Moresby|-9.44|147.18|GBR|J|0.05|1|0||1|col
Daru|-9.08|143.21|GBR|S|0.01|1|0||0|col
Thursday Island|-10.58|142.22|GBR|P|0.002|1|0||0|col
Koror|7.34|134.48|GER|H|0.005|1|0||0|col
Saipan|15.18|145.75|GER|H|0.002|1|0||0|col
Guam|13.44|144.79|USA|H|0.01|2|0||1|col
# ---- Philippines ----
Manila|14.60|120.98|USA|P|1.2|3|1||8|cap,col,+PHI
Batangas|13.76|121.06|USA|H|0.5|2|0||1|col,+PHI
Tarlac|15.48|120.59|PHI|P|0.5|2|0||2|cap
Palanan|17.06|122.43|PHI|J|0.05|1|0||0|
Vigan|17.57|120.39|USA|H|0.6|2|0||1|col,+PHI
Baguio|16.41|120.60|USA|M|0.2|1|0|gold|1|col,+PHI
Tuguegarao|17.61|121.73|USA|P|0.3|1|0||0|col,+PHI
Naga|13.62|123.19|USA|H|0.7|2|0||1|col,+PHI
Calapan|13.41|121.18|USA|J|0.1|1|0||0|col,+PHI
Puerto Princesa|9.74|118.73|USA|J|0.03|1|0||0|col,+PHI
Iloilo|10.72|122.56|USA|P|1.0|2|0||1|col,+PHI
Bacolod|10.68|122.95|USA|H|0.5|2|0||0|col,+PHI
Cebu|10.32|123.89|USA|H|0.8|2|0||2|col,+PHI
Tacloban|11.24|125.00|USA|H|0.6|2|0||0|col,+PHI
Cagayan de Oro|8.48|124.65|USA|J|0.1|1|0||0|col,+PHI
Zamboanga|6.92|122.08|USA|J|0.2|1|0||1|col,+PHI
Cotabato|7.22|124.25|USA|J|0.2|1|0||0|col,+PHI
Davao|7.07|125.61|USA|J|0.1|1|0||0|col,+PHI
Jolo|6.05|121.00|USA|J|0.1|1|0||0|col,+PHI
";
    }
}
