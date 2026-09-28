// Province seeds for January 1900.
// name | lat | lon | owner | terrain | pop (millions) | development 1-10 | factories | resource[:year] | victory points | flags
// terrain: P plains, F forest, H hills, M mountains, D desert, J jungle, S marsh, T tundra
// flags: cap = capital, col = colony, +TAG = extra core, ~TAG = claim

const RAW = `
# ---- British Isles ----
London|51.51|-0.13|GBR|P|7.5|10|8||30|cap
Southampton|50.90|-1.40|GBR|P|2.2|8|3||4|
Bristol|51.45|-2.59|GBR|H|2.3|7|3||4|
Exeter|50.72|-3.53|GBR|H|1.0|6|1||2|
Norwich|52.63|1.30|GBR|P|1.2|7|1||2|
Birmingham|52.48|-1.90|GBR|P|4.0|9|8|coal|8|
Manchester|53.48|-2.24|GBR|P|5.0|9|9|coal|8|
Leeds|53.80|-1.55|GBR|H|3.5|9|7|coal|6|
Newcastle|54.97|-1.61|GBR|H|1.5|8|6|coal|4|
Carlisle|54.89|-2.93|GBR|M|0.6|6|2|iron|1|
Cardiff|51.48|-3.18|GBR|M|2.0|7|5|coal|3|
Glasgow|55.86|-4.25|GBR|H|2.5|8|7|coal|6|
Edinburgh|55.95|-3.19|GBR|H|1.2|8|3||5|
Inverness|57.48|-4.22|GBR|M|0.5|4|0||1|
Belfast|54.60|-5.93|GBR|H|1.6|7|4||4|+IRE
Dublin|53.35|-6.26|GBR|P|1.2|6|2||6|+IRE
Cork|51.90|-8.47|GBR|H|1.1|4|1||3|+IRE
Galway|53.27|-9.05|GBR|H|0.65|3|0||1|+IRE
# ---- France & Low Countries ----
Paris|48.86|2.35|FRA|P|5.0|10|7||30|cap
Lille|50.63|3.06|FRA|P|2.5|8|7|coal|6|
Rouen|49.44|1.10|FRA|P|2.2|7|3||4|
Rennes|48.11|-1.68|FRA|H|3.0|5|1||3|
Nantes|47.22|-1.55|FRA|P|2.0|6|2||3|
Orléans|47.90|1.90|FRA|P|1.8|6|1||2|
Reims|49.26|4.03|FRA|P|1.5|6|2||3|
Nancy|48.69|6.18|FRA|H|1.3|7|4|iron|4|
Dijon|47.32|5.04|FRA|P|1.6|6|2||3|
Lyon|45.76|4.84|FRA|H|2.6|8|5||6|
Grenoble|45.19|5.72|FRA|M|1.2|5|1||2|
Marseille|43.30|5.37|FRA|H|2.2|7|3||6|
Montpellier|43.61|3.88|FRA|H|1.6|5|1||2|
Toulouse|43.60|1.44|FRA|P|1.8|5|1||3|
Bordeaux|44.84|-0.58|FRA|P|2.0|6|2||4|
Limoges|45.83|1.26|FRA|H|1.4|4|1||2|
Clermont|45.78|3.09|FRA|M|1.5|5|2|coal|2|
Corsica|42.10|9.00|FRA|M|0.3|3|0||1|
Strasbourg|48.58|7.75|GER|P|1.2|8|4||6|+FRA
Metz|49.12|6.18|GER|H|0.6|7|4|iron|4|+FRA
Brussels|50.85|4.35|BEL|P|2.5|9|5||10|cap
Antwerp|51.22|4.40|BEL|P|1.8|8|4||5|
Liège|50.63|5.57|BEL|H|2.4|8|7|coal|5|
Amsterdam|52.37|4.90|HOL|P|2.2|9|3||10|cap
Rotterdam|51.92|4.48|HOL|P|1.8|9|3||6|
Groningen|53.22|6.57|HOL|P|1.1|7|1||2|
Bern|46.95|7.45|SWI|M|1.6|8|3||8|cap
Zurich|47.37|8.54|SWI|H|1.7|9|4||5|
# ---- Germany ----
Berlin|52.52|13.40|GER|P|4.2|10|8||30|cap
Hamburg|53.55|9.99|GER|P|1.6|9|4||8|
Kiel|54.32|10.14|GER|P|1.4|7|2||3|
Bremen|53.08|8.80|GER|P|1.0|8|2||3|
Hanover|52.37|9.73|GER|P|2.6|8|4||5|
Essen|51.46|7.01|GER|P|4.5|9|10|coal|8|
Cologne|50.94|6.96|GER|H|4.0|9|6||6|
Frankfurt|50.11|8.68|GER|H|2.6|9|4||5|
Stuttgart|48.78|9.18|GER|H|2.2|8|4||5|
Karlsruhe|49.01|8.40|GER|H|1.9|8|3||3|
Munich|48.14|11.58|GER|M|2.5|8|3||8|
Nuremberg|49.45|11.08|GER|H|2.3|8|4||4|
Dresden|51.05|13.74|GER|H|2.3|9|7||6|
Leipzig|51.34|12.37|GER|P|1.9|9|6||4|
Magdeburg|52.12|11.63|GER|P|2.8|8|4||3|
Erfurt|50.98|11.03|GER|H|1.7|8|3||2|
Rostock|54.09|12.10|GER|P|0.8|6|1||2|
Stettin|53.43|14.55|GER|P|1.6|7|2||4|
Danzig|54.35|18.65|GER|P|1.6|6|2||5|+POL
Posen|52.41|16.93|GER|P|1.9|6|1||4|+POL
Breslau|51.11|17.03|GER|P|2.5|7|4||6|
Kattowitz|50.26|19.02|GER|H|1.9|7|7|coal|5|+POL
Allenstein|53.78|20.49|GER|F|0.6|5|0||1|
Königsberg|54.71|20.51|GER|P|1.2|6|2||5|
Hadersleben|55.25|9.49|GER|P|0.15|6|0||1|+DEN
# ---- Scandinavia ----
Copenhagen|55.68|12.57|DEN|P|1.2|8|3||8|cap
Jutland|56.16|9.60|DEN|P|1.3|7|1||3|
Iceland|64.15|-21.94|DEN|T|0.08|3|0||1|col
Greenland|64.18|-51.72|DEN|T|0.01|1|0||0|col
Stockholm|59.33|18.07|SWE|P|1.3|8|3||10|cap
Gothenburg|57.71|11.97|SWE|P|1.1|7|2||4|
Malmö|55.60|13.00|SWE|P|0.9|7|1||2|
Falun|60.60|15.63|SWE|F|0.8|6|2|iron|2|
Sundsvall|62.39|17.31|SWE|F|0.8|4|1||1|
Kiruna|67.86|20.23|SWE|T|0.2|3|0|iron|1|
Christiania|59.91|10.75|SWE|H|0.8|6|1||6|+NOR
Bergen|60.39|5.60|SWE|M|0.5|5|1||3|+NOR
Trondheim|63.43|10.39|SWE|M|0.4|4|0||2|+NOR
Tromsø|69.30|19.50|SWE|T|0.35|3|0||1|+NOR
Helsinki|60.17|24.94|RUS|F|0.8|6|1||5|+FIN
Tampere|61.50|23.76|RUS|F|0.9|5|1||2|+FIN
Kuopio|62.89|27.68|RUS|F|0.6|3|0||1|+FIN
Oulu|65.01|25.47|RUS|F|0.4|3|0||1|+FIN
Lapland|67.80|26.50|RUS|T|0.05|2|0||0|+FIN
# ---- Austria-Hungary ----
Vienna|48.21|16.37|AUH|P|3.1|9|6||25|cap,+AUS
Linz|48.31|14.29|AUH|H|0.8|7|2||2|+AUS
Innsbruck|47.27|11.39|AUH|M|0.9|6|1||2|+AUS
Graz|47.07|15.44|AUH|M|1.4|7|3|iron|3|+AUS
Trento|46.07|11.12|AUH|M|0.4|6|1||2|+ITA
Trieste|45.65|13.78|AUH|H|0.75|7|3||4|+ITA
Laibach|46.06|14.51|AUH|M|0.5|6|1||2|+YUG
Prague|50.08|14.44|AUH|H|3.2|9|7|coal|10|+CZE
Pilsen|49.74|13.38|AUH|H|1.4|8|5||3|+CZE
Reichenberg|50.77|15.06|AUH|M|1.6|8|5||3|+CZE,~GER
Brünn|49.20|16.61|AUH|H|2.4|8|5||4|+CZE
Ostrau|49.84|18.29|AUH|H|0.7|7|5|coal|2|+CZE
Krakau|50.06|19.94|AUH|H|2.8|5|2||5|+POL
Lemberg|49.84|24.03|AUH|H|4.0|4|1|oil|5|+POL
Czernowitz|48.29|25.94|AUH|H|0.7|4|0||2|+ROM
Ungvár|48.62|22.30|AUH|M|0.6|3|0||1|+CZE
Pressburg|48.15|17.11|AUH|H|0.9|6|2||3|+CZE
Neusohl|48.74|19.15|AUH|M|0.9|5|1|iron|1|+CZE
Kaschau|48.72|21.26|AUH|M|1.6|5|1||2|+CZE
Budapest|47.50|19.04|AUH|P|2.4|8|5||15|+HUN
Győr|47.69|17.63|AUH|P|1.2|6|2||2|+HUN
Pécs|46.07|18.23|AUH|H|1.8|6|2|coal|2|+HUN
Szeged|46.25|20.15|AUH|P|1.9|5|1||3|+HUN
Debrecen|47.53|21.64|AUH|P|1.8|5|1||3|+HUN
Nagyvárad|47.07|21.93|AUH|P|0.9|5|1||1|+ROM
Kolozsvár|46.77|23.59|AUH|M|1.6|4|1||3|+ROM
Hermannstadt|45.79|24.15|AUH|M|1.0|5|1||2|+ROM
Brassó|45.65|25.60|AUH|M|0.8|5|1||1|+ROM
Temesvár|45.75|21.23|AUH|P|1.4|6|2||3|+ROM
Újvidék|45.25|19.84|AUH|P|1.4|6|1||2|+YUG
Agram|45.81|15.98|AUH|H|1.6|6|2||4|+YUG
Osijek|45.55|18.69|AUH|P|0.9|5|1||1|+YUG
Spalato|43.51|16.44|AUH|M|0.6|4|0||2|+YUG
Sarajevo|43.86|18.41|AUH|M|1.2|4|1||4|+YUG,~SER
Banja Luka|44.77|17.19|AUH|H|0.5|3|0||1|+YUG,~SER
# ---- Italy ----
Rome|41.90|12.50|ITA|H|1.2|7|2||25|cap
Turin|45.07|7.69|ITA|M|3.3|8|5||6|
Milan|45.46|9.19|ITA|P|4.3|8|6||8|
Genoa|44.41|8.93|ITA|M|1.1|8|3||4|
Venice|45.44|12.33|ITA|P|3.1|7|2||5|
Bologna|44.49|11.34|ITA|P|2.4|7|2||3|
Florence|43.77|11.26|ITA|H|2.5|7|2||4|
Ancona|43.62|13.52|ITA|H|1.7|5|1||2|
Pescara|42.46|14.21|ITA|M|1.4|4|0||1|
Naples|40.85|14.27|ITA|H|3.2|6|2||6|
Bari|41.12|16.87|ITA|P|1.9|4|1||2|
Cosenza|39.30|16.25|ITA|M|1.4|3|0||1|
Palermo|38.12|13.36|ITA|H|2.0|4|1||4|
Catania|37.50|15.09|ITA|M|1.5|4|0||2|
Sardinia|40.00|9.00|ITA|M|0.8|3|0||2|
# ---- Iberia ----
Madrid|40.42|-3.70|SPA|P|1.9|6|2||20|cap
Barcelona|41.39|2.17|SPA|H|2.0|7|4||8|
Valencia|39.47|-0.38|SPA|P|1.6|5|1||4|
Seville|37.39|-5.98|SPA|P|2.0|4|1||4|
Granada|37.18|-3.60|SPA|M|1.5|4|1||2|
Murcia|37.99|-1.13|SPA|D|0.9|4|1||1|
Bilbao|43.26|-2.93|SPA|M|1.0|6|3|iron|3|
Oviedo|43.36|-5.85|SPA|M|0.8|5|2|coal|1|
Galicia|42.88|-8.00|SPA|H|2.0|4|1||2|
Zaragoza|41.65|-0.89|SPA|P|0.9|5|1||2|
Valladolid|41.65|-4.72|SPA|P|1.8|5|1||2|
Badajoz|38.88|-6.97|SPA|P|0.9|3|0||1|
Balearics|39.60|2.90|SPA|H|0.3|4|0||1|
Canary Islands|28.30|-16.50|SPA|H|0.36|3|0||1|
Lisbon|38.72|-9.14|POR|P|1.6|6|2||15|cap
Porto|41.15|-8.61|POR|H|2.4|5|2||5|
Évora|38.57|-7.91|POR|P|1.2|3|0||2|
# ---- Balkans ----
Belgrade|44.79|20.45|SER|P|1.2|5|1||10|cap
Niš|43.32|21.90|SER|H|1.3|3|0||3|
Cetinje|42.50|19.10|MNT|M|0.25|2|0||4|cap
Priština|42.66|21.17|OTT|H|0.5|2|0||2|~SER
Scutari|42.07|19.51|OTT|M|0.4|2|0||2|+ALB
Berat|40.70|19.95|OTT|M|0.45|2|0||1|+ALB
Üsküp|42.00|21.43|OTT|M|0.6|3|0||2|~SER,~BUL
Monastir|41.03|21.33|OTT|M|0.5|3|0||2|~GRE,~BUL
Salonika|40.64|22.94|OTT|P|0.8|5|1||5|~GRE,~BUL
Kavala|41.10|24.40|OTT|H|0.4|3|0||1|~GRE,~BUL
Janina|39.66|20.85|OTT|M|0.3|2|0||1|~GRE
Crete|35.24|24.90|OTT|M|0.3|3|0||2|+GRE
Athens|37.98|23.73|GRE|H|0.7|5|1||10|cap
Patras|37.80|22.10|GRE|M|0.9|4|0||3|
Larissa|39.64|22.42|GRE|P|0.4|3|0||2|
Sofia|42.70|23.32|BUL|M|1.2|4|1||10|cap
Plovdiv|42.14|24.75|BUL|P|1.2|4|1||3|
Varna|43.21|27.91|BUL|P|0.9|4|0||2|
Pleven|43.42|24.61|BUL|P|0.8|3|0||1|
Constantinople|41.01|28.98|OTT|P|1.1|7|3||30|cap
Adrianople|41.68|26.56|OTT|P|0.8|4|1||4|~BUL
Bucharest|44.43|26.10|ROM|P|1.8|6|2|oil|10|cap
Craiova|44.32|23.80|ROM|P|1.4|4|0||2|
Iași|47.16|27.59|ROM|P|1.8|4|0||4|
Constanța|44.17|28.63|ROM|P|0.4|3|0||1|~BUL
Kishinev|47.01|28.86|RUS|P|1.9|4|0||3|+ROM
# ---- Russian Empire, west ----
Warsaw|52.23|21.01|RUS|P|2.8|6|4||15|+POL
Łódź|51.76|19.46|RUS|P|2.2|6|5||4|+POL
Lublin|51.25|22.57|RUS|P|1.8|4|1||2|+POL
Białystok|53.13|23.16|RUS|F|1.0|4|1||2|+POL
Kielce|50.87|20.63|RUS|H|1.5|4|2|coal|1|+POL
Vilna|54.69|25.28|RUS|F|1.6|4|1||4|+LIT,~POL
Kovno|54.90|23.90|RUS|P|1.5|4|0||2|+LIT
Riga|56.95|24.11|RUS|P|1.3|6|3||5|+LAT
Libau|56.51|21.40|RUS|P|0.7|5|1||2|+LAT
Dvinsk|55.87|26.53|RUS|F|0.6|4|0||1|+LAT
Reval|59.44|24.75|RUS|P|0.6|5|1||3|+EST
Dorpat|58.38|26.72|RUS|F|0.5|4|0||1|+EST
Minsk|53.90|27.56|RUS|F|2.1|4|1||5|
Vitebsk|55.19|30.20|RUS|F|1.5|3|0||2|
Mogilev|53.90|30.34|RUS|F|1.7|3|0||2|
Brest-Litovsk|52.10|23.69|RUS|S|0.9|3|0||2|
Pinsk|52.11|26.10|RUS|S|0.8|2|0||1|
Kiev|50.45|30.52|RUS|P|3.5|5|3||10|
Kharkov|49.99|36.23|RUS|P|2.5|5|3||5|
Odessa|46.48|30.73|RUS|P|2.7|6|3||6|
Ekaterinoslav|48.46|35.05|RUS|P|2.1|5|4|iron|4|
Yuzovka|48.00|37.80|RUS|P|1.2|5|5|coal|3|
Poltava|49.59|34.55|RUS|P|2.8|4|1||2|
Zhitomir|50.25|28.66|RUS|F|3.0|4|1||2|
Vinnitsa|49.23|28.47|RUS|P|3.0|4|1||2|
Chernigov|51.49|31.29|RUS|F|2.3|3|0||1|
Crimea|45.00|34.10|RUS|H|1.4|5|2||4|
St. Petersburg|59.93|30.34|RUS|P|2.5|8|7||30|cap
Moscow|55.76|37.62|RUS|P|3.2|7|7||25|
Pskov|57.82|28.33|RUS|F|1.8|3|0||2|
Novgorod|58.52|31.27|RUS|F|1.4|3|0||1|
Smolensk|54.78|32.05|RUS|F|1.6|3|0||2|
Tver|56.86|35.90|RUS|F|2.2|4|2||2|
Yaroslavl|57.63|39.87|RUS|F|1.5|4|2||2|
Vologda|59.22|39.89|RUS|F|1.4|2|0||1|
Arkhangelsk|64.54|40.54|RUS|T|0.4|2|0||2|
Kola|68.40|33.50|RUS|T|0.05|1|0||1|
Petrozavodsk|61.79|34.35|RUS|F|0.4|2|0||1|
Ust-Sysolsk|61.67|50.84|RUS|T|0.2|1|0||0|
Pechora|67.00|55.00|RUS|T|0.05|1|0||0|
Vyatka|58.60|49.65|RUS|F|3.0|3|0||1|
Perm|58.01|56.23|RUS|F|3.0|4|2|iron|2|
Nizhny Novgorod|56.33|44.00|RUS|F|1.6|5|3||4|
Kazan|55.80|49.11|RUS|F|2.2|4|1||4|
Samara|53.20|50.15|RUS|P|2.8|4|1||3|
Saratov|51.53|46.03|RUS|P|2.4|4|1||3|
Penza|53.20|45.00|RUS|P|1.5|3|0||1|
Tula|54.19|37.62|RUS|P|1.4|5|4|iron|3|
Ryazan|54.63|39.74|RUS|P|1.8|3|0||1|
Kursk|51.73|36.19|RUS|P|2.4|4|1||2|
Orel|52.97|36.07|RUS|P|2.0|3|0||1|
Voronezh|51.66|39.20|RUS|P|2.6|4|1||2|
Tambov|52.72|41.45|RUS|P|2.7|3|0||1|
Tsaritsyn|48.71|44.51|RUS|P|1.0|3|1||3|
Rostov|47.24|39.71|RUS|P|2.6|4|2|coal|4|
Ekaterinodar|45.04|38.98|RUS|P|1.9|4|1||2|
Stavropol|45.04|41.97|RUS|P|0.9|3|0||1|
Grozny|43.32|45.69|RUS|M|0.9|3|1|oil|2|
Dagestan|42.98|47.50|RUS|M|0.6|2|0||1|
Astrakhan|46.35|48.03|RUS|D|1.0|3|0||2|
Orenburg|51.77|55.10|RUS|P|1.6|3|0||2|
Ufa|54.74|55.97|RUS|H|2.2|3|1||2|
Ekaterinburg|56.84|60.61|RUS|H|1.5|4|3|iron|3|
Kars|40.61|43.10|RUS|M|0.3|3|0||2|~OTT
Tiflis|41.72|44.79|RUS|M|1.1|4|1||4|
Kutais|42.27|42.70|RUS|M|1.0|3|0||1|
Erivan|40.18|44.51|RUS|M|0.8|3|0||2|
Baku|40.41|49.87|RUS|D|0.8|4|3|oil|5|
Elisavetpol|40.68|46.36|RUS|H|0.9|3|0||1|
# ---- Russian Central Asia & Siberia ----
Uralsk|51.23|51.37|RUS|P|0.6|2|0||1|col
Guryev|47.10|51.90|RUS|D|0.2|1|0||0|col
Aktyubinsk|50.28|57.17|RUS|D|0.3|1|0||0|col
Akmolinsk|51.17|71.43|RUS|P|0.7|2|0||1|col
Karkaralinsk|49.41|75.47|RUS|D|0.3|1|0||0|col
Semipalatinsk|50.41|80.25|RUS|P|0.7|2|0||1|col
Verny|43.24|76.89|RUS|M|1.0|2|0||2|col
Perovsk|44.85|65.51|RUS|D|0.5|1|0||0|col
Turgay|48.60|64.00|RUS|D|0.2|1|0||0|col
Tashkent|41.30|69.24|RUS|D|1.5|3|1||4|col
Samarkand|39.65|66.96|RUS|D|1.0|3|0||2|col
Bukhara|39.77|64.42|RUS|D|2.0|2|0||2|col
Khiva|41.38|60.36|RUS|D|0.8|2|0||1|col
Kokand|40.53|70.94|RUS|M|1.6|2|0||2|col
Pishpek|42.87|74.59|RUS|M|0.5|1|0||1|col
Dushanbe|38.56|68.79|RUS|M|0.7|1|0||1|col
Ashkhabad|37.95|58.38|RUS|D|0.4|2|0||2|col
Merv|37.60|61.83|RUS|D|0.3|1|0||0|col
Krasnovodsk|40.00|53.50|RUS|D|0.05|1|0||0|col
Tyumen|57.15|65.53|RUS|F|1.4|2|0||1|
Omsk|54.99|73.37|RUS|P|1.2|2|0||2|
Tomsk|56.48|84.95|RUS|F|1.5|3|0||2|
Barnaul|53.35|83.78|RUS|P|1.0|2|0||1|
Kuznetsk|53.76|87.12|RUS|H|0.3|2|1|coal|1|
Krasnoyarsk|56.01|92.87|RUS|F|0.6|2|0||2|
Turukhansk|65.80|87.95|RUS|T|0.02|1|0||0|
Taimyr|69.40|86.18|RUS|T|0.01|1|0||0|
Salekhard|66.53|66.60|RUS|T|0.02|1|0||0|
Surgut|61.25|73.40|RUS|S|0.05|1|0||0|
Irkutsk|52.29|104.28|RUS|F|0.5|3|1||3|
Kirensk|57.78|108.11|RUS|F|0.05|1|0|gold|0|
Chita|52.03|113.50|RUS|F|0.7|2|0||2|
Yakutsk|62.03|129.73|RUS|T|0.27|1|0||1|
Verkhoyansk|67.55|133.39|RUS|T|0.02|1|0||0|
Bulun|70.80|127.40|RUS|T|0.005|1|0||0|
Blagoveshchensk|50.26|127.53|RUS|F|0.12|2|0|gold|1|
Khabarovsk|48.48|135.08|RUS|F|0.1|2|0||1|
Vladivostok|43.12|131.89|RUS|F|0.2|3|1||4|
Okhotsk|59.36|143.24|RUS|T|0.01|1|0||0|
Kolyma|63.00|150.00|RUS|T|0.01|1|0|gold:1928|0|
Kamchatka|53.02|158.65|RUS|T|0.01|1|0||0|
Chukotka|64.73|177.51|RUS|T|0.01|1|0||0|
Sakhalin|50.90|142.60|RUS|F|0.03|1|0||1|
Port Arthur|39.10|121.80|RUS|H|0.3|3|1||5|col
# ---- Ottoman Empire & Arabia ----
Smyrna|38.42|27.14|OTT|H|1.4|5|1||6|
Brusa|40.19|29.06|OTT|H|1.5|4|1||4|
Angora|39.93|32.86|OTT|P|0.9|3|0||3|
Konya|37.87|32.48|OTT|D|1.0|3|0||2|
Antalya|36.95|30.70|OTT|M|0.3|2|0||1|
Kastamonu|41.38|33.78|OTT|M|1.0|2|0||1|
Adana|37.00|35.32|OTT|P|0.5|3|0||2|
Sivas|39.75|37.02|OTT|H|1.0|2|0||2|
Trebizond|40.80|39.72|OTT|M|1.2|3|0||3|
Erzurum|39.90|41.27|OTT|M|0.6|2|0||2|
Diyarbekir|37.91|40.24|OTT|H|0.5|2|0||2|
Van|38.49|43.38|OTT|M|0.4|2|0||1|
Aleppo|36.20|37.13|OTT|D|1.0|4|1||4|
Damascus|33.51|36.29|OTT|D|0.9|4|1||5|
Deir ez-Zor|35.34|40.14|OTT|D|0.15|1|0||0|
Beirut|33.89|35.60|OTT|M|0.5|5|1||3|
Jerusalem|31.60|34.95|OTT|H|0.35|4|0||5|
Amman|31.95|35.93|OTT|D|0.2|2|0||1|
Baghdad|33.31|44.36|OTT|D|0.9|3|0||5|
Mosul|36.34|43.13|OTT|H|0.5|2|0|oil:1927|3|
Basra|30.51|47.78|OTT|S|0.4|2|0||2|
Tabuk|28.38|36.57|OTT|D|0.05|1|0||0|
Medina|24.47|39.61|OTT|D|0.2|2|0||3|
Mecca|21.39|39.86|OTT|D|0.3|2|0||6|
Asir|18.22|42.50|OTT|M|0.3|1|0||1|
Hasa|25.38|49.59|OTT|D|0.2|1|0|oil:1938|1|
Qatar|25.29|51.40|OTT|D|0.03|1|0||0|
Riyadh|24.69|46.72|ARA|D|0.3|1|0||5|cap
Ha'il|27.52|41.69|ARA|D|0.2|1|0||2|
Empty Quarter|20.50|50.50|ARA|D|0.01|1|0||0|
Sana'a|15.37|44.19|OTT|M|1.0|2|0||3|
Aden|13.00|45.10|GBR|D|0.05|3|0||3|col
Hadhramaut|15.00|49.00|GBR|D|0.2|1|0||1|col
Muscat|23.40|58.20|OMA|D|0.5|2|0||5|cap
Dhofar|17.30|54.00|OMA|D|0.05|1|0||1|
Trucial Coast|24.00|54.80|GBR|D|0.08|1|0||1|col
Kuwait|29.37|47.80|GBR|D|0.05|2|0|oil:1938|1|col
Cyprus|35.10|33.20|GBR|H|0.24|4|0||2|col
Tripoli|32.60|13.19|OTT|D|0.5|3|0||3|
Benghazi|32.00|20.30|OTT|D|0.3|2|0||2|
Fezzan|25.92|13.92|OTT|D|0.05|1|0||0|
Kufra|24.18|23.29|OTT|D|0.01|1|0||0|
Sirte|29.50|17.50|OTT|D|0.02|1|0||0|
# ---- Egypt & Sudan ----
Cairo|30.04|31.24|GBR|D|4.0|4|1||10|col
Alexandria|31.10|29.92|GBR|P|2.5|5|1||5|col
Suez|29.97|32.55|GBR|D|0.1|4|1||6|col
Asyut|27.18|31.19|GBR|D|2.5|3|0||2|col
Aswan|24.09|32.90|GBR|D|1.0|2|0||1|col
Western Desert|28.00|27.00|GBR|D|0.01|1|0||0|col
Khartoum|15.50|32.56|GBR|D|1.0|2|0||3|col
Port Sudan|19.10|37.00|GBR|D|0.2|1|0||1|col
Dongola|19.17|30.48|GBR|D|0.2|1|0||0|col
Kassala|15.45|36.40|GBR|D|0.3|1|0||0|col
Kordofan|13.18|30.22|GBR|D|0.8|1|0||1|col
Darfur|13.63|25.35|GBR|D|0.6|1|0||1|col
Upper Nile|9.53|31.66|GBR|S|0.4|1|0||0|col
Bahr el Ghazal|7.70|27.99|GBR|J|0.4|1|0||0|col
Equatoria|4.85|31.58|GBR|J|0.5|1|0||0|col
# ---- Persia, Afghanistan ----
Tehran|35.69|51.39|PER|M|1.0|3|1||10|cap
Tabriz|38.08|46.29|PER|M|1.5|3|0||4|
Gilan|37.28|49.58|PER|F|0.6|3|0||1|
Mashhad|36.30|59.61|PER|M|1.0|2|0||3|
Isfahan|32.65|51.67|PER|D|1.0|3|0||4|
Yazd|31.90|54.37|PER|D|0.3|2|0||1|
Shiraz|29.59|52.58|PER|M|0.8|2|0||3|
Kermanshah|34.31|47.07|PER|M|0.6|2|0||1|
Khuzestan|31.32|48.67|PER|D|0.3|2|0|oil:1908|2|
Kerman|30.28|57.08|PER|D|0.4|2|0||1|
Baluchestan|28.00|61.00|PER|D|0.2|1|0||0|
Bandar Abbas|27.40|56.27|PER|D|0.2|1|0||0|
Kabul|34.53|69.17|AFG|M|1.5|2|0||8|cap
Herat|34.35|62.20|AFG|M|1.0|2|0||3|
Kandahar|31.61|65.71|AFG|D|1.0|2|0||3|
Mazar-i-Sharif|36.71|67.11|AFG|M|1.0|1|0||2|
# ---- British India ----
Lahore|31.55|74.34|GBR|P|12|3|1||6|col
Peshawar|34.01|71.58|GBR|M|2.2|2|0||3|col
Multan|30.20|71.47|GBR|D|4|2|0||2|col
Karachi|24.86|67.30|GBR|D|3.2|3|1||4|col
Quetta|29.00|66.00|GBR|M|0.8|1|0||2|col
Kashmir|34.08|74.80|GBR|M|2.9|2|0||3|col
Delhi|28.61|77.21|GBR|P|8|4|1||15|col
Ludhiana|30.90|75.85|GBR|P|8|3|0||2|col
Jaipur|26.91|75.79|GBR|D|6|2|0||3|col
Jodhpur|26.24|73.02|GBR|D|4|1|0||1|col
Ahmedabad|23.02|72.57|GBR|P|9|3|2||4|col
Bombay|19.10|73.00|GBR|P|10|5|4||10|col
Poona|18.52|74.50|GBR|H|8|3|1||3|col
Nagpur|21.15|79.09|GBR|F|10|2|0||3|col
Indore|22.72|75.86|GBR|H|9|2|0||2|col
Hyderabad|17.39|78.49|GBR|H|11|2|1||4|col
Madras|13.08|80.00|GBR|P|14|4|2||8|col
Madurai|9.93|78.12|GBR|P|12|3|0||2|col
Bangalore|12.97|77.59|GBR|H|6|3|1||3|col
Malabar|11.26|76.00|GBR|H|6|3|0||2|col
Travancore|8.70|77.00|GBR|H|3|3|0||1|col
Vizagapatam|17.69|82.90|GBR|P|8|2|0||2|col
Lucknow|26.85|80.95|GBR|P|13|3|1||4|col
Agra|27.18|78.01|GBR|P|12|3|1||3|col
Benares|25.32|82.97|GBR|P|12|3|0||3|col
Patna|25.59|85.14|GBR|P|24|2|0||3|col
Chota Nagpur|23.34|85.31|GBR|H|5|2|1|coal|1|col
Calcutta|22.57|88.36|GBR|S|20|5|4||15|col
Orissa|20.46|85.88|GBR|P|5|2|0||1|col
Assam|26.14|91.74|GBR|H|6|2|0|oil|2|col
Dacca|23.81|90.41|GBR|S|28|2|0||4|col
Chittagong|22.60|91.90|GBR|H|4|2|0||1|col
Ceylon|7.20|80.40|GBR|J|3.5|3|0||4|col
Rangoon|17.10|96.10|GBR|S|5|3|1||4|col
Mandalay|21.96|96.08|GBR|F|3.5|2|0|oil|2|col
Kachin|25.38|97.40|GBR|J|0.5|1|0||0|col
Shan|20.78|97.04|GBR|H|1.5|1|0||0|col
Tenasserim|15.50|98.20|GBR|J|0.6|2|0||1|col
Kathmandu|27.72|85.32|NEP|M|5|2|0||5|cap
# ---- China ----
Peking|39.90|116.40|CHI|P|10|3|1||20|cap
Tientsin|39.13|117.20|CHI|P|6|4|1||5|
Tsinan|36.67|117.00|CHI|H|20|2|0||4|
Tsingtao|36.30|120.20|GER|H|0.2|4|1||3|col
Weihaiwei|37.30|122.00|GBR|H|0.1|3|0||1|col
Taiyuan|37.87|112.55|CHI|M|11|2|1|coal|3|
Kaifeng|34.80|114.35|CHI|P|25|2|0||4|
Xi'an|34.34|108.94|CHI|H|8|2|0||4|
Lanchow|36.06|103.83|CHI|M|5|1|0||2|
Xining|36.62|101.78|CHI|M|1|1|0||1|
Tsaidam|36.40|94.90|CHI|D|0.1|1|0||0|
Yinchuan|38.49|106.23|CHI|D|0.5|1|0||0|
Jiuquan|39.73|98.49|CHI|D|0.3|1|0||0|
Lhasa|29.65|91.14|CHI|M|1|1|0||3|col
Ngari|32.50|80.10|CHI|M|0.05|1|0||0|col
Changtang|33.00|88.00|CHI|M|0.05|1|0||0|col
Chamdo|31.14|97.17|CHI|M|0.5|1|0||1|col
Urumqi|43.83|87.62|CHI|D|0.6|1|0||2|col
Ili|43.90|81.30|CHI|M|0.3|1|0||0|col
Kashgar|39.47|75.99|CHI|D|1.0|1|0||2|col
Khotan|37.11|79.93|CHI|D|0.4|1|0||0|col
Taklamakan|39.50|84.50|CHI|D|0.1|1|0||0|col
Hami|42.83|93.51|CHI|D|0.2|1|0||0|col
Urga|47.92|106.92|CHI|P|0.3|1|0||3|col,+MON
Kobdo|48.01|91.64|CHI|M|0.1|1|0||0|col,+MON
Uliastai|47.74|96.84|CHI|M|0.1|1|0||0|col,+MON
Kherlen|48.07|114.54|CHI|P|0.1|1|0||0|col,+MON
Gobi|44.00|104.00|CHI|D|0.05|1|0||0|col,+MON
Suiyuan|40.84|111.75|CHI|D|1.5|1|0||1|
Jehol|40.95|117.94|CHI|M|2|1|0||1|
Hulunbuir|49.21|119.74|CHI|P|0.1|1|0||0|
Alxa|40.00|103.50|CHI|D|0.1|1|0||0|
Chahar|43.00|114.00|CHI|P|0.3|1|0||0|
Mukden|41.80|123.43|CHI|P|5|3|1|coal|5|
Kirin|43.84|126.55|CHI|F|3|2|0||2|
Harbin|45.75|126.65|CHI|P|0.5|2|0||2|
Tsitsihar|47.35|123.92|CHI|P|1.5|1|0||2|
Nenjiang|49.90|125.22|CHI|F|0.2|1|0||0|
Mudanjiang|44.58|129.60|CHI|F|0.3|1|0||0|
Nanking|32.06|118.80|CHI|P|14|4|2||8|
Shanghai|31.23|121.20|CHI|P|6|5|3||10|
Hangchow|30.27|120.16|CHI|H|12|4|1||4|
Hefei|31.82|117.23|CHI|P|20|2|0||2|
Wuchang|30.59|114.31|CHI|P|25|3|2|iron|6|
Changsha|28.23|112.94|CHI|H|21|2|0||3|
Nanchang|28.68|115.86|CHI|H|22|2|0||3|
Foochow|26.07|119.00|CHI|M|20|2|0||3|
Canton|23.13|113.26|CHI|H|25|4|2||8|
Swatow|23.60|116.40|CHI|H|8|3|0||1|
Nanning|22.82|108.32|CHI|H|8|2|0||2|
Kweilin|25.27|110.29|CHI|M|4|2|0||1|
Hainan|19.20|109.70|CHI|J|2|1|0||1|
Kunming|25.04|102.71|CHI|M|12|2|0||3|
Dali|25.61|100.27|CHI|M|3|1|0||1|
Kweiyang|26.65|106.63|CHI|M|8|1|0||2|
Chengtu|30.57|104.07|CHI|P|35|2|0||5|
Chungking|29.56|106.55|CHI|H|25|2|1||3|
Xikang|30.05|101.00|CHI|M|0.8|1|0||0|
Taiwan|23.80|121.00|JAP|H|2.8|3|1||3|col
# ---- Korea & Japan ----
Seoul|37.57|126.98|KOR|H|4|2|0||10|cap
Pyongyang|39.04|125.76|KOR|H|3|2|0||3|
Busan|35.50|128.70|KOR|M|3.5|2|0||3|
Hamhung|40.40|127.80|KOR|M|1.5|1|0||1|
Jeolla|35.16|126.85|KOR|P|2|2|0||1|
Tokyo|35.68|139.69|JAP|P|8|7|4||25|cap
Osaka|34.69|135.50|JAP|P|7|7|4||10|
Nagoya|35.18|136.91|JAP|H|6|6|2||4|
Hiroshima|34.39|132.45|JAP|M|4|5|2||4|
Kochi|33.56|133.53|JAP|M|3|4|0||2|
Fukuoka|33.59|130.40|JAP|H|6|5|2|coal|4|
Kagoshima|31.60|130.56|JAP|M|1.5|4|0||1|
Sendai|38.27|140.87|JAP|M|5|4|1||3|
Niigata|37.92|139.04|JAP|M|3|4|1|oil|2|
Aomori|40.60|140.80|JAP|M|1.5|3|0||1|
Hokkaido|43.06|142.50|JAP|F|0.9|3|0|coal|2|
Okinawa|26.35|127.80|JAP|H|0.45|2|0||1|
# ---- Southeast Asia ----
Tonkin|21.03|105.85|FRA|P|6|3|1|coal|5|col
Annam|16.46|107.59|FRA|H|4|2|0||2|col
Central Highlands|13.00|108.10|FRA|J|0.3|1|0||0|col
Cochinchina|10.82|106.63|FRA|S|2.5|3|1||4|col
Cambodia|11.80|104.90|FRA|P|1.2|2|0||2|col
Luang Prabang|19.89|102.14|FRA|J|0.4|1|0||1|col
South Laos|16.00|105.50|FRA|J|0.3|1|0||0|col
Bangkok|13.76|100.50|SIA|S|2.5|3|1||10|cap
Chiang Mai|18.79|98.98|SIA|M|1.0|2|0||2|
Korat|15.30|102.60|SIA|P|2.0|2|0||2|
Phitsanulok|16.82|100.26|SIA|P|0.8|2|0||1|
Songkhla|7.50|100.30|SIA|J|0.8|2|0||1|
Kedah|6.00|100.60|GBR|J|0.4|2|0||1|col
Malaya|3.30|101.90|GBR|J|0.5|3|0||2|col
Singapore|1.70|103.50|GBR|J|0.3|4|1||5|col
Sarawak|1.90|111.50|GBR|J|0.4|2|0||1|col
North Borneo|5.50|117.00|GBR|J|0.1|2|0||1|col
West Borneo|0.20|110.00|HOL|J|0.4|2|0||1|col
South Borneo|-2.50|114.50|HOL|J|0.8|2|0||1|col
East Borneo|0.50|116.50|HOL|J|0.2|2|0|oil|2|col
Aceh|4.70|96.80|HOL|J|0.6|1|0||1|col
Medan|3.20|99.00|HOL|J|1.0|2|0|oil|2|col
Padang|-0.95|100.60|HOL|M|1.5|2|0||1|col
Palembang|-3.20|104.00|HOL|J|0.8|2|0|oil|2|col
Batavia|-6.40|106.85|HOL|P|8|3|1||8|col
Semarang|-7.20|110.40|HOL|H|11|3|0||3|col
Surabaya|-7.60|112.75|HOL|P|10|3|1||4|col
Makassar|-4.00|120.00|HOL|J|1.0|2|0||1|col
Manado|0.80|123.50|HOL|J|0.4|2|0||0|col
Moluccas|-3.20|129.50|HOL|J|0.3|2|0||1|col
Dutch Timor|-9.90|124.20|HOL|M|0.3|1|0||0|col
Portuguese Timor|-8.80|125.80|POR|M|0.3|1|0||0|col
Vogelkop|-1.30|133.00|HOL|J|0.05|1|0||0|col
Hollandia|-3.50|139.50|HOL|J|0.1|1|0||0|col
Merauke|-7.50|139.50|HOL|S|0.05|1|0||0|col
Papua|-8.50|145.50|GBR|J|0.2|1|0||1|col
Kaiser-Wilhelmsland|-5.40|144.50|GER|J|0.2|1|0||1|col
New Britain|-5.50|151.00|GER|J|0.1|1|0||1|col
Solomon Islands|-9.60|160.10|GBR|J|0.1|1|0||0|col
Luzon|15.00|121.00|USA|P|3|3|1||6|col
North Luzon|17.61|121.40|USA|M|1.0|2|0||1|col
Bicol|13.62|123.19|USA|H|0.8|2|0||0|col
Panay|10.90|122.50|USA|H|1.0|2|0||1|col
Cebu|10.32|123.89|USA|H|2.5|2|0||2|col
Mindanao|7.60|125.00|USA|J|0.8|1|0||1|col
# ---- Oceania ----
Sydney|-33.87|150.90|GBR|P|1.0|6|2|coal|6|
Melbourne|-37.81|144.96|GBR|P|1.2|7|2|gold|6|
Brisbane|-27.47|152.80|GBR|P|0.4|5|1||3|
Adelaide|-34.93|138.60|GBR|P|0.36|6|1||3|
Perth|-31.95|116.00|GBR|P|0.15|5|0||2|
Tasmania|-42.00|146.60|GBR|F|0.17|5|0||1|
Darwin|-12.80|131.20|GBR|J|0.005|2|0||1|
Townsville|-19.80|146.30|GBR|J|0.1|3|0||1|
Cape York|-14.50|143.50|GBR|J|0.005|1|0||0|
Longreach|-23.44|144.25|GBR|D|0.05|2|0||0|
Broken Hill|-31.95|141.45|GBR|D|0.05|3|0||0|
Alice Springs|-23.70|133.88|GBR|D|0.002|1|0||0|
Kalgoorlie|-30.75|121.47|GBR|D|0.05|3|0|gold|1|
Pilbara|-22.00|118.50|GBR|D|0.005|1|0||0|
The Kimberley|-17.50|126.00|GBR|D|0.005|1|0||0|
Nullarbor|-30.50|129.00|GBR|D|0.001|1|0||0|
Auckland|-37.00|175.00|GBR|H|0.3|6|0||3|
Wellington|-40.50|175.50|GBR|M|0.25|6|0||3|
Christchurch|-43.53|172.30|GBR|M|0.25|6|0||2|
Fiji|-17.80|178.00|GBR|J|0.12|2|0||1|col
New Caledonia|-21.50|165.50|FRA|H|0.05|2|0||1|col
Hawaii|19.70|-155.50|USA|H|0.15|4|0||3|col
# ---- United States ----
Washington|38.91|-77.04|USA|P|2.0|8|3||25|cap
New York|40.90|-74.10|USA|P|7.3|10|9||20|
Boston|42.36|-71.30|USA|H|4.5|9|7||8|
Maine|44.50|-69.50|USA|F|1.6|6|1||2|
Buffalo|42.89|-78.40|USA|P|2.5|8|5||3|
Philadelphia|39.95|-75.17|USA|P|4.0|9|8||10|
Pittsburgh|40.44|-80.00|USA|H|2.5|9|9|coal|6|
West Virginia|38.35|-81.63|USA|M|1.0|5|2|coal|1|
Richmond|37.54|-77.44|USA|H|1.9|5|2||4|
Raleigh|35.78|-78.64|USA|P|1.9|4|1||2|
Charleston|33.50|-80.80|USA|P|1.3|4|1||2|
Atlanta|33.75|-84.39|USA|H|2.2|4|1||3|
Jacksonville|30.20|-82.20|USA|S|0.5|4|0||2|
Tampa|27.40|-81.50|USA|S|0.1|3|0||1|
Birmingham AL|33.52|-86.80|USA|H|1.8|4|3|iron|2|
Mississippi|32.30|-90.18|USA|P|1.6|3|0||1|
New Orleans|30.30|-91.00|USA|S|1.4|5|2||4|
Nashville|36.16|-86.78|USA|H|2.0|4|1||2|
Louisville|38.00|-85.30|USA|H|2.1|5|2||2|
Cincinnati|39.50|-83.50|USA|H|2.0|8|6||4|
Cleveland|41.20|-81.69|USA|P|2.2|8|7||4|
Detroit|42.70|-84.50|USA|P|2.4|8|5||4|
Indianapolis|39.77|-86.16|USA|P|2.5|7|4||3|
Chicago|41.60|-88.20|USA|P|4.8|9|9|coal|10|
Milwaukee|43.80|-89.50|USA|P|2.1|7|4||3|
Minneapolis|44.98|-93.60|USA|P|1.8|7|3|iron|3|
Des Moines|41.59|-93.62|USA|P|2.2|6|1||2|
St. Louis|38.63|-90.60|USA|P|3.1|8|5||5|
Kansas City|39.00|-95.50|USA|P|1.5|6|2||3|
Omaha|41.26|-97.50|USA|P|1.1|6|1||2|
Little Rock|34.75|-92.29|USA|F|1.3|3|0||1|
Oklahoma|35.47|-97.52|USA|P|0.8|3|0|oil:1905|1|
Dallas|32.78|-96.80|USA|P|1.5|4|1||2|
Houston|29.76|-95.37|USA|P|0.9|4|1|oil:1901|2|
San Antonio|29.42|-98.49|USA|P|0.6|3|0||1|
West Texas|31.50|-102.50|USA|D|0.1|2|0|oil:1923|1|
North Dakota|47.20|-100.78|USA|P|0.35|4|0||1|
South Dakota|44.37|-100.35|USA|P|0.4|4|0|gold|1|
Montana|46.59|-110.00|USA|M|0.24|4|1||1|
Wyoming|42.80|-107.50|USA|P|0.09|3|0||1|
Denver|39.74|-104.99|USA|M|0.54|5|1|gold|2|
Utah|40.00|-111.89|USA|D|0.28|5|0||2|
Idaho|44.00|-115.00|USA|M|0.16|3|0||1|
New Mexico|34.50|-106.00|USA|D|0.2|3|0||1|
Arizona|33.45|-112.07|USA|D|0.12|3|0||1|
Nevada|39.50|-117.00|USA|D|0.04|3|0||0|
Seattle|47.61|-121.50|USA|F|0.52|5|1||3|
Spokane|47.00|-118.00|USA|P|0.1|4|0||0|
Oregon|44.50|-122.00|USA|F|0.41|5|1||2|
San Francisco|38.00|-121.80|USA|H|1.0|7|3||6|
Fresno|36.74|-119.79|USA|P|0.2|4|0||1|
Los Angeles|34.05|-117.80|USA|D|0.25|5|1|oil|3|
Alaska Panhandle|58.30|-134.42|USA|F|0.01|2|0||1|
Fairbanks|64.84|-147.72|USA|T|0.02|1|0|gold|1|
Nome|64.80|-162.00|USA|T|0.01|1|0|gold|0|
Cook Inlet|61.50|-150.50|USA|T|0.005|1|0||0|
North Slope|69.50|-154.00|USA|T|0.001|1|0||0|
Puerto Rico|18.20|-66.40|USA|H|0.95|3|0||2|col
# ---- Canada & Newfoundland ----
Montreal|45.50|-73.57|GBR|P|0.9|7|3||5|
Quebec|46.81|-71.21|GBR|F|0.7|6|1||3|
Toronto|43.65|-79.60|GBR|P|1.3|7|3||5|
Ottawa|45.42|-75.70|GBR|F|0.5|6|1||3|
Sudbury|46.49|-80.99|GBR|F|0.1|3|0||0|
Halifax|44.65|-63.57|GBR|F|0.46|6|1|coal|3|
New Brunswick|46.20|-66.00|GBR|F|0.33|5|0||1|
Winnipeg|49.90|-97.14|GBR|P|0.25|5|0||2|
Regina|50.45|-104.61|GBR|P|0.09|4|0||1|
Edmonton|53.55|-113.49|GBR|P|0.07|4|0||1|
Calgary|51.05|-114.07|GBR|P|0.05|4|0|oil:1914|1|
Vancouver|49.60|-122.80|GBR|M|0.18|5|1||2|
Northern BC|55.50|-124.00|GBR|F|0.01|2|0||0|
Yukon|64.06|-139.43|GBR|T|0.03|2|0|gold|1|
Mackenzie|65.00|-126.00|GBR|T|0.001|1|0||0|
Great Slave|61.00|-114.00|GBR|T|0.005|1|0||0|
Coppermine|67.00|-112.00|GBR|T|0.001|1|0||0|
Keewatin|63.50|-97.00|GBR|T|0.001|1|0||0|
Churchill|57.50|-95.00|GBR|T|0.002|1|0||0|
Saskatchewan North|56.50|-106.00|GBR|F|0.002|1|0||0|
Rupert's Land|51.50|-86.00|GBR|F|0.002|1|0||0|
Central Quebec|50.50|-75.00|GBR|F|0.005|1|0||0|
Ungava|57.00|-70.50|GBR|T|0.002|1|0||0|
Labrador|53.30|-61.50|GBR|T|0.005|1|0||0|
Newfoundland|48.50|-56.00|GBR|F|0.22|4|0||2|
Baffin|66.00|-70.00|GBR|T|0.001|1|0||0|
Arctic Islands|72.50|-100.00|GBR|T|0.001|1|0||0|
# ---- Mexico, Central America, Caribbean ----
Mexico City|19.43|-99.13|MEX|M|2.5|4|2||15|cap
Guadalajara|20.66|-103.35|MEX|H|1.5|3|1||3|
Monterrey|25.69|-100.32|MEX|D|0.6|4|2|iron|3|
Chihuahua|28.63|-106.07|MEX|D|0.4|2|0||2|
Sonora|29.07|-110.96|MEX|D|0.3|2|0||1|
Durango|24.03|-104.65|MEX|M|0.5|2|0||1|
Sinaloa|24.80|-107.39|MEX|D|0.3|2|0||0|
Tampico|22.23|-98.20|MEX|P|0.4|3|0|oil:1910|2|
San Luis Potosí|22.16|-100.98|MEX|D|1.2|3|1||2|
Veracruz|19.17|-96.40|MEX|J|1.0|3|0||3|
Oaxaca|17.07|-96.73|MEX|M|1.2|2|0||1|
Guerrero|17.50|-99.88|MEX|M|0.5|2|0||0|
Tabasco|17.50|-92.50|MEX|J|0.5|2|0||0|
Yucatán|20.50|-89.00|MEX|J|0.4|2|0||2|
Baja California|30.00|-115.50|MEX|D|0.01|1|0||0|
Baja Sur|24.50|-111.50|MEX|D|0.05|1|0||0|
Guatemala|14.63|-90.51|GUA|M|1.5|2|0||5|cap
Belize|17.25|-88.77|GBR|J|0.04|2|0||1|col
San Salvador|13.69|-89.19|SAL|M|1.0|2|0||5|cap
Tegucigalpa|14.60|-87.00|HON|M|0.5|2|0||5|cap
Managua|12.60|-85.50|NIC|P|0.5|2|0||5|cap
San José|9.93|-84.08|COS|M|0.3|3|0||5|cap
Panama|8.60|-80.00|COL|J|0.3|3|0||5|+PAN
Havana|22.90|-82.37|CUB|P|0.8|4|1||6|cap
Camagüey|21.38|-77.92|CUB|P|0.2|3|0||1|
Oriente|20.30|-75.82|CUB|H|0.6|3|0||2|
Haiti|18.90|-72.40|HAI|M|1.3|2|0||4|cap
Santo Domingo|18.80|-70.20|DOM|H|0.6|2|0||4|cap
Jamaica|18.10|-77.30|GBR|M|0.75|3|0||1|col
Trinidad|10.45|-61.30|GBR|H|0.25|3|0|oil:1908|1|col
# ---- South America ----
Bogotá|4.71|-74.07|COL|M|1.2|3|0||15|cap
Medellín|6.24|-75.58|COL|M|0.8|3|0|gold|3|
Cartagena|10.00|-75.20|COL|P|0.5|3|0||2|
Cali|3.45|-76.53|COL|M|0.7|2|0||2|
Llanos|4.50|-71.50|COL|P|0.1|1|0||0|
Colombian Amazon|0.50|-72.50|COL|J|0.02|1|0||0|
Caracas|10.30|-66.88|VEN|M|0.9|3|0||15|cap
Maracaibo|10.00|-71.80|VEN|P|0.4|2|0|oil:1914|3|
Barinas|8.62|-70.21|VEN|P|0.5|2|0||1|
Guayana|7.00|-63.50|VEN|J|0.3|1|0||1|
Amazonas VEN|4.00|-66.00|VEN|J|0.02|1|0||0|
British Guiana|5.50|-58.80|GBR|J|0.28|3|0|gold|1|col
Suriname|4.50|-55.50|HOL|J|0.07|2|0||1|col
French Guiana|4.20|-53.00|FRA|J|0.03|2|0|gold|1|col
Quito|-0.18|-78.47|ECU|M|0.8|2|0||15|cap
Guayaquil|-2.17|-79.70|ECU|P|0.5|3|0||3|
Oriente ECU|-1.20|-77.00|ECU|J|0.05|1|0||0|
Lima|-12.05|-76.80|PRU|D|0.8|3|1||15|cap
Piura|-5.19|-80.40|PRU|D|0.3|2|0|oil|1|
Trujillo|-8.11|-78.60|PRU|D|0.6|2|0||2|
Huancayo|-12.07|-75.20|PRU|M|0.6|2|0||1|
Cusco|-13.53|-71.97|PRU|M|0.7|2|0||2|
Arequipa|-16.41|-71.54|PRU|M|0.5|2|0||2|
Iquitos|-4.50|-74.50|PRU|J|0.1|1|0||1|
Ucayali|-9.00|-74.00|PRU|J|0.02|1|0||0|
La Paz|-16.49|-68.12|BOL|M|0.6|2|0||15|cap
Sucre|-19.04|-65.26|BOL|M|0.5|2|0||3|
Santa Cruz|-17.78|-63.18|BOL|J|0.3|1|0||2|
Beni|-13.50|-65.00|BOL|J|0.05|1|0||0|
Tarija|-21.53|-64.00|BOL|D|0.1|1|0|oil:1924|0|
Acre|-9.80|-69.50|BOL|J|0.03|1|0||1|~BRA
Chaco Boreal|-21.00|-60.50|PAR|D|0.01|1|0||0|~BOL
Asunción|-25.26|-57.30|PAR|P|0.5|2|0||15|cap
Santiago|-33.45|-70.67|CHL|M|1.3|4|1||15|cap
Iquique|-20.21|-69.80|CHL|D|0.1|3|0||2|~PRU
Antofagasta|-23.65|-69.90|CHL|D|0.1|3|0||3|
Copiapó|-27.37|-70.00|CHL|D|0.1|2|0||0|
Concepción|-36.83|-72.80|CHL|H|0.6|3|1|coal|2|
Araucanía|-38.74|-72.40|CHL|F|0.3|2|0||1|
Los Lagos|-41.47|-72.80|CHL|F|0.2|2|0||0|
Aysén|-45.57|-72.07|CHL|M|0.01|1|0||0|
Magallanes|-52.50|-71.50|CHL|T|0.01|2|0||1|
Buenos Aires|-34.60|-58.60|ARG|P|1.6|5|2||20|cap
Rosario|-32.95|-60.64|ARG|P|0.6|4|1||3|
Córdoba|-31.42|-64.18|ARG|P|0.5|4|0||3|
Mendoza|-32.89|-68.83|ARG|M|0.3|3|0||2|
Tucumán|-26.81|-65.22|ARG|H|0.4|3|0||2|
Salta|-24.00|-65.80|ARG|M|0.3|2|0||1|
Corrientes|-28.50|-58.30|ARG|S|0.5|3|0||1|
Gran Chaco|-25.50|-60.50|ARG|S|0.05|1|0||0|
Misiones|-27.00|-55.00|ARG|J|0.05|2|0||0|
Bahía Blanca|-38.50|-62.27|ARG|P|0.3|3|0||1|
La Pampa|-36.62|-65.29|ARG|P|0.1|2|0||0|
Neuquén|-38.95|-69.06|ARG|D|0.02|2|0||0|
Chubut|-44.00|-68.50|ARG|D|0.01|1|0|oil:1907|1|
Santa Cruz AR|-49.50|-70.00|ARG|T|0.01|1|0||0|
Montevideo|-34.70|-56.16|URU|P|0.6|5|1||15|cap
Uruguay Interior|-31.71|-55.98|URU|P|0.3|3|0||1|
Rio de Janeiro|-22.70|-43.30|BRA|M|1.8|5|2||20|cap
São Paulo|-23.30|-47.00|BRA|H|2.3|4|2||8|
Minas Gerais|-19.92|-43.94|BRA|M|3.6|3|1|iron|4|
Espírito Santo|-19.50|-40.80|BRA|H|0.2|2|0||0|
Bahia|-12.60|-39.50|BRA|H|2.1|3|0||4|
Pernambuco|-8.30|-35.50|BRA|P|2.0|3|0||3|
Ceará|-4.50|-39.50|BRA|D|1.1|2|0||2|
Piauí|-7.00|-42.80|BRA|D|0.4|2|0||0|
Maranhão|-4.00|-45.00|BRA|J|0.6|2|0||1|
Pará|-2.50|-48.50|BRA|J|0.5|2|0||2|
Amapá|1.00|-51.50|BRA|J|0.01|1|0||0|
Santarém|-4.00|-55.00|BRA|J|0.05|1|0||0|
Manaus|-3.12|-60.02|BRA|J|0.25|2|0||2|
Tefé|-4.00|-66.00|BRA|J|0.02|1|0||0|
Roraima|2.00|-61.50|BRA|J|0.01|1|0||0|
Rondônia|-10.50|-63.00|BRA|J|0.01|1|0||0|
Tocantins|-10.18|-48.33|BRA|P|0.05|1|0||0|
Goiás|-15.93|-50.14|BRA|P|0.3|1|0||1|
Mato Grosso|-14.00|-56.00|BRA|J|0.1|1|0||1|
Campo Grande|-20.47|-54.62|BRA|P|0.05|1|0||0|
Paraná|-25.20|-50.50|BRA|F|0.6|3|0||2|
Rio Grande do Sul|-29.80|-52.50|BRA|P|1.2|4|1||3|
Falklands|-51.70|-59.00|GBR|T|0.002|1|0||0|col
# ---- North Africa ----
Fez|34.03|-5.00|MOR|M|1.2|2|0||8|cap
Tangier|35.40|-5.83|MOR|H|0.4|3|0||3|
Casablanca|33.30|-7.40|MOR|P|0.6|2|0||2|
Marrakesh|31.63|-7.99|MOR|D|1.5|2|0||4|
Sous|30.00|-9.20|MOR|D|0.5|1|0||1|
Oujda|34.20|-2.50|MOR|D|0.4|1|0||1|
Tafilalt|31.00|-4.50|MOR|D|0.2|1|0||0|
Saguia el-Hamra|27.00|-12.00|SPA|D|0.01|1|0||0|col
Río de Oro|23.50|-15.00|SPA|D|0.01|1|0||0|col
Algiers|36.50|3.06|FRA|H|1.5|4|1||6|col
Oran|35.50|-0.63|FRA|H|1.2|4|1||3|col
Constantine|36.20|6.61|FRA|M|1.8|3|0||3|col
Ouargla|31.95|5.33|FRA|D|0.1|1|0||0|col
Béchar|30.50|-2.22|FRA|D|0.02|1|0||0|col
In Salah|27.20|2.48|FRA|D|0.01|1|0||0|col
Hoggar|22.79|5.52|FRA|D|0.01|1|0||0|col
Illizi|26.50|8.50|FRA|D|0.005|1|0||0|col
Tunis|36.60|10.00|FRA|P|1.2|4|1||4|col
Sfax|34.50|10.00|FRA|D|0.5|3|0||1|col
# ---- West Africa ----
Adrar|20.52|-12.00|FRA|D|0.1|1|0||0|col
Mauritania|17.00|-11.40|FRA|D|0.1|1|0||0|col
Dakar|14.72|-16.80|FRA|P|0.8|3|0||4|col
Gambia|13.45|-15.80|GBR|P|0.1|2|0||1|col
Portuguese Guinea|11.86|-15.00|POR|J|0.2|1|0||1|col
Conakry|10.00|-13.00|FRA|J|0.8|2|0||1|col
Upper Guinea|10.39|-9.31|FRA|P|0.5|1|0||0|col
Sierra Leone|8.48|-12.50|GBR|J|1.0|2|0||2|col
Liberia|6.50|-9.80|LBR|J|1.0|2|0||5|cap
Ivory Coast|5.80|-4.50|FRA|J|1.0|2|0||1|col
Bouaké|8.50|-5.50|FRA|P|0.5|1|0||0|col
Bamako|12.64|-8.00|FRA|P|1.0|1|0||2|col
Timbuktu|16.77|-3.01|FRA|D|0.3|1|0||1|col
Gao|16.27|-0.04|FRA|D|0.3|1|0||0|col
Kidal|19.50|1.41|FRA|D|0.02|1|0||0|col
Taoudenni|22.68|-4.00|FRA|D|0.001|1|0||0|col
Upper Volta|12.37|-1.52|FRA|P|1.5|1|0||1|col
Bobo-Dioulasso|11.18|-4.30|FRA|P|0.5|1|0||0|col
Gold Coast|5.90|-0.50|GBR|J|0.8|2|0|gold|3|col
Ashanti|6.69|-1.62|GBR|J|0.6|2|0|gold|1|col
Northern Territories|9.40|-0.84|GBR|P|0.4|1|0||0|col
Togoland|7.50|1.10|GER|J|0.8|2|0||2|col
Dahomey|6.70|2.40|FRA|J|0.8|2|0||1|col
North Dahomey|10.00|2.30|FRA|P|0.3|1|0||0|col
Niamey|13.51|2.11|FRA|D|0.4|1|0||1|col
Zinder|13.80|8.99|FRA|D|0.6|1|0||1|col
Agadez|16.97|7.99|FRA|D|0.05|1|0||0|col
Bilma|19.50|12.92|FRA|D|0.005|1|0||0|col
Lagos|6.80|3.60|GBR|J|3|2|0||4|col
Ilorin|8.50|4.55|GBR|P|2|1|0||1|col
Kano|12.00|8.52|GBR|P|5|2|0||3|col
Sokoto|13.06|5.24|GBR|P|2|1|0||1|col
Bornu|11.85|13.16|GBR|D|1|1|0||0|col
Jos Plateau|9.90|8.86|GBR|H|1|1|0||0|col
Iboland|6.46|7.55|GBR|J|3|1|0|coal:1909|1|col
Calabar|5.10|8.32|GBR|J|3|2|0||2|col
# ---- Central Africa ----
Duala|4.05|9.90|GER|J|1|2|0||2|col
Yaoundé|3.87|11.52|GER|J|1|1|0||1|col
Garoua|9.30|13.40|GER|P|0.8|1|0||0|col
East Kamerun|4.58|14.50|GER|J|0.3|1|0||0|col
Río Muni|1.60|10.20|SPA|J|0.1|1|0||0|col
Libreville|0.20|9.70|FRA|J|0.3|2|0||1|col
Upper Ogooué|-1.30|13.00|FRA|J|0.1|1|0||0|col
Brazzaville|-3.50|15.00|FRA|J|0.3|2|0||2|col
Ouesso|1.61|16.05|FRA|J|0.1|1|0||0|col
Bangui|4.60|18.56|FRA|J|0.4|1|0||1|col
Ndélé|8.41|20.65|FRA|P|0.1|1|0||0|col
Bangassou|5.20|23.50|FRA|J|0.1|1|0||0|col
Fort-Lamy|12.13|15.40|FRA|D|0.5|1|0||1|col
Wadai|13.83|20.83|FRA|D|0.4|1|0||0|col
Borkou|17.92|19.11|FRA|D|0.02|1|0||0|col
Tibesti|21.00|17.50|FRA|D|0.005|1|0||0|col
Moundou|8.57|16.08|FRA|P|0.4|1|0||0|col
Léopoldville|-4.80|15.60|BEL|J|1.0|2|0||3|col
Kwango|-5.50|17.80|BEL|J|0.8|1|0||0|col
Équateur|0.05|20.00|BEL|J|1.2|1|0||0|col
Stanleyville|0.52|25.19|BEL|J|1.5|1|0||1|col
Uele|3.20|27.00|BEL|J|0.8|1|0||0|col
Kasai|-5.90|22.42|BEL|J|1.5|1|0||1|col
Maniema|-2.95|25.92|BEL|J|0.6|1|0||0|col
Kivu|-2.00|28.50|BEL|M|1.2|1|0||0|col
Tanganyika|-6.00|28.00|BEL|J|0.4|1|0||0|col
Katanga|-10.50|26.50|BEL|P|0.5|2|0||2|col
Luanda|-9.00|14.00|POR|J|0.6|2|0||3|col
Malanje|-9.54|16.34|POR|P|0.4|1|0||0|col
Benguela|-12.50|14.20|POR|P|0.5|2|0||1|col
Huambo|-12.78|15.74|POR|P|0.8|1|0||0|col
Huíla|-15.50|13.80|POR|D|0.2|1|0||0|col
Moxico|-12.00|21.00|POR|P|0.2|1|0||0|col
Cuando Cubango|-16.00|18.50|POR|P|0.2|1|0||0|col
# ---- East & Southern Africa ----
Addis Ababa|9.03|38.74|ETH|M|1.5|2|0||10|cap
Gondar|12.60|37.47|ETH|M|1.5|2|0||2|
Tigray|13.50|39.47|ETH|M|0.8|2|0||1|
Harar|9.31|42.12|ETH|M|0.8|2|0||2|
Kaffa|7.67|36.83|ETH|M|1.0|1|0||1|
Borana|5.00|39.00|ETH|H|0.5|1|0||0|
Ogaden|6.50|44.00|ETH|D|0.2|1|0||0|
Eritrea|15.32|38.93|ITA|M|0.3|2|0||2|col
Danakil|13.50|41.50|ITA|D|0.02|1|0||0|col
Djibouti|11.59|42.80|FRA|D|0.02|2|0||1|col
British Somaliland|9.80|45.50|GBR|D|0.2|1|0||1|col
Mogadishu|2.50|45.00|ITA|D|0.3|1|0||1|col
Majerteen|8.40|48.48|ITA|D|0.1|1|0||0|col
Jubaland|0.50|42.00|GBR|D|0.1|1|0||0|col
Nairobi|-1.29|36.82|GBR|H|0.5|2|0||2|col
Mombasa|-3.50|39.50|GBR|J|0.3|2|0||2|col
Nyanza|0.00|34.80|GBR|P|0.8|1|0||0|col
Turkana|3.12|35.60|GBR|D|0.1|1|0||0|col
Northern Frontier|1.75|40.06|GBR|D|0.05|1|0||0|col
Kampala|0.35|32.58|GBR|P|2.0|2|0||2|col
Northern Uganda|2.78|32.30|GBR|P|0.5|1|0||0|col
Dar es Salaam|-7.00|38.80|GER|J|1.0|2|0||3|col
Kilimanjaro|-3.37|36.68|GER|M|0.8|2|0||1|col
Mwanza|-2.80|32.90|GER|P|1.0|1|0||1|col
Tabora|-5.02|32.80|GER|P|1.0|1|0||1|col
Dodoma|-6.16|35.75|GER|P|0.5|1|0||0|col
Mbeya|-8.90|33.46|GER|M|0.6|1|0||0|col
Lindi|-10.00|39.20|GER|J|0.6|1|0||0|col
Ruanda-Urundi|-2.50|29.80|GER|H|1.5|1|0||1|col
Madagascar|-18.88|47.51|FRA|H|1.2|2|0||3|col
Diego-Suarez|-13.00|49.20|FRA|H|0.2|2|0||1|col
Majunga|-16.00|46.80|FRA|P|0.3|1|0||0|col
Tamatave|-18.15|49.00|FRA|J|0.3|1|0||0|col
Tuléar|-23.00|44.50|FRA|D|0.3|1|0||0|col
Lourenço Marques|-25.50|32.50|POR|P|0.3|2|0||2|col
Inhambane|-23.00|34.80|POR|P|0.4|1|0||0|col
Beira|-19.50|34.50|POR|S|0.5|2|0||1|col
Tete|-16.16|33.00|POR|P|0.3|1|0||0|col
Quelimane|-17.50|36.50|POR|S|0.8|1|0||0|col
Mozambique|-15.00|39.00|POR|J|1.0|1|0||1|col
Niassa|-13.31|36.50|POR|H|0.2|1|0||0|col
Nyasaland|-15.50|35.00|GBR|H|0.8|2|0||1|col
North Nyasa|-11.46|33.90|GBR|H|0.3|1|0||0|col
Lusaka|-14.45|28.45|GBR|P|0.4|1|0||1|col
Barotseland|-15.25|23.13|GBR|P|0.2|1|0||0|col
North-East Rhodesia|-10.21|31.18|GBR|P|0.3|1|0||0|col
Copperbelt|-12.97|27.50|GBR|F|0.1|1|0||0|col
Salisbury|-17.83|31.05|GBR|P|0.3|2|0|gold|2|col
Matabeleland|-20.15|28.58|GBR|P|0.3|2|0|gold|1|col
Bechuanaland|-22.39|26.71|GBR|D|0.1|1|0||0|col
Kalahari|-22.50|22.00|GBR|D|0.01|1|0||0|col
Ngamiland|-19.50|23.00|GBR|S|0.02|1|0||0|col
Windhoek|-22.56|17.08|GER|D|0.1|2|0||2|col
Lüderitz|-26.65|16.00|GER|D|0.02|1|0|gold:1908|1|col
Ovamboland|-18.00|16.00|GER|P|0.1|1|0||0|col
Gobabis|-22.45|19.50|GER|D|0.02|1|0||0|col
Cape Town|-33.92|18.80|GBR|M|0.5|5|1||6|
Port Elizabeth|-33.50|25.60|GBR|H|0.5|4|0||2|
Transkei|-31.50|28.50|GBR|H|0.6|2|0||1|
Kimberley|-28.73|24.76|GBR|D|0.1|4|1|gold|3|
Northern Cape|-29.50|20.50|GBR|D|0.05|2|0||0|
Mafeking|-25.85|25.64|GBR|D|0.05|2|0||1|
Natal|-29.20|30.60|GBR|H|0.9|4|1|coal|3|
Pretoria|-25.90|28.10|TRA|P|0.6|4|1|gold|10|cap
Pietersburg|-23.90|29.45|TRA|P|0.3|2|0||1|
Lydenburg|-25.40|30.60|TRA|H|0.2|2|0||1|
Bloemfontein|-29.12|26.21|ORA|P|0.2|3|0||8|cap
Kroonstad|-27.65|27.23|ORA|P|0.1|2|0||1|
`;

