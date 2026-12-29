using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Springans", "AI_Springans")]
    public class SpringansExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Ratpier = 78872731; // Zoodiac Ratpier
            public const int Fraktall = 87209160; // Tri-Brigade Fraktall
            public const int Kitt = 56196385; // Tri-Brigade Kitt
            public const int Nervall = 14816857; // Tri-Brigade Nervall
            public const int Kerass = 50810455; // Tri-Brigade Kerass
            public const int SpringKitt = 19304410; // Tri-Brigade Springans Kitt
            public const int Captain = 29601381; // Springans Captain Sargas
            public const int Rockey = 20424878; // Springans Rockey
            public const int Brothers = 67436768; // Springans Brothers
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Barrage = 46060017; // Zoodiac Barrage
            public const int Tenki = 57103969; // Fire Formation - Tenki
            public const int Hammer = 92269002; // Tri-Brigade Hammer
            public const int Watch = 23499963; // Springans Watch
            public const int Booty = 7496001; // Springans Booty
            public const int Golgonda = 60884672; // Great Sand Sea - Gold Golgonda
            public const int Tally = 9175957; // Tally-ho! Springans

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Drident = 48905153; // Zoodiac Drident
            public const int Tigermortar = 11510448; // Zoodiac Tigermortar
            public const int Broadbull = 85115440; // Zoodiac Broadbull
            public const int Ferrijit = 26847978; // Tri-Brigade Ferrijit the Barren Blossom
            public const int Bearbrumm = 47163170; // Tri-Brigade Bearbrumm the Rampant Rampager
            public const int Shuraig = 99726621; // Tri-Brigade Shuraig the Ominous Omen
            public const int Elf = 27381364; // Spright Elf
            public const int Merrymaker = 48285768; // Springans Merrymaker
            public const int Champion = 11132674; // Gigantic "Champion" Sargas
            public const int GungHo = 4079728; // Gung-Ho! Springans!
            public const int Twins = 45852939; // Eclipse Twins
            public const int Zexal = 41522092; // Number F0: Utopic Future Zexal

            // Other card references
            public const int SpiritDragon = 59822133; // Blue-Eyes Spirit Dragon
            public const int Necrovalley = 47355498; // Necrovalley
            public const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao
            public const int Dragite = 9464441; // Adamancipator Risen - Dragite
            public const int Qixing = 47710198; // Swordsoul Sinister Sovereign - Qixing Longyuan
            public const int Chengying = 96633955; // Swordsoul Supreme Sovereign - Chengying
            public const int Magia = 12381100; // Dragon Master Magia
            public const int Tyrant = 11443677; // Blue-Eyes Tyrant Dragon
            public const int Sifr = 26268488; // Stardust Sifr Divine Dragon
            public const int Majesty = 43219114; // Majesty of the White Dragons
            public const int BlueEyes = 89631139; // Blue-Eyes White Dragon
        }

        private static readonly int[] MainList =
        {
            CardId.Ratpier, CardId.Ratpier, CardId.Ratpier, CardId.Barrage, CardId.Tenki,
            CardId.Tenki, CardId.Tenki, CardId.Fraktall, CardId.Fraktall, CardId.Fraktall,
            CardId.Kitt, CardId.Kitt, CardId.Nervall, CardId.Nervall, CardId.Kerass,
            CardId.Hammer, CardId.Hammer, CardId.SpringKitt, CardId.SpringKitt, CardId.Captain,
            CardId.Rockey, CardId.Rockey, CardId.Brothers, CardId.Watch, CardId.Watch,
            CardId.Watch, CardId.Booty, CardId.Booty, CardId.Booty, CardId.Golgonda,
            CardId.Golgonda, CardId.Golgonda, CardId.Tally, CardId.Tally, CardId.Regulus,
            CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence
        };

        private static readonly int[] ExtraList =
        {
            CardId.Drident, CardId.Tigermortar, CardId.Broadbull, CardId.Ferrijit, CardId.Bearbrumm,
            CardId.Bearbrumm, CardId.Shuraig, CardId.Shuraig, CardId.Elf, CardId.Merrymaker,
            CardId.Merrymaker, CardId.Champion, CardId.GungHo, CardId.Twins, CardId.Zexal
        };

        private static readonly int[] SpringCost =
        {
            CardId.Booty, CardId.Watch, CardId.Captain, CardId.Brothers,
            CardId.Rockey, CardId.SpringKitt, CardId.Tally
        };
        private static readonly int[] Four =
        {
            CardId.Ratpier, CardId.Fraktall, CardId.Rockey, CardId.Brothers, CardId.SpringKitt
        };
        private static readonly int[] Discards =
        {
            CardId.Kitt, CardId.Nervall, CardId.SpringKitt, CardId.Fraktall, CardId.Ratpier
        };
        private static readonly int[] Starters =
        {
            CardId.Tenki, CardId.Barrage, CardId.Watch, CardId.Booty, CardId.Golgonda,
            CardId.Tally, CardId.Fraktall, CardId.Kerass, CardId.SpringKitt
        };
        private const int DeadlineMs = 100;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private MainPhase prepared;
        private List<Offer> observedOffers;
        private Plan choice;
        private Step expected;
        private readonly HashSet<ClientCard> hosts = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> spentDragonEffects = new HashSet<ClientCard>();
        private readonly HashSet<int> spent = new HashSet<int>();
        private bool normalUsed, fieldUsed, bearLock, hammerLock, bearUsed, springUsed;
        private bool enemyChixiaoUsed, enemyDragiteUsed, enemyChengyingUsed;
        private bool enemyQixingMonsterUsed, enemyQixingSpellUsed;
        private int summons;
        private ClientCard properMerry;
        private bool properHost, cheatedHost, payingTally;
        private ClientCard cheatedMerry;
        private ClientCard hammerForShuraig;
        private ClientCard pendingGolgondaCost;
        private ChainInfo gungHoRegulus;

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && MainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(ExtraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("Springans list differs or is incomplete. Planning with observed resources only.");
        }

        // A projected sequence belongs to this one idle offer set. Only the
        // first transition can be committed. Draws and hidden blockers are unknown.
        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck, Extra, Stack, LevelFour, Emz;
            public HashSet<int> Spent;
            public bool Normal, Sand, SandUsed, CanSearch, ToGrave, Link, FreeEmz, Tax, Fuwalos, Purulia;
            public bool Battle, Revivable, BroadSearch, RatEffect, Found, Armed, BearUsed;
            public bool SingleSummon, NoRevival, BanishCost;
            public bool SpringUsed, OwnOnly, BeastExtra, Unknown, Faceup;
            public int Room, Slots, Summons, Exposure, EnemyLP, EnemyPower, Monsters, Backrow;
            public int Power, Disrupted, Bounce;

            public Position Copy()
            {
                var p = (Position)MemberwiseClone();
                p.Hand = new List<int>(Hand);
                p.Field = new List<int>(Field);
                p.Grave = new List<int>(Grave);
                p.Deck = new List<int>(Deck);
                p.Extra = new List<int>(Extra);
                p.Stack = new List<int>(Stack);
                p.LevelFour = new List<int>(LevelFour);
                p.Emz = new List<int>(Emz);
                p.Spent = new HashSet<int>(Spent);
                return p;
            }

            public bool Add(int id)
            {
                if (!CanSearch || !Deck.Remove(id)) return false;
                Hand.Add(id);
                return true;
            }

            public void Send(int id)
            {
                if (ToGrave) Grave.Add(id);
            }

            public void Deploy(int id, bool special, bool fromDeck)
            {
                Field.Add(id);
                if (Four.Contains(id)) LevelFour.Add(id);
                bool link = id == CardId.Bearbrumm || id == CardId.Shuraig || id == CardId.Ferrijit;
                if (link && FreeEmz)
                {
                    Emz.Add(id);
                    FreeEmz = false;
                }
                else Room--;
                if (link) Link = false;
                Summons++;
                Power += Attack(id);
                if (special && Tax) Exposure++;
                if (special && fromDeck && Fuwalos) Exposure++;
            }

            public void Material(int id)
            {
                Field.Remove(id);
                LevelFour.Remove(id);
                Power = Math.Max(0, Power - Attack(id));
                if (Emz.Remove(id)) FreeEmz = Link = true;
                else Room++;
            }

            public void Overlay(int id)
            {
                Material(id);
                Stack.Add(id);
            }
        }

        private sealed class Offer
        {
            public ExecutorType Kind;
            public int Id, Description, Index;
            public CardLocation Location;
        }

        private sealed class Step
        {
            public Offer Offer;
            public int Target, Other;
            public Position After;
        }

        private sealed class Plan
        {
            public Step First;
            public Position State;
            public int Score, Preference;
        }

        private static int Attack(int id)
        {
            switch (id)
            {
                case CardId.Champion: return 2800;
                case CardId.Regulus: return 2800;
                case CardId.Shuraig: return 3000;
                case CardId.Fraktall: return 1900;
                case CardId.Bearbrumm: return 1700;
                case CardId.Rockey: return 1800;
                case CardId.Brothers: return 300;
                case CardId.Kerass: return 1200;
                case CardId.Kitt: return 700;
                case CardId.SpringKitt: return 1700;
                case CardId.GungHo: return 2500;
                case CardId.Merrymaker: return 1100;
                case CardId.Ferrijit: return 1600;
                default: return 0;
            }
        }

        private static bool LevelFourMaterial(ClientCard card)
        {
            return card.Level == 4 && !card.HasType(CardType.Token | CardType.Link | CardType.Xyz)
                && !card.IsMonsterNotBeXyzMaterial();
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var enemy = Enemy.GetFaceupMonsters();
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Field = bodies.Select(c => c.Id).ToList(),
                LevelFour = bodies.Where(LevelFourMaterial).Select(c => c.Id).ToList(),
                Emz = bodies.Where(c => c.Sequence >= 5).Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                Stack = new List<int>(),
                Spent = new HashSet<int>(spent),
                Normal = normalUsed && Duel.MainPhase.SummonableCards.Count == 0,
                Sand = Field(CardId.Golgonda), SandUsed = fieldUsed,
                OwnOnly = bearLock, BeastExtra = hammerLock, BearUsed = bearUsed,
                SpringUsed = springUsed,
                CanSearch = DefaultCheckWhetherBotCanSearch(),
                SingleSummon = SingleSummonsOnly(),
                NoRevival = GraveLocked(),
                BanishCost = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay),
                ToGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                Link = Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard>(), CardType.Link) != 0,
                FreeEmz = (Util.GetBotAvailZonesFromExtraDeck(CardType.Link) & Zones.ExtraMonsterZones) != 0,
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                Room = Bot.MonsterZone.Take(5).Count(c => c == null),
                Slots = Bot.SpellZone.Take(5).Count(c => c == null),
                Summons = summons, Battle = Duel.MainPhase.CanBattlePhase,
                Power = bodies.Where(c => c.IsAttack() && !c.Attacked).Sum(c => Math.Max(0, c.Attack)),
                EnemyLP = Enemy.LifePoints, Monsters = Enemy.GetMonsterCount(), Backrow = Enemy.GetSpellCount(),
                EnemyPower = enemy.Select(c => c.GetDefensePower()).DefaultIfEmpty().Max(),
                Unknown = enemy.Count() != Enemy.GetMonsterCount(),
                Faceup = enemy.Any() || Enemy.GetSpells().Any(c => c.IsFaceup())
            };
            foreach (int id in MainList.Distinct())
                state.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            foreach (int id in new[] { CardId.Fraktall, CardId.Nervall, CardId.Kitt, CardId.Kerass, CardId.SpringKitt })
                if (DefaultCheckWhetherCardIdIsNegated(id)) state.Spent.Add(id);
            return state;
        }

        private static bool IsFuel(int id)
        {
            return Discards.Contains(id) || id == CardId.Kerass || id == CardId.Drident
                || id == CardId.Broadbull || id == CardId.Tigermortar || id == CardId.Shuraig
                || id == CardId.Ferrijit || id == CardId.Bearbrumm;
        }

        private static bool EnabledKitt(int id)
        {
            return id == CardId.Brothers || id == CardId.Rockey || id == CardId.Captain
                || id == CardId.Fraktall || id == CardId.Kitt || id == CardId.Nervall
                || id == CardId.Kerass || id == CardId.Bearbrumm || id == CardId.GungHo
                || id == CardId.Merrymaker || id == CardId.Shuraig || id == CardId.Ferrijit;
        }

        private static void ResolveSend(Position p, int id)
        {
            p.Send(id);
            if (!p.ToGrave) return;
            if (id == CardId.Kitt && p.Spent.Add(id))
            {
                if ((p.Spent.Contains(CardId.Nervall) || !p.Deck.Contains(CardId.Nervall) || !p.CanSearch)
                    && p.Grave.Contains(CardId.Fraktall) && p.Room > 0 && !p.SpringUsed && p.Deck.Remove(CardId.SpringKitt))
                {
                    p.Grave.Add(CardId.SpringKitt);
                    p.Grave.Remove(CardId.Fraktall);
                    p.Deploy(CardId.Fraktall, true, false);
                    p.SpringUsed = true;
                    return;
                }
                if (!p.Deck.Remove(CardId.Nervall)) return;
                p.Grave.Add(CardId.Nervall);
                id = CardId.Nervall;
            }
            if (id != CardId.Nervall || !p.Spent.Add(id)) return;
            if (p.Field.Contains(CardId.Kerass) && !p.Normal && p.Hand.Contains(CardId.Fraktall))
                p.Add(CardId.SpringKitt);
            else if (!p.Add(CardId.Fraktall)) p.Add(CardId.SpringKitt);
        }

        private static Step Transition(Offer offer, Position p, int target = 0, int other = 0)
        {
            return new Step { Offer = offer, After = p, Target = target, Other = other };
        }

        private static IEnumerable<Step> Open(Position origin, Offer offer)
        {
            int id = offer.Id;
            if (offer.Kind == ExecutorType.Summon)
            {
                if (origin.Normal || origin.Room == 0) yield break;
                var normal = origin.Copy();
                if (!normal.Hand.Remove(id)) yield break;
                normal.Normal = true;
                normal.Deploy(id, false, false);
                if (normal.Purulia) normal.Exposure++;
                if (id == CardId.Ratpier && normal.Deck.Remove(CardId.Barrage)) normal.Send(CardId.Barrage);
                if (id == CardId.Rockey && normal.Grave.Remove(CardId.SpringKitt)) normal.Hand.Add(CardId.SpringKitt);
                yield return Transition(offer, normal);
                yield break;
            }
            if (offer.Kind == ExecutorType.SpSummon)
            {
                if (origin.OwnOnly || origin.BeastExtra && id != CardId.Drident || !origin.Extra.Contains(id)) yield break;
                var rank = origin.Copy();
                rank.Extra.Remove(id);
                if (id == CardId.Drident && rank.Field.Contains(CardId.Ratpier))
                {
                    rank.Overlay(CardId.Ratpier);
                    rank.Deploy(id, true, true);
                    yield return Transition(offer, rank, CardId.Ratpier);
                }
                if (id != CardId.Merrymaker) yield break;
                var bodies = origin.LevelFour;
                for (int i = 0; i < bodies.Count; i++)
                    for (int j = i + 1; j < bodies.Count; j++)
                    {
                        var xyz = rank.Copy();
                        xyz.Overlay(bodies[i]);
                        xyz.Overlay(bodies[j]);
                        xyz.Deploy(id, true, true);
                        xyz.Revivable = true;
                        yield return Transition(offer, xyz, bodies[i], bodies[j]);
                    }
                yield break;
            }
            if (offer.Location == CardLocation.MonsterZone)
            {
                if (id == CardId.Fraktall)
                {
                    Position bear = ReviveFour(origin);
                    if (bear != null) yield return Transition(offer, bear, CardId.Bearbrumm);
                }
                yield break;
            }
            if (offer.Location == CardLocation.SpellZone)
            {
                if (id != CardId.Golgonda || origin.SandUsed || !origin.Sand || origin.OwnOnly
                    || origin.BeastExtra || origin.Room == 0 || !origin.Extra.Contains(CardId.Merrymaker)) yield break;
                foreach (int cost in SpringCost.Where(origin.Hand.Contains))
                {
                    if (cost == CardId.Tally && origin.CanSearch && !origin.Spent.Contains(CardId.Tally)
                        && origin.Hand.Count(c => c == cost) == 1 && !origin.Deck.Contains(cost)
                        && origin.Deck.Contains(CardId.SpringKitt) && origin.Slots > 0) continue;
                    var sand = origin.Copy();
                    sand.Hand.Remove(cost);
                    sand.Send(cost);
                    sand.SandUsed = true;
                    sand.Extra.Remove(CardId.Merrymaker);
                    sand.Deploy(CardId.Merrymaker, true, true);
                    yield return Transition(offer, sand, cost);
                }
                yield break;
            }
            if (!origin.Hand.Contains(id) || origin.Spent.Contains(id)) yield break;
            var p = origin.Copy();
            p.Hand.Remove(id);
            p.Spent.Add(id);
            switch (id)
            {
                case CardId.Golgonda:
                    if (!p.Sand)
                    {
                        p.Sand = true;
                        yield return Transition(offer, p);
                    }
                    break;
                case CardId.Watch:
                    if (!p.Sand && p.Slots > 0 && p.Add(CardId.Golgonda))
                        yield return Transition(offer, p, CardId.Golgonda);
                    break;
                case CardId.Booty:
                    if (!p.Sand && p.Slots > 0 && (p.Grave.Remove(CardId.Golgonda) || p.Deck.Remove(CardId.Golgonda)))
                    {
                        p.Sand = true;
                        yield return Transition(offer, p, CardId.Golgonda);
                    }
                    break;
                case CardId.Tenki:
                    if (p.Slots == 0) break;
                    p.Slots--;
                    foreach (int search in new[] { CardId.Ratpier, CardId.Fraktall })
                    {
                        var fetch = p.Copy();
                        if (fetch.Add(search)) yield return Transition(offer, fetch, search);
                    }
                    break;
                case CardId.Barrage:
                    if (!p.OwnOnly && p.Room > 0 && p.Slots > 0 && p.Deck.Remove(CardId.Ratpier))
                    {
                        p.Deploy(CardId.Ratpier, true, true);
                        yield return Transition(offer, p, p.Spent.Contains(CardId.Tenki) ? CardId.Tenki : CardId.Barrage);
                    }
                    break;
                case CardId.Fraktall:
                    if (!p.ToGrave) break;
                    p.Send(id);
                    int mill = p.Deck.Contains(CardId.Kitt) && !p.Spent.Contains(CardId.Kitt)
                        ? CardId.Kitt : CardId.Nervall;
                    if (p.Deck.Remove(mill))
                    {
                        ResolveSend(p, mill);
                        yield return Transition(offer, p, mill);
                    }
                    break;
                case CardId.Kerass:
                    if (p.Room == 0) break;
                    foreach (int discard in Discards.Where(p.Hand.Contains))
                    {
                        var kerass = p.Copy();
                        kerass.Hand.Remove(discard);
                        kerass.Deploy(id, true, false);
                        if (kerass.Purulia) kerass.Exposure++;
                        ResolveSend(kerass, discard);
                        yield return Transition(offer, kerass, discard);
                    }
                    break;
                case CardId.SpringKitt:
                    if (p.Room > 0 && p.Field.Any(EnabledKitt))
                    {
                        p.Deploy(id, true, false);
                        if (p.Purulia) p.Exposure++;
                        yield return Transition(offer, p);
                    }
                    break;
                case CardId.Tally:
                    if (p.Slots == 0) break;
                    if (p.Hand.Contains(CardId.SpringKitt) && !p.Normal && !p.Hand.Contains(CardId.Rockey)
                        && !p.Field.Any(EnabledKitt) && p.Add(CardId.Rockey))
                        yield return Transition(offer, p, CardId.Rockey);
                    else if (!p.Hand.Contains(CardId.SpringKitt) && (p.Field.Any(c => Four.Contains(c) && EnabledKitt(c))
                        || p.Sand && !p.Hand.Any(SpringCost.Contains) && !p.Deck.Contains(CardId.Tally))
                        && p.Add(CardId.SpringKitt))
                        yield return Transition(offer, p, CardId.SpringKitt);
                    break;
            }
        }

        private static Position ReviveFour(Position root)
        {
            if (!root.Link || !root.Field.Contains(CardId.Fraktall) || root.BearUsed || root.Hand.Count < 2
                || !root.LevelFour.Contains(CardId.Fraktall) || !root.Extra.Contains(CardId.Bearbrumm)
                || root.Room < (root.FreeEmz ? 1 : 2) || root.Grave.Count(IsFuel) < 2) return null;
            int reborn = root.Grave.Contains(CardId.Fraktall) ? CardId.Fraktall : CardId.SpringKitt;
            if (!root.Grave.Contains(reborn)) return null;
            var bear = root.Copy();
            bear.Grave.Remove(reborn);
            bear.Grave.Remove(bear.Grave.Contains(CardId.Nervall) ? CardId.Nervall : bear.Grave.First(IsFuel));
            bear.Extra.Remove(CardId.Bearbrumm);
            bear.Deploy(CardId.Bearbrumm, true, true);
            bear.BearUsed = true;
            for (int i = 0; i < 2; i++)
            {
                int cost = bear.Hand.OrderBy(Keep).First();
                bear.Hand.Remove(cost);
                bear.Send(cost);
            }
            bear.Deploy(reborn, true, false);
            return bear;
        }

        private static IEnumerable<Position> Extend(Position root)
        {
            // Compress only forced or chosen follow-ups. A normal Xyz summon and
            // Golgonda's special summon differ even after the host leaves play.
            if (root.Field.Contains(CardId.SpringKitt) && (root.Field.Contains(CardId.Kitt) || root.Field.Contains(CardId.Nervall))
                && root.Link && root.ToGrave && root.Extra.Contains(CardId.Ferrijit) && !root.Field.Contains(CardId.Ferrijit))
            {
                var ferri = root.Copy();
                int partner = ferri.Field.Contains(CardId.Kitt) ? CardId.Kitt : CardId.Nervall;
                ferri.Material(partner);
                ferri.Material(CardId.SpringKitt);
                ferri.Grave.Add(CardId.SpringKitt);
                ResolveSend(ferri, partner);
                ferri.Extra.Remove(CardId.Ferrijit);
                ferri.Deploy(CardId.Ferrijit, true, true);
                if (ferri.Room > 0 && ferri.Hand.Remove(CardId.Fraktall))
                {
                    ferri.Deploy(CardId.Fraktall, true, false);
                    if (ferri.Purulia) ferri.Exposure++;
                }
                yield return ferri;
            }
            if (root.Field.Contains(CardId.Merrymaker))
            {
                if (!root.Extra.Contains(CardId.Champion) || root.BeastExtra || root.OwnOnly) yield break;
                var p = root.Copy();
                if (p.ToGrave && p.Deck.Remove(CardId.Rockey)) p.Grave.Add(CardId.Rockey);
                else if (p.ToGrave && p.Deck.Remove(CardId.Brothers)) p.Grave.Add(CardId.Brothers);
                bool shortLine = !p.Battle && (p.Tax || p.Fuwalos) && p.Deck.Contains(CardId.Regulus)
                    && p.Grave.Any(CanAttach);
                if (!p.Spent.Contains(CardId.Rockey) && !shortLine && (p.Grave.Remove(CardId.Rockey) || p.Hand.Remove(CardId.Rockey)))
                    p.Stack.Add(CardId.Rockey);
                p.Overlay(CardId.Merrymaker);
                p.Extra.Remove(CardId.Champion);
                p.Deploy(CardId.Champion, true, true);
                if (shortLine)
                {
                    if (p.Add(CardId.Regulus) && p.Room > 0 && p.Slots > 0)
                    {
                        p.Hand.Remove(CardId.Regulus);
                        p.Grave.Remove(p.Grave.First(CanAttach));
                        p.Slots--;
                        p.Deploy(CardId.Regulus, true, false);
                        if (p.Purulia) p.Exposure++;
                    }
                }
                else if (!p.Hand.Contains(CardId.Tally) && !p.Spent.Contains(CardId.Tally))
                    p.Found = p.Add(CardId.Tally);
                else p.Add(CardId.Regulus);
                yield return p;
                yield break;
            }
            if (root.Field.Contains(CardId.Champion))
            {
                if (!root.CanSearch || root.Spent.Contains(CardId.Tally) || !root.Hand.Contains(CardId.Tally)
                    || root.Slots == 0 || root.OwnOnly || root.Armed) yield break;
                var p = root.Copy();
                p.Hand.Remove(CardId.Tally);
                p.Spent.Add(CardId.Tally);
                bool useGrave = !p.NoRevival;
                int available = 1 + p.Hand.Count(SpringBody) + (useGrave ? p.Grave.Count(SpringBody) : 0);
                var payment = TallyMaterials(p.Stack, id => id, 0, 3, p.Room, p.SingleSummon,
                    available, p.Revivable, useGrave && !p.BanishCost, false);
                foreach (int material in payment)
                {
                    p.Stack.Remove(material);
                    if (!p.BanishCost) p.Grave.Add(material);
                }
                bool separateKitt = payment.Count == 1 && p.Room > 1 && !p.BeastExtra
                    && p.Extra.Contains(CardId.GungHo) && !p.Spent.Contains(CardId.SpringKitt)
                    && !p.Field.Contains(CardId.Rockey) && !p.Field.Contains(CardId.SpringKitt)
                    && (p.Hand.Contains(CardId.Rockey) || useGrave && p.Grave.Contains(CardId.Rockey))
                    && (p.Hand.Contains(CardId.SpringKitt) || p.Deck.Contains(CardId.SpringKitt));
                bool hasKitt = p.Hand.Contains(CardId.SpringKitt) || !separateKitt && useGrave && p.Grave.Contains(CardId.SpringKitt);
                if (!(hasKitt && p.Add(CardId.Brothers)) && !p.Add(CardId.SpringKitt)
                    && !p.Add(CardId.Rockey) && !p.Add(CardId.Brothers) && !p.Add(CardId.Captain)) yield break;
                if (payment.Count == 0)
                {
                    yield return p;
                    yield break;
                }
                bool inHand = false;
                int deployed = 0;
                foreach (int body in new[] { CardId.SpringKitt, CardId.Rockey, CardId.Merrymaker, CardId.Brothers,
                    CardId.Captain, CardId.SpringKitt, CardId.Rockey })
                {
                    if (separateKitt && body != CardId.Rockey) continue;
                    if (deployed == payment.Count || body == CardId.Merrymaker && !p.Revivable) continue;
                    if (!useGrave || !p.Grave.Remove(body))
                    {
                        if (!p.Hand.Remove(body)) continue;
                        inHand = true;
                    }
                    deployed++;
                    p.Deploy(body, false, false);
                }
                if (deployed != payment.Count) yield break;
                if (p.Purulia && inHand) p.Exposure++;
                if (p.Tax) p.Exposure++;
                if (p.Monsters + p.Backrow > 0) p.Disrupted++;
                else if (p.Sand)
                {
                    p.Sand = false;
                    p.Hand.Add(CardId.Golgonda);
                    p.Bounce++;
                }
                p.Armed = true;
                yield return p;
                if (separateKitt)
                {
                    // This is a second summon, so draw effects apply again.
                    var hand = new Offer { Id = CardId.SpringKitt, Kind = ExecutorType.Activate, Location = CardLocation.Hand };
                    Step summon = Open(p, hand).FirstOrDefault();
                    if (summon == null) yield break;
                    p = summon.After;
                    yield return p;
                }
                if (!p.LevelFour.Contains(CardId.Rockey) || !p.LevelFour.Contains(CardId.SpringKitt)
                    || !p.Extra.Contains(CardId.GungHo) || p.BeastExtra) yield break;
                var gung = p.Copy();
                gung.Material(CardId.Rockey);
                gung.Material(CardId.SpringKitt);
                gung.Extra.Remove(CardId.GungHo);
                gung.Deploy(CardId.GungHo, true, true);
                if (!gung.Spent.Contains(CardId.GungHo) && gung.Room > 0 && gung.Deck.Remove(CardId.Regulus))
                {
                    gung.Send(CardId.Rockey);
                    gung.Send(CardId.SpringKitt);
                    gung.Deploy(CardId.Regulus, true, true);
                }
                yield return gung;
                yield break;
            }
            if (root.Field.Contains(CardId.Drident))
            {
                if (root.Room == 0 || root.RatEffect || !root.Stack.Contains(CardId.Ratpier)) yield break;
                var zoo = root.Copy();
                if (!zoo.Deck.Remove(CardId.Ratpier) && !zoo.Hand.Remove(CardId.Ratpier)) yield break;
                zoo.Stack.Remove(CardId.Ratpier);
                zoo.Send(CardId.Ratpier);
                zoo.Deploy(CardId.Ratpier, true, root.Deck.Contains(CardId.Ratpier));
                zoo.RatEffect = true;
                yield return zoo;
                var bull = zoo.Copy();
                if (!bull.Extra.Remove(CardId.Broadbull)) yield break;
                bull.Overlay(CardId.Drident);
                bull.Deploy(CardId.Broadbull, true, true);
                if (bull.Add(CardId.Fraktall))
                {
                    bull.Stack.Remove(CardId.Drident);
                    bull.Send(CardId.Drident);
                    bull.BroadSearch = true;
                }
                yield return bull;
                yield break;
            }
            if (root.Field.Contains(CardId.Broadbull)) yield break;
            Position revived = ReviveFour(root);
            if (revived != null) yield return revived;
            if (root.Sand && !root.SandUsed)
                foreach (Step step in Open(root, new Offer { Id = CardId.Golgonda, Location = CardLocation.SpellZone, Kind = ExecutorType.Activate }))
                    yield return step.After;
            foreach (int id in root.Hand.Distinct())
            {
                if (Starters.Contains(id))
                    foreach (Step step in Open(root, new Offer { Id = id, Location = CardLocation.Hand, Kind = ExecutorType.Activate }))
                        yield return step.After;
                if ((Four.Contains(id) || id == CardId.Kitt || id == CardId.Nervall) && !root.Normal)
                    foreach (Step step in Open(root, new Offer { Id = id, Location = CardLocation.Hand, Kind = ExecutorType.Summon }))
                        yield return step.After;
            }
            foreach (int id in new[] { CardId.Merrymaker, CardId.Drident })
                foreach (Step step in Open(root, new Offer { Id = id, Location = CardLocation.Extra, Kind = ExecutorType.SpSummon }))
                    yield return step.After;
        }

        private static int Keep(int id)
        {
            if (id == CardId.Ratpier || id == CardId.Fraktall || id == CardId.Hammer) return 7;
            if (id == CardId.InfiniteImpermanence || id == CardId.AshBlossomJoyousSpring) return 6;
            if (id == CardId.Tally || id == CardId.Regulus || id == CardId.SpringKitt) return 5;
            return 2;
        }

        private static int TallyPriority(int id)
        {
            if (id == CardId.Rockey) return 0;
            if (id == CardId.Merrymaker) return 1;
            if (id == CardId.Fraktall) return 2;
            if (id == CardId.Ratpier) return 5;
            return 3;
        }

        private static int Evaluate(Position p)
        {
            int value = p.Hand.Sum(Keep) + p.Field.Count * 5 + Math.Min(4, p.Grave.Count(IsFuel)) * 4;
            if (!p.Normal) value += 6;
            if (p.Field.Contains(CardId.Regulus)) value += 64;
            if (p.Field.Contains(CardId.Merrymaker)) value += 21;
            if (p.Field.Contains(CardId.Champion)) value += 37;
            if (p.Field.Contains(CardId.GungHo)) value += 27;
            if (p.Field.Contains(CardId.Bearbrumm) && p.Extra.Contains(CardId.Elf)) value += 19;
            if (p.Field.Contains(CardId.Drident) && p.Stack.Count > 0) value += p.Tax || p.Fuwalos ? 46 : 35;
            if (p.BroadSearch) value += 70;
            if (p.LevelFour.Count >= 2 && p.Extra.Contains(CardId.Merrymaker)) value += 15;
            if (p.Found) value += 4;
            if (p.Armed) value += 17;
            if (p.Sand && p.Field.Contains(CardId.Merrymaker)) value += 8;
            if (p.Field.Contains(CardId.Kerass) && p.Grave.Count(IsFuel) >= 2 && p.Link) value += 25;
            if (p.Field.Any(EnabledKitt) && p.Hand.Contains(CardId.SpringKitt)) value += 9;
            if (p.Hand.Contains(CardId.Hammer) && p.Grave.Count(c => IsFuel(c) && c != CardId.Ratpier) >= 4)
                value += 14;
            if (p.Summons >= 5 && !p.Field.Contains(CardId.Regulus)) value -= 8;
            value += p.Bounce * 2 + p.Disrupted * (p.Faceup ? 29 : 14);
            if (p.Battle)
            {
                value += Math.Min(24, p.Power / 500);
                if (p.Monsters == 0 && p.Power >= p.EnemyLP) value += 220;
                if (!p.Unknown && p.Monsters == 1 && p.EnemyPower > 2800 && p.Disrupted > 0) value += 20;
            }
            return value - p.Exposure * 30;
        }

        private static int Preference(Position root, Step step)
        {
            int id = step.Offer.Id;
            if (step.Offer.Location == CardLocation.MonsterZone && id == CardId.Fraktall)
                return root.Tax || root.Fuwalos ? 5 : 42;
            if (step.Offer.Kind == ExecutorType.SpSummon)
            {
                if (id == CardId.Drident && (root.Tax || !root.CanSearch)) return 15;
                if (id == CardId.Drident && root.Field.Count == 1 && root.Extra.Contains(CardId.Broadbull)
                    && (root.Deck.Contains(CardId.Ratpier) || root.Hand.Contains(CardId.Ratpier))
                    && root.Deck.Contains(CardId.Fraktall) && !root.Fuwalos) return 120;
                return 4;
            }
            if (step.Offer.Kind == ExecutorType.Summon)
            {
                if (id == CardId.Ratpier && root.Extra.Contains(CardId.Broadbull) && root.Deck.Contains(CardId.Ratpier)
                    && root.CanSearch && !root.Tax) return 132;
                if (root.Sand && !root.SandUsed && root.CanSearch && root.Hand.Any(SpringCost.Contains)
                    && root.Extra.Contains(CardId.Merrymaker)) return -38;
                if (id == CardId.Fraktall && root.Grave.Contains(id) && root.Grave.Count(IsFuel) >= 2) return 34;
                if (id == CardId.SpringKitt && root.Hand.Any(c => c == CardId.Rockey || c == CardId.Brothers
                    || c == CardId.Kitt || c == CardId.Nervall)) return -25;
                return 3;
            }
            if (id == CardId.Barrage) return root.Normal || !root.Hand.Contains(CardId.Ratpier) ? 35 : 4;
            if (id == CardId.Fraktall && root.CanSearch && !root.Normal && root.Deck.Contains(CardId.Nervall)
                && root.Deck.Contains(CardId.Fraktall) && !root.Tax) return 40;
            if (id == CardId.Golgonda && step.Offer.Location == CardLocation.Hand && root.Hand.Any(SpringCost.Contains)) return 26;
            if (id == CardId.Golgonda && step.Offer.Location == CardLocation.SpellZone)
                return 20 - Array.IndexOf(SpringCost, step.Target);
            if (id == CardId.Watch && root.Hand.Contains(CardId.Booty)) return 18;
            if (id == CardId.Kerass && (step.Target == CardId.Kitt || step.Target == CardId.Nervall)) return 22;
            if (id == CardId.Tenki) return step.Target == CardId.Ratpier && !root.Normal && !root.Hand.Contains(CardId.Ratpier) ? 140 : 6;
            return 0;
        }

        private static Plan Search(Position root, IList<Offer> offers, Stopwatch elapsed, CancellationToken stop)
        {
            const int nodeLimit = 384, width = 16, depthLimit = 9, layerLimit = 72;
            var best = new Plan { State = root, Score = Evaluate(root) };
            var layer = new List<Plan>();
            int nodes = 0;
            foreach (Offer offer in offers)
            {
                foreach (Step step in Open(root, offer))
                {
                    if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    int bonus = Preference(root, step);
                    var plan = new Plan { First = step, State = step.After,
                        Preference = bonus, Score = Evaluate(step.After) + bonus };
                    if (plan.Score > best.Score) best = plan;
                    layer.Add(plan);
                    nodes++;
                    if (layer.Count >= layerLimit) break;
                }
                if (layer.Count >= layerLimit) break;
            }
            for (int depth = 1; depth < depthLimit && layer.Count > 0 && nodes < nodeLimit; depth++)
            {
                var next = new List<Plan>();
                foreach (Plan line in layer.OrderByDescending(c => c.Score).Take(width))
                {
                    if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    foreach (Position state in Extend(line.State))
                    {
                        if (stop.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                        var child = new Plan { First = line.First, State = state,
                            Preference = line.Preference, Score = Evaluate(state) + line.Preference };
                        if (child.Score > best.Score) best = child;
                        next.Add(child);
                        if (++nodes >= nodeLimit || next.Count >= layerLimit) break;
                    }
                    if (nodes >= nodeLimit || next.Count >= layerLimit) break;
                }
                layer = next;
            }
            return best;
        }

        private void ObserveOffers(MainPhase menu)
        {
            observedOffers = new List<Offer>();
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                ClientCard card = menu.ActivableCards[i];
                int desc = menu.ActivableDescs[i];
                if (card.Controller == 0 && card.Location == CardLocation.MonsterZone && card.Id == CardId.Fraktall
                    && desc == Util.GetStringId(CardId.Fraktall, 1) && !DefaultCheckWhetherCardIsNegated(card))
                {
                    observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                        Description = desc, Index = i, Location = card.Location });
                    continue;
                }
                if (card.Controller != 0 || !Starters.Contains(card.Id)
                    || card.Location != CardLocation.Hand && !(card.Id == CardId.Golgonda
                        && card.Location == CardLocation.SpellZone && card.IsFaceup())
                    || desc != 0 && desc != -1 && desc != Util.GetStringId(card.Id, 0)
                    || DefaultCheckWhetherCardIsNegated(card)
                    || card.IsSpell() && DefaultCheckWhetherSpellActivateWillBeNegated(card)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                    Description = desc, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SummonableCards.Count; i++)
            {
                ClientCard card = menu.SummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !(Four.Contains(card.Id)
                    || card.IsCode(CardId.Kitt, CardId.Nervall) && Hand(CardId.SpringKitt))) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
                    Description = -1, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SpecialSummonableCards.Count; i++)
            {
                ClientCard card = menu.SpecialSummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Extra
                    || !card.IsCode(CardId.Merrymaker, CardId.Drident)) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.SpSummon, Id = card.Id,
                    Description = -1, Index = i, Location = card.Location });
            }
        }

        private Plan Decide(MainPhase menu)
        {
            var elapsed = Stopwatch.StartNew();
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(disconnected.Token))
            {
                budget.CancelAfter(DeadlineMs);
                bool entered = false;
                try
                {
                    ObserveOffers(menu);
                    if (observedOffers.Count == 0 || !Bot.DeckTrackingActive) return null;
                    int remaining = DeadlineMs - (int)elapsed.ElapsedMilliseconds;
                    if (remaining <= 0 || !(entered = SearchSlots.Wait(remaining, budget.Token))) return null;
                    var root = Observe();
                    Plan plan = Search(root, observedOffers, elapsed, budget.Token);
                    if (budget.IsCancellationRequested || elapsed.ElapsedMilliseconds >= DeadlineMs) return null;
                    return plan;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered) SearchSlots.Release();
                }
            }
        }

        private bool Planned(bool fallback)
        {
            MainPhase menu = Duel.MainPhase;
            if (disconnected.IsCancellationRequested) return false;
            if (Committed() || Duel.Player != 0 || menu == null || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || CurrentTiming != -1 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return fallback;
            if (!ReferenceEquals(prepared, menu))
            {
                Reconcile();
                prepared = menu;
                choice = Decide(menu);
            }
            if (choice == null) return !disconnected.IsCancellationRequested && fallback && !PreferFraktallFirst(menu);
            Step step = choice.First;
            if (step == null) return false;
            Offer offer = step.Offer;
            if (offer.Id != Card.Id || offer.Kind != Type || offer.Location != Card.Location
                || offer.Description != ActivateDescription) return false;
            IList<ClientCard> cards = Type == ExecutorType.Summon ? menu.SummonableCards
                : Type == ExecutorType.SpSummon ? menu.SpecialSummonableCards : menu.ActivableCards;
            if (offer.Index >= cards.Count || !ReferenceEquals(cards[offer.Index], Card)) return false;
            if (Type == ExecutorType.SpSummon)
            {
                if (offer.Id == CardId.Drident)
                {
                    if (!UseBody(CardId.Ratpier)) return false;
                }
                else
                {
                    var pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 4, 2).FirstOrDefault(group =>
                        group.Count == 2 && group.Select(c => c.Id).OrderBy(id => id)
                            .SequenceEqual(new[] { step.Target, step.Other }.OrderBy(id => id)));
                    if (pair == null) return false;
                    AI.SelectMaterials(pair);
                }
            }
            expected = step;
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.Id).OrderBy(id => id)))
                Logger.DebugWriteLine("Springans observed a different outcome for " + expected.Offer.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
        }

        private bool Committed()
        {
            // A prior turn's Elf, an unrelated stolen Xyz or a spent Zexal
            // must not suppress a new starter. Only protect an active sequence.
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Drident, CardId.Broadbull, CardId.Tigermortar,
                CardId.Ferrijit, CardId.Bearbrumm, CardId.Shuraig, CardId.Merrymaker, CardId.Champion, CardId.GungHo,
                CardId.Twins) && (hosts.Contains(c) || Duel.MainPhase != null && !c.IsDisabled()
                    && Duel.MainPhase.ActivableCards.Contains(c)));
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            normalUsed = fieldUsed = bearLock = hammerLock = bearUsed = springUsed = payingTally = false;
            enemyChixiaoUsed = enemyDragiteUsed = enemyChengyingUsed = false;
            enemyQixingMonsterUsed = enemyQixingSpellUsed = false;
            summons = 0;
            hammerForShuraig = null;
            pendingGolgondaCost = null;
            gungHoRegulus = null;
            spent.Clear();
            spentDragonEffects.Clear();
            hosts.Clear();
            expected = null;
            RetireMenu();
            if (Duel.Turn == 1) CheckList();
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            payingTally = false;
            pendingGolgondaCost = null;
            Reconcile();
            RetireMenu();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                normalUsed = true;
                summons++;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer != 0) return;
            summons += Duel.LastSummonedCards.Count;
            foreach (ClientCard card in Duel.LastSummonedCards)
            {
                if (card.HasType(CardType.Xyz | CardType.Link)) hosts.Add(card);
                if (card.Id == CardId.Merrymaker)
                {
                    var link = Duel.GetCurrentSolvingChainInfo();
                    if (link == null) properMerry = card;
                    else if (link.IsActivateCode(CardId.Golgonda)) cheatedMerry = card;
                }
                else if (card.Id == CardId.Champion)
                {
                    properHost = properMerry != null && properMerry.Location == CardLocation.Overlay;
                    cheatedHost = cheatedMerry != null && cheatedMerry.Location == CardLocation.Overlay;
                    properMerry = cheatedMerry = null;
                }
            }
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (previousLocation == (int)CardLocation.MonsterZone
                && currentLocation != (int)CardLocation.MonsterZone) spentDragonEffects.Remove(card);
            if (previousControler != 0 || previousLocation != (int)CardLocation.MonsterZone || card == null
                || currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone) return;
            hosts.Remove(card);
            if (card.Id == CardId.Champion) properHost = cheatedHost = false;
            if (cheatedMerry == card && currentLocation != (int)CardLocation.Overlay) cheatedMerry = null;
            if (properMerry == card && currentLocation != (int)CardLocation.Overlay) properMerry = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0) spentDragonEffects.Remove(card);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            RetireMenu();
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone)
            {
                // Both Chixiao effects share a use. Only Dragite's negate
                // spends its response, even if the effect is then negated.
                if (link.IsActivateCode(CardId.Chixiao)) enemyChixiaoUsed = true;
                if (link.IsActivateCode(CardId.Chengying)) enemyChengyingUsed = true;
                if (link.IsActivateCode(CardId.Dragite) && link.ActivateDescription == Util.GetStringId(CardId.Dragite, 1))
                    enemyDragiteUsed = true;
                if (link.IsActivateCode(CardId.Qixing))
                {
                    if (link.ActivateDescription == Util.GetStringId(CardId.Qixing, 1)) enemyQixingMonsterUsed = true;
                    if (link.ActivateDescription == Util.GetStringId(CardId.Qixing, 2)) enemyQixingSpellUsed = true;
                }
            }
            if (link == null || link.ActivatePlayer != 0) return;
            int id = link.ActivateId;
            if (id == CardId.Golgonda && link.ActivateDescription == Util.GetStringId(id, 0)) fieldUsed = true;
            if (id == CardId.Bearbrumm && link.ActivateLocation == CardLocation.MonsterZone) bearUsed = true;
            if (id == CardId.SpringKitt && link.ActivateLocation == CardLocation.Grave) springUsed = true;
            if (id == CardId.Tally || id == CardId.GungHo || id == CardId.Nervall && link.ActivateLocation == CardLocation.Grave
                || id == CardId.Kitt && link.ActivateLocation == CardLocation.Grave
                || link.ActivateLocation == CardLocation.Hand && (id == CardId.Fraktall || id == CardId.Kerass || id == CardId.SpringKitt))
                spent.Add(id);
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (expected != null && id == expected.Offer.Id) expected = null;
                return;
            }
            if (id == CardId.Bearbrumm && link.ActivateLocation == CardLocation.Grave) bearLock = true;
            if (id == CardId.Hammer) hammerLock = true;
            if (id == CardId.Tenki || id == CardId.Watch || id == CardId.Booty || id == CardId.Barrage) spent.Add(id);
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            // Magia can negate the activation before the attachment resolves.
            // Count the attempted effect while all activation links remain.
            foreach (ChainInfo link in Duel.CurrentChainInfo)
            {
                int id = link.ActivateId;
                if (link.ActivatePlayer == 0 && CanAttach(id)
                    && link.ActivateDescription == Util.GetStringId(id, id == CardId.Captain ? 0 : 1)) spent.Add(id);
                if (link.ActivatePlayer == 1 && (id == CardId.Tyrant || id == CardId.Sifr)
                    && link.ActivateLocation == CardLocation.MonsterZone
                    && link.ActivateDescription == Util.GetStringId(id, 0)
                    && link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup())
                    spentDragonEffects.Add(link.RelatedCard);
            }
            hammerForShuraig = null;
            gungHoRegulus = null;
            pendingGolgondaCost = null;
            payingTally = false;
            RetireMenu();
        }

        private bool RecoveryMerry()
        {
            // The Gold route normally pairs Broadbull with Gung-Ho. If an
            // earlier interrupted Ratpier line already lost Broadbull, the
            // second Merrymaker is another Rank 4 and frees space for Regulus.
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                || Duel.MainPhase == null || !Duel.MainPhase.SpecialSummonableCards.Contains(Card)
                || Card.Location != CardLocation.Extra || bearLock || hammerLock || disconnected.IsCancellationRequested
                // Regulus can have the first Merrymaker equipped in its spell zone.
                || !Grave(CardId.Broadbull) || Bot.HasInExtra(CardId.Broadbull) || Body(CardId.Merrymaker) != null
                || !Bot.HasInExtra(CardId.Zexal) || Field(CardId.Zexal)
                || !Hand(CardId.Regulus) && !Field(CardId.Regulus)
                || enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) return false;
            ClientCard gung = Body(CardId.GungHo);
            if (gung == null || gung.OverlayCount != 0 || gung.Rank != 4 || gung.IsMonsterNotBeXyzMaterial()) return false;
            // Keep the separate attackers until Main 2 unless a visible
            // monster is too strong for any of them to beat this turn.
            if (Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1)
            {
                int strongest = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked)
                    .Select(c => c.GetAttackPower()).DefaultIfEmpty().Max();
                if (!Enemy.GetFaceupMonsters().Any(c => GetBattleTargetPower(c) > strongest) || CanClose()) return false;
            }
            var pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 4, 2).FirstOrDefault(group =>
                group.All(LevelFourMaterial) && group.Any(c => c.IsCode(CardId.Rockey))
                    && group.Any(c => c.IsCode(CardId.SpringKitt)));
            if (pair == null) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool Promote()
        {
            if (Card.Id == CardId.Merrymaker && Field(CardId.Champion) && Field(CardId.GungHo)
                && spent.Contains(CardId.GungHo) && spent.Contains(CardId.Tally)) return RecoveryMerry();
            if (!Committed() && Duel.MainPhase != null && CurrentTiming == -1)
            {
                if (Planned(false)) return true;
                if (choice != null || disconnected.IsCancellationRequested) return false;
            }
            if (Field(CardId.Champion)) return false;
            return Card.Id == CardId.Drident ? UseBody(CardId.Ratpier)
                : Pair(4, CardId.Fraktall, CardId.Ratpier, CardId.Rockey, CardId.Brothers, CardId.SpringKitt);
        }

        // With one exposed attacker, Champion can clear the way for Rockey.
        // Recheck the board at Watch, the normal summon and the battle offer.
        private bool RockeyFinishes(int power)
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || !Duel.MainPhase.CanBattlePhase || Duel.CurrentChain.Count != 0
                || Enemy.GetMonsterCount() != 1 || Enemy.GetSpellCount() != 0) return false;
            ClientCard champion = Body(CardId.Champion);
            ClientCard blocker = Enemy.GetFaceupMonsters().FirstOrDefault();
            if (champion == null || !champion.IsAttack() || champion.Attacked || blocker == null
                || !blocker.IsAttack() || blocker.IsMonsterInvincible() || blocker.IsMonsterDangerous()) return false;
            champion.RealPower = champion.GetAttackPower();
            blocker.RealPower = GetBattleTargetPower(blocker);
            if (!OnPreBattleBetween(champion, blocker)) return false;
            int damage = champion.RealPower - blocker.RealPower;
            return damage > 0 && damage < Enemy.LifePoints && damage + power >= Enemy.LifePoints;
        }

        private bool WatchFinish()
        {
            if (normalUsed || Hand(CardId.Rockey) || !RockeyFinishes(Attack(CardId.Rockey))
                || !Ready() || !Bot.DeckTrackingActive || !Bot.MonsterZone.Take(5).Any(c => c == null)
                || !Duel.MainPhase.SummonableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand && c.Level <= 4)
                || !Bot.HasInSpellZone(CardId.Golgonda, true, true) || !Searchable(CardId.Rockey)
                || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
            // Watch's alternate effect needs a second Springans to send.
            return Bot.GetCardCountInDeck(CardId.Rockey) > 1
                || Bot.HasInDeck(CardId.SpringKitt, CardId.Brothers, CardId.Captain);
        }

        private bool CanClose()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || !Duel.MainPhase.CanBattlePhase) return false;
            var attackers = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.Attack > 0).ToList();
            if (Enemy.GetMonsterCount() == 0) return attackers.Sum(c => c.Attack) >= Enemy.LifePoints;
            return attackers.Any(c => c.IsCode(CardId.Rockey) && RockeyFinishes(c.GetAttackPower()))
                || attackers.Any(c => BestVictim(c, Enemy.GetFaceupMonsters()) != null);
        }

        private bool TyrantCanResetMajesty(ClientCard defender)
        {
            // Sifr can keep Tyrant on the board through a winning attack.
            // Check the visible trap and its fuel before giving Tyrant a battle.
            return defender != null && defender.Controller == 1 && defender.IsFaceup()
                && defender.IsCode(CardId.Tyrant) && !spentDragonEffects.Contains(defender)
                && !DefaultCheckWhetherCardIsNegated(defender) && !GraveLocked()
                && Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Sifr) && !DefaultCheckWhetherCardIsNegated(c))
                && Enemy.SpellZone.Take(5).Any(c => c == null) && Enemy.HasInGraveyard(CardId.Majesty)
                && Enemy.GetFaceupMonsters().Concat(Enemy.Graveyard).Any(c => c.CurrentCode == CardId.BlueEyes);
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (!base.OnPreBattleBetween(attacker, defender)) return false;
            return Duel.Player != 0 || defender.IsAttack() && attacker.RealPower - defender.RealPower >= Enemy.LifePoints
                || !TyrantCanResetMajesty(defender);
        }

        private ClientCard BestVictim(ClientCard attacker, IList<ClientCard> legal)
        {
            foreach (var target in legal.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetDefensePower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (attacker.RealPower - target.RealPower >= Enemy.LifePoints && OnPreBattleBetween(attacker, target)
                    && attacker.RealPower - target.RealPower >= Enemy.LifePoints) return target;
            }
            return null;
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
            {
                var finisher = attackers.FirstOrDefault(c => c.GetAttackPower() >= Enemy.LifePoints);
                if (finisher != null) return AI.Attack(finisher, null);
                return base.OnBattle(attackers, defenders);
            }
            foreach (var attacker in attackers.OrderByDescending(c => c.GetAttackPower()))
            {
                var defender = BestVictim(attacker, defenders);
                if (defender != null) return AI.Attack(attacker, defender);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            var target = attacker == null ? null : BestVictim(attacker, legalTargets);
            if (target == null && Duel.Player == 0 && attacker != null && TyrantCanResetMajesty(preferred))
            {
                foreach (var other in legalTargets.Where(c => c.Controller == 1 && c.IsFaceup()).OrderByDescending(GetBattleTargetPower))
                {
                    attacker.RealPower = attacker.GetAttackPower();
                    other.RealPower = GetBattleTargetPower(other);
                    if (OnPreBattleBetween(attacker, other) && attacker.RealPower > other.RealPower)
                        return new List<ClientCard> { other };
                }
                if (cancelable) return new List<ClientCard>();
            }
            return target == null ? base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable)
                : new List<ClientCard> { target };
        }

        private bool ShortSetup()
        {
            return Duel.Player == 0 && !EnemyBoard() && (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                && (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                    || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool MachineReady()
        {
            return Bot.Graveyard.Any(c => c.HasRace(CardRace.Machine) && c.IsMonster());
        }

        private bool HoldDrident()
        {
            ClientCard drident = Body(CardId.Drident);
            return Duel.Player == 0 && drident != null && drident.OverlayCount > 0 && !drident.IsDisabled()
                && !EnemyBoard() && (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                    || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) || !DefaultCheckWhetherBotCanSearch());
        }

        private bool FinishingLink()
        {
            ClientCard elf = Body(CardId.Elf);
            return elf != null && hosts.Contains(elf);
        }

        private bool NormalTri()
        {
            bool fallback = TriFuel() >= 2 && !FinishingLink();
            return Hand(CardId.SpringKitt) && !Committed() ? Planned(fallback) : fallback;
        }

        private bool RecoverySet()
        {
            return Bot.GetMonsterCount() == 0 && !normalUsed && TriFuel() < 2;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Discard costs and the first search can arrive on opposite sides
            // of MSG_CHAINING. Never apply the prediction to another link.
            ChainInfo link = RouteLink();
            if (hint == HintMsg.Discard && min == 1 && max == 1 && !AI.HaveSelectedCards()
                && Duel.GetCurrentSolvingChainInfo() == null && IsGolgondaCost(link))
            {
                pendingGolgondaCost = null;
                // Put the attachment in the GY as cost and keep the spare
                // spell. Attaching from hand would spend both resources.
                if (Bot.HasInExtra(CardId.Merrymaker) && ProtectMerryFromMagia() && !Bot.Graveyard.Any(LiveAttachment)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)
                    && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand && c.IsCode(CardId.Booty, CardId.Watch)))
                {
                    var offered = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand && LiveAttachment(c)).ToList();
                    var pick = Prefer(offered, 1, 1, CardId.Captain, CardId.Brothers, CardId.Rockey);
                    if (pick != null) return pick;
                }
            }
            if (payingTally && hint == HintMsg.RemoveXyz && !AI.HaveSelectedCards()
                && Duel.GetCurrentSolvingChainInfo() == null && (Duel.CurrentChain.Count == 0
                    || link != null && link.IsActivateCode(CardId.Tally))
                && cards.Count > 0 && cards.All(c => c.Location == CardLocation.Overlay))
            {
                payingTally = false;
                return TallyCost(cards, min, max) ?? base.OnSelectCard(cards, min, max, hint, cancelable);
            }
            if (expected != null && expected.Target != 0 && !AI.HaveSelectedCards()
                && (link != null ? link.ActivateId == expected.Offer.Id : Duel.CurrentChain.Count == 0)
                && min == 1 && max == 1)
            {
                int source = expected.Offer.Id;
                if (hint == HintMsg.Discard && (source == CardId.Kerass || source == CardId.Golgonda)
                    || hint == HintMsg.AddToHand && (source == CardId.Tenki || source == CardId.Watch || source == CardId.Tally)
                    || hint == HintMsg.ToGrave && source == CardId.Fraktall
                    || hint == HintMsg.Destroy && source == CardId.Barrage)
                {
                    var pick = Prefer(cards, min, max, expected.Target);
                    if (pick != null) return pick;
                }
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public SpringansExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            AddExecutor(ExecutorType.GoToBattlePhase, CanClose);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, OpeningImpermanence);
            AddExecutor(ExecutorType.Summon, CardId.Rockey, () => RockeyFinishes(Card.Attack));
            AddExecutor(ExecutorType.Activate, CardId.Watch, WatchFinish);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Zexal, () => Ready() && Respond() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Hammer, HammerAmbush);
            AddExecutor(ExecutorType.Activate, CardId.Shuraig, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : RemovalAvailable(CardId.Champion)));
            AddExecutor(ExecutorType.Activate, CardId.Elf, ElfRevival);

            // Ratpier confers a separate ignition effect on each Beast-Warrior
            // Xyz host. A native Drident pop must not consume the first Rat.
            AddExecutor(ExecutorType.Activate, CardId.Tenki, () => Ready() && Planned(DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Summon, CardId.Ratpier, () => Planned(!Field(CardId.Champion) && !Field(CardId.Ratpier)));
            AddExecutor(ExecutorType.Activate, CardId.Ratpier, () => Ready() && Bot.HasInDeck(CardId.Barrage));
            AddExecutor(ExecutorType.Activate, CardId.Barrage, UseBarrage);
            AddExecutor(ExecutorType.SpSummon, CardId.Drident, Promote);
            AddExecutor(ExecutorType.Activate, CardId.Drident, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, () => !HoldDrident() && UseBody(CardId.Drident));
            AddExecutor(ExecutorType.Activate, CardId.Broadbull, PreferredBroadbullEffect);
            AddExecutor(ExecutorType.Activate, CardId.Broadbull, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Tigermortar, () => Field(CardId.Broadbull) && Live(CardId.Ratpier) && UseBody(CardId.Ratpier));
            AddExecutor(ExecutorType.Activate, CardId.Tigermortar, ZooEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fraktall, () => Card.Location == CardLocation.Hand && Field(CardId.Broadbull) && TriBrigadeEffect());
            AddExecutor(ExecutorType.SpSummon, CardId.Zexal, RecoverRatpier);
            AddExecutor(ExecutorType.SpSummon, CardId.Ferrijit, () => UseBodies(CardId.Broadbull, CardId.Tigermortar)
                || !Field(CardId.Champion) && !Field(CardId.Bearbrumm) && !Field(CardId.Merrymaker)
                    && (UseBodies(CardId.Kitt, CardId.SpringKitt) || UseBodies(CardId.Nervall, CardId.SpringKitt)));
            AddExecutor(ExecutorType.Activate, CardId.Ferrijit, FerrijitEffect);

            AddExecutor(ExecutorType.Activate, CardId.Merrymaker, MerryEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rockey, SpringMonster);
            AddExecutor(ExecutorType.Activate, CardId.Brothers, SpringMonster);
            AddExecutor(ExecutorType.Activate, CardId.Captain, SpringMonster);
            AddExecutor(ExecutorType.SpSummon, CardId.Champion, () => !Field(CardId.Champion) && UseBody(CardId.Merrymaker));
            AddExecutor(ExecutorType.Activate, CardId.Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Tally, TallyEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.GungHo, GungHoSummon);
            AddExecutor(ExecutorType.Activate, CardId.GungHo, GungHoEffect);
            AddExecutor(ExecutorType.Activate, CardId.SpringKitt, SpringKittEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, () => Field(CardId.GungHo) && !Field(CardId.Merrymaker)
                && !Field(CardId.Bearbrumm) && Pair(4, CardId.SpringKitt, CardId.Rockey));
            AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, () => Duel.Phase == DuelPhase.Main2
                && EquippedMerryFollowup() && (UseBodies(CardId.Rockey, CardId.SpringKitt) || UseBodies(CardId.Rockey, CardId.Brothers)));
            AddExecutor(ExecutorType.SpSummon, CardId.Twins, TwinsSummon);
            AddExecutor(ExecutorType.Activate, CardId.Twins, TwinsEffect);

            AddExecutor(ExecutorType.Activate, CardId.Golgonda, GolgondaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Booty, BootyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Watch, () => Ready() && Planned(!Field(CardId.Champion) && DefaultCheckWhetherBotCanSearch()));

            AddExecutor(ExecutorType.Activate, CardId.Fraktall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kitt, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nervall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kerass, TriBrigadeEffect);
            AddExecutor(ExecutorType.Summon, CardId.Fraktall, () => Planned(!Field(CardId.Fraktall) && !Field(CardId.Ferrijit)));
            AddExecutor(ExecutorType.SpSummon, CardId.Bearbrumm, () => UseBodies(CardId.Shuraig, CardId.Ferrijit)
                || Field(CardId.Champion) && UseBodies(CardId.Shuraig, CardId.Fraktall));
            AddExecutor(ExecutorType.SpSummon, CardId.Zexal, FutureSummon);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Field(CardId.Regulus) && (!Field(CardId.GungHo) || Field(CardId.Zexal) || !Field(CardId.Merrymaker)));
            AddExecutor(ExecutorType.Activate, CardId.Bearbrumm, BearbrummEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Merrymaker, Promote);
            AddExecutor(ExecutorType.SpSummon, CardId.Elf, ElfSummon);

            // After Kitt used its hand effect, Normal Summon it before Brothers.
            // Its detach from Broadbull supplies the fourth card for Hammer.
            AddExecutor(ExecutorType.Summon, CardId.SpringKitt, () => spent.Contains(CardId.SpringKitt) && EquippedMerryFollowup());
            AddExecutor(ExecutorType.Summon, CardId.Rockey, () => Planned(NormalSpringans()));
            AddExecutor(ExecutorType.Summon, CardId.Brothers, () => Planned(NormalSpringans()));
            AddExecutor(ExecutorType.Summon, CardId.SpringKitt, () => Planned(NormalSpringans()));
            AddExecutor(ExecutorType.Summon, CardId.Kitt, NormalTri);
            AddExecutor(ExecutorType.Summon, CardId.Nervall, NormalTri);
            AddExecutor(ExecutorType.Summon, CardId.Kerass, () => TriFuel() >= 2 && !FinishingLink());
            AddExecutor(ExecutorType.SpellSet, CardId.Hammer, () => !Bot.HasInSpellZone(CardId.Hammer));
            AddExecutor(ExecutorType.MonsterSet, CardId.Kitt, RecoverySet);
            AddExecutor(ExecutorType.MonsterSet, CardId.Nervall, RecoverySet);
            FinishRoutes();
        }

        private bool OpensGolgonda(ClientCard card)
        {
            return !fieldUsed && Bot.HasInExtra(CardId.Merrymaker) && Bot.Hand.Any(c => c != card && SpringCost.Contains(c.Id))
                && (card.IsCode(CardId.Golgonda) || card.IsCode(CardId.Watch) && Searchable(CardId.Golgonda)
                    || card.IsCode(CardId.Booty) && (Bot.HasInDeck(CardId.Golgonda) || !GraveLocked() && Grave(CardId.Golgonda)));
        }

        private bool CanBanishOnEmptyField()
        {
            return !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool CanAnswerSifr(MainPhase menu)
        {
            // Fraktall leaves our field empty for Impermanence if Sifr
            // responds. Keep the payable field line for the next menu.
            return Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Sifr) && !spentDragonEffects.Contains(c)
                    && !DefaultCheckWhetherCardIsNegated(c) && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget())
                && menu.ActivableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && c.IsCode(CardId.InfiniteImpermanence) && !DefaultTrapWillBeNegated(c))
                && menu.ActivableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && OpensGolgonda(c) && !DefaultSpellWillBeNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c));
        }

        private bool PreferFraktallFirst(MainPhase menu)
        {
            if (Type != ExecutorType.Activate || Card.Location != CardLocation.Hand
                || !Card.IsCode(CardId.Booty, CardId.Golgonda, CardId.Watch, CardId.Barrage)
                || !Bot.IsFieldEmpty() || bearLock || hammerLock || !Hand(CardId.Fraktall)) return false;
            // If a response banishes Fraktall, Chengying needs both a
            // field and a GY card. Watch alone leaves the field empty.
            bool chengying = Card.IsCode(CardId.Booty, CardId.Golgonda) && !enemyChengyingUsed
                && CanBanishOnEmptyField() && OpensGolgonda(Card) && !DefaultSpellWillBeNegated(Card)
                && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                && Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Chengying) && !DefaultCheckWhetherCardIsNegated(c));
            if (!chengying && !CanAnswerSifr(menu)) return false;
            if (spent.Contains(CardId.Fraktall) || spent.Contains(CardId.Nervall)
                || !Bot.HasInDeck(CardId.Nervall) || DefaultCheckWhetherCardIdIsNegated(CardId.Nervall)
                || Bot.HasInDeck(CardId.Kitt) && (spent.Contains(CardId.Kitt) || DefaultCheckWhetherCardIdIsNegated(CardId.Kitt))
                || !DefaultCheckWhetherBotCanSearch() || !Bot.HasInDeck(CardId.Fraktall, CardId.SpringKitt)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                ClientCard offer = menu.ActivableCards[i];
                if (offer.Controller == 0 && offer.Location == CardLocation.Hand && offer.IsCode(CardId.Fraktall)
                    && menu.ActivableDescs[i] == Util.GetStringId(CardId.Fraktall, 0)
                    && !DefaultCheckWhetherCardIsNegated(offer)) return true;
            }
            return false;
        }

        private bool HasOpeningPlay(MainPhase menu)
        {
            bool zoo = Bot.HasInExtra(CardId.Drident) && (Bot.HasInDeck(CardId.Ratpier)
                || Bot.Hand.Count(c => c.IsCode(CardId.Ratpier)) > 1);
            if (menu.SummonableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand
                && (zoo && c.IsCode(CardId.Ratpier) || Hand(CardId.SpringKitt)
                    && c.IsCode(CardId.Rockey, CardId.Brothers, CardId.Kitt, CardId.Nervall)))) return true;
            foreach (ClientCard card in menu.ActivableCards)
            {
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !Starters.Contains(card.Id)
                    || DefaultCheckWhetherCardIsNegated(card) || card.IsSpell() && (DefaultSpellWillBeNegated(card)
                        || DefaultCheckWhetherSpellActivateWillBeNegated(card))) continue;
                if (card.IsCode(CardId.Fraktall) && Bot.HasInDeck(CardId.Kitt, CardId.Nervall)
                    || card.IsCode(CardId.Kerass) && Bot.Hand.Any(c => c.IsCode(CardId.Kitt, CardId.Nervall))
                    || card.IsCode(CardId.Barrage) && zoo && Bot.HasInDeck(CardId.Ratpier)
                    || card.IsCode(CardId.Tenki) && DefaultCheckWhetherBotCanSearch()
                        && Bot.HasInDeck(CardId.Ratpier, CardId.Fraktall)) return true;
                if (OpensGolgonda(card)) return true;
            }
            return false;
        }

        private bool OpeningImpermanence()
        {
            // The first summon or Field Spell closes the hand window.
            // Leave all reactive offers to the existing chain handler.
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || Duel.CurrentChain.Count != 0 || CurrentTiming != -1 || AI.SelectingEffectYn
                || Card.Location != CardLocation.Hand || !Duel.MainPhase.ActivableCards.Contains(Card)
                || !Bot.IsFieldEmpty() || !Ready() || AI.HaveSelectedCards() || !HasOpeningPlay(Duel.MainPhase)) return false;
            var active = Enemy.GetFaceupMonsters().Where(c => !DefaultCheckWhetherCardIsNegated(c)).ToList();
            bool canBanish = CanBanishOnEmptyField();
            // Qixing can burn us for the trap before it resolves. Its other
            // banish can remove Merrymaker before we can rank up.
            if (canBanish && !enemyQixingSpellUsed && Bot.LifePoints <= 1200 && active.Any(c => c.IsCode(CardId.Qixing)))
                return false;
            var targets = active.Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget()).ToList();
            ClientCard qixing = canBanish ? targets.FirstOrDefault(c => c.IsCode(CardId.Qixing)) : null;
            ClientCard target = enemyQixingMonsterUsed ? null : qixing;
            if (target == null && canBanish && !enemyChixiaoUsed && !GraveLocked()
                && Enemy.Graveyard.Any(c => c.HasSetcode(0x16b) || c.IsMonster() && c.HasRace(CardRace.Wyrm)))
                target = targets.FirstOrDefault(c => c.IsCode(CardId.Chixiao));
            if (target == null && qixing != null && !enemyQixingSpellUsed
                && Duel.MainPhase.ActivableCards.Any(c => c.Location == CardLocation.Hand
                    && c.IsCode(CardId.Golgonda, CardId.Booty, CardId.Tenki, CardId.Barrage))) target = qixing;
            if (target == null) target = targets.FirstOrDefault(c => c.IsCode(CardId.SpiritDragon));
            if (target == null && !enemyDragiteUsed && Enemy.Graveyard.Any(c => c.HasAttribute(CardAttribute.Water))
                && (Duel.MainPhase.ActivableCards.Any(c => c.IsSpell() && Starters.Contains(c.Id))
                    || !spent.Contains(CardId.Tally) && DefaultCheckWhetherBotCanSearch() && Live(CardId.Tally)))
                target = targets.FirstOrDefault(c => c.IsCode(CardId.Dragite));
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private ClientCard Body(int id)
        {
            return Bot.GetFaceupMonsters().FirstOrDefault(c => c.CurrentCode == id);
        }

        private bool UseBody(int id)
        {
            ClientCard body = Body(id);
            if (body == null || body.IsMonsterNotBeXyzMaterial()
                || Util.GetBotAvailZonesFromExtraDeck(body, CardType.Xyz) == 0) return false;
            AI.SelectMaterials(body);
            return true;
        }

        private bool UseBodies(int firstId, int secondId)
        {
            ClientCard first = Body(firstId);
            ClientCard second = Body(secondId);
            if (first == null || second == null || first == second) return false;
            var pair = new[] { first, second };
            if (Card.HasType(CardType.Xyz))
            {
                if (pair.Any(c => c.IsMonsterNotBeXyzMaterial())
                    || Util.GetBotAvailZonesFromExtraDeck(pair, CardType.Xyz) == 0) return false;
                if (Card.IsCode(CardId.GungHo, CardId.Broadbull) && !pair.All(LevelFourMaterial)) return false;
                if (Card.Id == CardId.Twins && pair.Any(c => !LevelFourMaterial(c)
                    && !(c.HasType(CardType.Xyz) && c.Rank == 4))) return false;
                if (Card.Id == CardId.Zexal && (!pair.All(c => c.HasType(CardType.Xyz))
                    || first.Rank != second.Rank)) return false;
            }
            else if (Card.HasType(CardType.Link) && Util.GetBotAvailZonesFromExtraDeck(pair, CardType.Link) == 0) return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool EquippedMerryFollowup()
        {
            // Regulus can equip the first Merrymaker before the normal
            // summon. It cannot be used for Twins there. Keep the attackers
            // through battle, then use Broadbull for the second Rank 4.
            if (Duel.Player != 0 || Duel.Turn <= 1 || Duel.MainPhase == null || Duel.CurrentChain.Count != 0
                || bearLock || hammerLock || disconnected.IsCancellationRequested
                || !spent.Contains(CardId.Tally) || !spent.Contains(CardId.GungHo)
                || !Bot.HasInExtra(CardId.Broadbull) || !Bot.HasInExtra(CardId.Zexal)
                || Body(CardId.Merrymaker) != null || Body(CardId.Bearbrumm) != null || Body(CardId.Champion) == null
                || enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) return false;
            ClientCard regulus = Body(CardId.Regulus);
            ClientCard rockey = Body(CardId.Rockey);
            ClientCard gung = Body(CardId.GungHo);
            return rockey != null && LevelFourMaterial(rockey) && gung != null && gung.Rank == 4
                && gung.OverlayCount == 0 && !gung.IsMonsterNotBeXyzMaterial() && regulus != null
                && regulus.EquipCards.Any(c => c.Controller == 0 && c.Location == CardLocation.SpellZone
                    && c.IsFaceup() && c.IsCode(CardId.Merrymaker));
        }

        private bool GungHoSummon()
        {
            return (Field(CardId.Champion) || spent.Contains(CardId.Tally) || !Bot.HasInExtra(CardId.Champion)
                || !DefaultCheckWhetherBotCanSearch()) && (UseBodies(CardId.Rockey, CardId.SpringKitt) || UseBodies(CardId.Brothers, CardId.SpringKitt)
                || UseBodies(CardId.Rockey, CardId.Brothers));
        }

        private bool TwinsSummon()
        {
            if (!Field(CardId.GungHo) || !Field(CardId.Merrymaker) || !Field(CardId.Champion)) return false;
            // Put a Machine in the GY for the hand summon of Regulus.
            return Hand(CardId.Regulus) ? UseBodies(CardId.Rockey, CardId.GungHo) : UseBodies(CardId.Rockey, CardId.Merrymaker);
        }

        private bool RecoverRatpier()
        {
            // Fraktall paid but no Beast arrived for Ferrijit. Use both
            // spent Xyz monsters before starting the available Gold line.
            if (Duel.Player != 0 || Duel.MainPhase == null || Duel.CurrentChain.Count != 0
                || !spent.Contains(CardId.Fraktall) || bearLock || hammerLock || disconnected.IsCancellationRequested
                || Field(CardId.Zexal) || Field(CardId.Ferrijit) || Field(CardId.Champion) || Field(CardId.Merrymaker)
                || !Bot.HasInExtra(CardId.Champion) || Bot.Hand.Any(c => Discards.Contains(c.Id) || c.IsCode(CardId.Kerass))
                || enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) return false;
            ClientCard bull = Body(CardId.Broadbull);
            ClientCard tiger = Body(CardId.Tigermortar);
            return bull != null && bull.OverlayCount == 0 && tiger != null && tiger.OverlayCount == 0
                && Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && OpensGolgonda(c) && !DefaultSpellWillBeNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c))
                && UseBodies(CardId.Broadbull, CardId.Tigermortar);
        }

        private bool FutureSummon()
        {
            if (Field(CardId.Zexal)) return false;
            if (Field(CardId.Champion) && (UseBodies(CardId.Twins, CardId.Merrymaker) || UseBodies(CardId.Twins, CardId.GungHo)
                || UseBodies(CardId.GungHo, CardId.Broadbull) || UseBodies(CardId.GungHo, CardId.Merrymaker))) return true;
            return !Hand(CardId.Fraktall) && !Field(CardId.Ferrijit) && UseBodies(CardId.Broadbull, CardId.Tigermortar);
        }

        private bool ElfSummon()
        {
            if (!Field(CardId.Bearbrumm) || Hand(CardId.Regulus)) return false;
            if (!Field(CardId.Champion))
                return Field(CardId.Kerass) && Field(CardId.Fraktall) && Bot.GetFaceupMonsters().Count(c => c.Level == 4) < 2
                    && Bot.Graveyard.Count(IsTri) >= 2 && Bot.Hand.Count > 0 && Searchable(CardId.Hammer)
                    && UseBodies(CardId.Bearbrumm, CardId.Kerass);
            return UseBodies(CardId.Bearbrumm, CardId.SpringKitt) || UseBodies(CardId.Bearbrumm, CardId.Kerass)
                || UseBodies(CardId.Bearbrumm, CardId.Kitt) || Field(CardId.Zexal) && UseBodies(CardId.Bearbrumm, CardId.Fraktall);
        }

        private bool UseBarrage()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Field(CardId.Drident) || Field(CardId.Broadbull) || Field(CardId.Tigermortar);
            bool use = !Field(CardId.Ratpier) && !Field(CardId.Drident) && !Field(CardId.Champion)
                && !Field(CardId.Broadbull) && Bot.HasInDeck(CardId.Ratpier);
            return Card.Location == CardLocation.Hand ? Planned(use) : use;
        }

        private bool PendingMonster(int id)
        {
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && link.ActivateLocation == CardLocation.MonsterZone && link.IsActivateCode(id)
                && (id != CardId.Champion || TargetedRemoval(link)));
        }

        // Shuraig must banish a card at resolution. Leave it the last enemy
        // card when both its trigger and Champion's detach trigger are offered.
        private bool RemovalAvailable(int other)
        {
            int count = Enemy.GetFieldCount();
            return count > 1 || count == 1 && !PendingMonster(other);
        }

        private bool TakingLastMonster()
        {
            return Enemy.GetMonsterCount() == 1 && PendingMonster(CardId.Zexal);
        }

        private bool ReserveHammerZone()
        {
            int zones = Util.GetBotAvailZonesFromExtraDeck(CardType.Link);
            if (zones == 0 || (zones & Zones.ExtraMonsterZones) != 0) return false;
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Hammer))
                || Bot.GetSpells().Any(c => c.IsCode(CardId.Hammer) && c.IsFacedown())
                    && Bot.Graveyard.Count(IsTri) >= 4 && Bot.HasInExtra(CardId.Shuraig);
        }

        private bool TwinsEffect()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.Grave)
                return Enemy.GetMonsterCount() > 1 && !Field(CardId.GungHo) && !Field(CardId.Merrymaker);
            if (Duel.Player != 1) return true;
            int room = Bot.MonsterZone.Take(5).Count(c => c == null);
            if (Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.GungHo)
                && link.ActivateLocation == CardLocation.Grave)) room--;
            return room > 1 || room == 1 && !ReserveHammerZone();
        }

        private bool ElfRevival()
        {
            if (!Ready() || Duel.Player != 1 || Enemy.GetMonsterCount() == 0) return false;
            // Elf resolves before the control change. Zexal needs a free
            // main zone, and Hammer may also need one of Elf's arrows.
            int room = Bot.MonsterZone.Take(5).Count(c => c == null);
            if (PendingMonster(CardId.Zexal))
            {
                room--;
                if (Grave(CardId.Twins) && Bot.Graveyard.Count(c => c.Rank == 4 && !c.IsCode(CardId.Twins)) >= 2)
                    room--;
            }
            return room > 1 || room == 1 && !ReserveHammerZone();
        }

        private bool TargetedRemoval(ChainInfo link)
        {
            return link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.MonsterZone
                && (link.IsActivateCode(CardId.Champion) && link.ActivateDescription != Util.GetStringId(CardId.Champion, 1)
                    || link.IsActivateCode(CardId.Captain) && link.ActivateDescription != Util.GetStringId(CardId.Captain, 0)
                    || link.IsActivateCode(CardId.Drident) && link.ActivateDescription != Util.GetStringId(CardId.Ratpier, 1));
        }

        private bool CanDestroyEnemy(ClientCard card)
        {
            if (card.Controller != 1 || !card.IsFaceup()
                || Duel.CurrentChainInfo.Any(link => TargetedRemoval(link) && link.Targets.Contains(card))) return false;
            if (card.Location == CardLocation.MonsterZone) return !TakingLastMonster();
            // Destroying a resolving Normal Spell does not stop its effect.
            return card.Location == CardLocation.SpellZone && (!Duel.CurrentChain.Contains(card)
                || card.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum));
        }

        private int PendingRemovals()
        {
            int pending = Duel.CurrentChainInfo.Count(TargetedRemoval);
            if (PendingMonster(CardId.Shuraig)) pending++;
            if (PendingMonster(CardId.Zexal)) pending++;
            return pending;
        }

        private bool FaceupRemoval()
        {
            // Reserve untargeted choices too. Shuraig would be forced to
            // banish our own card if every opposing card left the field.
            if (Enemy.GetFieldCount() == 1 && hammerForShuraig != null && Bot.HasInExtra(CardId.Shuraig)
                && Util.GetBotAvailZonesFromExtraDeck(CardType.Link) != 0
                && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Hammer)
                    && ReferenceEquals(link.RelatedCard, hammerForShuraig))) return false;
            return Enemy.GetFieldCount() > PendingRemovals()
                && Enemy.GetFaceupMonsters().Concat(Enemy.GetSpells()).Any(CanDestroyEnemy);
        }

        private IList<ClientCard> DestroyTarget(IList<ClientCard> cards, int min, int max)
        {
            return Threat(cards.Where(CanDestroyEnemy).ToList(), min, max) ?? Threat(cards, min, max);
        }

        private bool PreferredBroadbullEffect()
        {
            // An interrupted Drident can pass Ratpier to Broadbull. Summon
            // before a search can detach Ratpier if we can pay for both.
            // With one material prefer the search. Either offer can be absent.
            int first = Card.OverlayCount > 1 ? CardId.Ratpier : CardId.Broadbull;
            return ActivateDescription == Util.GetStringId(first, 1) && ZooEffect();
        }

        private bool ZooEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Ratpier, 1)) return !HoldDrident() && Live(CardId.Ratpier);
            if (Card.IsCode(CardId.Tigermortar))
                return Grave(CardId.Ratpier) && Live(CardId.Ratpier) && !Card.Overlays.Contains(CardId.Ratpier) && Field(CardId.Broadbull);
            if (Card.IsCode(CardId.Broadbull))
                return ActivateDescription == Util.GetStringId(CardId.Broadbull, 1) && DefaultCheckWhetherBotCanSearch();
            if (Card.IsCode(CardId.Drident))
                return (!Card.Overlays.Contains(CardId.Ratpier) || !Live(CardId.Ratpier) || Duel.Player == 1)
                    && FaceupRemoval();
            return false;
        }

        private bool GolgondaEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return Planned(!Field(CardId.Golgonda) && !Field(CardId.Champion) && !Field(CardId.Ferrijit) && !Field(CardId.Bearbrumm));
            if (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Golgonda, 1)) return Enemy.GetMonsterCount() > 0;
            if (!Planned(!Field(CardId.Champion) && !Field(CardId.Merrymaker) && !Field(CardId.Bearbrumm) && Bot.HasInExtra(CardId.Merrymaker)))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Golgonda, 0)) pendingGolgondaCost = Card;
            return true;
        }

        private bool IsGolgondaCost(ChainInfo link)
        {
            ClientCard field = Bot.GetFieldSpellCard();
            if (field == null || !field.IsFaceup() || !field.IsCode(CardId.Golgonda)) return false;
            if (link == null) return Duel.CurrentChain.Count == 0 && pendingGolgondaCost == field;
            return link.RelatedCard == field && link.ActivateLocation == CardLocation.SpellZone
                && link.IsActivateCode(CardId.Golgonda) && link.ActivateDescription == Util.GetStringId(CardId.Golgonda, 0);
        }

        private IList<ClientCard> GolgondaAttackLock(IList<ClientCard> cards)
        {
            ChainInfo field = RouteLink();
            if (Duel.Player != 1 || Duel.GetCurrentSolvingChainInfo() != null || field == null
                || field.ActivateLocation != CardLocation.SpellZone
                || field.ActivateDescription != Util.GetStringId(CardId.Golgonda, 1)) return null;
            // Champion may already be returning the strongest monster.
            // Keep Gung-Ho's intervening summon separate from that target.
            var offered = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone && c.IsFaceup()).ToList();
            if (!Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.MonsterZone
                && link.IsActivateCode(CardId.Champion) && link.ActivateDescription == Util.GetStringId(CardId.Champion, 2)
                && link.Targets.Any(offered.Contains))) return null;
            var remaining = offered.Where(CanDestroyEnemy).ToList();
            ClientCard tyrant = remaining.FirstOrDefault(c => c.IsAttack() && TyrantCanResetMajesty(c));
            return tyrant == null ? Threat(remaining, 1, 1) : new List<ClientCard> { tyrant };
        }

        private bool BootyEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Booty, 0) && Card.Location == CardLocation.SpellZone
                && Card.IsFaceup()) return Enemy.GetFaceupMonsters().Count > 0;
            bool use = !Field(CardId.Champion) && !Field(CardId.Golgonda) && !Hand(CardId.Golgonda)
                && !Field(CardId.Ferrijit) && !Field(CardId.Bearbrumm);
            return Card.Location == CardLocation.Hand ? Planned(use) : use;
        }

        private bool LiveAttachment(ClientCard card)
        {
            return CanAttach(card.Id) && !spent.Contains(card.Id) && !DefaultCheckWhetherCardIsNegated(card);
        }

        private bool ProtectMerryFromMagia()
        {
            return Duel.Player == 0 && !bearLock && !hammerLock && !GraveLocked()
                && Bot.HasInExtra(CardId.Champion) && !spent.Contains(CardId.Tally) && Live(CardId.Tally)
                && Searchable(CardId.SpringKitt) && !Enemy.HintDescriptions.Contains(Util.GetStringId(CardId.Magia, 3))
                && Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Magia) && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool MerryEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Merrymaker, 1))
                return Duel.Player == 1 && (Util.IsChainTarget(Card) || Enemy.GetMonsterCount() > 0);
            // Magia can destroy Merry on its optional mill. Try attaching
            // from the GY first so the host survives that response.
            if (Card == cheatedMerry && Card.OverlayCount == 0 && !Card.IsMonsterNotBeXyzMaterial()
                && ProtectMerryFromMagia() && Bot.Graveyard.Any(LiveAttachment))
                return false;
            return Bot.HasInDeck(CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.SpringKitt);
        }

        private bool SpringMonster()
        {
            if (!Ready()) return false;
            if (Card.IsCode(CardId.Rockey) && (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Rockey, 0)))
                return Grave(CardId.SpringKitt) || !Field(CardId.Champion) && (Grave(CardId.Golgonda) || Grave(CardId.Brothers) || Grave(CardId.Captain));
            if (Card.IsCode(CardId.Brothers) && (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Brothers, 0)))
                return !Field(CardId.Merrymaker) || Field(CardId.Champion);
            if (Card.IsCode(CardId.Captain) && ActivateDescription == Util.GetStringId(CardId.Captain, 1))
                return Duel.Player == 1 && FaceupRemoval();
            if (Card.Location == CardLocation.MonsterZone || Field(CardId.Champion)) return false;
            if (ShortSetup() && MachineReady() && (Hand(CardId.Regulus) || Searchable(CardId.Regulus))) return false;
            ClientCard merry = Body(CardId.Merrymaker);
            return merry != null && (Card.IsCode(CardId.Rockey) || merry.OverlayCount == 0
                || Card.IsCode(CardId.Captain) && Card.Location == CardLocation.Grave);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            // The detach trigger can arrive as a generic effect question.
            // Accepting it as the ignition search can bounce our freshly summoned Kitt.
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Champion, 2))
                return EnemyBoard() ? RemovalAvailable(CardId.Shuraig) : Duel.Player == 0 && Field(CardId.Golgonda);
            return ActivateDescription == Util.GetStringId(CardId.Champion, 1) && Card.OverlayCount > 0
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Tally, CardId.Regulus, CardId.SpringKitt);
        }

        private bool TallyEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Enemy.GetFaceupMonsters().Any(c => c.OverlayCount > 0)
                    || Field(CardId.Champion) && EnemyBoard() && Bot.GetFaceupMonsters().Any(c => c.OverlayCount > 0);
            if (!DefaultCheckWhetherBotCanSearch() || Duel.GetCurrentChainCard() != null
                || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            if (Card.Location == CardLocation.Hand && !Committed() && CurrentTiming == -1
                && Duel.MainPhase != null && Duel.Player == 0 && Bot.DeckTrackingActive) return Planned(false);
            ClientCard champion = Body(CardId.Champion);
            if (champion != null) return !ShortSetup() && champion.OverlayCount > 0 && !Field(CardId.GungHo);
            if (Duel.Player != 0 || Field(CardId.Merrymaker) || Field(CardId.Drident)) return false;
            // Do not spend the shared search/revival on the Fraktall window.
            // Two Level 4s or an available Tri-Brigade line already reach Sargas.
            if (Bot.GetFaceupMonsters().Count(c => c.Level == 4) >= 2 || Field(CardId.Ferrijit)
                || Field(CardId.Fraktall) && (TriFuel() >= 2 || Field(CardId.Bearbrumm))) return false;
            // Golgonda can discard this copy and Sargas can search another.
            if (Card.Location == CardLocation.Hand && Field(CardId.Golgonda)
                && Bot.HasInExtra(CardId.Merrymaker) && Bot.HasInExtra(CardId.Champion)
                && (Searchable(CardId.Tally) || Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Tally)))) return false;
            if (Field(CardId.Golgonda))
                return !Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Watch, CardId.Booty, CardId.Rockey,
                    CardId.Brothers, CardId.Captain, CardId.SpringKitt));
            return !Hand(CardId.SpringKitt) && Bot.GetFaceupMonsters().Any(c => c.Level == 4
                && c.IsCode(CardId.Fraktall, CardId.Rockey, CardId.Brothers));
        }

        private bool GungHoEffect()
        {
            if (!Ready()) return false;
            // Both effects use the same once-per-turn limit. Reserve two
            // materials for the Regulus search instead of fetching Captain.
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.GungHo, 0))
                return Card.Location == CardLocation.Grave || Card.OverlayCount < 2;
            return Card.Location == CardLocation.MonsterZone && Card.OverlayCount >= 2;
        }

        private bool CanExtendWithKitt(int freeZones)
        {
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !bearLock && !hammerLock && !spent.Contains(CardId.SpringKitt)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.SpringKitt)
                && Body(CardId.Champion) != null && Body(CardId.SpringKitt) == null
                && Bot.HasInExtra(CardId.GungHo) && Bot.MonsterZone.Take(5).Count(c => c == null) >= freeZones;
        }

        private bool CaptainFollowup(int freeZones)
        {
            return cheatedHost && !properHost && CanExtendWithKitt(freeZones)
                && (Body(CardId.Champion).Overlays.Contains(CardId.Merrymaker)
                    || Body(CardId.Champion).OverlayCount == 0 && spent.Contains(CardId.Captain))
                && !Hand(CardId.Regulus) && !GraveLocked() && !disconnected.IsCancellationRequested
                && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia);
        }

        private bool SpringKittEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Field(CardId.GungHo) || !Field(CardId.Merrymaker) && !Field(CardId.Champion);
            if (Card.Location != CardLocation.Hand || Field(CardId.SpringKitt)) return false;
            // Champion may have removed Spirit Dragon since Tally resolved.
            ClientCard partner = Body(CardId.Rockey) ?? (spent.Contains(CardId.Brothers) ? Body(CardId.Brothers) : null);
            if (spent.Contains(CardId.Tally) && partner != null && LevelFourMaterial(partner)
                && CanExtendWithKitt(1) && !disconnected.IsCancellationRequested) return true;
            if (spent.Contains(CardId.Tally) && Body(CardId.Captain) != null && CaptainFollowup(1)) return true;
            if (Field(CardId.Merrymaker) && !Field(CardId.GungHo)) return false;
            return Planned(Field(CardId.GungHo) || Field(CardId.Zexal) || !Field(CardId.Champion) && (Field(CardId.Rockey) || Field(CardId.Brothers)
                || Field(CardId.Fraktall) && !Field(CardId.Bearbrumm) && TriFuel() < 2));
        }

        private bool NormalSpringans()
        {
            return !FinishingLink() && (Bot.GetFaceupMonsters().Any(c => c.Level == 4)
                || Hand(CardId.SpringKitt) || Card.IsCode(CardId.Rockey) && Grave(CardId.SpringKitt) || Bot.GetMonsterCount() == 0);
        }

        private static bool IsTri(ClientCard c)
        {
            return c.IsCode(CardId.Fraktall, CardId.Kitt, CardId.Nervall, CardId.Kerass, CardId.SpringKitt, CardId.Hammer, CardId.Ferrijit, CardId.Shuraig, CardId.Bearbrumm);
        }

        private int TriFuel()
        {
            return Bot.Graveyard.Count(c => c.IsCode(CardId.Ratpier, CardId.Broadbull, CardId.Drident, CardId.Tigermortar)
                || IsTri(c) && !c.IsCode(CardId.Hammer));
        }

        private bool TriBrigadeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Card.IsCode(CardId.Kitt) ? Bot.HasInDeck(CardId.Nervall, CardId.SpringKitt) : DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
            {
                if (Card.IsCode(CardId.Kerass)) return Planned(!FinishingLink() && !Field(CardId.Bearbrumm)
                    && !Field(CardId.Fraktall) && (TriFuel() > 0 || Hand(CardId.Nervall) || Hand(CardId.Kitt)));
                return Card.IsCode(CardId.Fraktall) && Planned(Bot.HasInDeck(CardId.Kitt, CardId.Nervall) && !Field(CardId.Bearbrumm));
            }
            if (Card.IsCode(CardId.Fraktall) && ActivateDescription != Util.GetStringId(CardId.Fraktall, 1)) return false;
            if (ShortSetup() && !Committed() && !Field(CardId.Champion)) return false;
            bool canLink = TriFuel() >= 2 && !Field(CardId.Bearbrumm) && !Field(CardId.Shuraig) && !FinishingLink();
            if (Card.Id == CardId.Fraktall && !Committed() && (Grave(CardId.Fraktall) || Grave(CardId.SpringKitt))
                && Bot.Hand.Count >= 2 && Bot.HasInExtra(CardId.Bearbrumm) && canLink)
                return Planned(true);
            return canLink;
        }

        private bool FerrijitEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw();
            return !Field(CardId.Fraktall) && (Hand(CardId.Fraktall) || Hand(CardId.Kerass) || Hand(CardId.SpringKitt) || Hand(CardId.Kitt));
        }

        private bool BearbrummEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Searchable(CardId.Hammer) && Bot.Hand.Count > 0 && !Hand(CardId.Hammer);
            if (Bot.Hand.Count < 2 || Field(CardId.SpringKitt) || FinishingLink()) return false;
            if (Field(CardId.Champion)) return Field(CardId.Zexal) && Bot.Banished.Any(c => c.IsCode(CardId.SpringKitt, CardId.Kerass, CardId.Kitt));
            return (Field(CardId.Fraktall) || Field(CardId.Kerass) && Bot.Hand.Count >= 3)
                && !Field(CardId.Ratpier) && Bot.Banished.Any(c => c.IsCode(CardId.Fraktall, CardId.Ratpier, CardId.SpringKitt));
        }

        private bool HammerAmbush()
        {
            if (!Ready() || Duel.Player != 1 || !EnemyBoard()) return false;
            if (!Util.IsChainTarget(Card) && (TakingLastMonster() || Enemy.GetFieldCount() <= PendingRemovals())) return false;
            // Shuraig triggers after the chain. With other interruptions up,
            // wait for a card that will still be on the field at that point.
            if (Enemy.GetMonsterCount() == 0 && !Util.IsChainTarget(Card)
                && (Field(CardId.Zexal) && Field(CardId.Champion)
                    || Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Regulus)))
                && Enemy.GetSpells().All(c => c.IsFaceup() && Duel.CurrentChain.Contains(c)
                    && !c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum))) return false;
            int fuel = Bot.Graveyard.Count(IsTri);
            // Standard demands the exact Link Rating, four for Shuraig.
            // The four cards leave the graveyard as cost before Captain's
            // response window. Remember this exact Hammer through this chain.
            hammerForShuraig = fuel >= 4 && Bot.HasInExtra(CardId.Shuraig) ? Card : null;
            return hammerForShuraig != null || fuel >= 2 && (Util.IsChainTarget(Card) || Duel.Phase == DuelPhase.End);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                // OnHintZone already maps either player's resolved Impermanence
                // to our columns. Keep GameAI's usual order within the offer.
                int offered = available & Zones.SpellZones;
                int safe = offered;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    safe &= ~(1 << column);
                if (safe != 0 && safe != offered) return safe;
            }
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Elf || cardId == CardId.Ferrijit || cardId == CardId.Bearbrumm || cardId == CardId.Shuraig)
                {
                    if ((available & 32) != 0) return 32;
                    if ((available & 64) != 0) return 64;
                }
                // Keep extra zones and Ferrijit's left diagonal clear for Links.
                foreach (int zone in new[] { 8, 2, 16, 4, 1 })
                    if ((available & zone) != 0) return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Tally, 1))
            {
                // The server can restrict placement further than the idle
                // menu showed. Recheck the actual spell before detaching.
                ChainInfo link = RouteLink();
                int column = -1;
                if (link != null && link.ActivateController == 0 && link.IsActivateCode(CardId.Tally)
                    && link.ActivateLocation == CardLocation.SpellZone)
                    column = link.ActivateSequence;
                else if (Duel.CurrentChain.Count == 0)
                {
                    var active = Bot.GetSpells().Where(c => c.Controller == 0 && c.IsFaceup()
                        && c.IsCode(CardId.Tally)).ToList();
                    if (active.Count == 1) column = active[0].Sequence;
                }
                if (infiniteImpermanenceNegatedColumns.Contains(column))
                {
                    payingTally = false;
                    return false;
                }
                ClientCard champion = Body(CardId.Champion);
                payingTally = champion != null && champion.OverlayCount > 0
                    && Bot.MonsterZone.Take(5).Any(c => c == null)
                    && (!bearLock || Hand(CardId.SpringKitt) || Searchable(CardId.SpringKitt)
                        || !GraveLocked() && Grave(CardId.SpringKitt));
                return payingTally;
            }
            if (desc == Util.GetStringId(CardId.Tally, 2) || desc == Util.GetStringId(CardId.Tenki, 0)) return true;
            if (desc == Util.GetStringId(CardId.Watch, 0)) return Field(CardId.Golgonda);
            return base.OnSelectYesNo(desc);
        }

        private bool RegulusNeedsDirectSummon()
        {
            if (GraveLocked()) return true;
            // With Merrymaker still on the field, Twins can send Gung-Ho
            // to the GY for the Ratpier line's Regulus equip.
            if (Body(CardId.Merrymaker) != null) return false;
            int machines = Bot.Graveyard.Count(c => c.IsMonster() && (c.HasRace(CardRace.Machine)
                || c.Race == 0 && c.Data != null && (c.Data.Race & (int)CardRace.Machine) != 0));
            if (machines == 0) return true;
            // On a single detach, Merrymaker may still be under Champion.
            // Leave room for Kitt to revive the only available Machine.
            return machines == 1 && Grave(CardId.Rockey) && Grave(CardId.SpringKitt)
                && !springUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.SpringKitt)
                && Bot.MonsterZone.Take(5).Count(c => c == null) >= 2;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(CardId.GungHo))
                {
                    // A properly summoned Merrymaker is still on the field on
                    // the Fraktall line. There is no Machine in the GY yet.
                    int choice = !DefaultCheckWhetherBotCanSearch() || !Field(CardId.Champion)
                        || Field(CardId.Merrymaker) && !Grave(CardId.Shuraig)
                        || ReferenceEquals(link, gungHoRegulus) && RegulusNeedsDirectSummon() ? 1152 : 1190;
                    if (options.Contains(choice)) return options.IndexOf(choice);
                }
                if (link.IsActivateCode(CardId.Champion) && options.Contains(Util.GetStringId(CardId.Champion, 4)))
                    return options.IndexOf(Util.GetStringId(CardId.Champion, 4));
                if (link.IsActivateCode(CardId.Hammer) && options.Contains(Util.GetStringId(CardId.Hammer, 2)))
                    return options.IndexOf(Util.GetStringId(CardId.Hammer, 2));
            }
            return base.OnSelectOption(options);
        }

        private bool SingleSummonsOnly()
        {
            return Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters())
                .Any(c => c.Id == CardId.SpiritDragon && !c.IsDisabled());
        }

        private bool GraveLocked()
        {
            return new[] { Bot.SpellZone[5], Enemy.SpellZone[5] }.Any(c => c != null && c.IsFaceup()
                && c.Id == CardId.Necrovalley && !c.IsDisabled());
        }

        private static bool CanAttach(int id)
        {
            return id == CardId.Rockey || id == CardId.Brothers || id == CardId.Captain;
        }

        private static bool SpringBody(int id)
        {
            return id == CardId.SpringKitt || CanAttach(id);
        }

        // c9175957 checks the exact paid count after adding one monster.
        // Count physical copies, including those just detached, but never
        // count a cheated Merry or pay with material that cannot reach the GY
        // in expectation of reviving it. Both forecast and prompt use this rule.
        private static List<T> TallyMaterials<T>(IEnumerable<T> offered, Func<T, int> code,
            int min, int max, int room, bool single, int available, bool proper, bool grave, bool triOnly)
        {
            Func<T, bool> live = card => grave && (triOnly ? code(card) == CardId.SpringKitt
                : SpringBody(code(card)) || proper && code(card) == CardId.Merrymaker);
            int cap = Math.Min(Math.Min(max, room), single ? 1 : 3);
            var order = offered.OrderByDescending(live).ThenBy(c => TallyPriority(code(c))).ToList();
            int count = Math.Min(Math.Min(cap, order.Count), available + order.Count(live));
            return order.Take(Math.Max(min, count)).ToList();
        }

        private IList<ClientCard> TallyCost(IList<ClientCard> cards, int min, int max)
        {
            ClientCard champion = Body(CardId.Champion);
            if (champion == null || max < 1) return null;
            bool proper = properHost || !cheatedHost && champion.Overlays.Any(id =>
                id == CardId.Fraktall || id == CardId.Ratpier || id == CardId.SpringKitt);
            bool grave = !GraveLocked();
            Func<ClientCard, bool> legal = c => bearLock ? c.Id == CardId.SpringKitt : SpringBody(c.Id);
            int available = Bot.Hand.Count(legal) + (grave ? Bot.Graveyard.Count(legal) : 0);
            var own = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Overlay).Distinct();
            bool toGrave = grave && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay);
            // If Merry's mill was stopped, Captain can still enable Kitt
            // from hand. Leave Merry attached to pay for Captain next turn.
            if (min <= 1 && available == 0 && toGrave && Bot.GetMonsterCount() == 1
                && champion.OverlayCount == 2 && champion.Overlays.Contains(CardId.Captain)
                && Searchable(CardId.SpringKitt) && CaptainFollowup(2))
            {
                var captain = own.FirstOrDefault(c => c.IsCode(CardId.Captain) && c.OwnTargets.Contains(champion));
                if (captain != null) return new List<ClientCard> { captain };
            }
            if (DefaultCheckWhetherBotCanSearch() && (!bearLock || Bot.HasInDeck(CardId.SpringKitt))) available++;
            var pick = TallyMaterials(own, c => c.Id, Math.Max(1, min), max,
                Bot.MonsterZone.Take(5).Count(c => c == null), SingleSummonsOnly(), available, proper,
                toGrave, bearLock);
            return pick.Count > 0 && pick.Count >= min && pick.Count <= max ? pick : null;
        }

        private IList<ClientCard> TriCost(int source, IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // SelectSubGroup can ask repeatedly for just one card. Once a
            // Link-2 group is finishable, continue only for the Link-4 line.
            bool big = Bot.HasInExtra(CardId.Shuraig) && (source == CardId.Hammer ? Bot.Graveyard.Count(IsTri) >= 4
                : TriFuel() >= 4 && (Field(CardId.Ferrijit) || Field(CardId.Champion) || EnemyBoard()));
            if (min == 0 && cancelable && !big) return new List<ClientCard>();
            int count = Math.Max(min, Math.Min(big ? 4 : 2, Math.Min(max, cards.Count)));
            if (big)
                return Prefer(cards, count, max, CardId.Tigermortar, CardId.Broadbull, CardId.Ratpier, CardId.Drident, CardId.SpringKitt,
                    CardId.Nervall, CardId.Kitt, CardId.Fraktall, CardId.Kerass, CardId.Bearbrumm, CardId.Ferrijit, CardId.Shuraig, CardId.Hammer);
            if (source == CardId.Fraktall && !Grave(CardId.Fraktall) && Grave(CardId.SpringKitt))
                return Prefer(cards, count, max, CardId.SpringKitt, CardId.Nervall, CardId.Kitt, CardId.Ratpier, CardId.Kerass);
            return Prefer(cards, count, max, CardId.Fraktall, CardId.Nervall, CardId.Kitt, CardId.Ratpier, CardId.SpringKitt, CardId.Kerass, CardId.Hammer);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return null;
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == CardId.Tally && Duel.GetCurrentSolvingChainInfo() == null
                    && RouteLink().ActivateLocation != CardLocation.Grave) return TallyCost(cards, min, max);
                if (source == CardId.Zexal) return Prefer(cards, min, max, CardId.Twins, CardId.GungHo, CardId.Merrymaker, CardId.Broadbull);
                if (source == CardId.Captain) return Prefer(cards, min, max, CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.Merrymaker);
                if (source == CardId.Broadbull || source == CardId.Drident || source == CardId.Tigermortar)
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Ratpier, CardId.Drident, CardId.Barrage);
                return null;
            }

            switch (source)
            {
                case CardId.Tenki:
                    return !Hand(CardId.Ratpier) && !Field(CardId.Champion) ? Prefer(cards, min, max, CardId.Ratpier, CardId.Fraktall)
                        : Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier);
                case CardId.Ratpier:
                    return Prefer(cards, min, max, CardId.Barrage);
                case CardId.Barrage:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Tenki, CardId.Barrage);
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Drident, CardId.Tigermortar, CardId.Broadbull);
                    return Prefer(cards, min, max, CardId.Ratpier);
                case CardId.Drident:
                case CardId.Tigermortar:
                case CardId.Broadbull:
                    if (hint == Util.GetStringId(CardId.Tigermortar, 2)) return Prefer(cards, min, max, CardId.Broadbull, CardId.Drident, CardId.Tigermortar);
                    if (hint == HintMsg.Destroy) return DestroyTarget(cards, min, max);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier);
                    return Prefer(cards, min, max, CardId.Ratpier);
                case CardId.Golgonda:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Merrymaker, CardId.GungHo);
                    if (hint == HintMsg.Faceup && min == 1 && max == 1)
                        return GolgondaAttackLock(cards) ?? Threat(cards, min, max);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Booty, CardId.Watch, CardId.Captain, CardId.Brothers, CardId.Rockey, CardId.SpringKitt, CardId.Tally);
                case CardId.Booty:
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Golgonda);
                case CardId.Watch:
                    return hint == HintMsg.ToGrave ? Prefer(cards, min, max, CardId.Captain, CardId.Rockey, CardId.Brothers)
                        : Prefer(cards, min, max, CardId.Golgonda, CardId.Rockey, CardId.SpringKitt, CardId.Brothers);
                case CardId.Merrymaker:
                    return Prefer(cards, min, max, CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.SpringKitt);
                case CardId.Rockey:
                case CardId.Brothers:
                case CardId.Captain:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Merrymaker, CardId.GungHo);
                    if (hint == HintMsg.Destroy) return DestroyTarget(cards, min, max);
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Golgonda, CardId.Brothers, CardId.Captain);
                case CardId.Champion:
                    if (hint == HintMsg.AddToHand && ShortSetup() && MachineReady() && !Hand(CardId.Regulus))
                        return Prefer(cards, min, max, CardId.Regulus, CardId.Tally);
                    if (hint == HintMsg.AddToHand)
                        return Hand(CardId.Tally) ? Prefer(cards, min, max, CardId.Regulus, CardId.SpringKitt, CardId.Rockey)
                            : Prefer(cards, min, max, CardId.Tally, CardId.Regulus, CardId.SpringKitt);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Golgonda);
                case CardId.Tally:
                    // Prefer a graveyard copy even on a one-body revival. With
                    // more room keep distinct bodies for Gung-Ho and Merrymaker.
                    if (min >= 1 && cards.All(c => c.Location == CardLocation.Hand || c.Location == CardLocation.Grave))
                    {
                        var distinct = cards.Where(c => c.Controller == 0).GroupBy(c => c.CurrentCode)
                            .Select(g => g.OrderBy(c => c.Location == CardLocation.Grave ? 0 : 1).First()).ToList();
                        // Keep Kitt in hand for a second summon when Spirit
                        // limits the group or an attachment was negated.
                        if (min == 1 && max == 1 && Hand(CardId.SpringKitt) && CanExtendWithKitt(2))
                        {
                            if (Body(CardId.Rockey) == null && distinct.Any(c => c.IsCode(CardId.Rockey)))
                                return Prefer(distinct, min, max, CardId.Rockey);
                            if (spent.Contains(CardId.Brothers) && Body(CardId.Brothers) == null
                                && distinct.Any(c => c.IsCode(CardId.Brothers) && c.Location == CardLocation.Grave))
                                return Prefer(distinct, min, max, CardId.Brothers);
                        }
                        if (min == 1 && max == 1 && Hand(CardId.SpringKitt) && CaptainFollowup(2)
                            && distinct.Count == 2 && distinct.Any(c => c.IsCode(CardId.Captain) && c.Location == CardLocation.Grave))
                            return Prefer(distinct, min, max, CardId.Captain);
                        var group = Prefer(distinct, min, max, CardId.SpringKitt, CardId.Rockey,
                            CardId.Merrymaker, CardId.Brothers, CardId.Captain);
                        if (group != null) return group;
                    }
                    if (hint == HintMsg.AddToHand)
                    {
                        if (SingleSummonsOnly() && !Hand(CardId.SpringKitt) && Body(CardId.Rockey) == null
                            && (Hand(CardId.Rockey) || !GraveLocked() && Grave(CardId.Rockey))
                            && CanExtendWithKitt(2) && cards.Any(c => c.IsCode(CardId.SpringKitt)))
                            return Prefer(cards, min, max, CardId.SpringKitt);
                        return !bearLock && (Hand(CardId.SpringKitt) || !GraveLocked() && Grave(CardId.SpringKitt))
                            ? Prefer(cards, min, max, CardId.Brothers, CardId.Rockey, CardId.Captain)
                            : Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Brothers, CardId.Captain);
                    }
                    if (hint == HintMsg.Target) return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Champion);
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Merrymaker, CardId.Brothers, CardId.Captain);
                case CardId.GungHo:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Captain);
                    var selected = Prefer(cards, min, max, CardId.Regulus, CardId.SpringKitt, CardId.Rockey, CardId.Captain);
                    if (hint == HintMsg.OperateCard)
                        gungHoRegulus = selected != null && selected.Count == 1 && selected[0].IsCode(CardId.Regulus)
                            ? Duel.GetCurrentSolvingChainInfo() : null;
                    return selected;
                case CardId.SpringKitt:
                    if (!Field(CardId.GungHo) && !Field(CardId.Champion))
                        return Prefer(cards, min, max, CardId.Fraktall, CardId.Rockey, CardId.Brothers, CardId.Kitt);
                    return Prefer(cards, min, max, CardId.Rockey, CardId.Fraktall, CardId.GungHo, CardId.Merrymaker, CardId.Brothers, CardId.Kitt);
                case CardId.Regulus:
                    return Prefer(cards, min, max, CardId.GungHo, CardId.Merrymaker, CardId.Captain, CardId.Brothers, CardId.Rockey, CardId.Regulus);
                case CardId.Zexal:
                    return Threat(cards, min, max);
                case CardId.Twins:
                    return Prefer(cards, min, max, CardId.GungHo, CardId.Broadbull, CardId.Merrymaker, CardId.Drident, CardId.Tigermortar);
                case CardId.Fraktall:
                case CardId.Nervall:
                case CardId.Kerass:
                case CardId.Kitt:
                case CardId.Hammer:
                    if (hint == HintMsg.Remove) return TriCost(source, cards, min, max, cancelable);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Shuraig, CardId.Bearbrumm, CardId.Ferrijit);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fraktall, CardId.SpringKitt, CardId.Kerass, CardId.Kitt);
                    if (source == CardId.Kitt && hint == HintMsg.ToGrave && Grave(CardId.Fraktall)
                        && (spent.Contains(CardId.Nervall) || !Bot.HasInDeck(CardId.Nervall) || !DefaultCheckWhetherBotCanSearch()))
                        return Prefer(cards, min, max, CardId.SpringKitt, CardId.Nervall);
                    return Prefer(cards, min, max, CardId.Kitt, CardId.Nervall, CardId.SpringKitt, CardId.Kerass);
                case CardId.Ferrijit:
                case CardId.Bearbrumm:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Hammer);
                    if (source == CardId.Bearbrumm && hint == HintMsg.ToDeck && cards.Any(c => c.Id != CardId.Hammer))
                        return Prefer(cards, min, max, CardId.Brothers, CardId.Golgonda, CardId.Kerass, CardId.Booty,
                            CardId.Tenki, CardId.Watch, CardId.Barrage, CardId.Tally, CardId.Ratpier, CardId.Kitt,
                            CardId.Nervall, CardId.Captain, CardId.Rockey, CardId.Fraktall, CardId.SpringKitt,
                            CardId.InfiniteImpermanence, CardId.AshBlossomJoyousSpring);
                    if (hint == HintMsg.SpSummon)
                        return Field(CardId.Champion) ? Prefer(cards, min, max, CardId.SpringKitt, CardId.Kerass, CardId.Kitt, CardId.Fraktall)
                            : Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier, CardId.SpringKitt, CardId.Kerass, CardId.Kitt);
                    if (source == CardId.Bearbrumm && hint == HintMsg.Discard && min == 2 && max == 2)
                    {
                        // Only one Tally and one Hammer can summon this turn.
                        // Preserve the last of each before spending a hand trap.
                        var payable = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                            .Distinct().GroupBy(c => c.Id)
                            .SelectMany(g => g.Skip(g.Key == CardId.Hammer || g.Key == CardId.Tally ? 1 : 0)).ToList();
                        if (payable.Count >= 2 && payable.Any(c => c.IsCode(CardId.Hammer, CardId.Tally)))
                            return Prefer(payable, min, max, CardId.Brothers, CardId.Golgonda, CardId.Kerass,
                                CardId.Booty, CardId.Tenki, CardId.Watch, CardId.Barrage, CardId.Ratpier, CardId.Kitt,
                                CardId.Nervall, CardId.Captain, CardId.Rockey, CardId.Hammer, CardId.Tally,
                                CardId.InfiniteImpermanence, CardId.AshBlossomJoyousSpring);
                    }
                    return Prefer(cards, min, max, CardId.Brothers, CardId.Golgonda, CardId.Kerass, CardId.Booty, CardId.Tenki, CardId.Watch, CardId.Barrage,
                        CardId.Ratpier, CardId.Kitt, CardId.Nervall, CardId.Captain, CardId.Rockey, _CardId.InfiniteImpermanence, _CardId.AshBlossom);
                case CardId.Shuraig:
                    if (hint == HintMsg.Remove)
                    {
                        // Only lower links still need their targets. Shuraig
                        // chooses now, after all higher links have resolved.
                        var reserved = Duel.CurrentChainInfo.Take(Math.Max(0, Duel.SolvingChainIndex - 1))
                            .Where(TargetedRemoval).SelectMany(link => link.Targets).ToList();
                        return Threat(cards.Where(c => !reserved.Contains(c)).ToList(), min, max)
                            ?? Threat(cards, min, max);
                    }
                    return Field(CardId.Champion) ? Prefer(cards, min, max, CardId.Kerass, CardId.SpringKitt, CardId.Kitt)
                        : Prefer(cards, min, max, CardId.SpringKitt, CardId.Fraktall, CardId.Kerass);
                case CardId.Elf:
                    return Prefer(cards, min, max, CardId.Ferrijit, CardId.Bearbrumm, CardId.Kitt, CardId.Kerass);
            }
            return null;
        }
    }
}
