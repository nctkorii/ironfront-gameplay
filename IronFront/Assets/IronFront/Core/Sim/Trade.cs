using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    public enum Good { Oil, Coal, Iron, Goods }

    /// <summary>A trade contract: the exporter delivers every month, the importer pays every month.</summary>
    public sealed class TradeDeal
    {
        public int Id;
        public string Exporter, Importer;
        public Good Good;
        /// <summary>Oil: barrels a month. Coal and iron: shipments (a mining district's monthly surplus). Goods: 1900 dollars of manufactures a month.</summary>
        public double Amount;
        /// <summary>The monthly payment in 1900 dollars (paid at today's prices).</summary>
        public double Price1900;
        /// <summary>Month signed and the month it expires.</summary>
        public int Start, Until;
        /// <summary>Deliveries interrupted (a blockade cuts the sea lanes).</summary>
        public bool Suspended;
        /// <summary>An offer from a computer nation still awaiting the player's answer.</summary>
        public bool Offer;
    }

    public sealed class TradeQuote
    {
        public double Price1900, PriceNow, Fair1900;
        public string Error;
        public bool Accepts;
        public string Reason;
    }

    /// <summary>
    /// International trade in oil, coal, iron ore and manufactures. Contracts feed the national accounts directly:
    /// contracted oil counts towards the importer's supply (and against the exporter's), coal and iron shipments
    /// make good a missing raw material, and imported manufactures add to military production capacity.
    /// </summary>
    public static class Trade
    {
        /// <summary>A month of one coal or iron district's surplus, in 1900 dollars.</summary>
        public const double ShipmentValue1900 = 250_000;

        public static readonly string[] GoodNames = { "Oil", "Coal", "Iron ore", "Manufactures" };

        public static IEnumerable<TradeDeal> Active(GameState g) => g.Trade.Where(d => !d.Offer && !d.Suspended);

        public static double In(GameState g, string tag, Good good) => Active(g).Where(d => d.Importer == tag && d.Good == good).Sum(d => d.Amount);
        public static double Out(GameState g, string tag, Good good) => Active(g).Where(d => d.Exporter == tag && d.Good == good).Sum(d => d.Amount);
        public static double Paid(GameState g, string tag) => Active(g).Where(d => d.Importer == tag).Sum(d => d.Price1900) * Economy.Cpi(g);
        public static double Received(GameState g, string tag) => Active(g).Where(d => d.Exporter == tag).Sum(d => d.Price1900) * Economy.Cpi(g);

        /// <summary>A fair monthly price in 1900 dollars.</summary>
        public static double FairPrice(GameState g, Good good, double amount) => good switch
        {
            Good.Oil => amount * Economy.OilPrice(g) / Math.Max(0.5, Economy.Cpi(g)),
            Good.Coal => amount * ShipmentValue1900,
            Good.Iron => amount * ShipmentValue1900 * 1.2,
            _ => amount * 1.1,
        };

        static int Districts(GameState g, string tag, Resource r) =>
            Q.Owned(g, tag).Count(p => p.Controller == tag && p.Res == r && Economy.ResourceActive(p, g.Date.Y));

        /// <summary>What the exporter can still commit (in the good's units).</summary>
        public static double Spare(GameState g, string tag, Good good)
        {
            var n = g.Nations[tag];
            var a = n.Last ?? new Accounts();
            switch (good)
            {
                case Good.Oil: return Math.Max(0, a.OilProd - a.OilUse);
                case Good.Coal: return Math.Max(0, Districts(g, tag, Resource.Coal) - Out(g, tag, Good.Coal) - (a.MilitaryCapacity > 0 ? 1 : 0));
                case Good.Iron: return Math.Max(0, Districts(g, tag, Resource.Iron) - Out(g, tag, Good.Iron) - (a.MilitaryCapacity > 0 ? 1 : 0));
                default: return Math.Max(0, a.MilitaryCapacity / Math.Max(0.5, Economy.Cpi(g)) * 0.25 - Out(g, tag, Good.Goods));
            }
        }

        /// <summary>How much the importer wants (0 = no need).</summary>
        public static double Need(GameState g, string tag, Good good)
        {
            var a = g.Nations[tag].Last ?? new Accounts();
            switch (good)
            {
                case Good.Oil: return Math.Max(0, a.OilUse - a.OilProd);
                case Good.Coal: return Districts(g, tag, Resource.Coal) + In(g, tag, Good.Coal) == 0 ? 1 : 0;
                case Good.Iron: return Districts(g, tag, Resource.Iron) + In(g, tag, Good.Iron) == 0 ? 1 : 0;
                default: return Q.IsAtWar(g, tag) ? a.MilitaryCapacity / Math.Max(0.5, Economy.Cpi(g)) * 0.3 : 0;
            }
        }

        static bool Connected(GameState g, string a, string b)
        {
            if (!Q.IsBlockaded(g, a) && !Q.IsBlockaded(g, b)) return true;
            // a land frontier keeps trade flowing past a blockade
            return Q.Owned(g, a).Any(p => p.Neighbors.Any(x => g.Provinces[x].Owner == b));
        }

        public static string CanTrade(GameState g, string exporter, string importer)
        {
            if (exporter == importer) return "Choose another nation";
            if (!g.Nations.TryGetValue(exporter, out var e) || !e.Alive || !g.Nations.TryGetValue(importer, out var i) || !i.Alive) return "Invalid";
            if (Q.AtWar(g, exporter, importer)) return "At war";
            if (e.Law(LawCategory.Trade) == "autarky" || i.Law(LawCategory.Trade) == "autarky") return "Autarky forbids foreign contracts";
            if (!Connected(g, exporter, importer)) return "The sea lanes are blockaded";
            return null;
        }

        /// <summary>Price a contract and ask whether the other side would sign. <paramref name="premium"/> is −0.3..+0.5 on the fair price.</summary>
        public static TradeQuote Quote(GameState g, string exporter, string importer, Good good, double amount, double premium, string proposer)
        {
            var q = new TradeQuote { Fair1900 = FairPrice(g, good, amount) };
            premium = Math.Max(-0.3, Math.Min(0.5, premium));
            q.Price1900 = q.Fair1900 * (1 + premium);
            q.PriceNow = q.Price1900 * Economy.Cpi(g);
            if (amount <= 0) { q.Error = "Choose an amount"; return q; }
            q.Error = CanTrade(g, exporter, importer);
            if (q.Error != null) return q;
            double spare = Spare(g, exporter, good);
            if (spare + 1e-6 < amount) { q.Error = $"{Names.Nation(g, exporter)} cannot spare that much {GoodNames[(int)good].ToLower()}"; return q; }
            string other = proposer == exporter ? importer : exporter;
            double rel = Relations.Get(g, exporter, importer);
            if (other == exporter)
            {
                q.Accepts = rel >= -25 && premium >= -0.05 - rel / 400;
                q.Reason = q.Accepts ? "They will sell at this price" : rel < -25 ? "They refuse to deal with us" : "They want a better price";
            }
            else
            {
                double need = Need(g, importer, good);
                q.Accepts = rel >= -25 && (need > 0 || good == Good.Goods) && premium <= 0.1 + rel / 300;
                q.Reason = q.Accepts ? "They will buy at this price" : need <= 0 && good != Good.Goods ? "They have no need of it" : rel < -25 ? "They refuse to deal with us" : "Too expensive for them";
            }
            if (g.Nations.TryGetValue(other, out var on) && on.Tag == g.Player) q.Accepts = true;
            return q;
        }

        public static TradeDeal Sign(GameState g, string exporter, string importer, Good good, double amount, double price1900, int months, bool offer = false)
        {
            var d = new TradeDeal
            {
                Id = g.NextTradeId++, Exporter = exporter, Importer = importer, Good = good, Amount = amount, Price1900 = price1900,
                Start = g.Now, Until = g.Now + Math.Max(3, months), Offer = offer,
            };
            g.Trade.Add(d);
            if (!offer)
            {
                Relations.Add(g, exporter, importer, 5);
                if (exporter == g.Player || importer == g.Player)
                    GameLog.Add(g, $"Trade agreement: {Names.Nation(g, exporter)} sells {Describe(good, amount)} a month to {Names.Nation(g, importer)} for {Fmt.Money(price1900 * Economy.Cpi(g))}.", LogKind.Econ, 0, exporter, importer);
            }
            Cache.TouchMods(g);
            return d;
        }

        public static void Cancel(GameState g, TradeDeal d, string by)
        {
            g.Trade.Remove(d);
            if (by != null)
            {
                Relations.Add(g, d.Exporter, d.Importer, -10);
                if (d.Exporter == g.Player || d.Importer == g.Player)
                    GameLog.Add(g, $"{Names.Nation(g, by)} cancels the {GoodNames[(int)d.Good].ToLower()} contract between {Names.Nation(g, d.Exporter)} and {Names.Nation(g, d.Importer)}.", LogKind.Econ, 0, d.Exporter, d.Importer);
            }
        }

        public static string Describe(Good good, double amount) => good switch
        {
            Good.Oil => Fmt.Num(amount) + " barrels of oil",
            Good.Coal => amount + (amount == 1 ? " shipment" : " shipments") + " of coal",
            Good.Iron => amount + (amount == 1 ? " shipment" : " shipments") + " of iron ore",
            _ => Fmt.Money(amount) + " (1900) of manufactures",
        };

        /// <summary>Expire contracts, break those between enemies, suspend the blockaded, and let good trade warm relations.</summary>
        public static void Monthly(GameState g)
        {
            foreach (var d in g.Trade.ToList())
            {
                bool gone = !g.Nations.TryGetValue(d.Exporter, out var e) || !e.Alive || !g.Nations.TryGetValue(d.Importer, out var i) || !i.Alive;
                if (d.Offer) { if (g.Now - d.Start > 2 || gone) g.Trade.Remove(d); continue; }
                if (gone || Q.AtWar(g, d.Exporter, d.Importer)) { g.Trade.Remove(d); continue; }
                if (g.Now >= d.Until)
                {
                    g.Trade.Remove(d);
                    if (d.Exporter == g.Player || d.Importer == g.Player)
                        GameLog.Add(g, $"The {GoodNames[(int)d.Good].ToLower()} contract between {Names.Nation(g, d.Exporter)} and {Names.Nation(g, d.Importer)} has expired.", LogKind.Econ, 0, d.Exporter, d.Importer);
                    continue;
                }
                d.Suspended = !Connected(g, d.Exporter, d.Importer);
                if (!d.Suspended && Relations.Get(g, d.Exporter, d.Importer) < 40) Relations.Add(g, d.Exporter, d.Importer, 1);
            }
        }

        /// <summary>Computer nations look for oil, coal and iron they lack, and sell what they have to spare.</summary>
        public static void AiMonthly(GameState g, Nation n)
        {
            if (Rand.Next(g) > 0.35 || n.Law(LawCategory.Trade) == "autarky") return;
            foreach (Good good in new[] { Good.Oil, Good.Coal, Good.Iron, Good.Goods })
            {
                double need = Need(g, n.Tag, good);
                if (need <= 0) continue;
                var sellers = Q.Alive(g).Where(x => x.Tag != n.Tag && CanTrade(g, x.Tag, n.Tag) == null && Relations.Get(g, x.Tag, n.Tag) >= -10)
                    .Select(x => (x, spare: Spare(g, x.Tag, good))).Where(t => t.spare > 0)
                    .OrderByDescending(t => Relations.Get(g, t.x.Tag, n.Tag) + Math.Min(40, t.spare / Math.Max(1, need) * 20)).ToList();
                if (sellers.Count == 0) continue;
                var (seller, spare) = sellers[0];
                double amount = good == Good.Oil ? Math.Max(10_000, Math.Round(Math.Min(need, spare) / 10_000) * 10_000)
                              : good == Good.Goods ? Math.Round(Math.Min(need, spare) / 100_000) * 100_000 : 1;
                if (amount <= 0 || amount > spare) continue;
                var q = Quote(g, seller.Tag, n.Tag, good, amount, 0.05, n.Tag);
                if (q.Error != null) continue;
                if (seller.Tag == g.Player)
                {
                    // ask the player — but at most one proposal a month, and not the same nation again within a year
                    if (g.GetFlag("trade_offer_month") == g.Now + 1 || g.GetFlag("trade_offer:" + n.Tag) > g.Now) return;
                    g.Flags["trade_offer_month"] = g.Now + 1;
                    g.Flags["trade_offer:" + n.Tag] = g.Now + 12;
                    var d = Sign(g, seller.Tag, n.Tag, good, amount, q.Price1900, 24, offer: true);
                    g.Pending.Add(new Pending
                    {
                        Id = g.NextPendingId++, Kind = PendingKind.TradeOffer, Title = $"{n.Name} wants to buy {GoodNames[(int)good].ToLower()}", Pic = "trade", Ref = d.Id,
                        Desc = $"{n.Name} offers {Fmt.Money(q.PriceNow)} a month for {Describe(good, amount)} over the next two years.",
                        Options = { new PendingOption { Label = "Sign the contract" }, new PendingOption { Label = "Decline" } },
                    });
                }
                else if (q.Accepts) Sign(g, seller.Tag, n.Tag, good, amount, q.Price1900, 12 + (int)(Rand.Next(g) * 36));
                return;
            }
        }

        public static void AnswerOffer(GameState g, int dealId, bool accept)
        {
            var d = g.Trade.FirstOrDefault(x => x.Id == dealId && x.Offer);
            if (d == null) return;
            if (!accept || CanTrade(g, d.Exporter, d.Importer) != null) { g.Trade.Remove(d); return; }
            d.Offer = false;
            Relations.Add(g, d.Exporter, d.Importer, 5);
            GameLog.Add(g, $"Trade agreement: {Names.Nation(g, d.Exporter)} sells {Describe(d.Good, d.Amount)} a month to {Names.Nation(g, d.Importer)} for {Fmt.Money(d.Price1900 * Economy.Cpi(g))}.", LogKind.Econ, 0, d.Exporter, d.Importer);
            Cache.TouchMods(g);
        }
    }
}
