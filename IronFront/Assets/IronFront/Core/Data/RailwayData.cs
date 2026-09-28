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
            new Line("St Petersburg–Moscow", 0, "St. Petersburg", "Novgorod", "Tver", "Moscow") { Double = true },
            new Line("Trans-Siberian (western section)", 0, "Moscow", "Ryazan", "Penza", "Samara", "Ufa", "Ekaterinburg", "Tyumen", "Omsk", "Barnaul", "Tomsk", "Krasnoyarsk", "Irkutsk", "Chita"),
            new Line("Ussuri Railway", 0, "Vladivostok", "Khabarovsk"),
            new Line("Moscow–Kiev–Odessa", 0, "Moscow", "Orel", "Kursk", "Kiev", "Vinnitsa", "Odessa"),
            new Line("Moscow–Rostov–Baku", 0, "Moscow", "Tula", "Orel", "Kharkov", "Yuzovka", "Rostov", "Ekaterinodar", "Stavropol", "Grozny", "Dagestan", "Baku", "Elisavetpol", "Tiflis", "Kutais"),
            new Line("Warsaw–Moscow", 0, "Warsaw", "Brest-Litovsk", "Minsk", "Smolensk", "Moscow"),
            new Line("Moscow–Kazan", 0, "Moscow", "Nizhny Novgorod", "Kazan"),
            new Line("Trans-Caspian Railway", 0, "Krasnovodsk", "Ashkhabad", "Merv", "Bukhara", "Samarkand", "Tashkent", "Kokand"),
            new Line("Canadian Pacific", 0, "Halifax", "New Brunswick", "Quebec", "Montreal", "Ottawa", "Sudbury", "Rupert's Land", "Winnipeg", "Regina", "Calgary", "Vancouver"),
            new Line("Union & Central Pacific", 0, "Chicago", "Des Moines", "Omaha", "Wyoming", "Utah", "Nevada", "San Francisco"),
            new Line("Northern Pacific", 0, "Minneapolis", "North Dakota", "Montana", "Spokane", "Seattle"),
            new Line("Santa Fe", 0, "Kansas City", "New Mexico", "Arizona", "Los Angeles"),
            new Line("Southern Pacific", 0, "New Orleans", "Houston", "San Antonio", "West Texas", "Arizona", "Los Angeles", "Fresno", "San Francisco"),
            new Line("Mexican Central", 0, "Mexico City", "San Luis Potosí", "Durango", "Chihuahua", "West Texas"),
            new Line("Mexican National", 0, "Mexico City", "Monterrey", "San Antonio"),
            new Line("Mexico–Veracruz", 0, "Mexico City", "Veracruz"),
            new Line("Cape Government Railways", 0, "Cape Town", "Kimberley", "Mafeking", "Bechuanaland", "Matabeleland"),
            new Line("Port Elizabeth–Pretoria", 0, "Port Elizabeth", "Bloemfontein", "Kroonstad", "Pretoria"),
            new Line("Natal–Transvaal", 0, "Natal", "Pretoria", "Lydenburg", "Lourenço Marques"),
            new Line("Egyptian State Railways", 0, "Alexandria", "Cairo", "Asyut", "Aswan"),
            new Line("Sudan Military Railway", 0, "Dongola", "Khartoum"),
            new Line("Uganda Railway", 1901, "Mombasa", "Nairobi", "Nyanza"),
            new Line("Great Indian Peninsula", 0, "Bombay", "Poona", "Hyderabad", "Madras", "Bangalore", "Malabar"),
            new Line("Bombay–Delhi–Peshawar", 0, "Bombay", "Ahmedabad", "Jaipur", "Delhi", "Ludhiana", "Lahore", "Peshawar"),
            new Line("East Indian Railway", 0, "Calcutta", "Patna", "Benares", "Lucknow", "Agra", "Delhi"),
            new Line("Karachi–Lahore", 0, "Karachi", "Multan", "Lahore"),
            new Line("Bengal–Nagpur", 0, "Calcutta", "Chota Nagpur", "Nagpur", "Bombay"),
            new Line("Burma Railways", 0, "Rangoon", "Mandalay"),
            new Line("Ceylon Railway", 0, "Ceylon"),
            new Line("Anatolian Railway", 0, "Constantinople", "Brusa", "Angora"),
            new Line("Anatolian Railway (Konya branch)", 0, "Brusa", "Konya"),
            new Line("Beirut–Damascus", 0, "Beirut", "Damascus"),
            new Line("Salonika–Constantinople", 0, "Salonika", "Kavala", "Adrianople", "Constantinople"),
            new Line("Peking–Tientsin", 0, "Peking", "Tientsin"),
            new Line("Tokaido & Sanyo Lines", 0, "Tokyo", "Nagoya", "Osaka", "Hiroshima", "Fukuoka", "Kagoshima"),
            new Line("Tohoku Main Line", 0, "Tokyo", "Sendai", "Aomori"),
            new Line("Australian coastal lines", 0, "Brisbane", "Sydney", "Melbourne", "Adelaide"),
            new Line("Eastern Goldfields Railway", 0, "Perth", "Kalgoorlie"),
            new Line("Argentine pampas lines", 0, "Buenos Aires", "Rosario", "Córdoba", "Tucumán"),
            new Line("Buenos Aires Great Southern", 0, "Buenos Aires", "Bahía Blanca"),
            new Line("Buenos Aires Pacific", 0, "Buenos Aires", "La Pampa", "Mendoza"),
            new Line("Chilean Longitudinal (central)", 0, "Santiago", "Concepción", "Araucanía"),
            new Line("Central Railway of Peru", 0, "Lima", "Huancayo"),
            new Line("Brazilian Central", 0, "Rio de Janeiro", "São Paulo", "Minas Gerais"),
            new Line("Algerian Railways", 0, "Oran", "Algiers", "Constantine", "Tunis"),
            new Line("Java State Railways", 0, "Batavia", "Semarang", "Surabaya"),

            // ---- built during the game
            new Line("Chinese Eastern Railway", 1903, "Chita", "Hulunbuir", "Tsitsihar", "Harbin", "Mudanjiang", "Vladivostok"),
            new Line("South Manchuria Railway", 1903, "Harbin", "Kirin", "Mukden", "Port Arthur"),
            new Line("Tsingtao–Tsinan", 1904, "Tsingtao", "Tsinan"),
            new Line("Seoul–Busan", 1905, "Busan", "Seoul", "Pyongyang"),
            new Line("Peking–Hankow", 1906, "Peking", "Kaifeng", "Wuchang"),
            new Line("Orenburg–Tashkent", 1906, "Orenburg", "Aktyubinsk", "Perovsk", "Tashkent"),
            new Line("Hejaz Railway", 1908, "Damascus", "Amman", "Tabuk", "Medina"),
            new Line("Shanghai–Nanking", 1908, "Shanghai", "Nanking"),
            new Line("Tientsin–Pukow", 1912, "Tientsin", "Tsinan", "Nanking"),
            new Line("Amur Railway", 1916, "Chita", "Blagoveshchensk", "Khabarovsk"),
            new Line("Trans-Australian Railway", 1917, "Kalgoorlie", "Nullarbor", "Adelaide"),
            new Line("Baghdad Railway (Taurus section)", 1918, "Konya", "Adana", "Aleppo"),
            new Line("Lagos–Kano", 1912, "Lagos", "Ilorin", "Kano"),
            new Line("Benguela Railway", 1929, "Benguela", "Huambo", "Moxico", "Katanga"),
            new Line("Turkestan–Siberia Railway", 1930, "Tashkent", "Verny", "Semipalatinsk", "Barnaul"),
            new Line("Canton–Hankow", 1936, "Canton", "Changsha", "Wuchang"),
            new Line("Baghdad Railway (completion)", 1940, "Aleppo", "Deir ez-Zor", "Mosul", "Baghdad", "Basra"),
        };
    }
}
