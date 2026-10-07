using System;
using System.Collections.Generic;
using System.Globalization;

namespace IronFront.Core.Data
{
    public sealed class LeaderDef
    {
        public string Id, Tag, Office, Name, Trait;
        /// <summary>Party (in democracies the voters choose among them); null for soldiers and officials above party.</summary>
        public Ideology? Party;
        public int From, To, Skill;
    }

    /// <summary>
    /// The men who governed and commanded, 1900–1945: heads of government, foreign, finance and interior ministers,
    /// chiefs of the army and navy, and field commanders. Years are those in which each could plausibly hold the post.
    /// Minor nations get cabinets generated from period names.
    /// </summary>
    public static class LeaderData
    {
        public static readonly string[] Offices = { "head", "foreign", "economy", "security", "army", "navy" };

        public static readonly Dictionary<string, string> OfficeNames = new Dictionary<string, string>
        {
            ["head"] = "Head of Government", ["foreign"] = "Foreign Minister", ["economy"] = "Finance Minister",
            ["security"] = "Interior & Security", ["army"] = "Chief of the Army", ["navy"] = "Chief of the Navy", ["general"] = "General",
        };

        public static readonly Dictionary<string, string> TraitNames = new Dictionary<string, string>
        {
            ["statesman"] = "Statesman", ["reformer"] = "Reformer", ["war_leader"] = "War Leader", ["populist"] = "Populist", ["technocrat"] = "Technocrat",
            ["autocrat"] = "Autocrat", ["revolutionary"] = "Revolutionary", ["caretaker"] = "Caretaker", ["appeaser"] = "Appeaser",
            ["diplomat"] = "Master Diplomat", ["hawk"] = "Hawk", ["dove"] = "Conciliator",
            ["financier"] = "Financier", ["industrialist"] = "Industrialist", ["planner"] = "Central Planner", ["economist"] = "Economist",
            ["policeman"] = "Firm Hand", ["police_state"] = "Secret Police", ["liberal"] = "Civil Liberties",
            ["offensive"] = "Offensive Doctrine", ["defensive"] = "Defensive Doctrine", ["mobile"] = "Mobile Warfare", ["organiser"] = "Organiser", ["cavalry"] = "Cavalry Leader",
            ["sea_power"] = "Big-Gun Navy", ["submarine"] = "Submarine Warfare", ["carrier"] = "Naval Aviation",
            ["armour"] = "Armour Commander", ["infantry"] = "Infantry Commander", ["logistics"] = "Logistician", ["siege"] = "Siege Specialist",
        };

        public static readonly string[] PartyNames = { "Liberal", "Conservative", "Socialist", "Nationalist" };

