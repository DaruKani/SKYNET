using System;
using System.Collections.Generic;
using System.Threading;
using YGOSharp.OCGWrapper;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("SacredBeastFiendsmith", "AI_SacredBeastFiendsmith")]
    public class SacredBeastFiendsmithExecutor : FiendsmithRouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Raviel = 96345184; // Infinity of the Sacred Beasts - Raviel, Lord of Phantasms
            public const int Summoner = 22734799; // Summoner of the Sacred Beasts
            public const int Martyr = 59138498; // Martyr of the Sacred Beasts
            public const int Hamon = 50251045; // Calamity of the Sacred Beasts - Hamon, Lord of Striking Thunder
            public const int Uria = 23856331; // Inferno of the Sacred Beasts - Uria, Lord of Searing Flames
            public const int FiendsmithEngraver = 60764609; // Fiendsmith Engraver
            public const int LacrimaTheCrimsonTears = 28803166; // Lacrima the Crimson Tears

            // Spell Cards
            public const int Released = 38776201; // Sacred Beasts Released
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Thunderclap = 1259915; // Sacred Beasts Thunderclap
            public const int Paradise = 65861210; // Fallen Paradise of the Sacred Beasts
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Assault = 50147815; // Sacred Beasts Combined Assault

            // Extra Deck
            public const int Varudras = 70636044; // Varudras, the Final Bringer of the End Times
            public const int Chaos = 7894706; // The Chaotic Phantasmal Sacred Beasts (Overframe 7894707)
            public const int Colossus = 15291624; // Thunder Dragon Colossus
            public const int Gustav = 56910167; // Superdreadnought Rail Cannon Gustav Max
            public const int MoonOfTheClosedHeaven = 71818935; // Moon of the Closed Heaven
            public const int Reprodocus = 34989413; // Reprodocus
            public const int FiendsmithsRequiem = 2463794; // Fiendsmith's Requiem
            public const int Quartet = 27519978; // Charmer Quartet in Bloom
            public const int FiendsmithsSequence = 49867899; // Fiendsmith's Sequence
            public const int Chorozo = 66532962; // Magistus Chorozo
            public const int FiendsmithsLacrima = 46640168; // Fiendsmith's Lacrima
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int DDDWaveHighKingCaesar = 79559912; // D/D/D Wave High King Caesar

            // Other card references
            public const int SwordsoulBlackout = 14821890; // Swordsoul Blackout
            public const int SwordsoulOfMoYe = 20001443; // Swordsoul of Mo Ye
            public const int QixingLongyuan = 47710198; // Swordsoul Sinister Sovereign - Qixing Longyuan
        }

        private static readonly int[] Beasts = { CardId.Raviel, CardId.Hamon, CardId.Uria };

        public SacredBeastFiendsmithExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            // Check every offered column before the inherited monster-only
            // handler can spend a different copy of Impermanence.
            int imperm = Executors.IndexOf(Executors.First(e => e.CardId == CardId.InfiniteImpermanence));
            Executors.Insert(imperm, new CardExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, CoverBlackout));
            Executors.Insert(imperm, new CardExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, DenyRevivalOrToken));
            AddExecutor(ExecutorType.Activate, CardId.Varudras, VarudrasEffect);
            AddExecutor(ExecutorType.Activate, CardId.Chaos, () => Ready() && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                && (Duel.Player == 0 || Respond() || Enemy.BattlingMonster != null));
            AddExecutor(ExecutorType.Activate, CardId.Colossus);
            AddExecutor(ExecutorType.Activate, CardId.Gustav);
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += Disconnect;
            AddExecutor(ExecutorType.GoToEndPhase, PreserveAnswer);
            AddExecutor(ExecutorType.GoToBattlePhase, () =>
            {
                PrepareDecision();
                return _directStop || _taxStop && _candidate == null;
            });
            AddExecutor(ExecutorType.SpellSet, () => _taxStop && _candidate == null &&
                Card.IsCode(CardId.Assault, CardId.InfiniteImpermanence, CardId.CalledByTheGrave));
            AddExecutor(ExecutorType.Activate, TrySacredPlan);
            AddExecutor(ExecutorType.Summon, TrySacredPlan);
            AddExecutor(ExecutorType.SpSummon, TrySacredPlan);
            // Existing tactical handlers also cover chain prompts, disabled
            // tracking and offers outside the bounded model.
            AddExecutor(ExecutorType.Activate, CardId.Released, DefaultCheckWhetherBotCanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Hamon, () => Card.Location != CardLocation.Hand
                || !Hand(CardId.Released) && !Grave(CardId.Released) && Searchable(CardId.Released));
            AddExecutor(ExecutorType.Activate, CardId.Raviel, RavielEffect);
            AddExecutor(ExecutorType.Activate, CardId.Summoner, SummonerEffect);
            AddExecutor(ExecutorType.Summon, CardId.Martyr);
            AddExecutor(ExecutorType.Activate, CardId.Martyr, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Thunderclap, () => Card.Location != CardLocation.Hand || !Field(CardId.Thunderclap));
            AddExecutor(ExecutorType.Activate, CardId.Uria, UriaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Paradise, ParadiseEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Chaos, () => Enemy.GetMonsterCount() >= 2 || Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.SpSummon, CardId.Gustav, () => Enemy.LifePoints <= 2000 && Pair(10, CardId.Uria, CardId.Hamon, CardId.Raviel));
            AddExecutor(ExecutorType.SpSummon, CardId.Varudras, () => !Field(CardId.Varudras)
                && (Util.IsTurn1OrMain2() || Field(CardId.Uria)) && Pair(10, CardId.Uria, CardId.Hamon, CardId.Raviel));
            AddExecutor(ExecutorType.SpSummon, CardId.Reprodocus, LinkMartyrs);
            AddExecutor(ExecutorType.Activate, CardId.Reprodocus, LightConversion);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Field(CardId.Reprodocus) && Live(Crimson)
                && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Martyr && c.HasAttribute(CardAttribute.Light))
                && Spend(CardId.Martyr));
            AddExecutor(ExecutorType.SpSummon, CardId.Quartet, () => Field(Lacrima) && Field(Engraver)
                && Grave(CardId.Summoner) && Spend(CardId.Reprodocus, Sequence));
            AddExecutor(ExecutorType.Activate, CardId.Quartet, RevivePair);
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => Spend(CardId.Quartet, Sequence));
            AddExecutor(ExecutorType.Activate, CardId.Chorozo, () => Duel.Player == 1 && Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Spend(CardId.Chorozo, Engraver));
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            // With only two Martyrs, Moon can still start the Fiendsmith line.
            AddExecutor(ExecutorType.SpSummon, Moon, () => !Field(Moon) && !Field(Caesar)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                && Live(Crimson) && Spend(CardId.Martyr, CardId.Martyr));
            AddExecutor(ExecutorType.Activate, Lacrima, LacrimaDamage);
            AddFiendsmithRoutes(CardId.Martyr, CardId.Summoner);
            AddExecutor(ExecutorType.Activate, Requiem, RescueRequiem);
            AddExecutor(ExecutorType.SpSummon, CardId.Colossus, ReleaseSummoner);
            AddExecutor(ExecutorType.Activate, CardId.Assault, CombinedAssault);
            AddExecutor(ExecutorType.Activate, CardId.Raviel, RavielBlackoutLethal);
            FinishRoutes();
        }


        // A step names one server action. Its choices are intentions, never
        // prequeued answers. Hand discards on reveal effects happen at
        // resolution, unlike Summoner's ignition cost on the field.
        private sealed class Step
        {
            public readonly int Id, Offset;
            public readonly CardLocation Location;
            public readonly ExecutorType Kind;
            public int Target, Payment;
            public int[] Picks = new int[0], ResolvingDiscards = new int[0];
            public int[] Materials = new int[0];
            public bool LinkConversion;

            public Step(int id, CardLocation location, int offset = 0)
            {
                Id = id;
                Location = location;
                Offset = offset;
                Kind = ExecutorType.Activate;
            }

            public Step(int id, params int[] materials)
            {
                Id = id;
                Location = materials.Length == 0 ? CardLocation.Hand : CardLocation.Extra;
                Kind = materials.Length == 0 ? ExecutorType.Summon : ExecutorType.SpSummon;
                Materials = materials;
            }

            public int Effect { get { return Id * 16 + Offset; } }

            public string Key()
            {
                return Id + "/" + (int)Kind + "/" + (int)Location + "/" + Offset + "/" + Target + "/" +
                    Payment + "/" + string.Join(",", Picks) + "/" + string.Join(",", Materials);
            }
        }

        // All lists contain this client's cards. Opposing unknowns enter as
        // counts only. Card slots contain current, not printed, parameters.
        private sealed class Unit
        {
            public int Id, Name, Attribute, Race, Level, Type, Attack, Slot;
            public bool Disabled, CanAttack;
        }

        private sealed class Position
        {
            public List<int> Hand = new List<int>(), Deck = new List<int>(), Extra = new List<int>(),
                Grave = new List<int>(), Removed = new List<int>(), Spells = new List<int>();
            public List<Unit> Monsters = new List<Unit>();
            public HashSet<int> Used = new HashSet<int>();
            public int MonsterMask, EMZ, Space, ParadiseUses, Summons, OpponentLife, Damage, Draws, OtherDeckCards;
            public int OpponentHand, OpponentBoard, OpponentBackrow, OpponentNegates, OpponentAttack;
            public int Depth, Exposed, DrawTax, SpecialEvents, Delay;
            public bool Normal, Search, Draw, NoBanish, BanishMonster, BanishSpell, NoDeckSummon;
            public bool Winda, CanBattle, Tax, AssaultSet, ThunderUsed, ReserveAssault, NoSpecial;
            public bool RequiemUsed, FirstDraw, GraveLocked;
            public Step First;
            public string Expected;
            public int Grade;

            public bool Has(int id) { return Monsters.Any(c => c.Id == id); }
            public bool Active(int id) { return Monsters.Any(c => c.Id == id && !c.Disabled); }
            public int Count(int id) { return Monsters.Count(c => c.Id == id); }
            public int SpaceLeft { get { return 5 - Monsters.Count(c => c.Slot < 5); } }
            public bool CanSummon { get { return !NoSpecial && (!Winda || SpecialEvents == 0); } }
            public bool Open(int id, int offset = 0) { return !Used.Contains(id * 16 + offset); }
            public bool Access(int id) { return Deck.Contains(id) || Hand.Contains(id) || Grave.Contains(id); }

            public Position Copy()
            {
                var n = (Position)MemberwiseClone();
                n.Hand = new List<int>(Hand);
                n.Deck = new List<int>(Deck);
                n.Extra = new List<int>(Extra);
                n.Grave = new List<int>(Grave);
                n.Removed = new List<int>(Removed);
                n.Spells = new List<int>(Spells);
                // Units are immutable after placement. Conversion replaces one.
                n.Monsters = new List<Unit>(Monsters);
                n.Used = new HashSet<int>(Used);
                return n;
            }

            private static string Codes(IEnumerable<int> ids)
            {
                return string.Join(",", ids.OrderBy(i => i));
            }

            public string Observation()
            {
                return Codes(Hand) + "|" + Codes(Grave) + "|" + Codes(Removed) + "|" +
                    Codes(Monsters.Select(c => c.Id)) + "|" + Codes(Spells) + "|" + Codes(Extra);
            }

            public string Key()
            {
                return Observation() + "|" + Codes(Deck) + "|" + Codes(Used) + "|" + MonsterMask +
                    "|" + EMZ + "|" + ParadiseUses + "|" + Draws + "|" + Damage + "|" + Summons + "|" +
                    Normal + "|" + ThunderUsed + "|" + RequiemUsed + "|" + DrawTax + "|" +
                    string.Join(",", Monsters.Select(c => c.Slot + ":" + c.Id + ":" + c.Attribute + ":" + c.Disabled));
            }

            public void Send(int id, bool spell = false)
            {
                if (spell ? BanishSpell : BanishMonster) Removed.Add(id);
                else Grave.Add(id);
            }

            public bool Place(int id, bool extraZone = false, bool defence = false)
            {
                int slot = -1;
                if (extraZone)
                {
                    if (Monsters.Any(c => c.Slot >= 5)) return false;
                    if (id == CardId.Reprodocus)
                    {
                        var linked = Monsters.FirstOrDefault(c => c.Id == CardId.Martyr &&
                            (c.Slot == 1 || c.Slot == 3) && (EMZ & (1 << ((c.Slot + 9) / 2))) != 0);
                        if (linked == null) return false;
                        slot = (linked.Slot + 9) / 2;
                    }
                    else slot = (EMZ & Zones.z5) != 0 ? 5 : (EMZ & Zones.z6) != 0 ? 6 : -1;
                }
                else
                {
                    foreach (int i in id == CardId.Martyr ? MartyrZones : MainZones)
                        if ((MonsterMask & (1 << i)) != 0) { slot = i; break; }
                }
                if (slot < 0) return false;
                var data = NamedCard.Get(id);
                if (data == null) return false;
                Monsters.Add(new Unit
                {
                    Id = id, Name = id, Slot = slot, Level = data.Level, Attribute = data.Attribute,
                    Race = data.Race, Type = data.Type, Attack = data.Attack, CanAttack = !defence
                });
                MonsterMask &= ~(1 << slot);
                return true;
            }

            public bool SpendUnit(int id, bool overlay, int keep = -1)
            {
                var c = Monsters.FirstOrDefault(a => a.Id == id && a.Slot != keep);
                if (c == null) return false;
                Monsters.Remove(c);
                if (c.Slot < 5) MonsterMask |= 1 << c.Slot;
                if (!overlay) Send(c.Id);
                return true;
            }

            public int LinkedMartyr()
            {
                var link = Monsters.FirstOrDefault(c => c.Id == CardId.Reprodocus && !c.Disabled);
                if (link == null) return -1;
                int point = link.Slot == 5 ? 1 : link.Slot == 6 ? 3 : -1;
                return Monsters.Any(c => c.Slot == point && c.Id == CardId.Martyr) ? point : -1;
            }

            public int UnderFreeZone()
            {
                if ((EMZ & Zones.z5) != 0 && Monsters.Any(c => c.Id == CardId.Martyr && c.Slot == 1)) return 1;
                if ((EMZ & Zones.z6) != 0 && Monsters.Any(c => c.Id == CardId.Martyr && c.Slot == 3)) return 3;
                return -1;
            }
        }

        private static readonly int[] MartyrZones = { 1, 3, 0, 2, 4 };
        private static readonly int[] MainZones = { 0, 2, 4, 1, 3 };
        private static readonly int[] EngineNames = { CardId.Summoner, CardId.Martyr, CardId.Raviel,
            CardId.Hamon, CardId.Uria, CardId.Released, CardId.Thunderclap, CardId.Paradise, CardId.Assault, Crimson, Engraver };

        private static bool Sacred(int id)
        {
            return Beasts.Contains(id) || id == CardId.Martyr || id == CardId.Summoner;
        }

        private static int LevelTen(Position x)
        {
            return x.Monsters.Count(c => Beasts.Contains(c.Id) && c.Level == 10);
        }

        private static bool LightFiend(Unit c)
        {
            return (c.Attribute & (int)CardAttribute.Light) != 0 && (c.Race & (int)CardRace.Fiend) != 0;
        }

        private static int[] Discards(List<int> hand, int count, int preserve = 0)
        {
            var result = new List<int>();
            var left = new List<int>(hand);
            for (int i = 0; i < count; i++)
            {
                int candidate = left.Where(id => id != preserve || left.Count(j => j == id) > 1)
                    .OrderBy(id => DropRank(id, left)).FirstOrDefault();
                if (candidate == 0) return null;
                left.Remove(candidate);
                result.Add(candidate);
            }
            return result.ToArray();
        }

        private static int DropRank(int id, List<int> hand)
        {
            if (id == CardId.Released || id == Engraver || id == CardId.Thunderclap) return 0;
            if (hand.Count(j => j == id) > 1) return 1;
            if (id == CardId.Hamon) return 2;
            if (id == Crimson) return 9;
            if (id == CardId.CalledByTheGrave) return 7;
            if (id == CardId.AshBlossomJoyousSpring || id == CardId.InfiniteImpermanence || id == CardId.EffectVeiler) return 5;
            if (id == CardId.Assault || Sacred(id)) return 12;
            return 3;
        }


        private static IEnumerable<Step> SearchMoves(Position x)
        {
            if (!x.Search) yield break;
            bool starter = x.Hand.Contains(CardId.Released) && x.Open(CardId.Released) && x.Space > 0;
            if (starter)
            {
                var names = new[] { CardId.Raviel, CardId.Summoner, CardId.Martyr, CardId.Uria, CardId.Hamon }
                    .Where(x.Deck.Contains).OrderBy(i => x.Hand.Contains(i)).ToArray();
                for (int i = 0; i < names.Length; ++i)
                for (int j = i + 1; j < names.Length; ++j)
                for (int k = j + 1; k < names.Length; ++k)
                {
                    int[] picks = { names[i], names[j], names[k] };
                    // A redundant third monster is less useful than the
                    // missing half of the two-card normal summon line.
                    if (new[] { CardId.Summoner, CardId.Martyr }.Any(id => !x.Hand.Contains(id) &&
                        names.Contains(id) && !picks.Contains(id))) continue;
                    yield return new Step(CardId.Released, CardLocation.Hand) { Picks = picks };
                }
            }
            if (x.Grave.Contains(CardId.Released) && x.Open(CardId.Released, 1) && !x.NoBanish)
                foreach (int name in Beasts.Where(i => x.Deck.Contains(i) && !x.Hand.Contains(i)))
                    yield return new Step(CardId.Released, CardLocation.Grave, 1) { Picks = new[] { name } };
            bool hamon = x.Hand.Contains(CardId.Hamon) && x.Open(CardId.Hamon);
            bool releaseAvailable = x.Deck.Contains(CardId.Released) && x.Open(CardId.Released);
            if (hamon && !starter)
            {
                if (releaseAvailable)
                    yield return new Step(CardId.Hamon, CardLocation.Hand) { Picks = new[] { CardId.Released } };
                else if (!x.Hand.Contains(CardId.Raviel) && !x.Spells.Contains(CardId.Paradise) && !x.Hand.Contains(CardId.Paradise))
                    foreach (int id in new[] { CardId.Thunderclap, CardId.Paradise }.Where(x.Deck.Contains))
                        yield return new Step(CardId.Hamon, CardLocation.Hand) { Picks = new[] { id } };
            }
            if (x.Hand.Contains(CardId.Raviel) && x.Open(CardId.Raviel) && !starter)
            {
                foreach (int name in new[] { CardId.Hamon, CardId.Summoner, CardId.Martyr, CardId.Uria })
                {
                    if (x.Hand.Contains(name) || !x.Deck.Contains(name)) continue;
                    if (name == CardId.Hamon && (starter || !releaseAvailable || !x.Open(CardId.Hamon))) continue;
                    yield return new Step(CardId.Raviel, CardLocation.Hand) { Picks = new[] { name } };
                }
            }
            // If Martyr was stopped, a second Assault can pay Summoner
            // while the first stays available to set. Uria discards itself
            // on resolution, then its revival unlocks Paradise before
            // Summoner leaves for Colossus.
            bool spareAssault = x.Hand.Count == 2 && x.Hand.Contains(CardId.Assault) &&
                x.Has(CardId.Martyr) && !x.Active(CardId.Martyr) && x.Active(CardId.Summoner) &&
                x.Open(CardId.Summoner, 1) && x.CanSummon && x.SpaceLeft > 0 && !x.BanishMonster &&
                !x.GraveLocked && !x.Tax && x.Spells.Contains(CardId.Paradise) && x.Draw &&
                x.Open(CardId.Paradise, 1) && LevelTen(x) == 0;
            if (x.Hand.Contains(CardId.Uria) && x.Open(CardId.Uria) &&
                (!x.Hand.Contains(CardId.Assault) || spareAssault) &&
                x.Deck.Contains(CardId.Assault) && !x.AssaultSet &&
                (x.Spells.Contains(CardId.Paradise) || !x.Access(CardId.Thunderclap) ||
                 x.Hand.Count(Beasts.Contains) > 1 || !x.Access(CardId.Martyr)))
                yield return new Step(CardId.Uria, CardLocation.Hand) { Picks = new[] { CardId.Assault } };
        }

        private static IEnumerable<Step> Develop(Position x)
        {
            if (x.Normal && x.SpaceLeft > 0)
            {
                if (x.Hand.Contains(CardId.Martyr) && !x.Has(CardId.Martyr)) yield return new Step(CardId.Martyr);
                if (x.Hand.Contains(Crimson) && x.Deck.Contains(Engraver) && !x.Has(Crimson))
                    yield return new Step(Crimson);
            }
            if (!x.Spells.Contains(CardId.Paradise) && x.Hand.Contains(CardId.Paradise))
                yield return new Step(CardId.Paradise, CardLocation.Hand);
            if (x.Hand.Contains(CardId.Thunderclap) && !x.Spells.Contains(CardId.Thunderclap) && x.Space >= 3)
                yield return new Step(CardId.Thunderclap, CardLocation.Hand);
            if (x.Spells.Contains(CardId.Thunderclap) && x.Open(CardId.Thunderclap) && x.Space >= 2 &&
                (x.Hand.Any(Beasts.Contains) || x.Spells.Contains(CardId.Paradise)))
                yield return new Step(CardId.Thunderclap, CardLocation.SpellZone);
            // A search such as Uria's removes a card before Paradise
            // resolves. Deck tracks only engine names, so keep the rest.
            if (x.Spells.Contains(CardId.Paradise) && x.Draw && x.Deck.Count + x.OtherDeckCards >= 2 &&
                x.Open(CardId.Paradise, 1) && x.Monsters.Any(c => Beasts.Contains(c.Id)))
                yield return new Step(CardId.Paradise, CardLocation.SpellZone, 1);
            if (!x.CanSummon) yield break;
            if (x.SpaceLeft > 0)
            {
                if (x.Hand.Contains(CardId.Summoner) && x.Open(CardId.Summoner))
                    foreach (int name in Beasts.Concat(new[] { CardId.Martyr }).Where(x.Hand.Contains))
                        yield return new Step(CardId.Summoner, CardLocation.Hand) { Target = name, Payment = CardId.Summoner };
                if (x.Grave.Contains(CardId.Summoner) && x.Open(CardId.Summoner, 2) && !x.NoBanish)
                    foreach (int name in Beasts.Concat(new[] { CardId.Martyr }).Where(x.Grave.Contains))
                        yield return new Step(CardId.Summoner, CardLocation.Grave, 2) { Target = name };
                if (x.Active(CardId.Summoner) && x.Open(CardId.Summoner, 1) && x.Hand.Count > 0)
                {
                    foreach (int target in Beasts.Concat(new[] { CardId.Martyr }))
                    {
                        if (!x.Hand.Contains(target) && !x.Grave.Contains(target)) continue;
                        int[] payment = Discards(x.Hand, 1, x.Grave.Contains(target) ? 0 : target);
                        if (payment == null || payment[0] == CardId.Assault && x.Hand.Count(i => i == CardId.Assault) == 1) continue;
                        yield return new Step(CardId.Summoner, CardLocation.MonsterZone, 1) { Target = target, Payment = payment[0] };
                    }
                }
            }
            if (x.Active(CardId.Martyr) && x.Open(CardId.Martyr, 1) && x.SpaceLeft >= 2 &&
                x.Monsters.Count(c => Sacred(c.Id)) >= 2)
                yield return new Step(CardId.Martyr, CardLocation.MonsterZone, 1);
            if (!x.Spells.Contains(CardId.Paradise) || x.ParadiseUses >= 3) yield break;
            if (x.Spells.Count(i => i == CardId.Thunderclap) == 3 && !x.BanishSpell && x.SpaceLeft > 0)
            {
                foreach (int id in new[] { CardId.Summoner, CardId.Martyr, CardId.Raviel, CardId.Hamon, CardId.Uria })
                {
                    if (x.Has(id) || !(x.Access(id) || x.Removed.Contains(id))) continue;
                    yield return new Step(CardId.Paradise, CardLocation.SpellZone)
                    {
                        Target = id, Picks = new[] { CardId.Thunderclap, CardId.Thunderclap, CardId.Thunderclap }
                    };
                }
            }
            if (x.Has(CardId.Quartet) && x.Has(Sequence) && x.Has(Engraver) && x.Has(Lacrima) &&
                x.Has(CardId.Summoner) && x.Access(CardId.Raviel) && !x.BanishMonster && x.Open(Engraver, 2))
                yield return new Step(CardId.Paradise, CardLocation.SpellZone)
                {
                    Target = CardId.Raviel, LinkConversion = true, Picks = new[] { CardId.Quartet, Sequence, Engraver }
                };
        }

        private static IEnumerable<Step> ExtraMoves(Position x)
        {
            if (!x.CanSummon) yield break;
            var tens = x.Monsters.Where(c => Beasts.Contains(c.Id) && c.Level == 10)
                .OrderBy(c => c.CanAttack ? c.Attack : 0).ToArray();
            if (tens.Length >= 2)
            {
                if (x.Extra.Contains(CardId.Gustav) && x.OpponentLife <= 2000)
                    yield return new Step(CardId.Gustav, tens[0].Id, tens[1].Id);
                if (x.Extra.Contains(CardId.Varudras) && !x.Active(CardId.Varudras))
                    yield return new Step(CardId.Varudras, tens[0].Id, tens[1].Id);
                if (tens.Length >= 3 && x.Extra.Contains(CardId.Chaos) && !x.BanishMonster)
                    yield return new Step(CardId.Chaos, tens[0].Id, tens[1].Id, tens[2].Id);
            }
            if (x.Has(CardId.Summoner) && x.ThunderUsed && x.Extra.Contains(CardId.Colossus) &&
                x.Monsters.Any(c => c.Id == CardId.Summoner && (c.Race & (int)CardRace.Thunder) != 0))
                yield return new Step(CardId.Colossus, CardId.Summoner);
            if (!x.BanishMonster && x.Count(CardId.Martyr) >= 2 && !x.Has(Caesar) && !x.RequiemUsed && x.Extra.Contains(Requiem) &&
                (x.Deck.Contains(Crimson) || x.Hand.Contains(Crimson)))
            {
                if (x.Count(CardId.Martyr) == 3 && x.Has(CardId.Summoner) && x.UnderFreeZone() >= 0 && x.Extra.Contains(CardId.Reprodocus))
                    yield return new Step(CardId.Reprodocus, CardId.Martyr, CardId.Martyr);
                if (x.Extra.Contains(Moon)) yield return new Step(Moon, CardId.Martyr, CardId.Martyr);
            }
            if (x.LinkedMartyr() >= 0 && x.Open(CardId.Reprodocus, 1))
                yield return new Step(CardId.Reprodocus, CardLocation.MonsterZone, 1);
            if (x.Extra.Contains(Requiem) && !x.RequiemUsed && (x.Deck.Contains(Crimson) || x.Hand.Contains(Crimson)))
            {
                foreach (var u in x.Monsters.Where(LightFiend))
                    if (u.Id == CardId.Martyr || u.Id == Moon || u.Id == Crimson && x.Grave.Contains(Engraver))
                        yield return new Step(Requiem, u.Id);
            }
            if (x.Has(Crimson) && x.Extra.Contains(Sequence) && !x.Has(Caesar) && x.Monsters.Any(c => c.Id == Crimson && LightFiend(c)))
            {
                foreach (int partner in new[] { CardId.Martyr, CardId.Summoner, Engraver }.Where(x.Has))
                    yield return new Step(Sequence, Crimson, partner);
            }
            if (x.Active(Sequence) && x.Extra.Contains(Lacrima) && x.Open(Sequence) && x.SpaceLeft > 0)
            {
                var fuel = new[] { Requiem, Crimson, Moon, Engraver }.Where(x.Grave.Contains).Take(2).ToArray();
                if (fuel.Length == 2) yield return new Step(Sequence, CardLocation.MonsterZone) { Picks = fuel, Target = Lacrima };
            }
            if (x.Extra.Contains(CardId.Quartet) && x.Has(CardId.Reprodocus) && x.Has(Sequence) &&
                x.Has(Lacrima) && x.Has(Engraver) && x.Grave.Contains(CardId.Summoner))
                yield return new Step(CardId.Quartet, CardId.Reprodocus, Sequence);
            if (x.Has(CardId.Quartet) && x.Has(Sequence) && x.Extra.Contains(CardId.Chorozo) && !x.BanishMonster)
                yield return new Step(CardId.Chorozo, CardId.Quartet, Sequence);
            if (x.Has(CardId.Chorozo) && x.Has(Engraver) && x.Extra.Contains(CardId.Baronne) &&
                x.Monsters.Where(c => c.Id == CardId.Chorozo || c.Id == Engraver).Sum(c => c.Level) == 10)
                yield return new Step(CardId.Baronne, CardId.Chorozo, Engraver);
            if (x.Grave.Contains(Engraver) && x.Open(Engraver, 2) && x.SpaceLeft > 0 && !x.Has(Engraver))
            {
                int returnId = new[] { Moon, Sequence, Requiem, Crimson }.FirstOrDefault(x.Grave.Contains);
                if (returnId > 0) yield return new Step(Engraver, CardLocation.Grave, 2) { Payment = returnId };
            }
            if (x.Extra.Contains(Caesar) && x.Has(Lacrima) && x.Has(Engraver) &&
                x.Monsters.Count(c => (c.Id == Lacrima || c.Id == Engraver) && c.Level == 6 &&
                    (c.Race & (int)CardRace.Fiend) != 0) == 2)
                yield return new Step(Caesar, Lacrima, Engraver);
        }


        private static bool Recover(Position n, int id)
        {
            if (!n.Grave.Remove(id)) return false;
            if (id == Crimson || id == Engraver) n.Deck.Add(id);
            else n.Extra.Add(id);
            return true;
        }

        private static bool Discard(Position n, int id)
        {
            if (!n.Hand.Remove(id)) return false;
            var data = NamedCard.Get(id);
            n.Send(id, data != null && (data.Type & (int)CardType.Monster) == 0);
            return true;
        }

        private static bool Take(Position n, int name, bool summon)
        {
            return n.Grave.Remove(name) || n.Hand.Remove(name) || (!summon || !n.NoDeckSummon) && n.Deck.Remove(name);
        }

        private static void ResolveTrigger(Position n, int id)
        {
            // Expected on-summon trigger. A new menu reconciles negation,
            // optional declines, replacement effects and intermediate chains.
            if (!n.Open(id)) return;
            if (id == CardId.Martyr)
            {
                if (n.Space > 0 && !n.Hand.Contains(CardId.Thunderclap) && !n.Spells.Contains(CardId.Thunderclap) && n.Deck.Remove(CardId.Thunderclap))
                {
                    n.Spells.Add(CardId.Thunderclap);
                    n.Space--;
                }
                else if (!n.Spells.Contains(CardId.Paradise) && n.Deck.Remove(CardId.Paradise))
                    n.Spells.Add(CardId.Paradise);
                else return;
            }
            else if (id == Crimson && n.Deck.Remove(Engraver)) n.Send(Engraver);
            else return;
            n.Used.Add(id * 16);
        }

        private static void Summoned(Position n, int count = 1)
        {
            if (n.OpponentHand > 0 && n.Summons < 5 && n.Summons + count >= 5 &&
                !n.Active(CardId.Varudras) && !n.Active(CardId.Baronne)) n.Exposed++;
            n.Summons += count;
            n.SpecialEvents++;
            if (n.Tax) n.DrawTax++;
        }

        private static bool ExtraResult(Position n, Step a)
        {
            int id = a.Id;
            if (!n.Extra.Remove(id)) return false;
            bool overlay = id == CardId.Varudras || id == CardId.Gustav || id == Caesar;
            int keep = id == CardId.Reprodocus ? n.UnderFreeZone() : -1;
            foreach (int name in a.Materials)
                if (!n.SpendUnit(name, overlay, keep)) return false;
            bool link = id == Moon || id == CardId.Quartet || id == CardId.Reprodocus ||
                id == Requiem && !n.Has(CardId.Reprodocus) || id == Sequence && !n.Has(CardId.Reprodocus);
            if (!n.Place(id, link)) return false;
            Summoned(n);
            if (id == Requiem)
            {
                n.RequiemUsed = true;
                if (!n.CanSummon || !n.SpendUnit(Requiem, false) ||
                    !(!n.NoDeckSummon && n.Deck.Remove(Crimson) || n.Hand.Remove(Crimson)) || !n.Place(Crimson)) return false;
                n.Used.Add(Requiem * 16);
                Summoned(n);
                ResolveTrigger(n, Crimson);
            }
            if (id == CardId.Quartet && n.CanSummon && n.SpaceLeft >= 2 && n.Open(id) &&
                n.Grave.Contains(Sequence) && n.Grave.Contains(CardId.Summoner))
            {
                n.Used.Add(id * 16);
                n.Grave.Remove(Sequence);
                n.Grave.Remove(CardId.Summoner);
                if (!n.Place(Sequence) || !n.Place(CardId.Summoner)) return false;
                Summoned(n, 2);
            }
            // Gustav is credited only as a prospective burn, never as
            // confirmed damage before its own activation resolves.
            if (id == CardId.Gustav) n.Damage += 2000;
            return true;
        }

        private static bool Pay(Position n, Step a)
        {
            if (a.Kind != ExecutorType.Activate) return true;
            if (a.Location == CardLocation.Grave && (a.Id == CardId.Summoner || a.Id == CardId.Released))
            {
                if (n.NoBanish || !n.Grave.Remove(a.Id)) return false;
                n.Removed.Add(a.Id);
            }
            if (a.Id == Engraver && a.Location == CardLocation.Grave && !Recover(n, a.Payment)) return false;
            if (a.Id == CardId.Summoner && a.Location == CardLocation.MonsterZone && !Discard(n, a.Payment)) return false;
            if (a.Id == CardId.Released && a.Location == CardLocation.Hand)
            {
                if (!n.Hand.Remove(a.Id)) return false;
                n.Send(a.Id, true);
                n.Used.Add(a.Id * 16 + 1);
            }
            if (a.Id == CardId.Paradise && a.Location == CardLocation.SpellZone && a.Offset == 0) n.ParadiseUses++;
            else if (a.Location != CardLocation.Hand || (a.Id != CardId.Paradise && a.Id != CardId.Thunderclap))
                n.Used.Add(a.Effect);
            if (a.Location == CardLocation.Hand && (a.Id == CardId.Summoner || a.Id == CardId.Hamon))
                n.ThunderUsed = true;
            return true;
        }

        private static bool ResolveActivation(Position n, Step a)
        {
            int id = a.Id;
            if (id == CardId.Released || Beasts.Contains(id))
            {
                foreach (int i in a.Picks)
                {
                    if (!n.Deck.Remove(i)) return false;
                    n.Hand.Add(i);
                }
                if (a.Location == CardLocation.Grave) return true;
                int preserve = id == CardId.Raviel && a.Picks[0] == CardId.Hamon ? CardId.Hamon : a.Picks[0];
                if (id == CardId.Uria || id == CardId.Hamon) a.ResolvingDiscards = new[] { id };
                else if (id == CardId.Released) a.ResolvingDiscards = Discards(n.Hand, 2);
                else a.ResolvingDiscards = Discards(n.Hand, 1, preserve);
                if (a.ResolvingDiscards == null) return false;
                foreach (int code in a.ResolvingDiscards)
                    if (!Discard(n, code)) return false;
                return true;
            }
            if (id == CardId.Summoner)
            {
                if (a.Location == CardLocation.Hand)
                {
                    if (!Discard(n, a.Payment) || !n.Hand.Remove(a.Target)) return false;
                }
                else if (!n.Grave.Remove(a.Target) && (a.Location != CardLocation.MonsterZone || !n.Hand.Remove(a.Target)))
                    return false;
                if (!n.Place(a.Target, false, true)) return false;
                Summoned(n);
                ResolveTrigger(n, a.Target);
            }
            else if (id == CardId.Martyr)
            {
                for (int i = 0; i < 2; i++)
                    if (!Take(n, id, true) || !n.Place(id)) return false;
                Summoned(n, 2);
            }
            else if (a.Location == CardLocation.Hand)
            {
                if (!n.Hand.Remove(id)) return false;
                n.Spells.Add(id);
                if (id == CardId.Thunderclap) n.Space--;
            }
            else if (id == CardId.Thunderclap)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!Take(n, id, false)) return false;
                    n.Spells.Add(id);
                    n.Space--;
                }
                if (n.Hand.Any(Beasts.Contains) && !n.Spells.Contains(CardId.Paradise) && n.Deck.Remove(CardId.Paradise))
                    n.Spells.Add(CardId.Paradise);
            }
            else if (id == CardId.Paradise && a.Offset == 1) n.Draws += 2;
            else if (id == CardId.Paradise)
            {
                foreach (int send in a.Picks)
                {
                    if (a.LinkConversion)
                    {
                        if (!n.SpendUnit(send, false)) return false;
                    }
                    else
                    {
                        if (!n.Spells.Remove(send)) return false;
                        n.Send(send, true);
                        n.Space++;
                    }
                }
                if ((!n.Removed.Remove(a.Target) && !Take(n, a.Target, true)) || !n.Place(a.Target)) return false;
                Summoned(n);
                ResolveTrigger(n, a.Target);
            }
            else if (id == CardId.Reprodocus)
            {
                int i = n.Monsters.FindIndex(u => u.Slot == n.LinkedMartyr());
                if (i < 0) return false;
                var m = n.Monsters[i];
                n.Monsters[i] = new Unit { Id = m.Id, Name = m.Name, Attribute = (int)CardAttribute.Light, Race = m.Race,
                    Level = m.Level, Type = m.Type, Slot = m.Slot, Attack = m.Attack, CanAttack = m.CanAttack, Disabled = m.Disabled };
            }
            else if (id == Sequence)
            {
                foreach (int input in a.Picks) if (!Recover(n, input)) return false;
                if (!n.Extra.Remove(Lacrima) || !n.Place(Lacrima)) return false;
                Summoned(n);
                if (n.CanSummon && n.SpaceLeft > 0 && n.Open(Lacrima) && (n.Grave.Remove(Engraver) || n.Removed.Remove(Engraver)))
                {
                    n.Used.Add(Lacrima * 16);
                    if (!n.Place(Engraver)) return false;
                    Summoned(n);
                }
            }
            else if (id == Engraver)
            {
                if (!n.Grave.Remove(id) || !n.Place(id)) return false;
                Summoned(n);
            }
            return true;
        }

        private static Position Advance(Position x, Step a, bool negate)
        {
            var n = x.Copy();
            if (!Pay(n, a)) return null;
            if (negate) return n;
            if (a.Kind == ExecutorType.Summon)
            {
                if (!n.Hand.Remove(a.Id) || !n.Place(a.Id)) return null;
                n.Normal = false;
                n.Summons++;
                ResolveTrigger(n, a.Id);
            }
            else if (a.Kind == ExecutorType.SpSummon)
            {
                if (!ExtraResult(n, a)) return null;
            }
            else if (!ResolveActivation(n, a)) return null;
            n.Depth++;
            n.Delay += OpportunityCost(x, a);
            if (n.First == null)
            {
                n.First = a;
                n.Expected = n.Observation();
                n.FirstDraw = n.Draws > 0;
            }
            n.Grade = Score(n);
            return n;
        }


        private static bool Answer(Position x)
        {
            return x.Active(CardId.Varudras) || x.Active(CardId.Baronne) || x.Active(CardId.Colossus) ||
                x.Active(Caesar) || x.Active(CardId.Chaos) || x.Active(CardId.Raviel) && x.Count(CardId.Martyr) >= 2;
        }

        private static int Score(Position x)
        {
            int battle = x.CanBattle && x.OpponentBoard == 0 ?
                x.Monsters.Where(c => c.CanAttack).Sum(c => Math.Max(0, c.Attack)) : 0;
            if (x.OpponentLife > 0 && x.Damage >= x.OpponentLife) return 30000 - x.Depth;
            if (x.OpponentLife > 0 && battle >= x.OpponentLife) return 29000 - x.Depth;
            int value = 0;
            bool assault = x.AssaultSet || x.Hand.Contains(CardId.Assault) && x.Space > 0;
            if (x.Active(CardId.Varudras)) value += 960;
            if (x.Active(CardId.Chaos)) value += x.OpponentBoard - x.OpponentBackrow >= 2 ? 1500 : 930;
            if (x.Active(Caesar)) value += 760;
            if (x.Active(CardId.Baronne)) value += 800 + (x.OpponentBoard > 0 ? 160 : 0);
            if (x.Active(CardId.Colossus)) value += 580;
            if (x.Active(CardId.Uria)) value += 160 + (x.OpponentBackrow > 0 ? 170 : 0);
            if (x.Active(CardId.Raviel))
            {
                value += 180;
                if (x.Count(CardId.Martyr) >= 2 && x.OpponentBoard - x.OpponentBackrow >= 2) value += 480;
            }
            if (x.Active(CardId.Hamon)) value += 130;
            if (assault)
            {
                value += 110;
                // Raviel and an available Uria make Assault live even if the
                // second body enters only when the trap resolves.
                if (x.ReserveAssault && (x.Has(Caesar) || x.Has(Lacrima)) && x.Active(CardId.Raviel) && (x.Active(CardId.Uria) ||
                    x.SpaceLeft > 0 && (x.Hand.Contains(CardId.Uria) || x.Grave.Contains(CardId.Uria)))) value += 880;
                else if (x.Grave.Any(Beasts.Contains) && LevelTen(x) > 0) value += 120;
            }
            if (x.Spells.Contains(CardId.Paradise)) value += 100;
            if (x.Hand.Contains(CardId.Uria) && x.Open(CardId.Uria) && x.Search &&
                x.Deck.Contains(CardId.Assault) && !assault) value += 18;
            value += x.Draws * 95 + x.Hand.Count * 5 + x.Hand.Distinct().Count(id => id == CardId.CalledByTheGrave ||
                id == CardId.AshBlossomJoyousSpring || id == CardId.EffectVeiler || id == CardId.InfiniteImpermanence) * 12;
            value += Math.Min(190, battle / 80);
            if (x.OpponentAttack > 0 && x.Monsters.Any(c => c.CanAttack && c.Attack > x.OpponentAttack)) value += 40;
            value -= x.Exposed * 32 + x.DrawTax * 200;
            return value;
        }

        // Reserve access to a second Beast and the linked Fiend. This is
        // evaluated per successor. None of these reservations is a legality
        // test and the shorter branch can still win on pressure, tax or LP.
        private static int OpportunityCost(Position x, Step a)
        {
            if (a.Id == CardId.Gustav) return 0;
            // Do not wait for Paradise draws when the normal summon is
            // already covered. The held third Beast reveals for Thunderclap,
            // Paradise restores the banished Summoner and Martyr can still
            // call the pair. Without those resources keep the draw branch.
            bool lastCrimson = x.Draw && !x.Deck.Contains(Crimson) && x.Hand.Count(i => i == Crimson) == 1 &&
                x.Open(CardId.Paradise, 1) && !x.Hand.Contains(CardId.Assault) && !x.AssaultSet &&
                x.Hand.Contains(CardId.Uria) && !x.Hand.Any(i => i != Crimson && !Sacred(i));
            bool coverNormal = !lastCrimson && x.Normal && x.Has(CardId.Hamon) && x.Has(CardId.Raviel) &&
                LevelTen(x) == 2 && x.Extra.Contains(CardId.Varudras) && !x.Has(CardId.Varudras) &&
                x.Hand.Contains(CardId.Martyr) && x.Hand.Contains(CardId.Uria) && x.Hand.Count >= 3 &&
                x.Removed.Contains(CardId.Summoner) && x.Space >= 3 && !x.BanishSpell &&
                x.Deck.Contains(CardId.Thunderclap) && x.Deck.Contains(CardId.Paradise) &&
                x.Open(CardId.Thunderclap) && x.Open(CardId.Martyr, 1) && !x.NoDeckSummon;
            if (coverNormal) return a.Id == CardId.Varudras ? 0 : 75;
            // Negating Engraver's revival with graveyard removal can strand
            // Chorozo. An available Baronne protects the second rank pair.
            if (a.Id == Caesar && x.Extra.Contains(CardId.Baronne) && x.Open(Engraver, 2) &&
                (x.Has(CardId.Chorozo) && x.Grave.Any(i => i == Requiem || i == Sequence || i == Crimson || i == Moon) ||
                 x.Has(Sequence) && x.Has(CardId.Quartet) && x.Extra.Contains(CardId.Chorozo)))
                return 90;
            if (x.Tax || x.OpponentNegates > 0) return 0;
            int cost = 0;
            if (a.Id == CardId.Released && a.Location == CardLocation.Hand)
            {
                if (!x.Hand.Contains(CardId.Raviel) && x.Deck.Contains(CardId.Raviel) && x.Open(CardId.Raviel) &&
                    !a.Picks.Contains(CardId.Raviel)) cost += 160;
                if (x.Hand.Contains(CardId.Raviel) && x.Deck.Contains(CardId.Uria) && !x.Hand.Contains(CardId.Uria) &&
                    !a.Picks.Contains(CardId.Uria)) cost += 120;
            }
            bool pairFromHand = x.Hand.Contains(CardId.Summoner) && x.Open(CardId.Summoner) &&
                x.Hand.Any(Beasts.Contains) && x.SpaceLeft > 0;
            bool pairFromGrave = x.Grave.Contains(CardId.Summoner) && x.Open(CardId.Summoner, 2) &&
                x.Grave.Any(Beasts.Contains) && x.SpaceLeft > 0 && !x.NoBanish;
            bool canReveal = x.Search && x.Hand.Contains(CardId.Raviel) && x.Open(CardId.Raviel) &&
                !x.Hand.Contains(CardId.Uria) && x.Deck.Contains(CardId.Uria) && x.Hand.Count > 3;
            if (canReveal && pairFromHand && a.Id != CardId.Raviel) cost += 115;
            // A redundant search can absorb a hand response while preserving
            // the complete Summoner + Beast + Martyr line on either outcome.
            if (pairFromHand && x.Search && x.Normal && x.Hand.Contains(CardId.Martyr) &&
                x.Hand.Contains(CardId.Released) && x.Open(CardId.Released) && x.Space > 0 &&
                a.Id != CardId.Released && x.OpponentHand > 0) cost += 170;
            if (a.Id == CardId.Summoner && a.Location == CardLocation.Hand)
            {
                if (x.Hand.Contains(CardId.Raviel) && a.Target != CardId.Raviel) cost += 115;
                if (x.Hand.Any(Beasts.Contains) && a.Target == CardId.Martyr) cost += 200;
            }
            if (a.Id == CardId.Martyr && a.Kind == ExecutorType.Summon && (pairFromHand || pairFromGrave))
                cost += lastCrimson ? 300 : 85;
            bool canExpand = x.Active(CardId.Martyr) && x.Open(CardId.Martyr, 1) &&
                x.SpaceLeft >= 2 && x.Monsters.Count(c => Sacred(c.Id)) >= 2;
            if (a.Id == CardId.Thunderclap && canExpand) cost += 45;
            if (a.Id == CardId.Uria && !x.Active(Caesar) &&
                (x.Grave.Contains(CardId.Hamon) && x.Open(CardId.Summoner, 2) ||
                 !x.Open(CardId.Summoner, 2) && x.Extra.Contains(Caesar) &&
                 (x.Count(CardId.Martyr) >= 2 || x.Has(CardId.Reprodocus) || x.Has(CardId.Quartet) ||
                  x.Has(Sequence) || x.Has(Lacrima)))) cost += 85;
            if (a.Id == CardId.Varudras)
            {
                if (x.Draw && x.Open(CardId.Paradise, 1) && (x.Spells.Contains(CardId.Paradise) ||
                    x.Hand.Any(Beasts.Contains) && x.Spells.Contains(CardId.Thunderclap))) cost += 90;
                if (canExpand || x.Normal && x.Hand.Contains(CardId.Martyr)) cost += 50;
                if (lastCrimson) cost += 175;
            }
            if (a.Id == CardId.Paradise && a.Location == CardLocation.SpellZone && a.Offset == 0 && !a.LinkConversion)
            {
                if (LevelTen(x) >= 2 && x.Extra.Contains(CardId.Varudras) && !x.Has(CardId.Varudras)) cost += 110;
                if (!x.Has(CardId.Summoner) && x.Count(CardId.Martyr) >= 2 &&
                    (x.Access(CardId.Summoner) || x.Removed.Contains(CardId.Summoner)) && a.Target != CardId.Summoner) cost += 170;
                if (canExpand || pairFromGrave || x.Grave.Contains(CardId.Summoner) && x.Hand.Contains(CardId.Uria) &&
                    x.Search && x.Open(CardId.Uria) && x.Open(CardId.Summoner, 2)) cost += 130;
            }
            if (a.Id == Moon && x.Count(CardId.Martyr) == 3 && x.UnderFreeZone() >= 0 &&
                x.Extra.Contains(CardId.Reprodocus) && (x.Has(CardId.Summoner) ||
                x.Spells.Contains(CardId.Thunderclap) && x.Access(CardId.Summoner))) cost += 240;
            if (a.Id == CardId.Summoner && a.Location == CardLocation.MonsterZone &&
                a.Target == CardId.Uria && x.Hand.Contains(CardId.Uria) && !x.Hand.Contains(CardId.Assault) &&
                x.Deck.Contains(CardId.Assault) && x.Open(CardId.Uria) && x.Search) cost += 170;
            if (a.Id == CardId.Colossus && !x.Has(Caesar) &&
                (x.Count(CardId.Martyr) >= 2 || x.Has(CardId.Reprodocus) || x.Has(Lacrima) || x.Has(Sequence))) cost += 190;
            if (a.Id == CardId.Colossus && x.Active(CardId.Summoner) && x.Open(CardId.Summoner, 1) &&
                (x.Hand.Contains(CardId.Uria) || x.Grave.Contains(CardId.Uria)) && x.Hand.Count > 0) cost += 75;
            if (a.Id == CardId.Summoner && a.Location == CardLocation.MonsterZone &&
                (x.Has(Sequence) || x.Has(Lacrima) || x.Has(CardId.Reprodocus) || x.Has(CardId.Quartet) ||
                 x.Count(CardId.Martyr) >= 2)) cost += 140;
            return cost;
        }

        // A maximum of one representative per remaining conversion stage
        // survives before comparing raw board value. Otherwise many variants
        // of a quick Moon can crowd out a legal two-Link conversion.
        private static int DevelopmentStage(Position x)
        {
            if (x.Has(Caesar)) return x.Has(CardId.Baronne) ? 14 : 13;
            if (x.Has(CardId.Baronne)) return 12;
            if (x.Has(CardId.Chorozo)) return 11;
            if (x.Has(CardId.Quartet)) return 10;
            if (x.Has(CardId.Reprodocus))
            {
                if (x.Has(Lacrima)) return 9;
                if (x.Has(Sequence)) return 8;
                if (x.Has(Crimson)) return 7;
                return 6;
            }
            if (x.Has(Moon) || x.Has(Crimson) || x.Has(Sequence) || x.Has(Lacrima)) return -1;
            if (x.Count(CardId.Martyr) >= 3)
            {
                if (x.Has(CardId.Summoner)) return 5;
                if (x.Has(CardId.Varudras)) return 4;
                if (x.Spells.Count(i => i == CardId.Thunderclap) == 3) return 3;
                return 2;
            }
            if (x.Has(CardId.Martyr)) return 1;
            return 0;
        }

        private static int Potential(Position x)
        {
            int value = x.Grade;
            // Keep convertible pieces in the frontier. They are not credited
            // as completed interaction when comparing final positions.
            if (x.Hand.Contains(CardId.Released) && x.Open(CardId.Released) && x.Search) value += 180;
            if (x.Hand.Contains(CardId.Summoner) && x.Hand.Any(Beasts.Contains)) value += 155;
            if (x.Hand.Contains(CardId.Martyr) && x.Normal) value += 100;
            if (x.Has(CardId.Martyr)) value += x.Count(CardId.Martyr) * 95;
            if (x.Has(CardId.Summoner)) value += 310;
            if (x.Has(CardId.Reprodocus)) value += 410;
            if (x.Has(Moon)) value += 190;
            if (x.Has(Crimson)) value += 220;
            if (x.Has(Sequence)) value += 320;
            if (x.Has(Lacrima)) value += 410;
            if (x.Has(Engraver)) value += 280;
            if (x.Has(CardId.Quartet)) value += 680;
            if (x.Has(CardId.Chorozo)) value += 850;
            if (x.Spells.Count(i => i == CardId.Thunderclap) == 3) value += 220;
            if (x.Hand.Contains(CardId.Uria) && !x.Spells.Contains(CardId.Paradise)) value += 150;
            return value;
        }

        private sealed class Window
        {
            public readonly HashSet<string> Offered = new HashSet<string>();
            public static string Entry(ExecutorType kind, int id, CardLocation location, int offset)
            {
                return (int)kind + ":" + id + ":" + (int)location + ":" + offset;
            }

            public bool Accepts(Step a)
            {
                return Offered.Contains(Entry(a.Kind, a.Id, a.Location, a.Offset));
            }

            public static Window Read(MainPhase menu)
            {
                var result = new Window();
                foreach (var c in menu.SummonableCards.Where(c => c != null && c.Controller == 0))
                    result.Offered.Add(Entry(ExecutorType.Summon, c.Id, c.Location, 0));
                foreach (var c in menu.SpecialSummonableCards.Where(c => c != null && c.Controller == 0))
                    result.Offered.Add(Entry(ExecutorType.SpSummon, c.Id, c.Location, 0));
                for (int i = 0; i < menu.ActivableCards.Count && i < menu.ActivableDescs.Count; i++)
                {
                    var c = menu.ActivableCards[i];
                    if (c == null || c.Controller != 0 || c.IsDisabled()) continue;
                    int offset = EffectIndex(c.Id, menu.ActivableDescs[i]);
                    if (offset >= 0) result.Offered.Add(Entry(ExecutorType.Activate, c.Id, c.Location, offset));
                }
                return result;
            }
        }

        private static int EffectIndex(int id, int desc)
        {
            if (desc <= 0) return 0;
            int offset = desc - id * 16;
            return offset >= 0 && offset < 16 ? offset : -1;
        }

        private static readonly SemaphoreSlim Capacity = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        private sealed class Limit
        {
            public const int Milliseconds = 280;
            public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
            public CancellationToken Cancellation;
            public int Nodes;
            public bool Done
            {
                get { return Cancellation.IsCancellationRequested || Clock.ElapsedMilliseconds >= Milliseconds - 15 || Nodes >= 3600; }
            }
        }

        private sealed class Choice
        {
            public Position Result;
            public int Value, Risk;
        }

        // Only a possible response is modeled. It does not assert an unknown
        // card's identity. Resolve the cost before evaluating the fallback.
        private static int CounterRisk(Position root, Step a, Limit limit)
        {
            if (a.Kind != ExecutorType.Activate || limit.Done || root.OpponentHand + root.OpponentNegates == 0) return 0;
            var disrupted = Advance(root, a, true);
            if (disrupted == null) return 0;
            int backup = Score(disrupted);
            foreach (var other in SearchMoves(disrupted).Concat(Develop(disrupted)).Concat(ExtraMoves(disrupted)))
            {
                if (limit.Done) break;
                limit.Nodes++;
                var n = Advance(disrupted, other, false);
                if (n != null) backup = Math.Max(backup, n.Grade);
            }
            int exposure = Math.Max(0, root.Grade + 100 - backup);
            return root.OpponentNegates > 0 ? exposure : exposure / 6;
        }

        private static Choice Choose(Position root, Window window, Limit limit)
        {
            root.Grade = Score(root);
            var choice = new Choice { Value = root.Grade };
            var seen = new Dictionary<string, int>();
            var risks = new Dictionary<Step, int>();
            var frontier = new List<Position> { root };
            for (int depth = 0; depth < 29 && frontier.Count > 0 && !limit.Done; depth++)
            {
                var next = new List<Position>();
                foreach (var state in frontier)
                {
                    if (limit.Done || next.Count >= 220) break;
                    foreach (var step in SearchMoves(state).Concat(Develop(state)).Concat(ExtraMoves(state)))
                    {
                        if (limit.Done || next.Count >= 220) break;
                        if (depth == 0 && !window.Accepts(step)) continue;
                        if (state.Tax && Answer(state) && step.Kind == ExecutorType.SpSummon && step.Id != CardId.Gustav) continue;
                        limit.Nodes++;
                        var n = Advance(state, step, false);
                        if (n == null) continue;
                        string key = n.Key();
                        int cost;
                        if (seen.TryGetValue(key, out cost) && cost <= n.Delay) continue;
                        seen[key] = n.Delay;
                        if (depth == 0) risks[step] = CounterRisk(root, step, limit);
                        int risk = risks[n.First];
                        int value = n.Grade - risk - n.Delay;
                        if (n.Grade >= 29000) value = n.Grade;
                        if (value > choice.Value)
                        {
                            choice.Result = n;
                            choice.Value = value;
                            choice.Risk = risk;
                        }
                        if (value >= 29000) return choice;
                        if (!limit.Done) next.Add(n);
                    }
                }
                if (limit.Done) break;
                var ranked = next.OrderByDescending(n => Potential(n) - n.Delay).ToList();
                // Keep low-cost, reserved resources in the beam even while
                // an early Moon or Colossus offers the best immediate score.
                var conserved = ranked.OrderBy(n => n.Delay).ToList();
                var stages = conserved.GroupBy(DevelopmentStage).Select(g => g.First()).Take(14);
                var roots = conserved.GroupBy(n => n.First).Select(g => g.First()).Take(8);
                frontier = stages.Union(roots).Union(conserved.Take(10)).Union(ranked).Take(36).ToList();
            }
            return choice;
        }


        private readonly HashSet<int> _uses = new HashSet<int>();
        private readonly HashSet<ClientCard> _paradiseProtected = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _leftFieldThisChain = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _enemyAttackers = new HashSet<ClientCard>();
        private bool _qixingMonsterUsed, _qixingSpellUsed, _hamonShield;
        private ClientCard _spentBaronne;
        private MainPhase _seenMenu;
        private Position _candidate, _accepted;
        private bool _normalUsed, _requiemUsed, _thunderUsed, _inResponse, _taxStop, _directStop;
        private int _summonBodies, _specialEvents, _paradiseUses;

        private bool CannotBanish()
        {
            return resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private Position Observe()
        {
            var x = new Position
            {
                Normal = !_normalUsed, Used = new HashSet<int>(_uses), Summons = _summonBodies,
                SpecialEvents = _specialEvents, RequiemUsed = _requiemUsed, ThunderUsed = _thunderUsed,
                ParadiseUses = _paradiseUses, Search = DefaultCheckWhetherBotCanSearch(),
                Draw = Bot.Deck.Count >= 2 && DefaultCheckWhetherBotCanDraw(),
                NoBanish = CannotBanish(),
                BanishMonster = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                GraveLocked = Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true),
                BanishSpell = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                Tax = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                NoDeckSummon = Enemy.HasInSpellZone(_CardId.DeckLockdown, true, true),
                CanBattle = Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase,
                OpponentLife = Enemy.LifePoints, OpponentHand = Enemy.Hand.Count, OpponentBackrow = Enemy.GetSpellCount(),
                OpponentBoard = Enemy.GetMonsterCount() + Enemy.GetSpellCount(),
                Space = Bot.SpellZone.Take(5).Count(c => c == null)
            };
            foreach (int i in MainZones)
                if (Bot.MonsterZone[i] == null) x.MonsterMask |= 1 << i;
            if (Enemy.MonsterZone[6] == null) x.EMZ |= Zones.z5;
            if (Enemy.MonsterZone[5] == null) x.EMZ |= Zones.z6;
            x.Hand.AddRange(Bot.Hand.Select(c => c.Id));
            x.Grave.AddRange(Bot.Graveyard.Select(c => c.Id));
            x.Removed.AddRange(Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id));
            x.Extra.AddRange(Bot.ExtraDeck.Where(c => c.Id > 0).Select(c => c.Id));
            x.Spells.AddRange(Bot.GetSpells().Where(c => c.IsFaceup() && !c.IsDisabled()).Select(c => c.Id));
            x.AssaultSet = Bot.GetSpells().Any(c => c.IsCode(CardId.Assault) && c.IsFacedown());
            x.ReserveAssault = x.Hand.Contains(CardId.Assault) && x.Hand.Contains(CardId.Uria);
            foreach (int id in EngineNames)
                x.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            x.OtherDeckCards = Bot.Deck.Count - x.Deck.Count;
            foreach (var c in Bot.GetMonsters())
            {
                x.Monsters.Add(new Unit
                {
                    Id = c.IsFacedown() ? 0 : c.Id, Name = c.CurrentCode, Slot = c.Sequence, Attack = c.Attack,
                    Level = c.Level, Attribute = c.Attribute, Type = c.Type, Race = c.Race,
                    Disabled = c.IsDisabled() || c.IsFacedown(), CanAttack = c.IsFaceup() && c.IsAttack()
                });
            }
            foreach (var c in Enemy.GetFaceupMonsters())
            {
                x.OpponentAttack = Math.Max(x.OpponentAttack, c.GetDefensePower());
                if (c.IsDisabled()) continue;
                if (c.IsCode(CardId.Varudras, CardId.Baronne, Caesar)) x.OpponentNegates++;
                if (c.IsCode(94977269)) x.Winda = true; // El Shaddoll Winda
                if (c.IsCode(42009836, 47084486)) x.NoSpecial = true; // Fossil Dyna / Vanity's Fiend
            }
            return x;
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void TracePlan(string message)
        {
            Logger.DebugWriteLine("[SacredBeast/PLAN] " + message);
        }

        private void Disconnect(Exception error)
        {
            _lifetime.Cancel();
            _protectiveHamon = null;
            _accepted = _candidate = null;
        }

        private bool PrepareDecision()
        {
            var menu = Duel.MainPhase;
            if (Duel.Player != 0 || menu == null || Duel.CurrentChain.Count > 0 || AI.SelectingEffectYn ||
                Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 || ReferenceEquals(menu, _seenMenu))
                return false;
            _seenMenu = menu;
            _candidate = null;
            _inResponse = _directStop = _taxStop = false;
            if (!Bot.DeckTrackingActive || _lifetime.IsCancellationRequested) return false;
            var limit = new Limit { Cancellation = _lifetime.Token };
            var observed = Observe();
            if (_accepted != null)
            {
                TracePlan(_accepted.FirstDraw ? "replan after unknown draw" :
                    _accepted.Expected == observed.Observation() ? "prediction matched" : "replan after changed resources");
                _accepted = null;
            }
            var window = Window.Read(menu);
            if (window.Offered.Count == 0) return false;
            _directStop = Score(observed) >= 29000;
            _taxStop = observed.Tax && Answer(observed) && !_directStop;
            if (_directStop) return false;
            if (_taxStop && observed.OpponentLife > 2000)
            {
                // A trap search offers another response without granting a
                // draw. Keep the held Uria if its discard would be banished.
                var search = new Step(CardId.Uria, CardLocation.Hand) { Picks = new[] { CardId.Assault } };
                if (observed.Search && observed.Open(CardId.Uria) && observed.Deck.Contains(CardId.Assault) &&
                    !observed.AssaultSet && !observed.Hand.Contains(CardId.Assault) && !observed.BanishMonster &&
                    observed.Space > 0 && window.Accepts(search))
                    _candidate = Advance(observed, search, false);
                return false;
            }
            bool entered = false;
            try
            {
                entered = Capacity.Wait(Math.Max(0, Limit.Milliseconds - (int)limit.Clock.ElapsedMilliseconds), limit.Cancellation);
                if (!entered || limit.Done) return false;
                var choice = Choose(observed, window, limit);
                if (limit.Cancellation.IsCancellationRequested || limit.Clock.ElapsedMilliseconds >= Limit.Milliseconds) return false;
                _candidate = choice.Result;
                TracePlan("nodes=" + limit.Nodes + " value=" + choice.Value + " recovery penalty=" + choice.Risk +
                    (_candidate == null ? " hold" : " depth=" + _candidate.Depth + " first=" + _candidate.First.Key()));
            }
            catch (OperationCanceledException) { _candidate = null; }
            finally { if (entered) Capacity.Release(); }
            return false;
        }

        private bool TrySacredPlan()
        {
            PrepareDecision();
            if (_candidate == null || _lifetime.IsCancellationRequested || _inResponse || AI.SelectingEffectYn ||
                Card == null || Card.Controller != 0 || Duel.CurrentChain.Count > 0 || !ReferenceEquals(_seenMenu, Duel.MainPhase)) return false;
            var a = _candidate.First;
            if (a.Kind != Type || Card.Id != a.Id || Card.Location != a.Location) return false;
            if (a.Kind == ExecutorType.Activate)
            {
                if (EffectIndex(Card.Id, ActivateDescription) != a.Offset || !Ready()) return false;
                if (a.Id == CardId.Summoner && a.Location == CardLocation.MonsterZone)
                {
                    ClientCard cost = Bot.Hand.FirstOrDefault(c => c.Id == a.Payment);
                    if (cost == null) return false;
                    AI.SelectCard(cost);
                }
                if (a.Id == CardId.Reprodocus && !LightConversion()) return false;
                if (a.Id == Engraver) AI.SelectCard(a.Payment);
            }
            else if (a.Kind == ExecutorType.SpSummon)
            {
                if (a.Id == CardId.Reprodocus)
                {
                    if (!LinkMartyrs()) return false;
                }
                else if (a.Id == CardId.Gustav || a.Id == CardId.Varudras || a.Id == Caesar)
                {
                    int level = a.Id == Caesar ? 6 : 10;
                    var pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), level, 2).FirstOrDefault(group =>
                        group.Count == 2 && group.Select(c => c.Id).OrderBy(i => i).SequenceEqual(a.Materials.OrderBy(i => i)));
                    if (pair == null) return false;
                    AI.SelectMaterials(pair);
                }
                else if (a.Id == CardId.Colossus)
                {
                    if (!ReleaseSummoner()) return false;
                }
                else if (!Spend(a.Materials)) return false;
            }
            _accepted = _candidate;
            _candidate = null;
            return true;
        }

        public override void OnSelectChain(IList<ClientCard> cards)
        {
            base.OnSelectChain(cards);
            // Attacked is populated by the bot's own battle menu only.
            if (Duel.Player == 1 && Enemy.BattlingMonster != null)
                _enemyAttackers.Add(Enemy.BattlingMonster);
            _inResponse = true;
            _candidate = null;
            _seenMenu = Duel.MainPhase;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                _normalUsed = true;
                _summonBodies++;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer != 0) return;
            _specialEvents++;
            _summonBodies += Math.Max(1, Duel.LastSummonedCards.Count);
            if (Duel.LastSummonedCards.Any(c => c != null && c.Id == Requiem)) _requiemUsed = true;
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Paradise))
                foreach (var summoned in Duel.LastSummonedCards.Where(c => c != null))
                    _paradiseProtected.Add(summoned);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            _candidate = null;
            _inResponse = true;
            if (player == 1 && _accepted != null)
            {
                TracePlan("interrupt, release intended selections and re-evaluate the offer");
                _accepted = null;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null) return;
            if (link.ActivatePlayer != 0)
            {
                // Qixing can use each effect once per turn, even if negated.
                if (link.IsActivateCode(CardId.QixingLongyuan) && link.ActivateLocation == CardLocation.MonsterZone)
                {
                    _qixingMonsterUsed |= link.ActivateDescription == Util.GetStringId(CardId.QixingLongyuan, 1);
                    _qixingSpellUsed |= link.ActivateDescription == Util.GetStringId(CardId.QixingLongyuan, 2);
                }
                return;
            }
            int id = link.ActivateId, offset = EffectIndex(id, link.ActivateDescription);
            if (link.ActivateLocation == CardLocation.Hand && (id == CardId.Hamon || id == CardId.Summoner))
                _thunderUsed = true;
            if (id == CardId.Paradise && link.ActivateDescription == id * 16) _paradiseUses++;
            if (offset >= 0 && link.ActivateDescription > 0 &&
                EngineNames.Concat(new[] { Requiem, Lacrima, Sequence, CardId.Quartet, CardId.Reprodocus }).Contains(id))
                _uses.Add(id * 16 + offset);
            if (Duel.IsCurrentSolvingChainNegated())
            {
                TracePlan("negated " + id + ", retain actual paid costs");
                _accepted = null;
            }
            else if (id == CardId.Hamon && link.ActivateDescription == Util.GetStringId(CardId.Hamon, 2))
                _hamonShield = true;
            else if (id == CardId.Baronne && link.ActivateLocation == CardLocation.MonsterZone &&
                link.ActivateDescription == Util.GetStringId(CardId.Baronne, 1) &&
                Bot.MonsterZone.Contains(link.RelatedCard) && link.RelatedCard.IsFaceup() &&
                !_leftFieldThisChain.Contains(link.RelatedCard))
                _spentBaronne = link.RelatedCard;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            _candidate = null;
            if ((CardLocation)previousLocation == CardLocation.MonsterZone && (CardLocation)currentLocation != CardLocation.MonsterZone)
            {
                _paradiseProtected.Remove(card);
                _enemyAttackers.Remove(card);
                if (card == _spentBaronne) _spentBaronne = null;
            }
            if (card != null && Duel.CurrentChainInfo.Count != 0 && (previousLocation & (int)CardLocation.Onfield) != 0 &&
                (currentLocation & (int)CardLocation.Onfield) == 0) _leftFieldThisChain.Add(card);
            if (card != null && previousControler == 1 && (CardLocation)previousLocation == CardLocation.SpellZone)
            {
                _oldSpells.Remove(card);
                _freshSpells.Remove(card);
            }
            if (card != null && currentControler == 1 && (CardLocation)currentLocation == CardLocation.SpellZone)
                _freshSpells.Add(card);
            if (card == null || currentControler != 0) return;
            if (card.Id == CardId.Released && (CardLocation)currentLocation == CardLocation.Grave)
                _uses.Add(CardId.Released * 16 + 1);
            if (card.Id == CardId.Paradise && (CardLocation)currentLocation == CardLocation.SpellZone)
                _paradiseUses = 0;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            ObserveSpells();
            _seenMenu = null;
            _accepted = _candidate = null;
            _uses.Clear();
            _leftFieldThisChain.Clear();
            _enemyAttackers.Clear();
            _qixingMonsterUsed = _qixingSpellUsed = _hamonShield = false;
            _protectiveHamon = _battleDestroyer = null;
            _battleDestroyUsed = false;
            _requiemUsed = _thunderUsed = _normalUsed = false;
            _taxStop = _directStop = _inResponse = false;
            _paradiseUses = _specialEvents = _summonBodies = 0;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            ObserveSpells();
            _seenMenu = Duel.MainPhase;
            _accepted = _candidate = null;
            _inResponse = _taxStop = _directStop = false;
        }


        private static IList<ClientCard> SelectNames(IList<ClientCard> offered, int min, int max,
            int[] names, bool distinctNames = false)
        {
            int amount = Math.Max(1, min);
            if (names == null || amount > max || amount > names.Length) return null;
            var chosen = new List<ClientCard>();
            foreach (int name in names)
            {
                if (distinctNames && chosen.Any(c => c.Id == name)) continue;
                var card = offered.FirstOrDefault(c => c.Controller == 0 && c.Id == name && !chosen.Contains(c));
                if (card != null) chosen.Add(card);
                if (chosen.Count == amount) return chosen;
            }
            return null;
        }

        private IList<ClientCard> PlannedPrompt(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            if (_accepted == null || cards.Count == 0 || _lifetime.IsCancellationRequested) return null;
            Step a = _accepted.First;
            var link = RouteLink();
            if (a.Id != source || link == null || a.Kind != ExecutorType.Activate ||
                EffectIndex(source, link.ActivateDescription) != a.Offset ||
                link.ActivateLocation != a.Location && !(a.Location == CardLocation.Hand &&
                link.ActivateLocation == CardLocation.SpellZone)) return null;
            if (hint == HintMsg.SpSummon && a.Target > 0)
            {
                var ordered = cards.OrderByDescending(c => c.Location == CardLocation.Removed)
                    .ThenByDescending(c => c.Location == CardLocation.Grave).ToList();
                return SelectNames(ordered, min, max, new[] { a.Target });
            }
            if (hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return SelectNames(cards.Where(c => c.Location == CardLocation.Deck).ToList(), min, max, a.Picks, true);
            if (source == CardId.Paradise && hint == HintMsg.ToGrave)
                return SelectNames(cards.Where(c => c.Location == (a.LinkConversion ? CardLocation.MonsterZone : CardLocation.SpellZone))
                    .ToList(), min, max, a.Picks);
            if (cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.SpSummon)
            {
                if (source == CardId.Summoner) return SelectNames(cards, min, max, new[] { a.Payment });
                return SelectNames(cards, min, max, a.ResolvingDiscards);
            }
            return null;
        }

        private bool ActivationMatches()
        {
            if (Card == null || Card.Location != CardLocation.Hand || !EngineNames.Contains(Card.Id)) return true;
            return EffectIndex(Card.Id, ActivateDescription) == 0;
        }

        public override bool OnPreActivate(ClientCard card)
        {
            if (!ActivationMatches()) return false;
            if (card != null && card.Location == CardLocation.Hand &&
                (card.Id == CardId.Released || Beasts.Contains(card.Id)) && !DefaultCheckWhetherBotCanSearch()) return false;
            return base.OnPreActivate(card);
        }

        private bool PreserveAnswer()
        {
            PrepareDecision();
            if (!_taxStop || _candidate != null || _inResponse || Duel.Player != 0) return false;
            var set = Duel.MainPhase.SpellSetableCards.FirstOrDefault(c =>
                c.IsCode(CardId.Assault, CardId.InfiniteImpermanence, CardId.CalledByTheGrave));
            return set == null && !Duel.MainPhase.CanBattlePhase;
        }

        private ClientCard _battleDestroyer;
        private bool _battleDestroyUsed;

        private bool BattleRemoval(ClientCard attacker)
        {
            return Duel.Player == 0 && !_battleDestroyUsed && attacker != null && attacker.Controller == 0 &&
                attacker.Id == CardId.Varudras && attacker.OverlayCount > 0 && !attacker.IsDisabled() &&
                attacker.IsFaceup() && Bot.MonsterZone.Contains(attacker) && !DefaultCheckWhetherCardIsNegated(attacker);
        }

        private bool WinningBattle(ClientCard attacker, ClientCard defender)
        {
            if (defender.Controller != 1 || !defender.IsFaceup() || !defender.IsAttack() || Enemy.LifePoints <= 0)
                return false;
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = GetBattleTargetPower(defender);
            return OnPreBattleBetween(attacker, defender) && attacker.RealPower - defender.RealPower >= Enemy.LifePoints;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            // Preserve a direct or winning attack. Only rely on the optional
            // start-of-damage-step destruction for an otherwise losing battle
            // against a public, unprotected body with no active effect.
            if (BattleRemoval(attacker))
            {
                var win = defenders.FirstOrDefault(c => WinningBattle(attacker, c));
                if (win != null) return AI.Attack(attacker, win);
            }
            var normal = base.OnSelectAttackTarget(attacker, defenders);
            if (normal != null || !BattleRemoval(attacker)) return normal;
            var wall = defenders.Where(c => c.Controller == 1 && c.IsFaceup() && c.GetDefensePower() >= attacker.Attack &&
                (c.HasType(CardType.Normal) || c.IsDisabled()) && c.EquipCards.Count == 0 &&
                !c.IsMonsterHasPreventActivationEffectInBattle() && !c.IsMonsterDangerous())
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            return wall == null ? null : AI.Attack(attacker, wall);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
                return attackers.Where(c => c.CanDirectAttack && c.Attack >= Enemy.LifePoints).OrderBy(c => c.Attack).FirstOrDefault();
            var winner = attackers.FirstOrDefault(c => defenders.Any(target => WinningBattle(c, target)));
            if (winner != null) return winner;
            var remove = attackers.FirstOrDefault(BattleRemoval);
            if (remove != null && defenders.Any(c => c.IsFaceup() && c.GetDefensePower() >= remove.Attack)) return remove;
            return base.OnSelectAttacker(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker, ClientCard preferred,
            IList<ClientCard> legalTargets, bool cancelable)
        {
            if (attacker == null || legalTargets == null || legalTargets.Count == 0) return null;
            // A replay can change the set of legal targets. Only a public,
            // attack-position monster can supply credited battle damage.
            var kills = legalTargets.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.Attack);
            foreach (var target in kills)
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (OnPreBattleBetween(attacker, target) && Enemy.LifePoints > 0 &&
                    attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                    return new List<ClientCard> { target };
            }
            return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
        }

        public override bool OnSelectBattleReplay()
        {
            var a = Bot.BattlingMonster;
            if (a == null || a.Attack <= 0) return false;
            if (Enemy.GetMonsterCount() == 0) return true;
            return base.OnSelectBattleReplay();
        }

        private bool LacrimaDamage()
        {
            if (Card.Location != CardLocation.Grave || ActivateDescription != Util.GetStringId(Lacrima, 1))
                return false;
            // Return another LIGHT Fiend as cost, keeping Engraver for a revival.
            AI.SelectCard(Sequence, Requiem, Moon, Crimson, Engraver);
            return true;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Caesar pays before its chain link is announced. The overlay offer
            // identifies the actual Xyz host even while the opposing link is last.
            if (min == 1 && max == 1 && Duel.SolvingChainIndex == 0 && !AI.HaveSelectedCards() &&
                (hint == 0 || hint == HintMsg.RemoveXyz || hint == HintMsg.DeattachFrom) && cards.Count > 1)
            {
                var host = cards[0].OwnTargets.FirstOrDefault(c => c.IsCode(Caesar) && Bot.MonsterZone.Contains(c));
                if (host != null && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Overlay &&
                    c.OwnTargets.Contains(host)))
                {
                    // Without another LIGHT Fiend, detaching Lacrima first loses
                    // its damage trigger. Engraver can pay for it on the next negate.
                    bool burn = Bot.Graveyard.Any(c => c.Controller == 0 && c.Location == CardLocation.Grave &&
                        !cards.Contains(c) && c.HasType(CardType.Monster) && !c.HasType(CardType.Token) &&
                        ((c.Race != 0 ? c.Race : c.Data?.Race ?? 0) & (int)CardRace.Fiend) != 0 &&
                        ((c.Attribute != 0 ? c.Attribute : c.Data?.Attribute ?? 0) & (int)CardAttribute.Light) != 0) &&
                        !DefaultCheckWhetherCardIdIsNegated(Lacrima) &&
                        !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay);
                    return Prefer(cards, min, max, burn ? Lacrima : Engraver, burn ? Engraver : Lacrima);
                }
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool ReleaseSummoner()
        {
            // Colossus uses a release, not the Fusion-material prompt.
            // Keep a recovered Hamon live for Combined Assault.
            var card = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Summoner &&
                c.HasRace(CardRace.Thunder) && c.HasType(CardType.Effect));
            if (card == null) return false;
            AI.SelectMaterials(card, HintMsg.Release);
            return true;
        }

        private bool LinkMartyrs()
        {
            if (Field(CardId.Reprodocus) || !Live(Crimson) || !Field(CardId.Summoner) ||
                DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)) return false;
            var martyrs = Bot.GetFaceupMonsters().Where(c => c.Id == CardId.Martyr).ToList();
            if (martyrs.Count != 3) return false;
            // Keep the Fiend directly under the Extra Monster Zone we will use.
            ClientCard keep = martyrs.FirstOrDefault(c => c.Sequence == 1 && Enemy.MonsterZone[6] == null
                || c.Sequence == 3 && Enemy.MonsterZone[5] == null);
            if (keep == null) return false;
            AI.SelectMaterials(martyrs.Where(c => c != keep).ToList());
            return true;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (Beasts.Contains(cardId) || cardId == CardId.Summoner || cardId == CardId.Varudras)
                {
                    int unlinked = available & (Zones.z0 | Zones.z2 | Zones.z4);
                    if (unlinked != 0) return unlinked;
                    if ((available & Zones.z1) != 0 && Enemy.MonsterZone[6] != null) return Zones.z1;
                    if ((available & Zones.z3) != 0 && Enemy.MonsterZone[5] != null) return Zones.z3;
                    return available;
                }
                if (cardId == CardId.Martyr)
                {
                    if ((available & Zones.z1) != 0 && Enemy.MonsterZone[6] == null) return Zones.z1;
                    if ((available & Zones.z3) != 0 && Enemy.MonsterZone[5] == null) return Zones.z3;
                    return available;
                }
                if (cardId == CardId.Reprodocus)
                {
                    if ((available & Zones.z5) != 0 && Bot.MonsterZone[1] != null && Bot.MonsterZone[1].Id == CardId.Martyr) return Zones.z5;
                    if ((available & Zones.z6) != 0 && Bot.MonsterZone[3] != null && Bot.MonsterZone[3].Id == CardId.Martyr) return Zones.z6;
                    return available;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool LightConversion()
        {
            if (!Ready() || ActivateDescription != Util.GetStringId(CardId.Reprodocus, 1)) return false;
            int linked = Card.Sequence == 5 ? 1 : Card.Sequence == 6 ? 3 : -1;
            if (linked < 0 || Bot.MonsterZone[linked] == null || Bot.MonsterZone[linked].Id != CardId.Martyr) return false;
            AI.SelectAttribute(CardAttribute.Light);
            return true;
        }

        private bool RevivePair()
        {
            if (!Ready() || !Grave(Sequence) || !Grave(CardId.Summoner)) return false;
            AI.SelectCard(Sequence, CardId.Summoner);
            return true;
        }

        private bool RavielEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return DefaultCheckWhetherBotCanSearch() && (!Hand(CardId.Uria) || !Hand(CardId.Summoner));
            if (!Ready() || Enemy.GetMonsterCount() < 2) return false;
            var options = Bot.GetFaceupMonsters().Where(c => c != Card && Sacred(c.Id))
                .OrderBy(c => c.Id == CardId.Martyr ? 0 : c.IsDisabled() ? 1 :
                    c.Id == CardId.Summoner ? 2 : c.IsAttack() ? 4 : 3)
                .ThenBy(c => c.Attack).Take(2).ToList();
            if (options.Count != 2) return false;
            // Do not exchange two live level tens to clear only small
            // bodies when they could instead become the trap Fusion.
            if (options.All(c => Beasts.Contains(c.Id)) && Enemy.GetMonsterCount() < 3 &&
                !Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && c.Attack >= 2400) &&
                !(Duel.Player == 0 && Card.IsAttack() && Card.Attack >= Enemy.LifePoints)) return false;
            AI.SelectCard(options);
            return true;
        }

        private bool RavielBlackoutLethal()
        {
            // The lone Wyrm will already leave. Only spend two doomed Martyrs
            // when destroying it first puts Raviel's attack in lethal range.
            if (Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase != DuelPhase.Main1 ||
                Duel.MainPhase == null || !Duel.MainPhase.CanBattlePhase || Enemy.GetMonsterCount() != 1 ||
                !Respond() || Card.Location != CardLocation.MonsterZone || !Card.IsFaceup() || !Card.IsAttack() ||
                Card.Attacked || !Ready() || ActivateDescription != Util.GetStringId(CardId.Raviel, 1) ||
                Card.Attack >= Enemy.LifePoints || Card.Attack + 1000 < Enemy.LifePoints) return false;
            var blackout = PendingBlackout();
            var wyrm = Enemy.GetFaceupMonsters().FirstOrDefault();
            if (blackout == null || blackout.RelatedCard != Duel.GetCurrentChainCard() ||
                wyrm == null || !blackout.Targets.Contains(wyrm) || wyrm.EquipCards.Count != 0 ||
                !wyrm.IsDisabled() && wyrm.HasType(CardType.Synchro)) return false;
            var cost = Bot.GetFaceupMonsters().Where(c => c.Id == CardId.Martyr && BlackoutThreatens(blackout, c)).ToList();
            if (cost.Count != 2) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool BlackoutThreatens(ChainInfo blackout, ClientCard card)
        {
            // Paradise's immunity survives the turn, but not a trip to the
            // graveyard. A returning card likewise loses its target relation.
            return blackout != null && blackout.Targets.Contains(card) && !_leftFieldThisChain.Contains(card) &&
                !_paradiseProtected.Contains(card) && (Bot.MonsterZone.Contains(card) || Bot.SpellZone.Contains(card));
        }

        private ChainInfo PendingBlackout()
        {
            var solving = Duel.GetCurrentSolvingChainInfo();
            int count = solving == null ? Duel.CurrentChainInfo.Count : Duel.SolvingChainIndex - 1;
            for (int i = count - 1; i >= 0; i--)
            {
                var link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 1 || !link.IsActivateCode(CardId.SwordsoulBlackout) ||
                    link.ActivateLocation != CardLocation.SpellZone || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    link.RelatedCard.IsDisabled()) continue;
                if (link.Targets.Any(c => c != solving?.RelatedCard && BlackoutThreatens(link, c))) return link;
            }
            return null;
        }

        private bool DenyRevivalOrToken()
        {
            if (!Respond() || !Ready() || CannotBanish() ||
                DefaultCheckWhetherSpellActivateWillBeNegated(Card) ||
                Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true) ||
                Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)) return false;
            var link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone ||
                link.RelatedCard != Duel.GetCurrentChainCard() || !Enemy.MonsterZone.Contains(link.RelatedCard) ||
                !link.RelatedCard.IsFaceup() || DefaultCheckWhetherCardIsNegated(link.RelatedCard) ||
                Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count)) return false;

            // Banishing a different Mo Ye negates the token trigger by
            // original name and leaves Impermanence available for Blackout.
            if (link.IsActivateCode(CardId.SwordsoulOfMoYe) &&
                link.ActivateDescription == Util.GetStringId(CardId.SwordsoulOfMoYe, 0))
            {
                var copies = Enemy.Graveyard.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave &&
                    c.IsMonster() && c.OriginalCodeRule == link.ActivateOriginalCodeRule).ToList();
                if (copies.Count == 0) return false;
                AI.SelectCard(copies);
                return true;
            }

            // Let Baronne return to the Extra Deck, then its missing target
            // prevents the revival. Keep Impermanence and Assault available.
            if (Duel.Phase != DuelPhase.Standby || !link.IsActivateCode(CardId.Baronne) ||
                link.ActivateDescription != Util.GetStringId(CardId.Baronne, 2) || link.Targets.Count != 1) return false;
            var target = link.Targets[0];
            if (target == null || target.Controller != 1 || target.Location != CardLocation.Grave ||
                !target.IsMonster() || !Enemy.Graveyard.Contains(target)) return false;
            // If that instance isn't offered, another copy can still negate
            // the revived monster's effects by original name.
            AI.SelectCard(Enemy.Graveyard.Where(c => c.OriginalCodeRule == target.OriginalCodeRule)
                .OrderByDescending(c => c == target).ToList());
            return true;
        }

        private bool CoverBlackout()
        {
            if (Card.Location != CardLocation.SpellZone || !Card.IsFacedown() || !Respond() ||
                Card.Sequence < 0 || Card.Sequence > 4 || Bot.SpellZone[Card.Sequence] != Card ||
                !Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            var blackout = PendingBlackout();
            if (blackout == null || blackout.RelatedCard != Duel.GetCurrentChainCard() ||
                blackout.ActivateSequence != 4 - Card.Sequence) return false;
            // A set Impermanence disables the column only if its monster
            // target is still face-up and can be disabled at resolution.
            var target = Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled() &&
                (c.HasType(CardType.Effect) || c.HasOriginalType(CardType.Effect)) &&
                !c.IsMonsterImmuneTrap() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget())
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool RescueRequiem()
        {
            // The usual route already handles Crimson. Tribute a threatened
            // Requiem for Engraver when no Crimson is left to summon.
            return Card.Location == CardLocation.MonsterZone && ActivateDescription == Util.GetStringId(Requiem, 0) &&
                Respond() && Live(Engraver) && !DefaultCheckWhetherCardIdIsNegated(Requiem) &&
                BlackoutThreatens(PendingBlackout(), Card);
        }

        // Combined Assault revives in Defense Position. A newly summoned
        // Raviel cannot release itself, and an empty Rank 10 supplies no
        // tribute. Martyr and Summoner cannot use their ignition effects
        // on this turn. Count only live bodies or an actual pending summon.
        private ClientCard DefensiveAssault(IList<ClientCard> cards)
        {
            var offered = cards.Where(c => c.Controller == 0 &&
                (c.Location == CardLocation.Hand || c.Location == CardLocation.Grave))
                .OrderByDescending(c => c.Location == CardLocation.Grave).ToList();
            var hamon = offered.FirstOrDefault(c => c.Id == CardId.Hamon);
            var uria = offered.FirstOrDefault(c => c.Id == CardId.Uria);
            var raviel = offered.FirstOrDefault(c => c.Id == CardId.Raviel);
            var blackout = PendingBlackout();
            var bodies = Bot.GetFaceupMonsters();
            // Without a second Level 10, Assault cannot stop Blackout.
            // Raviel gets its first chance to tribute only after the chain.
            if (blackout != null && !bodies.Any(c => Beasts.Contains(c.Id)))
                bodies = bodies.Where(c => !BlackoutThreatens(blackout, c)).ToList();
            // The Caesar fallback favors a grave Uria. With no opposing
            // backrow and at most two Traps in both graves, even Assault
            // reaching the grave leaves Uria below either 4000 DEF Beast.
            if (raviel != null && uria != null && uria.Location == CardLocation.Grave &&
                Bot.HasInMonstersZone(Caesar, faceUp: true) && !Enemy.GetSpells().Any(c => c != blackout?.RelatedCard) &&
                Bot.Graveyard.Concat(Enemy.Graveyard).Count(c => c.HasType(CardType.Trap)) <= 2)
            {
                if (hamon == null || DefaultCheckWhetherCardIdIsNegated(CardId.Hamon)) return raviel;
                // Require two expendable bodies already present. With a
                // level ten up, Assault itself can remove one enemy first.
                if (bodies.Count(c => c.IsCode(CardId.Martyr, CardId.Summoner)) >= 2 &&
                    Enemy.GetMonsterCount() >= (bodies.Any(c => Beasts.Contains(c.Id)) ? 3 : 2) &&
                    !DefaultCheckWhetherCardIdIsNegated(CardId.Raviel) && !DefaultCheckWhetherNumber41IsActive() &&
                    !Bot.HasInSpellZone(_CardId.SkillDrain, true, true) &&
                    !Enemy.HasInMonstersZone(CardId.Chaos, true, faceUp: true)) return raviel;
                return hamon;
            }
            if (hamon == null || DefaultCheckWhetherCardIdIsNegated(CardId.Hamon)) return null;
            int tributes = bodies.Count(c => Sacred(c.Id));
            for (int i = 0; i + 1 < Duel.SolvingChainIndex && i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo next = Duel.CurrentChainInfo[i];
                if (next.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1)) continue;
                if (next.ActivateId == CardId.Summoner ||
                    next.ActivateId == CardId.Martyr && next.ActivateDescription == Util.GetStringId(CardId.Martyr, 1))
                    tributes++;
            }
            if (tributes >= 2) return null;
            // Keep Uria's immediate removal only for a public permanent
            // that will still exist after the chain. An unknown set card
            // or a normal spell about to leave does not outweigh Hamon.
            if (uria != null && !DefaultCheckWhetherCardIdIsNegated(CardId.Uria) &&
                Enemy.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                    (c.HasType(CardType.Field) || c.HasType(CardType.Continuous) || c.HasType(CardType.Equip)) &&
                    !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())) return uria;
            return hamon;
        }

        private IList<ClientCard> PreserveAssaultHand(IList<ClientCard> offered, IList<ClientCard> chosen)
        {
            // The chosen Beast still wins. Reviving an offered grave copy
            // keeps its namesake in hand for a later discard or summon.
            if (Duel.Player != 1 || chosen == null || chosen.Count != 1 ||
                chosen[0].Location != CardLocation.Hand) return chosen;
            var revive = offered.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Grave &&
                c.Id == chosen[0].Id);
            return revive == null ? chosen : new List<ClientCard> { revive };
        }

        private bool AssaultMaterial(ClientCard card)
        {
            if (card.Controller != 0 || card.Location != CardLocation.Hand && card.Location != CardLocation.MonsterZone ||
                (card.Level > 0 ? card.Level : card.Data?.Level ?? 0) != 10) return false;
            // Chaos requires Level 10 monsters that cannot be Normal Summoned.
            // Keep Baronne's once-while-face-up negate until it is actually used.
            return Beasts.Contains(card.Id) || card == _spentBaronne && card.IsCode(CardId.Baronne) &&
                card.Location == CardLocation.MonsterZone && card.IsFaceup();
        }

        private bool LiveQixing()
        {
            return !CannotBanish() && Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.QixingLongyuan) &&
                !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool AssaultRisksLethal()
        {
            if (Card.Location != CardLocation.SpellZone || !Card.IsFacedown() || _hamonShield ||
                _qixingMonsterUsed && _qixingSpellUsed || !LiveQixing()) return false;

            // Only the trap banish can resolve above Hamon's protection.
            // The summon banish would start a new chain after the shield.
            bool trapLethal = !_qixingSpellUsed && Bot.LifePoints <= 1200;
            if (Duel.GetCurrentChainCard() != null)
            {
                for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
                {
                    var pending = Duel.CurrentChainInfo[i];
                    if (pending.ActivatePlayer == 0 && pending.IsActivateCode(CardId.Hamon) &&
                        pending.ActivateDescription == Util.GetStringId(CardId.Hamon, 2) &&
                        !Duel.NegatedChainIndexList.Contains(i + 1)) return trapLethal;
                }
            }

            // Banishing a Normal Trap does not stop it resolving. With the
            // summon banish spent, Hamon can still block the attacks.
            if (_qixingMonsterUsed) return trapLethal;
            int burn = _qixingSpellUsed ? 1200 : 2400;
            if (Bot.GetMonsterCount() != 0)
            {
                if (trapLethal) return true;
                // A lone Qixing cannot pierce the defender. Only a second
                // original Level 10 lets Assault disable it before the banish.
                if (Duel.Player != 1 || Duel.Phase < DuelPhase.BattleStart || Bot.LifePoints > burn ||
                    Bot.GetMonsterCount() != 1 || Enemy.GetMonsterCount() != 1 ||
                    Enemy.GetFaceupMonsters().Any(c => c.CanDirectAttack || c.EquipCards.Count != 0)) return false;
                var defender = Bot.GetFaceupMonsters().FirstOrDefault();
                if (defender == null || !defender.IsDefense() || !Sacred(defender.Id) || DefaultOnBecomeTarget(defender) ||
                    Enemy.BattlingMonster != null && Bot.BattlingMonster != defender) return false;
                return !Beasts.Contains(defender.Id) || !Beasts.Any(id => Hand(id) || Grave(id));
            }

            // On an empty field Assault cannot make a pair to disable Qixing.
            // Count the pending direct attack, but not earlier declarations.
            long attacks = 0;
            if (Duel.Player == 1 && Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)
                attacks = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && c.Attack > 0 &&
                    (c == Enemy.BattlingMonster || !_enemyAttackers.Contains(c) && !c.Attacked))
                    .Sum(c => (long)c.Attack);
            return attacks < Bot.LifePoints && attacks + burn >= Bot.LifePoints;
        }

        private bool SaveAssault()
        {
            if (AssaultRisksLethal()) return true;
            // Summoner alone is a blocker. Keep the trap for Martyr's
            // on-summon placement or a Level 10 unless we need that body now.
            if (Card.Location != CardLocation.SpellZone || !Card.IsFacedown() || Enemy.BattlingMonster != null ||
                !Hand(CardId.Summoner) && !Grave(CardId.Summoner) || Hand(CardId.Martyr) || Grave(CardId.Martyr) ||
                Beasts.Any(id => Hand(id) || Grave(id))) return false;

            var beasts = Bot.GetFaceupMonsters().Where(c => Beasts.Contains(c.Id)).ToList();
            if (beasts.Count > 1 || beasts.Any(c => c.Id != CardId.Hamon)) return false;
            var blackout = PendingBlackout();
            if (blackout != null && Duel.CurrentChainInfo.Count == 2)
            {
                // A live set Impermanence already covers this column. Do
                // not chain the threatened Assault to our own protection.
                var cover = Duel.CurrentChainInfo[1];
                var trap = cover.RelatedCard;
                if (cover.ActivatePlayer == 0 && cover.IsActivateCode(CardId.InfiniteImpermanence) &&
                    cover.ActivateLocation == CardLocation.SpellZone && !Duel.NegatedChainIndexList.Contains(2) &&
                    Bot.SpellZone.Contains(trap) && trap.IsFaceup() && !_leftFieldThisChain.Contains(trap) &&
                    trap.Sequence == 4 - blackout.ActivateSequence && !DefaultCheckWhetherCardIsNegated(trap) &&
                    !DefaultCheckWhetherSpellActivateWillBeNegated(trap) && cover.Targets.Any(c =>
                        Enemy.MonsterZone.Contains(c) && c.IsFaceup() && !c.IsDisabled() &&
                        !_leftFieldThisChain.Contains(c) && !c.IsMonsterImmuneTrap())) return true;
            }
            if (Duel.Player != 1 || DefaultOnBecomeTarget() ||
                Duel.CurrentChainInfo.Any(link => link.IsActivateCode(_CardId.HeavyStorm)) ||
                Bot.Graveyard.Any(c => c.Id == CardId.Summoner && DefaultOnBecomeTarget(c))) return false;
            bool losingMartyr = Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Martyr && BlackoutThreatens(blackout, c));
            // If Blackout will send both monsters to the grave, wait for
            // Hamon's damage protection and revive it instead of Summoner.
            if (beasts.Count == 1)
                return Duel.Phase <= DuelPhase.BattleStart && losingMartyr && BlackoutThreatens(blackout, beasts[0]) &&
                    !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone) &&
                    !Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true) &&
                    !Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true);
            return Duel.Phase < DuelPhase.BattleStart || Duel.Phase == DuelPhase.BattleStart && losingMartyr;
        }

        private bool CombinedAssault()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (EffectIndex(Card.Id, ActivateDescription) != 1 || !Bot.HasInExtra(CardId.Chaos) ||
                    resolvedEffectIdList.Contains(_CardId.ArtifactLancea)) return false;
                var available = Bot.Hand.Concat(Bot.GetMonsters()).Where(AssaultMaterial).ToList();
                if (available.Count < 3) return false;
                // The trap banishes itself now. The three materials are
                // selected at resolution and may have changed by then.
                return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) ||
                    Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 &&
                    Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 5000 ||
                    available.Any(c => c.Location == CardLocation.MonsterZone && Duel.ChainTargets.Contains(c));
            }
            return !SaveAssault() && Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => c.IsFaceup() && !c.IsDisabled()) &&
                (Duel.Player == 0 || Respond() || Duel.Phase >= DuelPhase.BattleStart);
        }

        private ClientCard _protectiveHamon;

        // Continuous, Field and Equip cards can activate their effects
        // after their own activation chain. Remember actual instances:
        // a new copy entering the same slot is not the previous card.
        private readonly HashSet<ClientCard> _oldSpells = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _freshSpells = new HashSet<ClientCard>();

        private void ObserveSpells()
        {
            _oldSpells.Clear();
            _freshSpells.Clear();
            foreach (var card in Enemy.GetSpells().Where(c => c.IsFaceup())) _oldSpells.Add(card);
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0)
            {
                _paradiseProtected.Remove(card);
                if (card == _spentBaronne) _spentBaronne = null;
            }
            if (card == null || card.Controller != 1 || card.Location != CardLocation.SpellZone) return;
            _oldSpells.Remove(card);
            if ((previousPosition & (int)CardPosition.FaceDown) != 0 &&
                (currentPosition & (int)CardPosition.FaceUp) != 0) _freshSpells.Add(card);
        }

        private bool RemainsAfterNegate(ClientCard card, ChainInfo link)
        {
            if (link == null || link.RelatedCard != card) return true;
            if (link.ActivatePlayer != 1 || !link.HasLocation(CardLocation.SpellZone) || !card.IsFaceup() ||
                _freshSpells.Contains(card) || !link.HasPosition(CardPosition.FaceUp)) return false;
            if (_oldSpells.Contains(card)) return true;
            // A snapshot can lack the transition event. A known ignition
            // is still distinguishable when the previous zone is unknown:
            // these scripts use an unlabelled card activation. A real fresh
            // activation or flip observed above always takes precedence.
            if (card.LastLocation != CardLocation.SpellZone && card.LastLocation != 0) return false;
            int index = EffectIndex(link.ActivateId, link.ActivateDescription);
            if (index < 0 || link.ActivateDescription <= 0) return false;
            const int fireKingIsland = 57554544;
            if ((link.ActivateId == CardId.Paradise || link.ActivateId == fireKingIsland) && index <= 1 ||
                link.ActivateId == CardId.Thunderclap && index == 0) return true;
            int persistent = (int)(CardType.Field | CardType.Continuous | CardType.Equip);
            return card.LastLocation == CardLocation.SpellZone && (link.ActivateType & persistent) != 0;
        }

        private static long BattleDamage(ClientCard attacker, ClientCard defender)
        {
            return attacker != null && defender.IsAttack() ? Math.Max(0L, (long)attacker.Attack - defender.Attack) : 0;
        }

        // At Battle Start give the normal removal the strongest attacker.
        // Count damage over each independent attack-position defender once.
        // A destroyed Hamon can protect against further attacks, so use only
        // damage dealt before that trigger, with Hamon as the last battle.
        private ClientCard EmergencyHamon(ChainInfo source)
        {
            if (Duel.Player != 1 || Duel.Phase != DuelPhase.BattleStart || Bot.LifePoints <= 0 ||
                Duel.SolvingChainIndex != 2 || source == null || !source.IsActivateCode(CardId.Varudras) ||
                source.ActivatePlayer != 0 || source.ActivateLocation != CardLocation.MonsterZone ||
                source.ActivateDescription != Util.GetStringId(CardId.Varudras, 1) ||
                source.RelatedCard == null || !Bot.MonsterZone.Contains(source.RelatedCard) ||
                Duel.CurrentChainInfo.Count != 2 || Duel.CurrentChainInfo[0].ActivatePlayer != 1 ||
                DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)) return null;
            var hamon = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Hamon) &&
                c != source.RelatedCard && !c.IsDisabled() && c.EquipCards.Count == 0);
            if (hamon == null || Bot.GetMonsterCount() != 2 || source.RelatedCard.EquipCards.Count > 0 ||
                Bot.GetSpells().Any(c => !c.IsFaceup() || !c.IsCode(CardId.Paradise, CardId.Thunderclap)) ||
                Enemy.GetSpells().Any(c => c.IsFaceup() && c != Duel.CurrentChainInfo[0].RelatedCard)) return null;
            var attacks = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked &&
                c.Attack > 0 && c.EquipCards.Count == 0).OrderByDescending(c => c.Attack).Skip(1).ToList();
            var boss = source.RelatedCard;
            foreach (ClientCard first in attacks)
            {
                long firstHit = BattleDamage(first, boss);
                if (firstHit >= Bot.LifePoints || BattleDamage(first, hamon) >= Bot.LifePoints) return hamon;
                var second = attacks.FirstOrDefault(c => c != first);
                if (firstHit + BattleDamage(second, hamon) >= Bot.LifePoints) return hamon;
            }
            return null;
        }

        public override void OnChainEnd()
        {
            _protectiveHamon = _battleDestroyer = null;
            _leftFieldThisChain.Clear();
            ObserveSpells();
            base.OnChainEnd();
        }

        private bool VarudrasEffect()
        {
            // The delayed destruction trigger can also open a new chain on the opposing turn.
            if (ActivateDescription == Util.GetStringId(CardId.Varudras, 2)) return EnemyBoard();
            if (ActivateDescription != Util.GetStringId(CardId.Varudras, 1) || !Ready() || Card.OverlayCount == 0) return false;
            // Both effects print offset 1. The reply detaches as a cost,
            // while the attack trigger just needs a remaining material.
            if (Respond()) return true;
            if (Duel.Phase != DuelPhase.Damage || Bot.BattlingMonster != Card || !BattleRemoval(Card)) return false;
            var opponent = Enemy.BattlingMonster;
            if (opponent != null && opponent.IsFaceup() && opponent.IsMonsterHasPreventActivationEffectInBattle()) return false;
            bool needRemoval = opponent != null && opponent.IsFaceup() &&
                (opponent.GetDefensePower() >= Card.GetAttackPower() || opponent.IsMonsterInvincible() || opponent.IsMonsterDangerous());
            if (!needRemoval && Enemy.GetMonsterCount() + Enemy.GetSpellCount() <= (opponent == null ? 0 : 1)) return false;
            // A damage-step removal has no replay. Do not lose a winning
            // attack or turn a weaker, sole opposing monster into zero damage.
            if (opponent != null && WinningBattle(Card, opponent) && !Enemy.GetMonsters().Any(c => c != opponent &&
                c.IsFaceup() && c.Attack >= Card.Attack)) return false;
            _battleDestroyer = Card;
            _battleDestroyUsed = true;
            return true;
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(CardId.Baronne, 0)) return false;
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool SummonerEffect()
        {
            if (Card.Location == CardLocation.Hand) return Beasts.Any(Hand) || Hand(CardId.Martyr) && !Field(CardId.Martyr);
            if (Card.Location == CardLocation.Grave) return Beasts.Any(Grave) || !Field(CardId.Martyr) && Grave(CardId.Martyr);
            // The fourth main zone must stay free until Quartet revives both targets.
            if (!Ready() || !Beasts.Any(Hand) && !Beasts.Any(Grave)) return false;
            if (Hand(CardId.Uria) && !Hand(CardId.Assault) && Field(Caesar) && Searchable(CardId.Assault)) return false;
            if (!Field(Caesar) && (Field(Lacrima) || Field(CardId.Baronne) || Field(CardId.Reprodocus) || Field(Sequence) || Field(CardId.Quartet) || Field(CardId.Chorozo)
                || Field(Moon) || Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Martyr) >= 2)) return false;
            ClientCard cost = Bot.Hand.Where(c => c.Id != CardId.Assault).OrderBy(DiscardRank).FirstOrDefault();
            if (cost == null) return false;
            AI.SelectCard(cost);
            return true;
        }

        private ClientCard UriaBeforeBanish(IList<ClientCard> cards)
        {
            // After Summoner discards, Uria can chain its removal to
            // Qixing's summon banish. Raviel has no tributes on an empty field.
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivateLocation != CardLocation.Hand ||
                link.ActivateDescription != Util.GetStringId(CardId.Summoner, 0) || Duel.IsCurrentSolvingChainNegated() ||
                _normalUsed || _specialEvents != 0 || Bot.GetMonsterCount() != 0 || _qixingMonsterUsed || !LiveQixing() ||
                DefaultCheckWhetherNumber41IsActive() || Bot.HasInSpellZone(_CardId.SkillDrain, true, true) ||
                Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return null;
            var target = Util.GetBestEnemySpell();
            if (target == null || !target.IsFacedown() || target.IsShouldNotBeTarget() || target.IsShouldNotBeMonsterTarget() ||
                !cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand && c.Id == CardId.Raviel)) return null;
            return cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Hand &&
                c.Id == CardId.Uria && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool UriaEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return Searchable(CardId.Assault) && (Grave(CardId.Summoner) && !Field(CardId.Reprodocus) && !Field(CardId.Quartet)
                    || Field(CardId.Summoner) && Field(Caesar)
                    || Hand(CardId.Summoner) && !Hand(CardId.Raviel));
            ClientCard target = Util.GetBestEnemySpell();
            if (target == null || !Ready()) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool ParadiseEffect()
        {
            if (Card.Location == CardLocation.Hand || !Card.IsFaceup()) return !Field(CardId.Paradise);
            if (ActivateDescription == Util.GetStringId(CardId.Paradise, 1)) return DefaultCheckWhetherBotCanDraw();
            // The second Paradise conversion trades the returned Link bodies for
            // Raviel when the trap is already covered or the Synchro line is unavailable.
            if (Field(CardId.Quartet) && Field(Sequence) && Field(Engraver) && Field(Lacrima)
                && Bot.HasInDeck(CardId.Raviel) && (Hand(CardId.Assault) && Hand(CardId.Uria) || !Bot.HasInExtra(CardId.Chorozo) || !Bot.HasInExtra(CardId.Baronne)))
                return true;
            return Bot.GetMonsterCount() < 5 && Bot.GetSpells().Count(c => c.IsFaceup() && c.Id == CardId.Thunderclap) == 3;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Thunderclap, 2))
                return !Field(CardId.Paradise) || _paradiseUses >= 3;
            if (desc == Util.GetStringId(CardId.Paradise, 2)) return true;
            if (desc == Util.GetStringId(CardId.Assault, 2))
                return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => c.IsFaceup() && !c.IsDisabled());
            if (desc != Util.GetStringId(CardId.Varudras, 3)) return base.OnSelectYesNo(desc);
            // A negated Spell/Trap activation can still occupy a client zone even
            // though the server no longer offers it for the mandatory destruction.
            int previous = Duel.SolvingChainIndex - 2;
            ChainInfo link = previous >= 0 && previous < Duel.CurrentChainInfo.Count
                ? Duel.CurrentChainInfo[previous] : null;
            _protectiveHamon = EmergencyHamon(RouteLink());
            if (_protectiveHamon != null) return true;
            // Preserve a last material for the next negate or battle trigger
            // if only a small, already disabled body would be removed.
            var source = RouteLink();
            bool spare = source != null && source.RelatedCard != null && source.RelatedCard.OverlayCount > 1;
            return Enemy.GetMonsters().Any(c => spare || !c.IsFaceup() || !c.IsDisabled() ||
                c.Attack >= 2000 || c.Attack >= Bot.LifePoints) ||
                Enemy.GetSpells().Any(c => RemainsAfterNegate(c, link) &&
                    (spare || !c.IsFaceup() || !c.IsDisabled()));
        }

        private static int DiscardRank(ClientCard card)
        {
            if (card.IsCode(CardId.Thunderclap, Engraver, CardId.Released)) return 0;
            if (card.IsCode(CardId.Martyr, CardId.Summoner, CardId.Raviel, CardId.Uria)) return 3;
            if (card.IsCode(CardId.Paradise, CardId.Hamon, CardId.Assault)) return 2;
            return 1;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Summoner && hint == HintMsg.SpSummon && min == 1 && max == 1)
            {
                var uria = UriaBeforeBanish(cards);
                if (uria != null)
                {
                    _accepted = null;
                    return new List<ClientCard> { uria };
                }
            }
            var planned = PlannedPrompt(source, cards, min, max, hint);
            if (planned != null) return planned;
            if (source == CardId.Released && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, Hand(CardId.Raviel) ? CardId.Uria : CardId.Raviel, Hand(CardId.Summoner) ? CardId.Hamon : CardId.Summoner, CardId.Martyr, CardId.Uria, CardId.Hamon);
            if (source == CardId.Raviel && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, !Hand(CardId.Released) && !Grave(CardId.Released) && !Hand(CardId.Hamon) ? CardId.Hamon
                    : !Hand(CardId.Summoner) ? CardId.Summoner : !Hand(CardId.Martyr) ? CardId.Martyr : CardId.Uria, CardId.Hamon);
            if (source == CardId.Hamon && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck)) return Prefer(cards, min, max, CardId.Released, CardId.Paradise);
            if (source == CardId.Martyr && hint == HintMsg.ToField && Hand(CardId.Thunderclap))
                return Prefer(cards, min, max, CardId.Paradise, CardId.Thunderclap);
            if (source == CardId.Martyr && hint == HintMsg.ToField)
                return Prefer(cards, min, max, Field(CardId.Thunderclap) ? CardId.Paradise : CardId.Thunderclap, CardId.Paradise);
            if (source == CardId.Paradise)
            {
                if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Thunderclap, CardId.Quartet, Engraver, Sequence);
                if (hint == HintMsg.SpSummon && Field(CardId.Summoner) && Field(Lacrima)) return Prefer(cards, min, max, CardId.Raviel);
                if (hint == HintMsg.SpSummon)
                {
                    if (Field(CardId.Martyr))
                    {
                        var revive = SelectNames(cards.Where(c => c.Location == CardLocation.Removed).ToList(),
                            min, max, new[] { CardId.Summoner });
                        if (revive != null) return revive;
                    }
                    return Prefer(cards, min, max, !Field(CardId.Martyr) ? CardId.Martyr : CardId.Summoner, CardId.Hamon, CardId.Raviel);
                }
            }
            if (source == CardId.Assault && hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                return SelectNames(cards.Where(c => c.Location == CardLocation.Extra).ToList(), min, max, new[] { CardId.Chaos });
            if (source == CardId.Assault && hint == HintMsg.Disable && min == 1 && max == 1)
            {
                var trap = PendingBlackout()?.RelatedCard;
                if (trap != null && cards.Contains(trap) && !_leftFieldThisChain.Contains(trap) && trap.Controller == 1 &&
                    trap.Location == CardLocation.SpellZone && trap.IsFaceup()) return new List<ClientCard> { trap };
            }
            if (source == CardId.Assault && hint == HintMsg.FusionMaterial)
            {
                var materials = cards.Where(AssaultMaterial).Distinct()
                    .OrderBy(c => c.Location == CardLocation.Hand ? 0 : c.IsDisabled() ? 1 : c == _spentBaronne ? 3 : 2)
                    .ThenBy(c => c.Attack).Take(Math.Max(1, min)).ToList();
                if (materials.Count >= Math.Max(1, min) && materials.Count <= max) return materials;
            }
            if (source == CardId.Assault && hint == HintMsg.SpSummon &&
                Field(CardId.Raviel) && Field(CardId.Uria))
                return PreserveAssaultHand(cards, Prefer(cards, min, max, CardId.Hamon, CardId.Uria, CardId.Raviel, CardId.Martyr));
            if (source == CardId.Assault && Duel.Player == 1 && hint == HintMsg.SpSummon && min == 1 && max == 1)
            {
                ClientCard choice = DefensiveAssault(cards);
                if (choice != null) return new List<ClientCard> { choice };
            }
            if ((source == CardId.Summoner || source == CardId.Assault) && hint == HintMsg.SpSummon)
            {
                var preferred = Prefer(cards, min, max, Field(Caesar) && Grave(CardId.Uria) ? CardId.Uria : CardId.Raviel,
                    CardId.Hamon, CardId.Uria, CardId.Martyr, CardId.Chaos);
                return source == CardId.Assault ? PreserveAssaultHand(cards, preferred) : preferred;
            }
            if ((source == CardId.Released || source == CardId.Uria || source == CardId.Summoner || source == CardId.Raviel || source == CardId.Hamon)
                && cards.Count > 0 && cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.SpSummon)
            {
                if (source == CardId.Summoner) return Prefer(cards, min, max, CardId.Summoner);
                if (source == CardId.Uria) return Prefer(cards, min, max, CardId.Uria);
                if (source == CardId.Hamon) return Prefer(cards, min, max, CardId.Hamon);
                if (max > 0 && min <= max && min <= cards.Count)
                {
                    var discard = Discards(cards.Select(c => c.Id).ToList(), Math.Max(1, min),
                        source == CardId.Raviel && Hand(CardId.Hamon) && !Hand(CardId.Released) ? CardId.Hamon : 0);
                    return SelectNames(cards, min, max, discard);
                }
            }
            // After the second detach the script offers both fields without a destroy hint.
            if (source == CardId.Varudras && min == 1 && max == 1 && cards.All(c => c.IsOnField()))
            {
                if (_battleDestroyer != null && Bot.BattlingMonster == _battleDestroyer &&
                    Duel.Phase == DuelPhase.Damage && Duel.SolvingChainIndex == 1)
                {
                    ClientCard target = Enemy.BattlingMonster;
                    if (target != null && target.IsFaceup() && cards.Contains(target) &&
                        (target.GetDefensePower() >= _battleDestroyer.GetAttackPower() ||
                        target.IsMonsterInvincible() || target.IsMonsterDangerous()))
                        return new List<ClientCard> { target };
                    var alternative = Threat(cards.Where(c => c != target).ToList(), min, max);
                    if (alternative != null) return alternative;
                }
                var survival = _protectiveHamon;
                _protectiveHamon = null;
                if (survival != null && cards.Contains(survival) && EmergencyHamon(RouteLink()) == survival)
                    return new List<ClientCard> { survival };
                if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart)
                {
                    var attacker = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone &&
                        c.IsFaceup() && c.IsAttack() && !c.Attacked).OrderByDescending(c => c.Attack).FirstOrDefault();
                    if (attacker != null) return new List<ClientCard> { attacker };
                }
                return Threat(cards, min, max);
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