export interface ProvinceDef {
  name: string;
  lat: number;
  lon: number;
  owner: string;
  terrain: Terrain;
  pop: number;
  dev: number;
  ind: number;
  res: Resource | null;
  resYear: number;
  vp: number;
  capital: boolean;
  colony: boolean;
  cores: string[];
  claims: string[];
}

export type Terrain = 'P' | 'F' | 'H' | 'M' | 'D' | 'J' | 'S' | 'T';
export type Resource = 'coal' | 'iron' | 'oil' | 'gold';

export const TERRAIN_NAMES: Record<Terrain, string> = {
  P: 'Plains', F: 'Forest', H: 'Hills', M: 'Mountains', D: 'Desert', J: 'Jungle', S: 'Marsh', T: 'Tundra',
};

function parse(): ProvinceDef[] {
  const out: ProvinceDef[] = [];
  for (const raw of RAW.split('\n')) {
    const line = raw.trim();
    if (!line || line.startsWith('#')) continue;
    const f = line.split('|');
    if (f.length < 10) throw new Error('bad province line: ' + line);
    const [name, lat, lon, owner, terrain, pop, dev, ind, res, vp, flags = ''] = f;
    const flagList = flags.split(',').map((s) => s.trim()).filter(Boolean);
    const colony = flagList.includes('col');
    const cores: string[] = colony ? [] : [owner];
    const claims: string[] = [];
    for (const fl of flagList) {
      if (fl.startsWith('+')) cores.push(fl.slice(1));
      if (fl.startsWith('~')) claims.push(fl.slice(1));
    }
    let resource: Resource | null = null;
    let resYear = 0;
    if (res) {
      const [r, y] = res.split(':');
      resource = r as Resource;
      resYear = y ? parseInt(y, 10) : 0;
    }
    out.push({
      name,
      lat: parseFloat(lat),
      lon: parseFloat(lon),
      owner,
      terrain: terrain as Terrain,
      pop: parseFloat(pop),
      dev: parseInt(dev, 10),
      ind: parseInt(ind, 10),
      res: resource,
      resYear,
      vp: parseInt(vp, 10),
      capital: flagList.includes('cap'),
      colony,
      cores,
      claims,
    });
  }
  return out;
}

export const PROVINCES: ProvinceDef[] = parse();