        // TAG|office|name|party (lib/con/soc/nat/-)|from|to|trait[:skill]
        const string Raw = @"
USA|head|William McKinley|con|1897|1901|statesman
USA|head|Theodore Roosevelt|con|1900|1912|reformer
USA|head|William Jennings Bryan|lib|1896|1912|populist
USA|head|Alton B. Parker|lib|1904|1904|caretaker
USA|head|William Howard Taft|con|1908|1913|caretaker
USA|head|Woodrow Wilson|lib|1912|1921|reformer
USA|head|Charles Evans Hughes|con|1916|1916|statesman
USA|head|Warren G. Harding|con|1920|1923|caretaker
USA|head|James M. Cox|lib|1920|1920|reformer
USA|head|Calvin Coolidge|con|1923|1929|economist
USA|head|John W. Davis|lib|1924|1924|statesman
USA|head|Herbert Hoover|con|1928|1933|technocrat
USA|head|Al Smith|lib|1928|1928|populist
USA|head|Franklin D. Roosevelt|lib|1932|1945|war_leader
USA|head|Alf Landon|con|1936|1936|caretaker
USA|head|Wendell Willkie|con|1940|1940|reformer
USA|head|Thomas E. Dewey|con|1944|1948|statesman
USA|head|Harry S. Truman|lib|1945|1953|war_leader
USA|head|Eugene V. Debs|soc|1900|1920|populist
USA|head|Norman Thomas|soc|1928|1948|populist
USA|foreign|John Hay|con|1898|1905|diplomat
USA|foreign|Elihu Root|con|1905|1909|diplomat
USA|foreign|Philander Knox|con|1909|1913|hawk
USA|foreign|William Jennings Bryan|lib|1913|1915|dove
USA|foreign|Robert Lansing|lib|1915|1920|hawk
USA|foreign|Charles Evans Hughes|con|1921|1925|diplomat
USA|foreign|Frank B. Kellogg|con|1925|1929|dove
USA|foreign|Henry L. Stimson|con|1929|1933|hawk
USA|foreign|Cordell Hull|lib|1933|1944|diplomat
USA|foreign|James F. Byrnes|lib|1945|1947|hawk
USA|economy|Lyman Gage|con|1897|1902|financier
USA|economy|Leslie M. Shaw|con|1902|1907|economist
USA|economy|George Cortelyou|con|1907|1909|financier
USA|economy|William G. McAdoo|lib|1913|1918|planner
USA|economy|Carter Glass|lib|1918|1920|financier
USA|economy|Andrew Mellon|con|1921|1932|financier
USA|economy|Henry Morgenthau Jr.|lib|1934|1945|planner
USA|security|John W. Griggs|con|1898|1901|policeman
USA|security|Philander Knox|con|1901|1904|policeman
USA|security|Charles J. Bonaparte|con|1906|1909|policeman
USA|security|A. Mitchell Palmer|lib|1919|1921|police_state
USA|security|J. Edgar Hoover|-|1924|1972|policeman
USA|security|Francis Biddle|lib|1941|1945|liberal
USA|army|Nelson A. Miles|-|1895|1903|cavalry
USA|army|J. Franklin Bell|-|1906|1910|organiser
USA|army|Leonard Wood|-|1910|1914|organiser
USA|army|Peyton C. March|-|1918|1921|organiser
USA|army|John J. Pershing|-|1921|1924|offensive
USA|army|Douglas MacArthur|-|1930|1935|offensive
USA|army|George C. Marshall|-|1939|1945|organiser
USA|army|Dwight D. Eisenhower|-|1945|1948|mobile
USA|navy|George Dewey|-|1900|1917|sea_power
USA|navy|William S. Benson|-|1915|1919|sea_power
USA|navy|William D. Leahy|-|1937|1939|sea_power
USA|navy|Harold R. Stark|-|1939|1942|submarine
USA|navy|Ernest J. King|-|1942|1945|carrier
USA|navy|Chester W. Nimitz|-|1945|1947|carrier
USA|general|John J. Pershing|-|1900|1924|offensive:4
USA|general|Leonard Wood|-|1900|1920|organiser:3
USA|general|Frederick Funston|-|1900|1917|infantry:3
USA|general|Hunter Liggett|-|1910|1921|infantry:3
USA|general|Douglas MacArthur|-|1917|1951|offensive:4
USA|general|George S. Patton|-|1917|1945|armour:5
USA|general|Omar N. Bradley|-|1935|1953|infantry:4
USA|general|Dwight D. Eisenhower|-|1941|1952|logistics:4
USA|general|Mark W. Clark|-|1941|1953|infantry:3
USA|general|Joseph W. Stilwell|-|1935|1946|defensive:3
USA|general|Walter Krueger|-|1938|1946|logistics:3
GBR|head|Lord Salisbury|con|1895|1902|statesman
GBR|head|Arthur Balfour|con|1900|1911|caretaker
GBR|head|Henry Campbell-Bannerman|lib|1900|1908|reformer
GBR|head|H. H. Asquith|lib|1905|1926|reformer
GBR|head|David Lloyd George|lib|1908|1931|war_leader
GBR|head|Bonar Law|con|1911|1923|caretaker
GBR|head|Stanley Baldwin|con|1922|1937|caretaker
GBR|head|Ramsay MacDonald|soc|1911|1935|reformer
GBR|head|Keir Hardie|soc|1900|1915|populist
GBR|head|Neville Chamberlain|con|1937|1940|appeaser
GBR|head|Winston Churchill|con|1939|1955|war_leader
GBR|head|Clement Attlee|soc|1935|1955|reformer
GBR|foreign|Lord Lansdowne|con|1900|1905|diplomat
GBR|foreign|Sir Edward Grey|lib|1905|1916|diplomat
GBR|foreign|Arthur Balfour|con|1916|1919|diplomat
GBR|foreign|Lord Curzon|con|1919|1924|hawk
GBR|foreign|Austen Chamberlain|con|1924|1929|diplomat
GBR|foreign|Arthur Henderson|soc|1929|1931|dove
GBR|foreign|Sir John Simon|lib|1931|1935|dove
GBR|foreign|Anthony Eden|con|1935|1945|diplomat
GBR|foreign|Lord Halifax|con|1938|1940|dove
GBR|foreign|Ernest Bevin|soc|1945|1951|hawk
GBR|economy|Michael Hicks Beach|con|1895|1902|financier
GBR|economy|Austen Chamberlain|con|1903|1905|financier
GBR|economy|David Lloyd George|lib|1908|1915|reformer
GBR|economy|Reginald McKenna|lib|1915|1916|financier
GBR|economy|Winston Churchill|con|1924|1929|financier
GBR|economy|Philip Snowden|soc|1924|1931|economist
GBR|economy|Neville Chamberlain|con|1931|1937|economist
GBR|economy|Kingsley Wood|con|1940|1943|planner
GBR|economy|Hugh Dalton|soc|1945|1947|planner
GBR|security|Matthew White Ridley|con|1895|1902|policeman
GBR|security|Aretas Akers-Douglas|con|1902|1905|policeman
GBR|security|Herbert Gladstone|lib|1905|1910|liberal
GBR|security|Winston Churchill|lib|1910|1911|policeman
GBR|security|Reginald McKenna|lib|1911|1915|policeman
GBR|security|William Joynson-Hicks|con|1924|1929|policeman
GBR|security|Herbert Morrison|soc|1940|1945|policeman
GBR|army|Lord Roberts|-|1900|1904|offensive
GBR|army|William Nicholson|-|1908|1912|organiser
GBR|army|Lord Kitchener|-|1914|1916|organiser
GBR|army|William Robertson|-|1915|1918|defensive
GBR|army|Henry Wilson|-|1918|1922|offensive
GBR|army|Edmund Ironside|-|1939|1940|defensive
GBR|army|Alan Brooke|-|1941|1946|organiser
GBR|navy|John Fisher|-|1904|1915|sea_power
GBR|navy|Prince Louis of Battenberg|-|1912|1914|sea_power
GBR|navy|John Jellicoe|-|1916|1917|sea_power
GBR|navy|David Beatty|-|1919|1927|sea_power
GBR|navy|Dudley Pound|-|1939|1943|submarine
GBR|navy|Andrew Cunningham|-|1943|1946|carrier
GBR|general|Lord Kitchener|-|1900|1916|organiser:4
GBR|general|Douglas Haig|-|1900|1920|offensive:3
GBR|general|Horace Smith-Dorrien|-|1900|1915|defensive:3
GBR|general|Herbert Plumer|-|1900|1919|siege:4
GBR|general|Edmund Allenby|-|1900|1925|cavalry:4
GBR|general|Henry Rawlinson|-|1900|1925|infantry:3
GBR|general|Julian Byng|-|1900|1921|armour:3
GBR|general|Archibald Wavell|-|1914|1947|defensive:3
GBR|general|Bernard Montgomery|-|1914|1946|siege:4
GBR|general|Harold Alexander|-|1914|1946|infantry:4
GBR|general|William Slim|-|1914|1948|logistics:5
GBR|general|Claude Auchinleck|-|1914|1947|defensive:3
GBR|general|Richard O'Connor|-|1914|1945|armour:4
FRA|head|Pierre Waldeck-Rousseau|lib|1899|1902|statesman
FRA|head|Émile Combes|lib|1902|1905|reformer
FRA|head|Maurice Rouvier|lib|1905|1906|financier
FRA|head|Georges Clemenceau|lib|1906|1920|war_leader
FRA|head|Aristide Briand|lib|1909|1932|statesman
FRA|head|Joseph Caillaux|lib|1911|1912|economist
FRA|head|Raymond Poincaré|con|1912|1929|statesman
FRA|head|Jean Jaurès|soc|1900|1914|populist
FRA|head|René Viviani|soc|1914|1915|caretaker
FRA|head|Alexandre Millerand|con|1920|1924|caretaker
FRA|head|Édouard Herriot|lib|1924|1932|reformer
FRA|head|André Tardieu|con|1929|1932|technocrat
FRA|head|Pierre Laval|con|1931|1936|appeaser
FRA|head|Léon Blum|soc|1936|1938|reformer
FRA|head|Édouard Daladier|lib|1933|1940|appeaser
FRA|head|Paul Reynaud|con|1938|1940|war_leader
FRA|head|Philippe Pétain|nat|1940|1944|autocrat
FRA|head|Charles de Gaulle|con|1944|1946|war_leader
FRA|foreign|Théophile Delcassé|lib|1898|1915|diplomat
FRA|foreign|Stéphen Pichon|lib|1906|1920|diplomat
FRA|foreign|Aristide Briand|lib|1925|1932|dove
FRA|foreign|Louis Barthou|con|1934|1934|hawk
FRA|foreign|Yvon Delbos|lib|1936|1938|dove
FRA|foreign|Georges Bonnet|lib|1938|1939|dove
FRA|foreign|Georges Bidault|con|1944|1946|diplomat
FRA|economy|Joseph Caillaux|lib|1899|1926|economist
FRA|economy|Maurice Rouvier|lib|1902|1905|financier
FRA|economy|Louis-Lucien Klotz|lib|1910|1920|financier
FRA|economy|Raymond Poincaré|con|1926|1928|financier
FRA|economy|Vincent Auriol|soc|1936|1937|planner
FRA|economy|Paul Reynaud|con|1938|1940|economist
FRA|security|Pierre Waldeck-Rousseau|lib|1899|1902|policeman
FRA|security|Émile Combes|lib|1902|1905|liberal
FRA|security|Georges Clemenceau|lib|1906|1909|policeman
FRA|security|Louis Malvy|lib|1914|1917|liberal
FRA|security|Albert Sarraut|lib|1926|1936|policeman
FRA|security|Georges Mandel|con|1940|1940|policeman
FRA|army|Joseph Joffre|-|1911|1916|offensive
FRA|army|Robert Nivelle|-|1916|1917|offensive
FRA|army|Philippe Pétain|-|1917|1931|defensive
FRA|army|Maxime Weygand|-|1930|1940|defensive
FRA|army|Maurice Gamelin|-|1931|1940|defensive
FRA|army|Alphonse Juin|-|1944|1947|mobile
FRA|navy|Augustin Boué de Lapeyrère|-|1909|1915|sea_power
FRA|navy|François Darlan|-|1937|1942|sea_power
FRA|general|Joseph Joffre|-|1900|1916|organiser:4
FRA|general|Ferdinand Foch|-|1900|1920|offensive:5
FRA|general|Philippe Pétain|-|1900|1931|defensive:5
FRA|general|Joseph Gallieni|-|1900|1916|logistics:4
FRA|general|Louis Franchet d'Espèrey|-|1900|1921|offensive:4
FRA|general|Charles Mangin|-|1900|1925|offensive:3
FRA|general|Robert Nivelle|-|1910|1917|siege:2
FRA|general|Henri Giraud|-|1914|1944|infantry:3
FRA|general|Charles de Gaulle|-|1935|1946|armour:4
FRA|general|Jean de Lattre de Tassigny|-|1935|1952|infantry:4
FRA|general|Alphonse Juin|-|1935|1952|mobile:4
FRA|general|Philippe Leclerc|-|1940|1947|armour:4
GER|head|Chlodwig zu Hohenlohe|con|1894|1900|caretaker
GER|head|Bernhard von Bülow|con|1900|1909|statesman
GER|head|Theobald von Bethmann Hollweg|con|1909|1917|caretaker
GER|head|Georg von Hertling|con|1917|1918|caretaker
GER|head|Max von Baden|lib|1918|1918|reformer
GER|head|Friedrich Ebert|soc|1918|1925|statesman
GER|head|Philipp Scheidemann|soc|1918|1920|reformer
GER|head|Hermann Müller|soc|1920|1930|reformer
GER|head|Joseph Wirth|con|1921|1922|reformer
GER|head|Wilhelm Cuno|con|1922|1923|technocrat
GER|head|Gustav Stresemann|lib|1923|1929|statesman
GER|head|Wilhelm Marx|con|1923|1928|caretaker
GER|head|Heinrich Brüning|con|1930|1932|economist
GER|head|Franz von Papen|con|1932|1932|caretaker
GER|head|Paul von Hindenburg|con|1925|1934|autocrat
GER|head|Adolf Hitler|nat|1930|1945|autocrat
GER|head|Ernst Thälmann|soc|1925|1933|revolutionary
GER|head|Karl Dönitz|nat|1945|1945|caretaker
GER|foreign|Oswald von Richthofen|con|1900|1906|diplomat
GER|foreign|Alfred von Kiderlen-Wächter|con|1910|1912|hawk
GER|foreign|Gottlieb von Jagow|con|1913|1916|hawk
GER|foreign|Arthur Zimmermann|con|1916|1917|hawk
GER|foreign|Richard von Kühlmann|con|1917|1918|diplomat
GER|foreign|Walther Rathenau|lib|1922|1922|diplomat
GER|foreign|Gustav Stresemann|lib|1923|1929|diplomat
GER|foreign|Konstantin von Neurath|con|1932|1938|diplomat
GER|foreign|Joachim von Ribbentrop|nat|1938|1945|hawk
GER|economy|Max von Thielmann|con|1897|1903|financier
GER|economy|Hermann von Stengel|con|1903|1908|economist
GER|economy|Reinhold Sydow|con|1908|1909|financier
GER|economy|Adolf Wermuth|con|1909|1912|financier
GER|economy|Hermann Kühn|con|1912|1915|economist
GER|economy|Karl Helfferich|con|1915|1917|financier
GER|economy|Walther Rathenau|lib|1914|1915|industrialist
GER|economy|Matthias Erzberger|con|1919|1920|financier
GER|economy|Hjalmar Schacht|con|1923|1937|financier
GER|economy|Walther Funk|nat|1938|1945|planner
GER|economy|Albert Speer|nat|1942|1945|industrialist
GER|security|Arthur von Posadowsky-Wehner|con|1897|1907|policeman
GER|security|Clemens von Delbrück|con|1909|1916|policeman
GER|security|Karl Jarres|con|1923|1925|policeman
GER|security|Carl Severing|soc|1928|1930|liberal
GER|security|Wilhelm Groener|-|1931|1932|policeman
GER|security|Wilhelm Frick|nat|1933|1943|police_state
GER|security|Heinrich Himmler|nat|1943|1945|police_state
GER|army|Alfred von Schlieffen|-|1891|1906|offensive
GER|army|Helmuth von Moltke|-|1906|1914|offensive
GER|army|Erich von Falkenhayn|-|1914|1916|siege
GER|army|Paul von Hindenburg|-|1916|1919|defensive
GER|army|Hans von Seeckt|-|1920|1926|organiser
GER|army|Werner von Fritsch|-|1934|1938|organiser
GER|army|Walther von Brauchitsch|-|1938|1941|offensive
GER|army|Franz Halder|-|1938|1942|mobile
GER|army|Heinz Guderian|-|1944|1945|mobile
GER|navy|Alfred von Tirpitz|-|1897|1916|sea_power
GER|navy|Reinhard Scheer|-|1916|1918|sea_power
GER|navy|Erich Raeder|-|1928|1943|sea_power
GER|navy|Karl Dönitz|-|1936|1945|submarine
GER|general|Alexander von Kluck|-|1900|1916|offensive:3
GER|general|Karl von Bülow|-|1900|1915|infantry:3
GER|general|Paul von Hindenburg|-|1900|1919|defensive:4
GER|general|Erich Ludendorff|-|1910|1918|offensive:5
GER|general|August von Mackensen|-|1900|1920|offensive:5
GER|general|Oskar von Hutier|-|1910|1919|siege:4
GER|general|Paul von Lettow-Vorbeck|-|1910|1920|logistics:4
GER|general|Gerd von Rundstedt|-|1920|1945|infantry:4
GER|general|Erich von Manstein|-|1930|1944|mobile:5
GER|general|Heinz Guderian|-|1930|1945|armour:5
GER|general|Erwin Rommel|-|1935|1944|armour:5
GER|general|Fedor von Bock|-|1920|1942|infantry:3
GER|general|Albert Kesselring|-|1935|1945|defensive:4
GER|general|Walter Model|-|1935|1945|defensive:4
RUS|head|Sergei Witte|con|1900|1906|technocrat
RUS|head|Pyotr Stolypin|con|1906|1911|reformer
RUS|head|Vladimir Kokovtsov|con|1911|1914|economist
RUS|head|Ivan Goremykin|con|1906|1916|caretaker
RUS|head|Georgy Lvov|lib|1917|1917|reformer
RUS|head|Alexander Kerensky|soc|1917|1917|populist
RUS|head|Vladimir Lenin|soc|1917|1924|revolutionary
RUS|head|Joseph Stalin|soc|1922|1953|autocrat
RUS|head|Alexei Rykov|soc|1924|1930|planner
RUS|head|Vyacheslav Molotov|soc|1930|1941|planner
RUS|foreign|Vladimir Lamsdorf|con|1900|1906|diplomat
RUS|foreign|Alexander Izvolsky|con|1906|1910|diplomat
RUS|foreign|Sergei Sazonov|con|1910|1916|hawk
RUS|foreign|Pavel Milyukov|lib|1917|1917|hawk
RUS|foreign|Leon Trotsky|soc|1917|1918|revolutionary
RUS|foreign|Georgy Chicherin|soc|1918|1930|diplomat
RUS|foreign|Maxim Litvinov|soc|1930|1939|diplomat
RUS|foreign|Vyacheslav Molotov|soc|1939|1949|hawk
RUS|economy|Sergei Witte|con|1892|1903|industrialist
RUS|economy|Vladimir Kokovtsov|con|1904|1914|financier
RUS|economy|Pyotr Bark|con|1914|1917|financier
RUS|economy|Grigory Sokolnikov|soc|1922|1926|economist
RUS|economy|Valerian Kuibyshev|soc|1926|1935|planner
RUS|economy|Nikolai Voznesensky|soc|1938|1949|planner
RUS|security|Dmitry Sipyagin|con|1899|1902|police_state
RUS|security|Vyacheslav von Plehve|con|1902|1904|police_state
RUS|security|Pyotr Durnovo|con|1905|1906|police_state
RUS|security|Felix Dzerzhinsky|soc|1917|1926|police_state
RUS|security|Genrikh Yagoda|soc|1934|1936|police_state
RUS|security|Lavrentiy Beria|soc|1938|1953|police_state
RUS|army|Alexei Kuropatkin|-|1898|1904|defensive
RUS|army|Vladimir Sukhomlinov|-|1909|1915|organiser
RUS|army|Mikhail Alekseyev|-|1915|1917|defensive
RUS|army|Alexei Brusilov|-|1917|1917|offensive
RUS|army|Leon Trotsky|-|1918|1925|organiser
RUS|army|Kliment Voroshilov|-|1925|1940|cavalry
RUS|army|Boris Shaposhnikov|-|1937|1942|organiser
RUS|army|Aleksandr Vasilevsky|-|1942|1949|mobile
RUS|navy|Stepan Makarov|-|1900|1904|sea_power
RUS|navy|Ivan Grigorovich|-|1911|1917|sea_power
RUS|navy|Nikolai Kuznetsov|-|1939|1946|submarine
RUS|general|Alexei Kuropatkin|-|1900|1916|defensive:2
RUS|general|Alexei Brusilov|-|1900|1920|offensive:5
RUS|general|Nikolai Yudenich|-|1900|1920|offensive:4
RUS|general|Lavr Kornilov|-|1910|1918|infantry:3
RUS|general|Mikhail Tukhachevsky|-|1918|1937|mobile:5
RUS|general|Semyon Budyonny|-|1918|1945|cavalry:3
RUS|general|Georgy Zhukov|-|1935|1957|armour:5
RUS|general|Konstantin Rokossovsky|-|1935|1949|mobile:5
RUS|general|Ivan Konev|-|1935|1956|offensive:4
RUS|general|Vasily Chuikov|-|1939|1945|defensive:4
ITA|head|Giuseppe Zanardelli|lib|1900|1903|reformer
ITA|head|Giovanni Giolitti|lib|1900|1921|statesman
ITA|head|Sidney Sonnino|con|1906|1910|caretaker
ITA|head|Luigi Luzzatti|lib|1910|1911|economist
ITA|head|Antonio Salandra|con|1914|1916|war_leader
ITA|head|Vittorio Emanuele Orlando|lib|1917|1919|war_leader
ITA|head|Francesco Nitti|lib|1919|1920|economist
ITA|head|Filippo Turati|soc|1900|1926|populist
ITA|head|Ivanoe Bonomi|soc|1921|1945|reformer
ITA|head|Benito Mussolini|nat|1919|1943|autocrat
ITA|head|Pietro Badoglio|con|1943|1944|caretaker
ITA|foreign|Tommaso Tittoni|lib|1903|1909|diplomat
ITA|foreign|Antonino di San Giuliano|con|1910|1914|diplomat
ITA|foreign|Sidney Sonnino|con|1914|1919|hawk
ITA|foreign|Carlo Sforza|lib|1920|1921|diplomat
ITA|foreign|Dino Grandi|nat|1929|1932|diplomat
ITA|foreign|Galeazzo Ciano|nat|1936|1943|hawk
ITA|economy|Paolo Carcano|lib|1900|1906|financier
ITA|economy|Luigi Luzzatti|lib|1903|1906|financier
ITA|economy|Francesco Nitti|lib|1917|1919|economist
ITA|economy|Alberto de' Stefani|nat|1922|1925|economist
ITA|economy|Giuseppe Volpi|nat|1925|1928|industrialist
ITA|security|Giovanni Giolitti|lib|1901|1903|policeman
ITA|security|Luigi Federzoni|nat|1924|1926|police_state
ITA|security|Arturo Bocchini|nat|1926|1940|police_state
ITA|army|Alberto Pollio|-|1908|1914|defensive
ITA|army|Luigi Cadorna|-|1914|1917|offensive
ITA|army|Armando Diaz|-|1917|1921|defensive
ITA|army|Pietro Badoglio|-|1925|1940|organiser
ITA|navy|Paolo Thaon di Revel|-|1913|1919|sea_power
ITA|navy|Domenico Cavagnari|-|1934|1940|sea_power
ITA|general|Luigi Cadorna|-|1900|1917|offensive:2
ITA|general|Armando Diaz|-|1900|1921|defensive:4
ITA|general|Luigi Capello|-|1910|1917|offensive:3
ITA|general|Duke of Aosta|-|1900|1926|defensive:3
ITA|general|Pietro Badoglio|-|1915|1943|organiser:3
ITA|general|Rodolfo Graziani|-|1920|1944|infantry:3
ITA|general|Giovanni Messe|-|1935|1943|defensive:4
JAP|head|Itō Hirobumi|con|1900|1901|statesman
JAP|head|Katsura Tarō|con|1901|1913|war_leader
JAP|head|Saionji Kinmochi|lib|1906|1912|statesman
JAP|head|Yamamoto Gonnohyōe|con|1913|1924|caretaker
JAP|head|Ōkuma Shigenobu|lib|1914|1916|reformer
JAP|head|Terauchi Masatake|con|1916|1918|autocrat
JAP|head|Hara Takashi|lib|1918|1921|reformer
JAP|head|Takahashi Korekiyo|lib|1921|1922|economist
JAP|head|Katō Takaaki|lib|1924|1926|reformer
JAP|head|Tanaka Giichi|con|1927|1929|hawk
JAP|head|Hamaguchi Osachi|lib|1929|1931|economist
JAP|head|Inukai Tsuyoshi|con|1931|1932|statesman
JAP|head|Saitō Makoto|con|1932|1934|caretaker
JAP|head|Okada Keisuke|con|1934|1936|caretaker
JAP|head|Hirota Kōki|nat|1936|1937|autocrat
JAP|head|Fumimaro Konoe|nat|1937|1941|autocrat
JAP|head|Hideki Tōjō|nat|1941|1944|war_leader
JAP|head|Kuniaki Koiso|nat|1944|1945|caretaker
JAP|head|Kantarō Suzuki|con|1945|1945|caretaker
JAP|foreign|Komura Jutarō|con|1901|1911|diplomat
JAP|foreign|Katō Takaaki|lib|1914|1915|hawk
JAP|foreign|Kijūrō Shidehara|lib|1924|1931|dove
JAP|foreign|Yōsuke Matsuoka|nat|1940|1941|hawk
JAP|foreign|Shigenori Tōgō|con|1941|1945|diplomat
JAP|economy|Matsukata Masayoshi|con|1898|1901|financier
JAP|economy|Sone Arasuke|con|1901|1906|financier
JAP|economy|Takahashi Korekiyo|lib|1913|1936|economist
JAP|economy|Inoue Junnosuke|lib|1929|1931|financier
JAP|security|Hara Takashi|lib|1906|1908|policeman
JAP|security|Hiranuma Kiichirō|nat|1923|1940|police_state
JAP|army|Yamagata Aritomo|-|1900|1922|organiser
JAP|army|Ōyama Iwao|-|1899|1905|offensive
JAP|army|Ugaki Kazushige|-|1924|1931|mobile
JAP|army|Araki Sadao|-|1931|1934|offensive
JAP|army|Sugiyama Hajime|-|1940|1944|offensive
JAP|navy|Yamamoto Gonnohyōe|-|1898|1906|sea_power
JAP|navy|Tōgō Heihachirō|-|1905|1909|sea_power
JAP|navy|Katō Tomosaburō|-|1915|1923|sea_power
JAP|navy|Isoroku Yamamoto|-|1939|1943|carrier
JAP|navy|Osami Nagano|-|1941|1944|carrier
JAP|general|Nogi Maresuke|-|1900|1912|siege:3
JAP|general|Ōyama Iwao|-|1900|1916|offensive:4
JAP|general|Kuroki Tamemoto|-|1900|1909|infantry:4
JAP|general|Tomoyuki Yamashita|-|1930|1945|mobile:5
JAP|general|Masaharu Homma|-|1935|1945|infantry:3
JAP|general|Yasuji Okamura|-|1935|1945|infantry:3
JAP|general|Hisaichi Terauchi|-|1935|1945|logistics:3
AUH|head|Ernest von Koerber|con|1900|1904|technocrat
AUH|head|Max Wladimir von Beck|lib|1906|1908|reformer
AUH|head|István Tisza|con|1903|1917|autocrat
AUH|head|Karl von Stürgkh|con|1911|1916|autocrat
AUH|head|Ernst Seidler|con|1917|1918|caretaker
AUH|foreign|Agenor Gołuchowski|con|1895|1906|diplomat
AUH|foreign|Alois Lexa von Aehrenthal|con|1906|1912|hawk
AUH|foreign|Leopold Berchtold|con|1912|1915|hawk
AUH|foreign|Ottokar Czernin|con|1916|1918|dove
AUH|army|Friedrich von Beck-Rzikowsky|-|1881|1906|defensive
AUH|army|Franz Conrad von Hötzendorf|-|1906|1917|offensive
AUH|army|Arthur Arz von Straußenburg|-|1917|1918|defensive
AUH|navy|Rudolf Montecuccoli|-|1904|1913|sea_power
AUH|navy|Anton Haus|-|1913|1917|sea_power
AUH|navy|Miklós Horthy|-|1918|1918|sea_power
AUH|general|Franz Conrad von Hötzendorf|-|1900|1918|offensive:2
AUH|general|Svetozar Boroević|-|1900|1918|defensive:5
AUH|general|Viktor Dankl|-|1900|1918|infantry:3
AUH|general|Hermann Kövess|-|1900|1918|offensive:3
OTT|head|Mehmed Said Pasha|con|1900|1912|caretaker
OTT|head|Kâmil Pasha|lib|1908|1913|statesman
OTT|head|Mahmud Şevket Pasha|nat|1913|1913|autocrat
OTT|head|Said Halim Pasha|nat|1913|1917|caretaker
OTT|head|Talaat Pasha|nat|1913|1918|autocrat
OTT|head|Mustafa Kemal Atatürk|nat|1920|1938|reformer
OTT|head|İsmet İnönü|nat|1923|1950|statesman
OTT|foreign|Tevfik Rüştü Aras|nat|1925|1938|diplomat
OTT|foreign|Şükrü Saracoğlu|nat|1938|1942|dove
OTT|army|Enver Pasha|-|1914|1918|offensive
OTT|army|Fevzi Çakmak|-|1921|1944|defensive
OTT|navy|Cemal Pasha|-|1914|1918|sea_power
OTT|general|Mustafa Kemal|-|1905|1923|defensive:5
OTT|general|Enver Pasha|-|1908|1918|offensive:2
OTT|general|Colmar von der Goltz|-|1909|1916|organiser:4
OTT|general|Otto Liman von Sanders|-|1913|1918|defensive:4
OTT|general|Fevzi Çakmak|-|1900|1944|defensive:3
OTT|general|Kâzım Karabekir|-|1910|1924|offensive:3
CHI|head|Ronglu|con|1900|1903|autocrat
CHI|head|Li Hongzhang|con|1900|1901|statesman
CHI|head|Prince Qing|con|1903|1911|caretaker
CHI|head|Zhang Zhidong|con|1907|1909|reformer
CHI|head|Prince Chun|con|1908|1911|caretaker
CHI|head|Yuan Shikai|con|1911|1916|autocrat
CHI|economy|Liang Qichao|lib|1917|1917|financier
CHI|head|Li Yuanhong|lib|1916|1923|caretaker
CHI|head|Duan Qirui|nat|1916|1926|autocrat
CHI|head|Xu Shichang|con|1918|1922|caretaker
CHI|head|Cao Kun|con|1923|1924|autocrat
CHI|head|Zhang Zuolin|con|1926|1928|autocrat
CHI|foreign|Li Hongzhang|con|1900|1901|diplomat
CHI|foreign|Prince Qing|con|1901|1911|dove
CHI|foreign|Lu Zhengxiang|lib|1912|1920|diplomat
CHI|foreign|Cao Rulin|con|1915|1919|dove
CHI|foreign|Wellington Koo|lib|1920|1928|diplomat
CHI|economy|Sheng Xuanhuai|con|1900|1911|industrialist
CHI|economy|Zaize|con|1907|1911|financier
CHI|economy|Zhou Xuexi|con|1912|1920|industrialist
CHI|economy|Liang Shiyi|con|1912|1922|financier
CHI|security|Yuan Shikai|con|1901|1908|policeman
CHI|security|Zhao Bingjun|con|1912|1914|police_state
CHI|security|Xu Shuzheng|nat|1917|1925|policeman
CHI|army|Ronglu|-|1900|1903|organiser
CHI|army|Yuan Shikai|-|1903|1909|organiser
CHI|army|Tieliang|-|1906|1910|defensive
CHI|army|Yinchang|-|1910|1912|defensive
CHI|army|Duan Qirui|-|1912|1920|organiser
CHI|army|Wu Peifu|-|1920|1926|offensive
CHI|navy|Sa Zhenbing|-|1900|1926|sea_power
CHI|navy|Zaixun|-|1909|1911|sea_power
CHI|general|Nie Shicheng|-|1900|1900|infantry:2
CHI|general|Dong Fuxiang|-|1900|1901|cavalry:2
CHI|general|Song Qing|-|1900|1902|defensive:2
CHI|general|Ma Yukun|-|1900|1908|infantry:2
CHI|general|Yuan Shikai|-|1900|1911|organiser:3
CHI|general|Zhang Xun|-|1900|1917|defensive:2
CHI|general|Feng Guozhang|-|1905|1919|infantry:3
CHI|general|Duan Qirui|-|1905|1920|organiser:3
CHI|general|Duan Zhigui|-|1910|1920|defensive:2
CHI|general|Cao Kun|-|1906|1924|infantry:2
CHI|general|Xu Shuzheng|-|1914|1925|offensive:3
CHI|general|Wu Peifu|-|1914|1927|offensive:4
CHI|general|Sun Chuanfang|-|1920|1927|infantry:3
CHI|general|Zhang Zongchang|-|1922|1928|cavalry:2
KMT|head|Sun Yat-sen|nat|1911|1925|revolutionary
KMT|head|Huang Xing|nat|1911|1916|war_leader
KMT|head|Song Jiaoren|lib|1912|1913|reformer
KMT|head|Hu Hanmin|nat|1925|1931|statesman
KMT|head|Wang Jingwei|nat|1925|1938|appeaser
KMT|head|Chiang Kai-shek|nat|1926|1975|autocrat
KMT|head|Lin Sen|nat|1931|1943|caretaker
KMT|head|Sun Fo|lib|1931|1948|reformer
KMT|head|Li Zongren|nat|1948|1949|caretaker
KMT|foreign|Wang Chonghui|lib|1912|1937|diplomat
KMT|foreign|Eugene Chen|nat|1926|1932|hawk
KMT|foreign|Wang Zhengting|lib|1928|1931|diplomat
KMT|foreign|Wellington Koo|lib|1931|1946|diplomat
KMT|foreign|Song Ziwen|lib|1941|1945|diplomat
KMT|foreign|Wang Shijie|lib|1945|1948|dove
KMT|economy|Liao Zhongkai|nat|1923|1925|economist
KMT|economy|Song Ziwen|lib|1928|1933|financier
KMT|economy|Kong Xiangxi|con|1933|1944|financier
KMT|economy|Weng Wenhao|lib|1935|1948|industrialist
KMT|economy|Yu Hongjun|lib|1944|1948|economist
KMT|security|Chen Qimei|nat|1911|1916|policeman
KMT|security|Chen Lifu|nat|1928|1949|police_state
KMT|security|Dai Li|nat|1932|1946|police_state
KMT|army|Huang Xing|-|1911|1916|organiser
KMT|army|Chiang Kai-shek|-|1924|1949|organiser
KMT|army|He Yingqin|-|1930|1948|defensive
KMT|army|Bai Chongxi|-|1946|1949|mobile
KMT|army|Chen Cheng|-|1946|1949|organiser
KMT|navy|Chen Shaokuan|-|1928|1945|sea_power
KMT|navy|Gui Yongqing|-|1948|1952|sea_power
KMT|general|Huang Xing|-|1911|1916|infantry:3
KMT|general|Cai E|-|1911|1916|defensive:4
KMT|general|Chen Jiongming|-|1917|1922|infantry:3
KMT|general|Xu Chongzhi|-|1917|1925|infantry:2
KMT|general|Chiang Kai-shek|-|1924|1949|organiser:3
KMT|general|Li Zongren|-|1926|1949|defensive:4
KMT|general|Bai Chongxi|-|1926|1949|mobile:5
KMT|general|Xue Yue|-|1926|1949|defensive:5
KMT|general|Zhang Fakui|-|1926|1949|offensive:4
KMT|general|Chen Cheng|-|1930|1949|organiser:3
KMT|general|Tang Enbo|-|1930|1949|infantry:3
KMT|general|Hu Zongnan|-|1930|1949|infantry:2
KMT|general|Gu Zhutong|-|1930|1949|logistics:2
KMT|general|Zhang Zizhong|-|1930|1940|defensive:4
KMT|general|Wei Lihuang|-|1935|1949|infantry:3
KMT|general|Fu Zuoyi|-|1937|1949|defensive:4
KMT|general|Sun Liren|-|1937|1949|infantry:5
KMT|general|Du Yuming|-|1937|1949|armour:3
CCP|head|Chen Duxiu|soc|1921|1927|revolutionary
CCP|head|Qu Qiubai|soc|1927|1928|revolutionary
CCP|head|Li Lisan|soc|1928|1930|revolutionary
CCP|head|Bo Gu|soc|1931|1935|caretaker
CCP|head|Zhang Wentian|soc|1935|1943|caretaker
CCP|head|Mao Zedong|soc|1935|1976|revolutionary
CCP|foreign|Zhou Enlai|soc|1927|1976|diplomat
CCP|economy|Mao Zemin|soc|1931|1943|planner
CCP|economy|Chen Yun|soc|1935|1976|planner
CCP|security|Deng Fa|soc|1931|1937|police_state
CCP|security|Kang Sheng|soc|1937|1949|police_state
CCP|army|Zhu De|-|1928|1954|organiser
CCP|army|Peng Dehuai|-|1937|1954|offensive
CCP|general|Zhu De|-|1927|1954|infantry:4
CCP|general|He Long|-|1927|1954|infantry:3
CCP|general|Ye Ting|-|1927|1946|infantry:4
CCP|general|Peng Dehuai|-|1928|1954|offensive:5
CCP|general|Chen Yi|-|1928|1954|infantry:4
CCP|general|Lin Biao|-|1930|1971|mobile:5
CCP|general|Liu Bocheng|-|1930|1954|offensive:5
CCP|general|Xu Xiangqian|-|1931|1954|infantry:4
CCP|general|Zhang Guotao|-|1931|1938|infantry:3
CCP|general|Su Yu|-|1934|1954|mobile:5
CCP|general|Nie Rongzhen|-|1937|1954|organiser:3
FNG|head|Zhang Zuolin|con|1916|1928|autocrat
FNG|head|Zhang Xueliang|nat|1928|1936|reformer
FNG|army|Yang Yuting|-|1920|1929|organiser
FNG|general|Zhang Zuolin|-|1916|1928|cavalry:3
FNG|general|Zhang Zuoxiang|-|1916|1931|defensive:2
FNG|general|Guo Songling|-|1920|1925|offensive:4
FNG|general|Zhang Xueliang|-|1925|1936|mobile:3
FNG|general|Wan Fulin|-|1925|1937|infantry:2
ZHI|head|Feng Guozhang|con|1916|1919|caretaker
ZHI|head|Cao Kun|con|1919|1924|autocrat
ZHI|head|Wu Peifu|con|1924|1927|war_leader
ZHI|head|Sun Chuanfang|con|1925|1927|autocrat
ZHI|general|Wu Peifu|-|1916|1927|offensive:4
ZHI|general|Sun Chuanfang|-|1920|1927|infantry:3
ZHI|general|Qi Xieyuan|-|1920|1926|defensive:2
ZHI|general|Xiao Yaonan|-|1920|1926|infantry:2
ANH|head|Duan Qirui|nat|1916|1926|autocrat
ANH|army|Xu Shuzheng|-|1917|1925|offensive
ANH|general|Xu Shuzheng|-|1917|1925|offensive:3
ANH|general|Duan Zhigui|-|1917|1920|infantry:2
ANH|general|Lu Yongxiang|-|1917|1925|defensive:2
SHX|head|Yan Xishan|con|1911|1949|reformer
SHX|general|Shang Zhen|-|1920|1937|infantry:2
SHX|general|Xu Yongchang|-|1920|1937|organiser:2
SHX|general|Fu Zuoyi|-|1926|1949|defensive:4
GXI|head|Lu Rongting|con|1916|1921|autocrat
GXI|head|Li Zongren|nat|1925|1949|reformer
GXI|general|Lu Rongting|-|1911|1924|infantry:2
GXI|general|Li Zongren|-|1922|1949|defensive:4
GXI|general|Bai Chongxi|-|1922|1949|mobile:5
GXI|general|Huang Shaohong|-|1922|1930|infantry:3
YUN|head|Cai E|nat|1915|1916|war_leader
YUN|head|Tang Jiyao|con|1916|1927|autocrat
YUN|head|Long Yun|con|1927|1945|autocrat
YUN|general|Cai E|-|1911|1916|defensive:4
YUN|general|Tang Jiyao|-|1913|1927|infantry:2
YUN|general|Long Yun|-|1927|1945|infantry:2
YUN|general|Lu Han|-|1930|1949|infantry:2
SZC|head|Liu Xiang|con|1920|1938|autocrat
SZC|head|Liu Wenhui|con|1920|1949|autocrat
SZC|general|Liu Xiang|-|1920|1938|infantry:3
SZC|general|Yang Sen|-|1920|1949|infantry:2
SZC|general|Deng Xihou|-|1920|1949|defensive:2
GMJ|head|Feng Yuxiang|soc|1924|1930|populist
GMJ|general|Feng Yuxiang|-|1916|1930|organiser:4
GMJ|general|Song Zheyuan|-|1924|1940|defensive:3
GMJ|general|Sun Lianzhong|-|1924|1949|infantry:3
GMJ|general|Han Fuju|-|1924|1938|infantry:2
MAC|head|Ma Qi|con|1912|1931|autocrat
MAC|head|Ma Bufang|con|1931|1949|autocrat
MAC|general|Ma Zhongying|-|1928|1934|cavalry:4
MAC|general|Ma Bufang|-|1928|1949|cavalry:4
MAC|general|Ma Hongkui|-|1928|1949|cavalry:3
XNJ|head|Yang Zengxin|con|1912|1928|autocrat
XNJ|head|Jin Shuren|con|1928|1933|autocrat
XNJ|head|Sheng Shicai|soc|1933|1944|autocrat
XNJ|general|Sheng Shicai|-|1930|1944|infantry:2
MAN|head|Zheng Xiaoxu|con|1932|1935|caretaker
MAN|head|Zhang Jinghui|con|1935|1945|caretaker
MAN|general|Xi Qia|-|1932|1945|infantry:1
MNG|head|Prince De|nat|1936|1945|autocrat
MNG|general|Li Shouxin|-|1936|1945|cavalry:2
RNG|head|Wang Jingwei|nat|1940|1944|appeaser
RNG|head|Chen Gongbo|nat|1944|1945|caretaker
RNG|economy|Zhou Fohai|nat|1940|1945|financier
ETR|head|Khoja Niyaz|nat|1933|1934|revolutionary
ETR|head|Elihan Tore|nat|1944|1946|revolutionary
ETR|head|Ehmetjan Qasimi|soc|1946|1949|revolutionary
MON|head|Bogd Khan|con|1911|1924|caretaker
MON|head|Damdin Sukhbaatar|soc|1921|1923|revolutionary
MON|head|Khorloogiin Choibalsan|soc|1928|1952|autocrat
MON|general|Khatanbaatar Magsarjav|-|1912|1927|cavalry:3
TIB|head|13th Dalai Lama|con|1912|1933|reformer
TIB|head|Reting Rinpoche|con|1934|1941|caretaker
TIB|general|Tsarong Dzasa|-|1913|1930|organiser:2
KOR|head|Emperor Gojong|con|1897|1907|caretaker
KOR|head|Yi Wan-yong|con|1905|1910|appeaser
JAP|general|Kodama Gentaro|-|1900|1906|logistics:5
JAP|general|Oku Yasukata|-|1900|1911|infantry:3
JAP|general|Nozu Michitsura|-|1900|1908|infantry:3
JAP|general|Kamio Mitsuomi|-|1910|1916|siege:3
JAP|general|Ishiwara Kanji|-|1928|1941|mobile:4
JAP|general|Itagaki Seishiro|-|1931|1945|offensive:3
JAP|general|Doihara Kenji|-|1931|1945|infantry:2
JAP|general|Matsui Iwane|-|1935|1938|infantry:2
JAP|general|Hata Shunroku|-|1937|1945|infantry:3
JAP|general|Umezu Yoshijiro|-|1934|1945|organiser:3
RUS|general|Yevgeni Alekseyev|-|1900|1905|organiser:1
RUS|general|Nikolai Linevich|-|1900|1906|infantry:2
RUS|general|Anatoly Stessel|-|1900|1905|defensive:1
RUS|general|Roman Kondratenko|-|1900|1904|defensive:4
RUS|general|Vasily Blyukher|-|1921|1938|offensive:4
RUS|general|Rodion Malinovsky|-|1941|1957|mobile:5
GBR|general|Alfred Gaselee|-|1900|1906|infantry:3
GBR|general|Orde Wingate|-|1940|1944|mobile:4
USA|general|Arthur MacArthur|-|1900|1902|infantry:3
USA|general|Claire Chennault|-|1937|1945|logistics:3
SPA|head|Antonio Maura|con|1903|1921|reformer
SPA|head|José Canalejas|lib|1910|1912|reformer
SPA|head|Eduardo Dato|con|1913|1921|caretaker
SPA|head|Miguel Primo de Rivera|nat|1923|1930|autocrat
SPA|head|Manuel Azaña|lib|1931|1936|reformer
SPA|head|Francisco Largo Caballero|soc|1936|1937|revolutionary
SPA|head|Juan Negrín|soc|1937|1939|war_leader
SPA|head|Francisco Franco|nat|1936|1975|autocrat
SPA|general|Francisco Franco|-|1920|1975|infantry:4
SPA|general|Emilio Mola|-|1920|1937|offensive:3
SPA|general|Vicente Rojo|-|1930|1939|defensive:4
POL|head|Józef Piłsudski|nat|1918|1935|autocrat
POL|head|Ignacy Paderewski|con|1919|1919|statesman
POL|head|Władysław Sikorski|lib|1922|1943|war_leader
POL|foreign|Józef Beck|nat|1932|1939|hawk
POL|army|Edward Rydz-Śmigły|-|1935|1939|defensive
POL|general|Józef Piłsudski|-|1914|1935|cavalry:4
POL|general|Władysław Anders|-|1930|1946|cavalry:3
";

