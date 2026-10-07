using System.Collections.Generic;

namespace IronFront.Core.Data
{
    /// <summary>
    /// Historical trunk railways. Waypoints are province names; consecutive waypoints are joined by the
    /// shortest overland route. Lines with a year are completed during the game.
    /// </summary>
    public static class RailwayData
    {
        public sealed class Line
        {
            public string Name;
            public int Year, Month = 6; // 0 = already open in 1900
            public string[] Via;
            public bool Double;
            public Line(string name, int year, params string[] via) { Name = name; Year = year; Via = via; }
        }

        public static readonly List<Line> Lines = new List<Line>
        {
            // ---- open in 1900
            new Line("Imperial Northern Railway", 0, "Peking", "Tientsin", "Kaiping", "Shanhaikwan"),
            new Line("Trans-Siberian Railway", 0, "Petropavlovsk", "Omsk", "Novonikolayevsk", "Krasnoyarsk", "Nizhneudinsk", "Irkutsk"),
            new Line("Transbaikal Railway", 0, "Verkhneudinsk", "Chita", "Nerchinsk"),
            new Line("Ussuri Railway", 0, "Vladivostok", "Iman", "Khabarovsk"),
            new Line("Central Asian Railway", 0, "Tashkent", "Khodjent", "Kokand", "Andijan"),
            new Line("Tokaido and Sanyo Lines", 0, "Tokyo", "Shizuoka", "Nagoya", "Kyoto", "Osaka", "Himeji", "Okayama", "Hiroshima", "Yamaguchi"),
            new Line("Tohoku Main Line", 0, "Tokyo", "Fukushima", "Sendai", "Morioka", "Aomori"),
            new Line("Hokuriku Line", 0, "Nagoya", "Kanazawa"),
            new Line("Kyushu Railway", 0, "Fukuoka", "Kumamoto"),
            new Line("Nagasaki Line", 0, "Fukuoka", "Nagasaki"),
            new Line("Hokkaido Railways", 0, "Hakodate", "Sapporo", "Asahikawa"),
            new Line("Taiwan Railway", 0, "Taihoku", "Shinchiku"),
            new Line("East Indian Railway", 0, "Calcutta", "Gaya", "Benares", "Allahabad", "Agra", "Delhi"),
            new Line("North-Western Railway", 0, "Delhi", "Lahore", "Rawalpindi", "Peshawar"),
            new Line("Indus Valley Railway", 0, "Lahore", "Multan", "Sukkur", "Hyderabad (Sind)"),
            new Line("Great Indian Peninsula Railway", 0, "Bombay", "Jabalpur", "Allahabad"),
            new Line("Bombay–Madras Line", 0, "Bombay", "Poona", "Hyderabad", "Madras"),
            new Line("Bengal Nagpur Railway", 0, "Bombay", "Nagpur", "Raipur", "Calcutta"),
            new Line("Rajputana–Malwa Railway", 0, "Delhi", "Jaipur", "Ahmedabad", "Baroda", "Bombay"),
            new Line("Eastern Bengal Railway", 0, "Calcutta", "Rajshahi", "Darjeeling"),
            new Line("Madras Railway", 0, "Madras", "Bangalore", "Calicut"),
            new Line("South Indian Railway", 0, "Madras", "Madura"),
            new Line("Burma Railways", 0, "Rangoon", "Toungoo", "Mandalay", "Myitkyina"),
            new Line("Rangoon–Prome Line", 0, "Rangoon", "Prome"),
            new Line("Federated Malay States Railways", 0, "Penang", "Ipoh", "Kuala Lumpur"),
            new Line("Java State Railways", 0, "Batavia", "Bandung", "Jogjakarta", "Madiun", "Surabaya", "Malang"),
            new Line("Manila Railroad", 0, "Manila", "Tarlac"),
            // ---- built during the game
            new Line("Transbaikal Railway (Lake Baikal)", 1904, "Irkutsk", "Verkhneudinsk"),
            new Line("Chinese Eastern Railway", 1903, "Chita", "Hailar", "Tsitsihar", "Harbin", "Ninguta", "Vladivostok"),
            new Line("South Manchuria Railway", 1903, "Harbin", "Shuangcheng", "Changchun", "Changtu", "Mukden", "Liaoyang", "Newchwang", "Port Arthur"),
            new Line("Bangkok–Korat Railway", 1901, "Bangkok", "Korat"),
            new Line("Haiphong–Lang Son Railway", 1902, "Haiphong", "Hanoi", "Lang Son"),
            new Line("Burma Railways (Lashio branch)", 1903, "Mandalay", "Lashio"),
            new Line("Assam Bengal Railway", 1903, "Chittagong", "Gauhati", "Dibrugarh"),
            new Line("Kiaochow–Tsinan Railway", 1904, "Tsingtao", "Kiaochow", "Tsingchow", "Tsinan"),
            new Line("Peking–Hankow Railway", 1905, "Peking", "Paoting", "Chengting", "Shunteh", "Kwangping", "Anyang", "Weihwei", "Chengchow", "Hsuchang", "Junning", "Sinyang", "Wuchang"),
            new Line("Seoul–Fusan Railway", 1905, "Seoul", "Kongju", "Taegu", "Fusan"),
            new Line("Seoul–Uiju Railway", 1906, "Seoul", "Haeju", "Pyongyang", "Uiju"),
            new Line("Tashkent Railway", 1906, "Turkestan", "Tashkent"),
            new Line("Chengting–Taiyuan Railway", 1907, "Chengting", "Pingting", "Taiyuan"),
            new Line("Peking–Mukden Railway", 1907, "Shanhaikwan", "Kinchow", "Mukden"),
            new Line("Rangoon–Moulmein Line", 1907, "Rangoon", "Moulmein"),
            new Line("Shanghai–Nanking Railway", 1908, "Shanghai", "Soochow", "Changchow", "Chinkiang", "Nanking"),
            new Line("Taiwan West Line", 1908, "Shinchiku", "Taichu", "Tainan", "Takao"),
            new Line("Peking–Kalgan Railway", 1909, "Peking", "Kalgan"),
            new Line("Shanghai–Hangchow Railway", 1909, "Shanghai", "Kiahing", "Hangchow"),
            new Line("Kaifeng–Loyang Railway", 1909, "Kaifeng", "Chengchow", "Loyang"),
            new Line("Kyushu Main Line", 1909, "Kumamoto", "Kagoshima"),
            new Line("Johore Railway", 1909, "Kuala Lumpur", "Malacca", "Johore", "Singapore"),
            new Line("Yunnan Railway", 1910, "Haiphong", "Hanoi", "Lao Cai", "Mengtsz", "Kunming"),
            new Line("Kowloon–Canton Railway", 1911, "Hong Kong", "Canton"),
            new Line("Antung–Mukden Railway", 1911, "Antung", "Mukden"),
            new Line("Yalu Bridge", 1911, "Uiju", "Antung"),
            new Line("Tientsin–Pukow Railway", 1912, "Tientsin", "Hokien", "Tsinan", "Taian", "Yenchow", "Hsuchow", "Fengyang", "Chuhsien", "Nanking"),
            new Line("Kirin–Changchun Railway", 1912, "Changchun", "Kirin"),
            new Line("Shin'etsu Line", 1904, "Tokyo", "Maebashi", "Nagano", "Niigata"),
            new Line("Honam Line", 1914, "Kongju", "Chonju", "Kwangju"),
            new Line("Seoul–Wonsan Railway", 1914, "Seoul", "Hamhung"),
            new Line("Longhai Railway (east)", 1915, "Hsuchow", "Kweiteh", "Kaifeng"),
            new Line("Altai Railway", 1915, "Novonikolayevsk", "Barnaul"),
            new Line("Kiukiang–Nanchang Railway", 1916, "Kiukiang", "Nanchang"),
            new Line("Amur Railway", 1916, "Nerchinsk", "Blagoveshchensk", "Khabarovsk"),
            new Line("Southern Siamese Line", 1918, "Bangkok", "Nakhon Si Thammarat", "Alor Setar", "Penang"),
            new Line("Northern Siamese Line", 1921, "Bangkok", "Phitsanulok", "Chiang Mai"),
            new Line("Peking–Suiyuan Railway", 1923, "Kalgan", "Tatung", "Kweihwa", "Paotow"),
            new Line("Longhai Railway (to the sea)", 1925, "Haichow", "Hsuchow"),
            new Line("Taonan–Tsitsihar Railway", 1926, "Changtu", "Taonan", "Tsitsihar"),
            new Line("Hamgyong Line", 1928, "Hamhung", "Chongjin"),
            new Line("Shenyang–Hailung Railway", 1929, "Mukden", "Hailung", "Kirin"),
            new Line("Turkestan–Siberia Railway", 1930, "Chimkent", "Aulie-Ata", "Vernyi", "Semipalatinsk", "Barnaul"),
            new Line("Korat–Ubon Line", 1930, "Korat", "Ubon"),
            new Line("Longhai Railway (Tungkwan)", 1931, "Loyang", "Shanchow", "Tungkwan"),
            new Line("Kirin–Tumen Railway", 1933, "Kirin", "Yenki"),
            new Line("Longhai Railway (Sian)", 1934, "Tungkwan", "Weinan", "Sian"),
            new Line("Nanking–Wuhu Railway", 1935, "Nanking", "Wuhu"),
            new Line("Canton–Hankow Railway", 1936, "Wuchang", "Yochow", "Changsha", "Hengchow", "Chenchow", "Shiuchow", "Canton"),
            new Line("Huainan Railway", 1936, "Wuhu", "Hofei"),
            new Line("Longhai Railway (Paoki)", 1936, "Sian", "Fengsiang"),
            new Line("Trans-Indochinese Railway", 1936, "Hanoi", "Thanh Hoa", "Vinh", "Hue", "Tourane", "Qui Nhon", "Nha Trang", "Saigon"),
            new Line("Chekiang–Kiangsi Railway", 1937, "Hangchow", "Kinhwa", "Chuchow", "Kwangsin", "Nanchang", "Yichun", "Changsha"),
            new Line("Hangchow–Ningpo Railway", 1937, "Hangchow", "Shaohing", "Ningpo"),
            new Line("Tatung–Puchow Railway", 1937, "Tatung", "Taiyuan", "Pingyang", "Puchow"),
            new Line("Hunan–Kwangsi Railway", 1939, "Hengchow", "Kweilin", "Liuchow"),
            new Line("Longhai Railway (Tienshui)", 1945, "Fengsiang", "Tsinchow"),
            new Line("Trans-Mongolian Railway", 1949, "Verkhneudinsk", "Kyakhta", "Urga"),
        };
    }
}