        public static readonly List<LeaderDef> All = new List<LeaderDef>();
        public static readonly Dictionary<string, LeaderDef> ById = new Dictionary<string, LeaderDef>();
        static bool _loaded;

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            foreach (var line in Raw.Split('\n'))
            {
                var l = line.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                var f = l.Split('|');
                if (f.Length < 7) continue;
                var tr = f[6].Split(':');
                var d = new LeaderDef
                {
                    Tag = f[0], Office = f[1], Name = f[2], Party = ParseParty(f[3]),
                    From = int.Parse(f[4], CultureInfo.InvariantCulture), To = int.Parse(f[5], CultureInfo.InvariantCulture),
                    Trait = tr[0], Skill = tr.Length > 1 ? int.Parse(tr[1], CultureInfo.InvariantCulture) : 0,
                };
                d.Id = d.Tag + ":" + d.Office + ":" + d.Name;
                if (ById.ContainsKey(d.Id)) continue;
                All.Add(d);
                ById[d.Id] = d;
            }
        }

        static Ideology? ParseParty(string s) => s switch
        {
            "lib" => Ideology.Lib,
            "con" => Ideology.Con,
            "soc" => Ideology.Soc,
            "nat" => Ideology.Nat,
            _ => (Ideology?)null,
        };

        // ---- generated cabinets for the smaller nations ----------------------------------------------

        static readonly Dictionary<string, (string[] first, string[] last)> Pools = new Dictionary<string, (string[], string[])>
        {
            ["en"] = (new[] { "John", "William", "Robert", "James", "Arthur", "Edward", "Thomas", "George", "Henry", "Charles" },
                      new[] { "Macdonald", "Bennett", "Fraser", "Hughes", "Ward", "Scullin", "Lyons", "Menzies", "Curtin", "Smuts", "Hertzog", "Cosgrave", "Laurier", "Borden", "King" }),
            ["ger"] = (new[] { "Hendrik", "Pieter", "Johan", "Karl", "Gustaf", "Hjalmar", "Thorvald", "Frederik", "Emil", "Jan" },
                       new[] { "de Vries", "Colijn", "Ruys", "Branting", "Hansson", "Stauning", "Nygaardsvold", "Michelsen", "Motta", "Musy", "Kuyper", "Lindman", "Zahle", "Madsen" }),
            ["rom"] = (new[] { "José", "Juan", "Manuel", "Carlos", "António", "Afonso", "Luis", "Julio", "Hipólito", "Getúlio" },
                       new[] { "Batlle", "Yrigoyen", "Alessandri", "Vargas", "Salazar", "Costa", "Madero", "Carranza", "Obregón", "Cárdenas", "Leguía", "Justo", "Ibáñez", "Gómez" }),
            ["sla"] = (new[] { "Nikola", "Stefan", "Milan", "Aleksandar", "Tomáš", "Edvard", "Vasil", "Ion", "Ionel", "Karel" },
                       new[] { "Pašić", "Stamboliyski", "Masaryk", "Beneš", "Brătianu", "Maniu", "Radić", "Stojadinović", "Švehla", "Kramář", "Averescu", "Radoslavov" }),
            ["gre"] = (new[] { "Eleftherios", "Dimitrios", "Georgios", "Ioannis", "Andreas", "Nikolaos" },
                       new[] { "Venizelos", "Gounaris", "Metaxas", "Kondylis", "Tsaldaris", "Theotokis", "Rallis" }),
            ["de"] = (new[] { "Karl", "Friedrich", "Wilhelm", "Otto", "Ernst", "Heinrich", "Hans", "Georg", "Hermann", "Ludwig" },
                      new[] { "von Berg", "Richter", "von Arnim", "Schulze", "von Kessel", "Hoffmann", "von Stein", "Becker", "von Loebell", "Wagner", "von Rheinbaben", "Keller" }),
            ["fr"] = (new[] { "Louis", "Pierre", "Henri", "Georges", "Jules", "Paul", "Maurice", "Émile", "Joseph", "André" },
                      new[] { "Dubois", "Lefèvre", "Moreau", "Laurent", "Girard", "Bonnet", "Rousseau", "Mercier", "Fontaine", "Chevalier", "Garnier", "Perrin" }),
            ["it"] = (new[] { "Giovanni", "Giuseppe", "Luigi", "Antonio", "Francesco", "Carlo", "Vittorio", "Paolo", "Enrico", "Alberto" },
                      new[] { "Rossi", "Bianchi", "Ferrari", "Esposito", "Romano", "Colombo", "Ricci", "Marino", "Greco", "Bruno", "Gallo", "Conti" }),
            ["ru"] = (new[] { "Nikolai", "Sergei", "Pyotr", "Alexei", "Ivan", "Dmitry", "Vladimir", "Mikhail", "Grigory", "Andrei" },
                      new[] { "Ivanov", "Petrov", "Sokolov", "Volkov", "Orlov", "Kuznetsov", "Lebedev", "Morozov", "Pavlov", "Semyonov", "Golitsyn", "Obolensky" }),
            ["jp"] = (new[] { "Hiroshi", "Takeshi", "Kenji", "Masao", "Ichirō", "Saburō", "Shigeru", "Tadashi", "Yoshio", "Kōichi" },
                      new[] { "Tanaka", "Suzuki", "Watanabe", "Yamada", "Nakamura", "Kobayashi", "Katō", "Yoshida", "Matsumoto", "Inoue", "Kimura", "Hayashi" }),
            ["tr"] = (new[] { "Mehmed", "Ahmed", "Mustafa", "Hüseyin", "Hasan", "İsmail", "Halil", "Rıza", "Kâzım", "Cemal" },
                      new[] { "Pasha", "Bey", "Efendi", "Rauf", "Nazım", "Şükrü", "Fethi", "Hilmi", "Refet", "Adnan" }),
            ["zh"] = (new[] { "Wang", "Li", "Zhang", "Liu", "Chen", "Yang", "Zhao", "Huang", "Zhou", "Wu" },
                      new[] { "Shiqi", "Tingfang", "Zhijiang", "Yuanhong", "Qichao", "Kunshan", "Jingwei", "Zhongkai", "Hanmin", "Yixian" }),
            ["ko"] = (new[] { "Kim", "Yi", "Pak", "Choe", "Chong", "Kang", "Cho", "Yun", "Chang", "Im" },
                      new[] { "Ok-gyun", "Wan-yong", "Chae-pil", "Chang-ho", "Kyu-sik", "Sung-man", "Ku", "Chun-yong", "Pong-chang", "Il-sung" }),
            ["mn"] = (new[] { "Damdin", "Tserendorj", "Bodoo", "Dogsom", "Genden", "Amar", "Dashi", "Jamyang", "Togtokh", "Sonom" },
                      new[] { "Bavuu", "Namnansuren", "Sanjaa", "Bat-Ochir", "Dorj", "Gombo", "Tseveen", "Luvsan", "Batbayar", "Choijil" }),
            ["asi"] = (new[] { "Chao", "Prince", "Phraya", "Reza", "Ahmad", "Mohammed", "Abdul", "Haile", "Faisal", "Ali" },
                       new[] { "Phahon", "Pibulsonggram", "Pahlavi", "Qavam", "Pasha", "Selassie", "al-Said", "Khan", "Rashid", "Zaghloul", "Sidqi" }),
        };

        static string Culture(string tag) => tag switch
        {
            "GBR" or "USA" or "CAN" or "AST" or "NZL" or "SAF" or "IRE" or "LIB" => "en",
            "GER" or "AUS" or "AUH" => "de",
            "FRA" => "fr",
            "ITA" => "it",
            "RUS" or "UKR" => "ru",
            "JAP" => "jp",
            "OTT" or "TUR" => "tr",
            "CHI" or "MAN" or "KMT" or "CCP" or "ANH" or "ZHI" or "FNG" or "SHX" or "GXI" or "YUN" or "SZC" or "GMJ" or "MAC" or "XNJ" or "RNG" => "zh",
            "KOR" or "NKO" or "SKO" => "ko",
            "MON" or "MNG" or "TUV" or "TIB" => "mn",
            "NET" or "BEL" or "LUX" or "SWE" or "NOR" or "DEN" or "SWI" or "FIN" or "HUN" => "ger",
            "SPA" or "POR" or "MEX" or "ARG" or "BRA" or "CHL" or "COL" or "PER" or "VEN" or "URU" or "PAR" or "BOL" or "ECU" or "CUB" or "GUA" or "HON" or "NIC" or "ELS" or "COS" or "PAN" or "DOM" or "HAI" => "rom",
            "SER" or "BUL" or "ROM" or "CZE" or "YUG" or "MNT" or "LAT" or "LIT" or "EST" => "sla",
            "GRE" or "ALB" => "gre",
            _ => "asi",
        };

        static int Hash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        /// <summary>A plausible office-holder for a nation without a historical roster (changes every eight years).</summary>
        public static LeaderDef Generated(string tag, string office, int year, Ideology party)
        {
            var (first, last) = Pools[Culture(tag.Length > 3 ? tag.Substring(0, 3) : tag)];
            int era = (year - 1896) / 8;
            int h = Hash(tag + office + era + (int)party);
            var d = new LeaderDef
            {
                Tag = tag, Office = office, Party = office == "army" || office == "navy" || office == "general" ? (Ideology?)null : party,
                Name = first[h % first.Length] + " " + last[(h / 7) % last.Length], From = 1896 + era * 8, To = 1896 + era * 8 + 11,
                Trait = office switch
                {
                    "head" => new[] { "statesman", "reformer", "caretaker", "populist" }[h % 4],
                    "foreign" => new[] { "diplomat", "dove", "hawk" }[h % 3],
                    "economy" => new[] { "financier", "economist", "industrialist" }[h % 3],
                    "security" => new[] { "policeman", "liberal" }[h % 2],
                    "army" => new[] { "defensive", "organiser", "offensive" }[h % 3],
                    "navy" => "sea_power",
                    _ => new[] { "infantry", "defensive", "offensive", "logistics" }[h % 4],
                },
                Skill = office == "general" ? 1 + h % 3 : 0,
            };
            d.Id = "gen:" + tag + ":" + office + ":" + era + ":" + (int)party;
            return d;
        }
    }
}
