using System;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("VanquishSoul", "AI_VanquishSoul")]
    public class VanquishSoulExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Razen = 29302858; // Vanquish Soul Razen
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int Mad = 29280200; // Vanquish Soul Dr. Mad Love
            public const int Sue = 93156774; // Vanquish Soul Hollie Sue
            public const int Jiao = 9091064; // Vanquish Soul Jiaolong
            public const int Borger = 92895501; // Vanquish Soul Heavy Borger
            public const int Caesar = 91073013; // Vanquish Soul Caesar Valius
            public const int Pantera = 66401502; // Vanquish Soul Pantera
            public const int Crow = 24508238; // D.D. Crow

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Start = 35550352; // Vanquish Soul, Start!
            public const int Stake = 54562327; // Stake your Soul!
            public const int Continue = 27345070; // Vanquish Soul - Continue?
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki
            public const int Terraforming = 73628505; // Terraforming

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Snow = 60883493; // Vanquish Soul Snow Devil

            // Extra Deck
            public const int Rock = 28168628; // Rock of the Vanquisher
            public const int Rocks = 77894049; // Vanquish Soul Rocks
            public const int Castel = 82633039; // Castel, the Skyblaster Musketeer
            public const int Exciton = 46772449; // Evilswarm Exciton Knight
            public const int Utopia = 84013237; // Number 39: Utopia
            public const int Lightning = 56832966; // Number S39: Utopia the Lightning
            public const int Dweller = 21044178; // Abyss Dweller

            // Other card references
            public const int VanitysEmptiness = 5851097; // Vanity's Emptiness
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Kristya = 59509952; // Archlord Kristya
            public const int VanitysFiend = 47084486; // Vanity's Fiend
            public const int VanitysRuler = 72634965; // Vanity's Ruler
            public const int Jowgen = 41855169; // Jowgen the Spiritualist
            public const int LastWarrior = 86099788; // The Last Warrior from Another Planet
            public const int Jinzo = 77585513; // Jinzo
            public const int DesWombat = 9637706; // Des Wombat
            public const int PrimeMaterial = 12298909; // Prime Material Dragon
            public const int OracleKing = 82956492; // D/D/D Oracle King d'Arc
            public const int GreedySarameya = 21313376; // Number 14: Greedy Sarameya
            public const int BlackWingedDragon = 9012916; // Black-Winged Dragon
            public const int LifeStreamDragon = 25165047; // Life Stream Dragon
            public const int ArmedDragonWhite = 84425220; // Armed Dragon LV10 White
            public const int RebelKingLeonidas = 92536468; // D/D/D Rebel King Leonidas
            public const int DracoEquiste = 14017402; // Dragon Knight Draco-Equiste
            public const int Lantron = 76865611; // Morphtronic Lantron
            public const int Plaguespreader = 33420078; // Plaguespreader Zombie
            public const int GlowUpBulb = 67441435; // Glow-Up Bulb
            public const int Byblisp = 44932065; // Predaplant Byblisp
            public const int Chandraglier = 37629703; // Labrynth Chandraglier
            public const int JetSynchron = 9742784; // Jet Synchron
            public const int Steam = 9047460; // Blackwing - Steam the Cloak
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int Almiraj = 60303245; // Salamangreat Almiraj
            public const int Linguriboh = 24842059; // Linguriboh
            public const int LinkDecoder = 30342076; // Link Decoder
            public const int BoneArchfiend = 25784595; // Bone Archfiend
            public const int Cooclock = 2511; // Labrynth Cooclock
            public const int StovieTorbie = 74018812; // Labrynth Stovie Torbie
            public const int Arias = 73602965; // Arias the Labrynth Butler
            public const int Iblee = 10158145; // Knightmare Corruptor Iblee
            public const int StardustDragon = 44508094; // Stardust Dragon
            public const int Scythe = 20292186; // Artifact Scythe
            public const int FairyTailSnow = 55623480; // Fairy Tail - Snow
            public const int Reinoheart = 73956664; // Tearlaments Reinoheart
            public const int KaleidoHeart = 28226490; // Tearlaments Kaleido-Heart
            public const int Rulkallos = 84330567; // Tearlaments Rulkallos
            public const int Scheiren = 572850; // Tearlaments Scheiren
            public const int Havnis = 37961969; // Tearlaments Havnis
            public const int Merrli = 74078255; // Tearlaments Merrli
            public const int Engraver = 60764609; // Fiendsmith Engraver
            public const int Lurrie = 97651498; // Fabled Lurrie
            public const int Lotus = 62318994; // Samsara D Lotus
            public const int Zephyros = 14785765; // Blackwing - Zephyros the Elite
            public const int Darkwurm = 69610326; // Supreme King Dragon Darkwurm
            public const int Deskbot001 = 94693857; // Deskbot 001
            public const int Destrudo = 5560911; // Destrudo the Lost Dragon's Frisson
            public const int Lamia = 19580308; // D/D Lamia
            public const int RaidersWing = 52159691; // Raider's Wing
            public const int StoneAncients = 71039903; // The White Stone of Ancients
            public const int StoneLegend = 79814787; // The White Stone of Legend
            public const int Sangan = 26202165; // Sangan
        }

        private static readonly int[] Starters = { CardId.Razen, CardId.Mad, CardId.Pantera };

        private static readonly int[] MainList =
        {
            CardId.Razen, CardId.AshBlossomJoyousSpring, CardId.InfiniteImpermanence, CardId.MaxxC, CardId.CalledByTheGrave,
            CardId.Razen, CardId.Razen, CardId.Mad, CardId.Mad, CardId.Mad,
            CardId.Sue, CardId.Sue, CardId.Sue, CardId.Jiao, CardId.Jiao,
            CardId.Borger, CardId.Borger, CardId.Borger, CardId.Caesar, CardId.Caesar,
            CardId.Pantera, CardId.Pantera, CardId.Start, CardId.Start, CardId.Start,
            CardId.Stake, CardId.Stake, CardId.Stake, CardId.Snow, CardId.Snow,
            CardId.Continue, CardId.AshBlossomJoyousSpring, CardId.AshBlossomJoyousSpring, CardId.InfiniteImpermanence, CardId.InfiniteImpermanence,
            CardId.MaxxC, CardId.HarpiesFeatherDuster, CardId.Raigeki, CardId.Terraforming, CardId.Crow,
            CardId.Crow
        };

        private static readonly int[] ExtraList =
        {
            CardId.Rock, CardId.Rock, CardId.Rock, CardId.Rocks, CardId.Rocks,
            CardId.Rocks, CardId.Castel, CardId.Castel, CardId.Exciton, CardId.Exciton,
            CardId.Utopia, CardId.Utopia, CardId.Lightning, CardId.Lightning, CardId.Dweller
        };

        private static readonly int[] Fighters =
        {
            CardId.Razen, CardId.Mad, CardId.Sue, CardId.Jiao, CardId.Borger, CardId.Caesar, CardId.Pantera
        };

        private const int DeadlineMs = 100;
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource disconnected = new CancellationTokenSource();
        private MainPhase prepared;
        private List<Offer> observedOffers;
        private Plan choice;
        private Step expected;
        private bool normalSpent, usedRazen, usedMad, usedStart, usedStake, usedSue, usedRecruit;
        private bool usedRock, usedPantera, usedJiao, usedJiaoSearch, usedBorger, usedBorgerReveal;
        private int summons;
        private bool revealStake, detachingRocks, excitonResolved;
        private bool MaxxActive { get { return enemyResolvedEffectIdList.Contains(_CardId.MaxxC); } }
        private bool FuwalosActive { get { return enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos); } }
        private ClientCard borrowed;
        private ChainInfo jetDiscard;
        private readonly HashSet<int> snowReveals = new HashSet<int>();

        private void CheckList()
        {
            if (!Bot.DeckTrackingActive) return;
            bool main = Bot.Deck.Count + Bot.Hand.Count == MainList.Length
                && MainList.GroupBy(id => id).All(group => group.Count() ==
                    Bot.GetCardCountInDeck(group.Key) + Bot.Hand.Count(c => c.Id == group.Key));
            bool extra = Bot.ExtraDeck.Count == ExtraList.Length
                && Bot.ExtraDeck.Select(c => c.Id).OrderBy(id => id).SequenceEqual(ExtraList.OrderBy(id => id));
            if (!main || !extra)
                Logger.DebugWriteLine("VanquishSoul list differs or is incomplete. Planning with observed resources only.");
        }

        private sealed class Position
        {
            public List<int> Hand, Field, Grave, Deck;
            public Dictionary<int, int> Attributes;
            public bool Normal, Razen, Mad, Start, Stake, Sue, Recruit, Rock, Pantera, Jiao, JiaoSearch, Borger;
            public bool CanLink, ToGrave, CanSearch, CanDraw, CanBurn, Maxx, Fuwalos, ActiveStart, Snow, Battle;
            public bool PrepareSnow, GraveLocked;
            public int Free, Spells, Summons, Exposure, Borrowed, Power, OpposingPower, Enemies, EnemyLP, Backrow;
            public int DrawChances, Burn;

            public Position Copy()
            {
                Position p = (Position)MemberwiseClone();
                p.Hand = new List<int>(Hand);
                p.Field = new List<int>(Field);
                p.Grave = new List<int>(Grave);
                p.Deck = new List<int>(Deck);
                return p;
            }

            public int Attribute(int id)
            {
                int value;
                if (Attributes.TryGetValue(id, out value)) return value;
                if (id == CardId.Razen || id == CardId.Jiao) return (int)CardAttribute.Fire;
                if (id == CardId.Borger || id == CardId.Mad) return (int)CardAttribute.Dark;
                return Fighters.Contains(id) ? (int)CardAttribute.Earth : 0;
            }

            public int Reveals(CardAttribute attribute)
            {
                return Hand.Count(id => (Attribute(id) & (int)attribute) != 0);
            }

            public int Add(params int[] order)
            {
                int id = CanSearch ? order.FirstOrDefault(Deck.Contains) : 0;
                if (id != 0)
                {
                    Deck.Remove(id);
                    Hand.Add(id);
                }
                return id;
            }

            public void Summon(int id, bool special, bool fromDeck)
            {
                Field.Add(id);
                if (id != CardId.Rock) Free--;
                Summons++;
                Power += BasePower(id);
                if (special && Maxx) Exposure++;
                if ((fromDeck || id == CardId.Rock) && Fuwalos) Exposure++;
            }

            public void Leave(int id)
            {
                Field.Remove(id);
                if (Borrowed == id) Borrowed = 0;
                Power -= BasePower(id);
                Free++;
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
            public int Reveal, Target;
            public Position After;
        }

        private sealed class Plan
        {
            public Step First;
            public Position State;
            public int Score, Preference;
        }

        private static int BasePower(int id)
        {
            switch (id)
            {
                case CardId.Razen: return 1800;
                case CardId.Mad: return 1200;
                case CardId.Sue: return 500;
                case CardId.Pantera: return 1700;
                case CardId.Jiao: return 2400;
                case CardId.Borger: return 2500;
                case CardId.Caesar: return 3000;
                default: return 0;
            }
        }

        private Position Observe()
        {
            var bodies = Bot.GetFaceupMonsters();
            var state = new Position
            {
                Hand = Bot.Hand.Select(c => c.Id).ToList(),
                Attributes = Bot.Hand.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First().Attribute),
                Field = bodies.Select(c => c.CurrentCode).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Deck = new List<int>(),
                Normal = normalSpent && !Duel.MainPhase.SummonableCards.Any(c => Starters.Contains(c.Id)),
                Razen = usedRazen || DefaultCheckWhetherCardIdIsNegated(CardId.Razen),
                Mad = usedMad || DefaultCheckWhetherCardIdIsNegated(CardId.Mad),
                Sue = usedSue,
                Recruit = usedRecruit || DefaultCheckWhetherCardIdIsNegated(CardId.Sue),
                Rock = usedRock || DefaultCheckWhetherCardIdIsNegated(CardId.Rock),
                Start = usedStart || DefaultCheckWhetherCardIdIsNegated(CardId.Start),
                Jiao = usedJiao,
                JiaoSearch = usedJiaoSearch || DefaultCheckWhetherCardIdIsNegated(CardId.Jiao),
                Borger = usedBorger,
                Stake = usedStake,
                Pantera = usedPantera,
                CanLink = Bot.HasInExtra(CardId.Rock) && !Field(CardId.Rock)
                    && Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard>(), CardType.Link) != 0,
                ToGrave = !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone),
                CanSearch = DefaultCheckWhetherBotCanSearch(),
                CanDraw = !usedBorgerReveal && DefaultCheckWhetherBotCanDraw(),
                CanBurn = !usedBorgerReveal && CanInflictEffectDamage(),
                Maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos),
                ActiveStart = Field(CardId.Start),
                Snow = Bot.HasInSpellZone(CardId.Snow),
                PrepareSnow = CanPrepareSnow(),
                GraveLocked = ValleyActive(),
                Free = Bot.MonsterZone.Take(5).Count(c => c == null),
                Spells = Bot.SpellZone.Take(5).Count(c => c == null),
                Summons = summons,
                Borrowed = bodies.Contains(borrowed) ? borrowed.Id : 0,
                Battle = Duel.MainPhase.CanBattlePhase && !excitonResolved,
                Power = bodies.Where(c => c.IsAttack() && !c.Attacked).Sum(c => Math.Max(0, c.Attack)),
                OpposingPower = Enemy.GetFaceupMonsters().Select(c => c.GetDefensePower()).DefaultIfEmpty().Max(),
                Enemies = Enemy.GetMonsterCount(),
                EnemyLP = Enemy.LifePoints,
                Backrow = Enemy.GetSpellCount()
            };
            foreach (int id in MainList.Distinct())
                state.Deck.AddRange(Enumerable.Repeat(id, Math.Max(0, Bot.GetCardCountInDeck(id))));
            return state;
        }

        // Resolve only the immediate summon and its eligible trigger. Reveals keep
        // their attribute in hand. A subsequent tag, retrieval or draw is a new edge.
        private static void Arrive(Position p, int id, bool special, bool fromDeck)
        {
            p.Summon(id, special, fromDeck);
            if (id == CardId.Razen && !p.Razen && p.CanSearch)
            {
                p.Razen = true;
                int partner = SnowPartner(p.Reveals(CardAttribute.Dark) > 0, p.Reveals(CardAttribute.Earth) > 0,
                    p.Grave);
                if (p.PrepareSnow && p.CanLink && p.ToGrave && !p.Rock && p.Reveals(CardAttribute.Fire) == 0
                    && p.Deck.Contains(partner))
                    p.Add(partner);
                else if (p.Maxx && !p.Battle)
                    p.Add(p.Hand.Contains(CardId.Sue) || p.Hand.Contains(CardId.Jiao)
                        ? CardId.Borger : CardId.Sue, CardId.Borger, CardId.Mad);
                else if ((p.Hand.Contains(CardId.Stake) && !p.Stake && !p.Mad && p.Deck.Contains(CardId.Mad)
                        || p.ActiveStart && !p.Start) && p.Reveals(CardAttribute.Dark) == 0
                    && p.Reveals(CardAttribute.Fire) == 0)
                    p.Add(CardId.Borger, CardId.Sue, CardId.Mad);
                else if (p.ActiveStart && p.Field.Contains(CardId.Rock) && !p.Hand.Contains(CardId.Borger))
                    p.Add(CardId.Borger, CardId.Jiao, CardId.Caesar);
                else if (p.Reveals(CardAttribute.Fire) > 0 && (!p.Hand.Contains(CardId.Jiao) || p.Reveals(CardAttribute.Fire) == 1)
                    && !p.Field.Contains(CardId.Jiao))
                    p.Add(CardId.Jiao, CardId.Sue, CardId.Borger);
                else if (!p.Hand.Contains(CardId.Sue) && !p.Field.Contains(CardId.Sue))
                    p.Add(CardId.Sue, CardId.Borger, CardId.Mad);
                else
                    p.Add(CardId.Borger, CardId.Mad, CardId.Caesar);
            }
            if (id == CardId.Mad && !p.Mad && p.CanSearch)
            {
                p.Mad = true;
                p.Add(!p.ActiveStart && !p.Hand.Contains(CardId.Start) ? CardId.Start
                    : p.Snow || p.Hand.Contains(CardId.Snow) ? CardId.Continue : CardId.Snow,
                    CardId.Snow, CardId.Continue);
            }
        }

        private static IEnumerable<Step> Open(Position p, Offer offer)
        {
            int id = offer.Id;
            if (p.Free <= 0 || !p.Hand.Contains(id)) yield break;
            if (offer.Kind == ExecutorType.Activate && p.Maxx && !p.Battle
                && p.Field.Any(c => c == CardId.Mad || c == CardId.Rock || c == CardId.Razen)) yield break;
            if (offer.Kind == ExecutorType.Summon)
            {
                if (p.Normal || p.Field.Contains(id)) yield break;
                var normal = p.Copy();
                normal.Normal = true;
                normal.Hand.Remove(id);
                Arrive(normal, id, false, false);
                yield return new Step { Offer = offer, After = normal };
            }
            else if (id == CardId.Stake && !p.Stake && p.Spells > 0)
            {
                foreach (int reveal in p.Hand.Distinct())
                {
                    if (p.Attribute(reveal) == 0) continue;
                    foreach (int target in Fighters)
                    {
                        if (target == reveal || (p.Attribute(target) & p.Attribute(reveal)) == 0
                            || p.Field.Contains(target) || !p.Deck.Contains(target)) continue;
                        var stake = p.Copy();
                        stake.Hand.Remove(id);
                        stake.Grave.Add(id);
                        stake.Stake = true;
                        stake.Deck.Remove(target);
                        stake.Borrowed = target;
                        Arrive(stake, target, true, true);
                        yield return new Step { Offer = offer, Reveal = reveal, Target = target, After = stake };
                    }
                }
            }
            else if (id == CardId.Pantera && !p.Pantera && p.Free == 5)
            {
                var pantera = p.Copy();
                pantera.Hand.Remove(id);
                pantera.Pantera = true;
                Arrive(pantera, id, true, false);
                yield return new Step { Offer = offer, After = pantera };
            }
            else if (id == CardId.Sue && !p.Sue && !p.Field.Contains(id))
            {
                int reveal = p.Hand.FirstOrDefault(c => c != id && Fighters.Contains(c));
                if (reveal == 0 && p.Hand.Count(c => c == id) < 2) yield break;
                var sue = p.Copy();
                sue.Hand.Remove(id);
                sue.Sue = true;
                Arrive(sue, id, true, false);
                yield return new Step { Offer = offer, Reveal = reveal == 0 ? id : reveal, After = sue };
            }
        }

        private static IEnumerable<Position> Extend(Position p)
        {
            if (!p.ActiveStart && p.Hand.Contains(CardId.Start))
            {
                var start = p.Copy();
                start.Hand.Remove(CardId.Start);
                start.ActiveStart = true;
                yield return start;
            }
            if (p.ActiveStart && !p.Start && p.CanSearch)
            {
                foreach (int target in p.Field.Where(Fighters.Contains).Distinct())
                {
                    var search = p.Copy();
                    search.Start = true;
                    int[] order = !p.Field.Contains(CardId.Razen) && !p.Hand.Contains(CardId.Razen) && !p.Razen
                        && (p.Field.Contains(CardId.Mad) && p.Reveals(CardAttribute.Fire) == 0
                            || !p.Normal && (target == CardId.Pantera || target == CardId.Sue))
                        ? new[] { CardId.Razen, CardId.Sue, CardId.Jiao }
                        : new[] { p.Hand.Contains(CardId.Sue) || p.Field.Contains(CardId.Sue)
                            ? CardId.Caesar : CardId.Sue, CardId.Borger, CardId.Razen, CardId.Jiao };
                    if (search.Add(order.Where(c => p.Attribute(c) != p.Attribute(target)).ToArray()) != 0)
                        yield return search;
                }
            }
            foreach (int id in p.Hand.Distinct())
            {
                if (id == CardId.Sue || id == CardId.Pantera || id == CardId.Stake)
                {
                    foreach (Step step in Open(p, new Offer { Id = id, Kind = ExecutorType.Activate }))
                        yield return step.After;
                }
                if (!Starters.Contains(id)) continue;
                foreach (Step step in Open(p, new Offer { Id = id, Kind = ExecutorType.Summon }))
                    yield return step.After;
            }
            if (p.CanLink)
            {
                foreach (int material in p.Field.Where(Fighters.Contains).Distinct())
                {
                    var link = p.Copy();
                    link.CanLink = false;
                    link.Leave(material);
                    if (link.ToGrave) link.Grave.Add(material);
                    link.Summon(CardId.Rock, true, false);
                    yield return link;
                }
            }
            if (p.Field.Contains(CardId.Rock) && !p.Rock)
            {
                if (!p.GraveLocked)
                {
                    foreach (int id in p.Grave.Where(Fighters.Contains).Distinct())
                    {
                        var recover = p.Copy();
                        recover.Rock = true;
                        recover.Grave.Remove(id);
                        recover.Hand.Add(id);
                        yield return recover;
                    }
                }
                if (p.Free > 0)
                {
                    foreach (int id in p.Hand.Where(Fighters.Contains).Distinct())
                    {
                        var play = p.Copy();
                        play.Hand.Remove(id);
                        play.Rock = true;
                        Arrive(play, id, true, false);
                        yield return play;
                    }
                }
            }
            bool fire = p.Reveals(CardAttribute.Fire) > 0;
            bool dark = p.Reveals(CardAttribute.Dark) > 0;
            if (p.Free > 0 && fire && dark && !p.Recruit && p.Field.Contains(CardId.Sue))
            {
                foreach (int id in new[] { CardId.Mad, CardId.Razen, CardId.Borger, CardId.Caesar })
                {
                    if (p.Field.Contains(id) || !p.Deck.Contains(id)) continue;
                    var recruit = p.Copy();
                    recruit.Recruit = true;
                    recruit.Deck.Remove(id);
                    Arrive(recruit, id, true, true);
                    yield return recruit;
                }
            }
            if ((!p.Maxx || p.Battle) && !p.Jiao && p.Free > 0 && p.Hand.Contains(CardId.Jiao)
                && (p.Field.Contains(CardId.Razen) && fire || p.Field.Contains(CardId.Mad) && dark && p.Enemies > 0))
            {
                var jiao = p.Copy();
                jiao.Jiao = true;
                jiao.Hand.Remove(CardId.Jiao);
                Arrive(jiao, CardId.Jiao, true, false);
                yield return jiao;
            }
            if (!p.JiaoSearch && p.Field.Contains(CardId.Jiao) && p.CanSearch && p.Reveals(CardAttribute.Fire) >= 2)
            {
                var add = p.Copy();
                add.JiaoSearch = true;
                int search = !p.ActiveStart && !p.Hand.Contains(CardId.Start)
                    ? (!p.Normal && !p.Mad && !p.Hand.Contains(CardId.Mad) ? CardId.Mad : CardId.Start)
                    : CardId.Borger;
                if (add.Add(search, CardId.Sue, CardId.Caesar, CardId.Snow) != 0) yield return add;
            }
            if (!p.Borger && p.Hand.Contains(CardId.Borger) && !p.Field.Contains(CardId.Borger))
            {
                foreach (int id in p.Field.Where(Fighters.Contains).Distinct())
                {
                    var tag = p.Copy();
                    tag.Borger = true;
                    tag.Hand.Remove(CardId.Borger);
                    tag.Leave(id);
                    tag.Hand.Add(id);
                    Arrive(tag, CardId.Borger, true, false);
                    if (p.CanBurn && tag.Reveals(CardAttribute.Earth) > 0 && tag.Reveals(CardAttribute.Fire) > 0
                        && (p.EnemyLP <= 1500 || !p.CanDraw || tag.Reveals(CardAttribute.Dark) == 0
                            || p.Battle && p.Enemies == 0 && p.Backrow == 0
                                && BurnThenAttack(p.EnemyLP, BasePower(CardId.Borger))))
                        tag.Burn += 1500;
                    else if (p.CanDraw && tag.Reveals(CardAttribute.Dark) > 0 && p.Deck.Count > 0)
                        tag.DrawChances++;
                    yield return tag;
                }
            }
        }

        private static int Evaluate(Position p)
        {
            bool fire = p.Reveals(CardAttribute.Fire) > 0;
            bool dark = p.Reveals(CardAttribute.Dark) > 0;
            bool earth = p.Reveals(CardAttribute.Earth) > 0;
            int colors = (fire ? 1 : 0) + (dark ? 1 : 0) + (earth ? 1 : 0);
            int bodies = p.Field.Count(Fighters.Contains) - (p.Borrowed == 0 ? 0 : 1);
            bool set = p.Spells > 0 && (p.Hand.Contains(CardId.Snow)
                || p.ActiveStart && bodies >= 2 && p.Deck.Contains(CardId.Snow));
            int score = 9 * bodies + 3 * p.Hand.Count + 5 * colors + (p.ActiveStart ? 10 : 0)
                + (p.Field.Contains(CardId.Rock) ? 13 : 0) + (p.Normal ? 0 : 5)
                + (set || p.Snow ? 6 + colors * 6 : 0) + p.DrawChances * 4 + p.Burn / 300;
            if (p.Field.Contains(CardId.Sue) && dark && (earth || fire)) score += 12;
            if (p.Field.Contains(CardId.Razen) && fire && dark && p.Enemies > 0) score += 8;
            if (p.Field.Contains(CardId.Mad) && earth && dark && p.Enemies > 0) score += 7;
            if (p.Field.Contains(CardId.Pantera) && earth && fire && p.Backrow > 0) score += 10;
            if (p.Hand.Contains(CardId.Borger) || p.Hand.Contains(CardId.Caesar)) score += 5;
            if (p.Hand.Contains(CardId.Sue) && dark && fire) score += 7;
            score -= p.Exposure * 19;
            if (p.Summons >= 5 && bodies >= 2) score -= 7;
            int clear = p.Battle && p.Enemies == 0 ? Math.Max(0, p.Power) : 0;
            if (p.Battle) score += Math.Max(0, p.Power - p.OpposingPower) / 550;
            if (p.Burn + clear >= p.EnemyLP) score += 300;
            return score;
        }

        private static int Preference(Position p, Step step)
        {
            int id = step.Offer.Id;
            if (id == CardId.Stake)
            {
                if (step.Target == CardId.Razen && !p.Razen) return 17;
                if (step.Target == CardId.Mad && !p.Mad) return 13;
                if (step.Target == CardId.Sue && p.Reveals(CardAttribute.Fire) > 0
                    && p.Reveals(CardAttribute.Dark) > 0) return 8;
                if (step.Target == CardId.Sue && !p.Hand.Any(Fighters.Contains)) return 4;
                return -5;
            }
            if (id == CardId.Mad)
                return p.Reveals(CardAttribute.Fire) > (p.Hand.Contains(CardId.Razen) ? 1 : 0)
                    && !p.ActiveStart && !p.Mad ? 14 : 1;
            if (id == CardId.Razen && !p.Razen && !p.Stake && !p.Mad && p.Hand.Contains(CardId.Stake)
                && p.CanSearch && p.Reveals(CardAttribute.Dark) == 0 && p.Reveals(CardAttribute.Fire) == 1
                && p.Deck.Contains(CardId.Borger) && p.Deck.Contains(CardId.Mad)) return 18;
            if (id == CardId.Razen) return !p.Razen ? 7 : 0;
            if (id == CardId.Sue && !p.Maxx && p.Reveals(CardAttribute.Fire) > 0
                && p.Reveals(CardAttribute.Dark) > 0 && p.Deck.Contains(CardId.Mad)) return 12;
            if (id == CardId.Sue && p.Maxx) return -4;
            if (id == CardId.Pantera && step.Offer.Kind == ExecutorType.Activate) return 2;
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
                if (card.Controller != 0 || card.Location != CardLocation.Hand
                    || !card.IsCode(CardId.Stake, CardId.Sue, CardId.Pantera)
                    || desc != 0 && desc != -1 && desc != Util.GetStringId(card.Id, 0)
                    || DefaultCheckWhetherCardIsNegated(card) || card.IsSpell() && DefaultCheckWhetherSpellActivateWillBeNegated(card))
                    continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Activate, Id = card.Id,
                    Description = desc, Index = i, Location = card.Location });
            }
            for (int i = 0; i < menu.SummonableCards.Count; i++)
            {
                ClientCard card = menu.SummonableCards[i];
                if (card.Controller != 0 || card.Location != CardLocation.Hand || !Starters.Contains(card.Id)
                    || card.Level > 4 || !card.IsMonster()) continue;
                observedOffers.Add(new Offer { Kind = ExecutorType.Summon, Id = card.Id,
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
            if (Duel.Player == 0 && MaxxActive && Card.Location == CardLocation.Hand
                && Type == ExecutorType.Activate && !LiveBattle()
                && (Field(CardId.Mad) || Field(CardId.Rock) || Field(CardId.Razen))) return false;
            if (Duel.Player != 0 || menu == null || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn
                || CurrentTiming != -1 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return fallback;
            if (!ReferenceEquals(prepared, menu))
            {
                Reconcile();
                prepared = menu;
                choice = Decide(menu);
            }
            if (choice == null) return fallback;
            Step step = choice.First;
            if (step == null) return false;
            Offer offer = step.Offer;
            if (offer.Id != Card.Id || offer.Kind != Type || offer.Location != Card.Location
                || offer.Description != ActivateDescription) return false;
            IList<ClientCard> cards = Type == ExecutorType.Summon ? menu.SummonableCards : menu.ActivableCards;
            if (offer.Index >= cards.Count || !ReferenceEquals(cards[offer.Index], Card)) return false;
            revealStake = offer.Id == CardId.Stake;
            expected = step;
            return true;
        }

        private void Reconcile()
        {
            if (expected == null) return;
            Position after = expected.After;
            if (!after.Hand.OrderBy(id => id).SequenceEqual(Bot.Hand.Select(card => card.Id).OrderBy(id => id))
                || !after.Field.OrderBy(id => id).SequenceEqual(Bot.GetFaceupMonsters().Select(card => card.CurrentCode).OrderBy(id => id)))
                Logger.DebugWriteLine("VanquishSoul observed a different outcome for " + expected.Offer.Id + ". Replanning.");
            expected = null;
        }

        private void RetireMenu()
        {
            prepared = null;
            choice = null;
            observedOffers = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            RetireMenu();
            expected = null;
            borrowed = null;
            jetDiscard = null;
            snowReveals.Clear();
            revealingSnow = revealStake = detachingRocks = false;
            normalSpent = usedRazen = usedMad = usedStart = usedStake = usedSue = usedRecruit = false;
            usedRock = usedPantera = usedJiao = usedJiaoSearch = usedBorger = usedBorgerReveal = false;
            excitonResolved = false;
            summons = 0;
            if (Duel.Turn == 1) CheckList();
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            Reconcile();
            RetireMenu();
            snowReveals.Clear();
            revealingSnow = revealStake = detachingRocks = false;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
            {
                normalSpent = true;
                summons++;
            }
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            if (Duel.LastSummonPlayer != 0) return;
            summons += Duel.LastSummonedCards.Count;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Stake))
                borrowed = Duel.LastSummonedCards.FirstOrDefault();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            // Both Jet Synchron effects have no description. Only the revival
            // discards at activation. The discarded card's identity is irrelevant.
            if (previousControler != 1 || currentControler != 1 || previousLocation != (int)CardLocation.Hand
                || currentLocation != (int)CardLocation.Grave || Duel.SolvingChainIndex != 0) return;
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.JetSynchron)
                && link.ActivateLocation == CardLocation.Grave)
                jetDiscard = link;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            jetDiscard = null;
            RetireMenu();
            revealStake = false;
            revealingSnow = player == 0 && card != null && card.Id == CardId.Snow;
            detachingRocks = player == 0 && card != null && card.Id == CardId.Rocks;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0) return;
            if (link.IsActivateCode(CardId.Snow)) revealingSnow = false;
            if (link.IsActivateCode(CardId.Rocks)) detachingRocks = false;
            bool first = link.ActivateDescription == Util.GetStringId(link.ActivateId, 0);
            bool hand = link.ActivateLocation == CardLocation.Hand;
            // "Use" counts include interruptions. No predicted additions or bodies
            // are committed. The next menu must independently offer them.
            if (link.IsActivateCode(CardId.Razen) && first) usedRazen = true;
            if (link.IsActivateCode(CardId.Mad) && first) usedMad = true;
            if (link.IsActivateCode(CardId.Start) && first) usedStart = true;
            if (link.IsActivateCode(CardId.Rock)) usedRock = true;
            if (link.IsActivateCode(CardId.Jiao))
            {
                if (hand) usedJiao = true;
                else usedJiaoSearch = true;
            }
            if (link.IsActivateCode(CardId.Sue))
            {
                if (hand) usedSue = true;
                else usedRecruit = true;
            }
            if (link.IsActivateCode(CardId.Borger) && hand) usedBorger = true;
            if (link.IsActivateCode(CardId.Borger) && link.ActivateLocation == CardLocation.MonsterZone)
                usedBorgerReveal = true;
            if (link.IsActivateCode(CardId.Pantera) && hand) usedPantera = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (expected != null && expected.Offer.Id == link.ActivateId) expected = null;
                return;
            }
            if (link.IsActivateCode(CardId.Stake)) usedStake = true;
            // Exciton applies its damage restriction even if destruction fails.
            if (link.IsActivateCode(CardId.Exciton)) excitonResolved = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            jetDiscard = null;
            RetireMenu();
            snowReveals.Clear();
            revealingSnow = revealStake = detachingRocks = false;
        }

        public VanquishSoulExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error => disconnected.Cancel();
            AddExecutor(ExecutorType.GoToBattlePhase, () => !excitonResolved && Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.Id != CardId.Rock)
                    .Sum(c => Math.Max(0, c.GetAttackPower())) >= Enemy.LifePoints);
            // A live tag must precede Sue and the other free-chain effects.
            // Otherwise a targeted summon trigger can be negated before we save it.
            AddExecutor(ExecutorType.Activate, CardId.Caesar, () => Card.Location == CardLocation.Hand && Respond() && TagOut(true));
            AddExecutor(ExecutorType.Activate, CardId.Borger, () => Card.Location == CardLocation.Hand && Respond() && TagOut(false));
            AddExecutor(ExecutorType.Activate, CardId.Crow, BanishGraveThreat);
            AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, BanishGraveThreat);
            AddExecutor(ExecutorType.Activate, CardId.Razen, RazenEffect);
            AddExecutor(ExecutorType.Activate, CardId.Mad, MadStopAttack);
            AddExecutor(ExecutorType.Activate, CardId.Mad, MadEffect);
            AddExecutor(ExecutorType.Activate, CardId.Jiao, JiaoStopAttack);
            AddExecutor(ExecutorType.Activate, CardId.Jiao, JiaoEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sue, SueEffect);
            AddExecutor(ExecutorType.Activate, CardId.Caesar, CaesarEffect);
            // Borger shares one use between two effects. Prefer an offered finish
            // over a draw, then a draw over ordinary damage, in either menu order.
            AddExecutor(ExecutorType.Activate, CardId.Borger, BorgerFinish);
            AddExecutor(ExecutorType.Activate, CardId.Borger, BorgerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Borger, BorgerBurn);
            AddExecutor(ExecutorType.Activate, CardId.Rock, RockEffect);
            AddExecutor(ExecutorType.Activate, CardId.Snow, SnowEffect);
            AddExecutor(ExecutorType.Activate, CardId.Start, StartEffect);
            AddExecutor(ExecutorType.Activate, CardId.Stake, StakeEffect);
            AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, UnlockContinue);
            AddExecutor(ExecutorType.Activate, CardId.Continue, ContinueEffect);
            AddExecutor(ExecutorType.Activate, CardId.Pantera, PanteraBattleProtection);
            AddExecutor(ExecutorType.Activate, CardId.Pantera, PanteraEffect);
            AddExecutor(ExecutorType.Summon, CardId.Razen, () => Planned(!Field(CardId.Razen)));
            AddExecutor(ExecutorType.Summon, CardId.Mad, () => Planned(!Field(CardId.Mad)));
            AddExecutor(ExecutorType.Summon, CardId.Pantera, () => Planned(!Field(CardId.Pantera)));
            AddExecutor(ExecutorType.SpSummon, CardId.Rock, LinkStarter);
            AddExecutor(ExecutorType.Activate, CardId.Rocks, RocksEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Rocks, SummonRocks);
            AddExecutor(ExecutorType.Activate, CardId.Castel, DefaultCastelTheSkyblasterMusketeerEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Castel, () => DefaultCastelTheSkyblasterMusketeerSummon() && Pair(4, CardId.Mad, CardId.Pantera));
            AddExecutor(ExecutorType.SpSummon, CardId.Exciton, () => DefaultEvilswarmExcitonKnightSummon() && Pair(4));
            AddExecutor(ExecutorType.Activate, CardId.Exciton, DefaultEvilswarmExcitonKnightEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Utopia, () => DefaultNumberS39UtopiaTheLightningSummon() && Pair(4));
            AddExecutor(ExecutorType.SpSummon, CardId.Lightning);
            AddExecutor(ExecutorType.Activate, CardId.Lightning, DefaultNumberS39UtopiaTheLightningEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Dweller, () => Util.IsTurn1OrMain2() && !Field(CardId.Dweller) && Pair(4, CardId.Mad, CardId.Pantera));
            AddExecutor(ExecutorType.Activate, CardId.Dweller, () => Duel.Player == 1 && Duel.LastChainPlayer != 0);
            FinishRoutes();
            // Last resort after all engine plays and back row sets. A second
            // once-per-turn Ash also has more DEF than Crow.
            AddExecutor(ExecutorType.MonsterSet, CardId.AshBlossomJoyousSpring, SetSpareDefender);
            AddExecutor(ExecutorType.MonsterSet, CardId.Crow, SetSpareDefender);
        }

        private bool SetSpareDefender()
        {
            if (Duel.Player != 0 || Duel.MainPhase == null || Bot.GetMonsterCount() != 0
                || Duel.MainPhase.SummonableCards.Any(c => Starters.Contains(c.Id))
                || !Bot.Hand.Contains(Card)) return false;
            if (!Bot.Hand.Any(c => c != Card && c.Id == Card.Id))
            {
                // A set Called by the Grave can cover an opposing revival.
                // Keep Crow for DARK reveals when our engine can still use it.
                if (Card.Id != CardId.Crow || Bot.HasInHandOrInSpellZone(CardId.Snow)
                    || Hand(CardId.Stake) || Bot.Hand.Any(c => Fighters.Contains(c.Id))
                    || Bot.HasInHandOrInSpellZone(CardId.Continue) && Bot.Graveyard.Any(c => Fighters.Contains(c.Id)))
                    return false;
                return Bot.SpellZone.Take(5).Any(c => c != null && c.Id == CardId.CalledByTheGrave
                    && c.IsFacedown() && CalledByEnabled(c));
            }
            // After setting Ash and summoning Jiaolong, two other FIRE
            // monsters must still be in hand for Jiaolong's search.
            return Card.Id != CardId.AshBlossomJoyousSpring || !Hand(CardId.Jiao)
                || RevealCount(CardAttribute.Fire) >= 4;
        }

        private bool LiveBattle()
        {
            return Duel.Phase == DuelPhase.Main1 && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase;
        }

        private int RevealCount(CardAttribute attribute)
        {
            return Bot.Hand.Count(c => c.HasAttribute(attribute));
        }

        private bool Offset(int offset)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, offset);
        }

        private bool NeedsGraveSource(ChainInfo link)
        {
            if (link.IsActivateCode(CardId.JetSynchron)) return link == jetDiscard;
            // Steam's token and Byblisp's search do not need the source. Their
            // revivals and Tearlaments fusions using that card as material do.
            if (link.IsActivateCode(CardId.Steam, CardId.Byblisp, CardId.Havnis, CardId.Merrli, CardId.Scheiren))
                return link.ActivateDescription == Util.GetStringId(link.ActivateId, 1);

            // These have only one GY activation and it requires the same card
            // to return. Keep Crow against unrelated searches, mills and tokens.
            return link.IsActivateCode(CardId.Plaguespreader, _CardId.TreebornFrog, CardId.Linkuriboh,
                CardId.Almiraj, CardId.Linguriboh, CardId.LinkDecoder, CardId.BoneArchfiend, CardId.Cooclock,
                CardId.StovieTorbie, CardId.Arias, CardId.Iblee, CardId.StardustDragon, CardId.Scythe,
                CardId.FairyTailSnow, CardId.Reinoheart, CardId.KaleidoHeart, CardId.Rulkallos,
                CardId.Engraver, CardId.Lurrie, CardId.Lotus, CardId.Zephyros, CardId.Darkwurm,
                CardId.Deskbot001, CardId.Destrudo, CardId.Lamia, CardId.RaidersWing,
                CardId.GlowUpBulb, CardId.Chandraglier);
        }

        private bool SpellEnabled(ClientCard spell)
        {
            return !DefaultCheckWhetherCardIsNegated(spell) && !DefaultCheckWhetherSpellActivateWillBeNegated(spell)
                && !Enemy.HasInSpellZone(_CardId.ImperialOrder, true, true)
                && !Bot.HasInSpellZone(_CardId.ImperialOrder, true, true)
                && !Enemy.HasInMonstersZone(new[] { (int)Enums.Floodgate.SpellCanceller, _CardId.SwordsmanLV7 },
                    notDisabled: true, faceUp: true);
        }

        private bool CalledByEnabled(ClientCard spell)
        {
            return SpellEnabled(spell) && !ValleyActive()
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool NegateGraveSource(ChainInfo link, bool fromGrave)
        {
            // Called by the Grave can negate the monster by original name
            // even when moving the source alone would not stop the effect.
            if (link.RelatedCard.OriginalCodeRule != link.ActivateOriginalCodeRule
                || DefaultCheckWhetherCardIdIsNegated(link.ActivateId)) return false;
            if (fromGrave)
            {
                if (link.IsActivateCode(CardId.StoneAncients))
                    return link.ActivateDescription == Util.GetStringId(link.ActivateId, 1);
                return link.IsActivateCode(CardId.StoneLegend, CardId.Sangan)
                    && link.ActivateDescription == Util.GetStringId(link.ActivateId, 0);
            }

            // A discarded Crow is worth negating when it would remove our
            // Continue target or a fighter Rock is about to recover.
            if (!link.IsActivateCode(CardId.Crow) || !(Duel.LastChainLocation == CardLocation.Hand
                || Duel.LastChainLocation == 0 && link.ActivateLocation == CardLocation.Hand)) return false;
            return link.Targets.Any(c => c.Controller == 0 && c.Location == CardLocation.Grave
                && Bot.Graveyard.Contains(c) && Duel.CurrentChainInfo.Any(own => own.ActivatePlayer == 0
                    && (own.IsActivateCode(CardId.Continue) && own.Targets.Contains(c) && ContinueDefender(c)
                        || own.IsActivateCode(CardId.Rock) && Fighters.Contains(c.Id)
                            && own.ActivateDescription == Util.GetStringId(CardId.Rock, 1))));
        }

        private bool BanishGraveThreat()
        {
            if (!Respond() || !Ready()) return false;
            bool called = Card.Id == CardId.CalledByTheGrave;
            if (called && !CalledByEnabled(Card)) return false;
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1 || link.RelatedCard != Duel.GetCurrentChainCard())
                return false;

            // LastChainTargets may still belong to an earlier link. A hand trap
            // discarded for cost also appears in the GY, but banishing it cannot
            // stop that hand effect. Keep Crow as a DARK reveal in either case.
            ClientCard target = link.Targets.FirstOrDefault(c => c.Controller == 1
                && c.Location == CardLocation.Grave && (!called || c.IsMonster()) && Enemy.Graveyard.Contains(c));
            bool fromGrave = link.ActivateLocation == CardLocation.Grave
                && (Duel.LastChainLocation == 0 || Duel.LastChainLocation == CardLocation.Grave);
            if (target == null && link.RelatedCard.Controller == 1 && link.RelatedCard.Location == CardLocation.Grave
                && link.RelatedCard.IsMonster() && Enemy.Graveyard.Contains(link.RelatedCard)
                && (fromGrave && NeedsGraveSource(link) || called && NegateGraveSource(link, fromGrave)))
                target = link.RelatedCard;
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        // Columns 1 and 3 include a shared Extra Monster Zone. The
        // opponent sees those zones in reverse order. Protect our own
        // occupant even when the opposite main zone is also occupied.
        private int RazenColumn(int column)
        {
            if (column < 0 || column >= 5) return -1;
            int extra = column == 1 ? 5 : column == 3 ? 6 : -1;
            if (extra >= 0 && Bot.MonsterZone[extra] != null) return -1;
            ClientCard main = Enemy.MonsterZone[4 - column];
            ClientCard shared = extra < 0 ? null : Enemy.MonsterZone[11 - extra];
            if (main == null && shared == null) return -1;
            return ColumnValue(main) + ColumnValue(shared);
        }

        private static int ColumnValue(ClientCard card)
        {
            return card == null || !card.IsFaceup() ? 0 : 1 + Math.Max(0, card.Attack);
        }

        private bool RazenEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || Offset(0)) return DefaultCheckWhetherBotCanSearch();
            // Either reveal triggers Jiaolong. Save the shared use for destruction
            // only when there is a safe monster in Razen's actual column.
            if (Offset(1)) return DefaultOnBecomeTarget() || Hand(CardId.Jiao) && !usedJiao
                && Duel.Player == 0 && !MaxxActive && !DefaultCheckWhetherCardIdIsNegated(CardId.Jiao)
                && Bot.MonsterZone.Take(5).Any(c => c == null)
                && (RevealCount(CardAttribute.Dark) == 0 || RazenColumn(Card.Sequence) < 0);
            return Offset(2) && RazenColumn(Card.Sequence) >= 0;
        }

        private bool MadEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || Offset(0)) return DefaultCheckWhetherBotCanSearch();
            if (Offset(2)) return Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)
                && !Bot.GetFaceupMonsters().Any(own => !own.HasType(CardType.Link) && own.Defense < c.Defense));
            return Offset(1) && (Enemy.BattlingMonster != null || Hand(CardId.Jiao));
        }

        private ClientCard IncomingAttacker()
        {
            ClientCard attacker = Enemy.BattlingMonster;
            return Duel.Player == 1 && Bot.UnderAttack && attacker != null && Enemy.MonsterZone.Contains(attacker)
                && attacker.IsFaceup() && attacker.IsAttack() ? attacker : null;
        }

        private int AttackDamage(ClientCard attacker)
        {
            ClientCard defender = Bot.BattlingMonster;
            if (attacker == null || defender != null && !defender.IsAttack()) return 0;
            return attacker.Attack - (defender == null ? 0 : defender.Attack);
        }

        private bool MadStopAttack()
        {
            if (Card.Location != CardLocation.MonsterZone || !Offset(1) || !Ready()) return false;
            ClientCard attacker = IncomingAttacker();
            int damage = AttackDamage(attacker);
            if (attacker == null || damage < Bot.LifePoints || damage - 500 >= Bot.LifePoints) return false;
            // A different minimum-DEF monster could be returned, leaving this attack intact.
            return attacker.HasType(CardType.Link) || Bot.GetFaceupMonsters().Concat(Enemy.GetFaceupMonsters())
                .Any(c => !c.HasType(CardType.Link) && c.Defense < attacker.Defense);
        }

        private bool JiaoStopAttack()
        {
            if (Card.Location != CardLocation.MonsterZone || !Offset(1) || !Ready()) return false;
            ClientCard attacker = IncomingAttacker();
            return attacker != null && !attacker.HasType(CardType.Link) && AttackDamage(attacker) >= Bot.LifePoints;
        }

        private bool JiaoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
            {
                if (MaxxActive && Duel.Player == 0 && !LiveBattle()) return false;
                if (Duel.Player == 1 && Bot.HasInSpellZone(CardId.Snow) && RevealCount(CardAttribute.Fire) == 1)
                    return false;
                // Rock can recover Mad Love for the DARK reveal. Keep our only FIRE
                // until Sue can reveal both and summon Razen from the Deck.
                return !(Duel.Player == 0 && Field(CardId.Sue) && Field(CardId.Mad) &&
                    !Field(CardId.Rock) && Bot.HasInExtra(CardId.Rock) && Bot.HasInDeck(CardId.Razen) &&
                    RevealCount(CardAttribute.Fire) == 1);
            }
            if (Offset(2)) return DefaultCheckWhetherBotCanSearch();
            return Offset(1) && Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack()
                && !Enemy.BattlingMonster.HasType(CardType.Link);
        }

        private bool SueEffect()
        {
            if (!Ready()) return false;
            bool dark = RevealCount(CardAttribute.Dark) > 0;
            bool fire = RevealCount(CardAttribute.Fire) > 0;
            bool earth = RevealCount(CardAttribute.Earth) > 0;
            if (Card.Location == CardLocation.Hand)
            {
                if (Duel.Player == 1)
                    return dark && (earth && RevealCount(CardAttribute.Earth) > 1 || fire)
                        && (Enemy.GetMonsterCount() > 0 || Duel.Phase == DuelPhase.Main1 && Respond());
                // Without DARK neither quick effect is live. Let their chain
                // finish before exposing Sue to non-targeting removal.
                if (Respond() && !dark) return false;
                if (MaxxActive && (Field(CardId.Mad) || Field(CardId.Rock))) return false;
                return Planned(true);
            }
            if (Offset(1))
            {
                if (!Enemy.GetFaceupMonsters().Any()) return false;
                if (Duel.Player == 1 || !fire || !DefaultCheckWhetherBotCanSearch()) return true;
                return Enemy.GetFaceupMonsters().Min(c => c.Attack) >= 1800 || Respond();
            }
            if (!Offset(2) || MaxxActive && Duel.Player == 0 && !Duel.MainPhase.CanBattlePhase) return false;
            if (Duel.Player == 1 && (earth || Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby))
                return false;
            if (earth && Enemy.GetFaceupMonsters().Any() && Enemy.GetFaceupMonsters().Min(c => c.Attack) >= 1800)
                return false;
            return !Field(CardId.Mad) || !Field(CardId.Razen);
        }

        private bool TagTarget(ClientCard target)
        {
            return Fighters.Contains(target.Id)
                && !target.HasRace(Card.Id == CardId.Caesar ? CardRace.Dragon : CardRace.Machine);
        }

        // The incoming fighter leaves the hand. Only the returned fighter and
        // the other cards in hand can pay for the next reveal.
        private bool AfterTag(ClientCard target, CardAttribute attribute)
        {
            return target.HasAttribute(attribute) || Bot.Hand.Any(c => c != Card && c.HasAttribute(attribute));
        }

        private int TagPriority(ClientCard target, bool keepSnow)
        {
            bool fire = AfterTag(target, CardAttribute.Fire);
            bool dark = AfterTag(target, CardAttribute.Dark);
            bool earth = AfterTag(target, CardAttribute.Earth);
            bool burn = Card.Id == CardId.Borger && fire && earth && CanInflictEffectDamage();
            if (burn && Enemy.LifePoints <= 1500) return 4;
            if (Card.Id == CardId.Caesar && fire && dark && earth) return 3;
            if (keepSnow && !(fire && dark && earth))
            {
                int power = Bot.GetFaceupMonsters().Where(c => c != target && c.IsAttack() && !c.Attacked)
                    .Sum(c => Math.Max(0, c.GetAttackPower()));
                if (!LiveBattle() || excitonResolved || Enemy.GetMonsterCount() != 0
                    || power + BasePower(Card.Id) < Enemy.LifePoints) return -1;
            }
            if (Card.Id == CardId.Borger && dark && DefaultCheckWhetherBotCanDraw()) return 2;
            return burn ? 1 : 0;
        }

        private bool TagOut(bool requireEnemyBoard)
        {
            if (!Respond())
            {
                if (Duel.Player != 0 || !Field(CardId.Rock) || requireEnemyBoard && !EnemyBoard()
                    || MaxxActive && !LiveBattle()) return false;
                if (!usedRecruit && Field(CardId.Sue) && !Field(CardId.Mad)
                    && (RevealCount(CardAttribute.Fire) > 0 || !usedRock && Grave(CardId.Razen))
                    && RevealCount(CardAttribute.Dark) > 0 && Bot.HasInDeck(CardId.Mad)) return false;
                var monsters = Bot.GetFaceupMonsters();
                bool keepSnow = RevealCount(CardAttribute.Fire) > 0 && RevealCount(CardAttribute.Dark) > 0
                    && RevealCount(CardAttribute.Earth) > 0 && (Bot.HasInHandOrInSpellZone(CardId.Snow)
                        || Field(CardId.Start) && monsters.Count(c => Fighters.Contains(c.Id)) >= 2
                            && Bot.HasInDeck(CardId.Snow) && Bot.SpellZone.Take(5).Any(c => c == null));
                var choices = monsters.Where(c => TagTarget(c) && !WaitingForTarget(c)
                    && (Starters.Contains(c.Id) || c == borrowed || c.Id == CardId.Sue && usedRecruit
                        && Card.Id == CardId.Caesar && RevealCount(CardAttribute.Earth) == 1))
                    .Select(c => new { Target = c, Priority = TagPriority(c, keepSnow) })
                    .Where(x => x.Priority >= 0)
                    .OrderByDescending(x => x.Priority).ThenByDescending(x => x.Target == borrowed)
                    .ThenByDescending(x => x.Target.IsDisabled()).ThenByDescending(x => x.Target.Id == CardId.Razen)
                    .Select(x => x.Target).ToList();
                if (choices.Count == 0) return false;
                AI.SelectCard(choices);
                return true;
            }

            // Both tag-outs target at activation, before their own link is recorded.
            // Prefer the threatened copy only if the server offers it for this tag-out.
            var targets = Duel.CurrentChainInfo.LastOrDefault()?.Targets ?? Duel.LastChainTargets;
            var threatened = targets.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()).ToList();
            threatened.RemoveAll(c => !TagTarget(c));
            if (threatened.Count == 0) return false;
            AI.SelectCard(threatened);
            return true;
        }

        private bool WaitingForTarget(ClientCard monster)
        {
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && (link.IsActivateCode(CardId.Start) && link.Targets.Contains(monster)
                    || link.RelatedCard == monster && monster.IsCode(CardId.Razen, CardId.Pantera)
                    && link.ActivateDescription == Util.GetStringId(monster.Id, 2)));
        }

        private bool CaesarEffect()
        {
            if (Card.Location == CardLocation.Hand) return !Respond() && TagOut(requireEnemyBoard: true);
            return Ready() && (Offset(1) ? Respond() && DefaultOnBecomeTarget() : Offset(2) && EnemyBoard());
        }

        private bool BorgerEffect()
        {
            if (Card.Location == CardLocation.Hand) return !Respond() && TagOut(requireEnemyBoard: false);
            return Offset(1) && Ready() && DefaultCheckWhetherBotCanDraw();
        }

        private static bool BurnThenAttack(int life, int attack)
        {
            return attack > 0 && life > attack && life <= attack + 1500;
        }

        private bool ActiveEnemyBackrow()
        {
            return Enemy.SpellZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled());
        }

        private bool BorgerFinish()
        {
            // Recheck the field after Snow resolves. Any remaining blocker
            // or unavailable attack keeps the usual draw priority.
            return BorgerBurn() && (Enemy.LifePoints <= 1500 || Duel.Player == 0 && LiveBattle()
                && Duel.CurrentChain.Count == 0 && Enemy.GetMonsterCount() == 0 && !ActiveEnemyBackrow() && Card.IsFaceup()
                && Card.IsAttack() && !Card.Attacked && BurnThenAttack(Enemy.LifePoints, Card.Attack));
        }

        private bool BorgerBurn()
        {
            return Card.Location == CardLocation.MonsterZone && Offset(2) && Ready() && CanInflictEffectDamage();
        }

        private bool DamageReflected()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && (c.IsCode(CardId.GreedySarameya)
                || c.IsAttack() && c.IsCode(CardId.DracoEquiste, CardId.Lantron)));
        }

        private bool CanInflictEffectDamage()
        {
            return !excitonResolved && !DamageReflected()
                && !Bot.HasInMonstersZone(CardId.PrimeMaterial, notDisabled: true, faceUp: true)
                && !Enemy.HasInMonstersZone(new[] { CardId.DesWombat, CardId.PrimeMaterial, CardId.OracleKing,
                    CardId.BlackWingedDragon, CardId.LifeStreamDragon, CardId.ArmedDragonWhite, CardId.RebelKingLeonidas },
                    notDisabled: true, faceUp: true);
        }

        private bool ValleyActive()
        {
            return Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                || Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true);
        }

        private int RockRevealForSnow()
        {
            // On the next Main Phase the fresh Rock activation can put
            // the third attribute in hand. Recheck it again on resolution.
            if (Duel.Player != 1 || RevealCount(CardAttribute.Fire) == 0 || !SnowSet() || ValleyActive()
                || !CanInflictEffectDamage() || Enemy.GetMonsterCount() == 0) return 0;
            int missing = SnowPartner(RevealCount(CardAttribute.Dark) > 0, RevealCount(CardAttribute.Earth) > 0);
            return missing != 0 && Grave(missing) ? missing : 0;
        }

        private bool RockEffect()
        {
            if (!Ready()) return false;
            if (RockRevealForSnow() != 0) return Offset(1);
            if (Duel.Player == 1 && Offset(0))
            {
                if (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby) return false;
                if (Bot.HasInSpellZone(CardId.Snow) && RevealCount(CardAttribute.Fire) == 1
                    && Hand(CardId.Razen) && RevealCount(CardAttribute.Earth) > 0 && RevealCount(CardAttribute.Dark) > 0)
                    return false;
            }
            // The GY choice is offered before the Necrovalley filter runs.
            if (ValleyActive()) return Offset(0) && Bot.Hand.Any(c => Fighters.Contains(c.Id));
            if (Hand(CardId.Razen) && Grave(CardId.Mad) && !Field(CardId.Razen) && !Hand(CardId.Sue))
            {
                bool recruit = Field(CardId.Sue) && !usedRecruit && !usedRazen && Bot.HasInDeck(CardId.Razen)
                    && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Sue && !c.IsDisabled());
                return Offset(recruit ? 1 : 0);
            }
            if (Offset(1)) return Bot.Graveyard.Any(c => Fighters.Contains(c.Id));
            return Offset(0) && (!Grave(CardId.Razen) && !Grave(CardId.Mad) || Duel.Player == 1);
        }

        private bool LinkStarter()
        {
            if (Field(CardId.Rock)) return false;
            if (MaxxActive && Field(CardId.Mad) && !Field(CardId.Razen) && Field(CardId.Start)) return false;
            bool dark = RevealCount(CardAttribute.Dark) > 0;
            bool earth = RevealCount(CardAttribute.Earth) > 0;
            bool snowFire = RevealCount(CardAttribute.Fire) == 0
                && (dark && (earth || Grave(CardId.Caesar)) || earth && Grave(CardId.Borger)) && CanPrepareSnow()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone);
            bool needFire = snowFire || (Hand(CardId.Sue) || Field(CardId.Sue)) && RevealCount(CardAttribute.Fire) == 0
                && RevealCount(CardAttribute.Dark) > 0 && !usedRecruit;
            ClientCard starter = Bot.GetFaceupMonsters().Where(c => Starters.Contains(c.Id) || c == borrowed
                || c.Id == CardId.Sue && FuwalosActive && Field(CardId.Mad) && usedRecruit)
                .Where(c => Util.GetBotAvailZonesFromExtraDeck(new List<ClientCard> { c }, CardType.Link) != 0)
                .OrderByDescending(c => needFire && c.Id == CardId.Razen)
                .ThenByDescending(c => c == borrowed || c.Id == CardId.Sue)
                .ThenByDescending(c => c.Id == CardId.Razen).FirstOrDefault();
            if (starter == null) return false;
            if (!(snowFire && starter.Id == CardId.Razen) && !Hand(CardId.Sue)
                && !Field(CardId.Jiao) && !Hand(CardId.Borger) && !Util.IsTurn1OrMain2() && !starter.IsDisabled())
            {
                // With the normal summon spent, Rock can still put Start's Razen
                // into play. The existing battle check takes immediate lethal first.
                if (starter.Id != CardId.Mad || !normalSpent || !Field(CardId.Start)
                    || !Hand(CardId.Razen) || Field(CardId.Razen) || usedRazen || usedRock || usedBorger
                    || MaxxActive || FuwalosActive || !Searchable(CardId.Borger)
                    || DefaultCheckWhetherCardIdIsNegated(CardId.Rock)
                    || DefaultCheckWhetherCardIdIsNegated(CardId.Razen)
                    || DefaultCheckWhetherCardIdIsNegated(CardId.Borger)
                    || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                    || Bot.HasInSpellZone(_CardId.SkillDrain, true, true)) return false;
            }
            AI.SelectMaterials(starter);
            return true;
        }

        private bool StakeEffect()
        {
            if (!Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            bool starter = !Field(CardId.Razen) || !Field(CardId.Mad);
            if (Card.Location == CardLocation.SpellZone)
                return starter && !Card.IsFaceup() && Duel.Player == 0 && Duel.CurrentChain.Count == 0;
            return Planned(starter);
        }

        private bool SnowEnabled(ClientCard snow)
        {
            return !DefaultCheckWhetherCardIsNegated(snow) && !DefaultCheckWhetherSpellActivateWillBeNegated(snow)
                && !Enemy.HasInSpellZone(_CardId.RoyalDecreel, true, true)
                && !Bot.HasInSpellZone(_CardId.RoyalDecreel, true, true)
                && !Enemy.HasInMonstersZone(CardId.Jinzo, notDisabled: true, faceUp: true)
                && !Bot.HasInMonstersZone(CardId.Jinzo, notDisabled: true, faceUp: true);
        }

        private bool SnowSet()
        {
            return Bot.SpellZone.Take(5).Any(c => c != null && c.Id == CardId.Snow && c.IsFacedown() && SnowEnabled(c));
        }

        private static int SnowPartner(bool dark, bool earth, IEnumerable<int> grave = null)
        {
            // If Continue had to revive the defender and it fell again,
            // Rock can recover Razen now and that defender next turn.
            if (!dark && !earth && grave != null)
            {
                dark = grave.Contains(CardId.Borger);
                earth = grave.Contains(CardId.Caesar);
            }
            if (dark == earth) return 0;
            return dark ? CardId.Caesar : CardId.Borger;
        }

        private bool CanPrepareSnow()
        {
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && SnowSet() && !MaxxActive && !usedRock && !ValleyActive() && CanInflictEffectDamage()
                && (Enemy.GetMonsterCount() >= 2 || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2400))
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Rock)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                && !Bot.HasInSpellZone(_CardId.SkillDrain, true, true);
        }

        private bool MissingReveal(ClientCard card)
        {
            return card != null && Fighters.Contains(card.Id)
                && card.HasAttribute(CardAttribute.Dark | CardAttribute.Fire | CardAttribute.Earth)
                && RevealCount((CardAttribute)card.Attribute) == 0;
        }

        private bool UnlockContinue()
        {
            return Duel.Player == 0 && SpellEnabled(Card) && Bot.LifePoints > 500
                && Enemy.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                && !Bot.HasInSpellZone((int)Enums.Floodgate.Necrovalley, true, true)
                && Bot.Graveyard.Any(c => Fighters.Contains(c.Id))
                && Bot.SpellZone.Take(5).Any(c => c != null && c.Id == CardId.Continue
                    && c.IsFacedown() && SpellEnabled(c));
        }

        private bool RecoverForSnow()
        {
            if (Bot.GetMonsterCount() != 0 || !SnowSet()) return false;
            if (Duel.Player == 1) return Duel.Phase == DuelPhase.Main2 || Duel.Phase == DuelPhase.End;
            // A cleared Necrovalley can leave Continue live in our own Main
            // Phase. Count Razen only after the actual draw is observed.
            return !normalSpent && !usedRazen && Hand(CardId.Razen) && CanPrepareSnow() && !SummonLocked()
                && DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIdIsNegated(CardId.Razen)
                && Bot.HasInExtra(CardId.Rock)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone);
        }

        private bool SummonLocked()
        {
            return Enemy.HasInSpellZone(CardId.VanitysEmptiness, true, true)
                || Bot.HasInSpellZone(CardId.VanitysEmptiness, true, true)
                || Enemy.HasInMonstersZone(new[] { CardId.FossilDyna, CardId.Kristya, CardId.VanitysFiend,
                    CardId.VanitysRuler, CardId.Jowgen, CardId.LastWarrior }, notDisabled: true, faceUp: true);
        }

        private bool NeedsBlocker(int cost)
        {
            return Duel.Player == 1 && Duel.Phase <= DuelPhase.BattleStep && Bot.GetMonsterCount() == 0
                && Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack))
                    >= Bot.LifePoints - cost;
        }

        private static bool ContinueDefender(ClientCard card)
        {
            // A properly summoned Rocks can return in DEF, but cannot
            // supply a hand reveal through Rock of the Vanquisher.
            return (Fighters.Contains(card.Id) || card.Id == CardId.Rocks) && card.IsCanRevive();
        }

        private bool ContinueEffect()
        {
            if (Bot.LifePoints <= 500 || !SpellEnabled(Card) || Respond() || ValleyActive()) return false;
            // Under a summon lock the hand-only option can still be offered.
            // Do not pay into lethal damage if nothing can actually defend.
            if (NeedsBlocker(500) && (SummonLocked() || !Bot.Graveyard.Any(ContinueDefender))) return false;
            if (Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && link.IsActivateCode(CardId.Rock) && link.ActivateDescription == Util.GetStringId(CardId.Rock, 1)))
                return false;

            // Wait for a new attack before committing the only blocker. Once
            // battle ends, the missing attribute can fuel the next Snow Devil.
            if (Duel.Player == 1 && Bot.GetMonsterCount() == 0 && SnowSet()
                && (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.BattleStep)
                && IncomingAttacker() == null && Bot.Graveyard.Any(MissingReveal)) return false;
            if (RecoverForSnow())
            {
                int[] order = { CardId.Borger, CardId.Caesar, CardId.Mad, CardId.Razen,
                    CardId.Sue, CardId.Pantera, CardId.Jiao };
                var recover = Bot.Graveyard.Where(MissingReveal).OrderBy(c => Array.IndexOf(order, c.Id)).ToList();
                if (recover.Count > 0) AI.SelectCard(recover);
            }
            return true;
        }

        private bool StartEffect()
        {
            if (Card.Location == CardLocation.Hand) return !Field(CardId.Start);
            // The server can ask for a phase trigger with a generic YES/NO
            // description even though the recorded chain link has offset 1.
            if ((Offset(1) || Duel.Phase == DuelPhase.End) && Bot.HasInSpellZone(CardId.Snow)) return false;
            if (Offset(0) && !DefaultCheckWhetherBotCanSearch()) return false;
            if (Offset(0) && Field(CardId.Jiao) && Field(CardId.Mad))
                AI.SelectCard(CardId.Jiao); // A FIRE target leaves the DARK Borger eligible.
            else if (Offset(0) && Field(CardId.Mad) && Field(CardId.Sue))
                AI.SelectCard(CardId.Mad);
            return true;
        }

        private bool LethalDirectAttack()
        {
            ClientCard attacker = IncomingAttacker();
            return (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.BattleStep)
                && Bot.GetMonsterCount() == 0 && Bot.LifePoints > 0 && attacker != null && attacker.Attack >= Bot.LifePoints;
        }

        // Even a single reveal can put a defender in the way. Snow must
        // inflict the first 400 before the hand summon is offered.
        private bool SnowBlock()
        {
            return LethalDirectAttack() && Enemy.LifePoints > 400 && !SummonLocked()
                && Bot.Hand.Any(c => Fighters.Contains(c.Id));
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Snow)
                && link.ActivateLocation == CardLocation.SpellZone && !Duel.IsCurrentSolvingChainNegated()
                && LethalDirectAttack() && Fighters.Contains(cardId) && positions.Contains(CardPosition.FaceUpDefence))
            {
                // On a clear field Caesar can trade with a Normal Monster.
                // Keep DEF when a visible effect could change its ATK on entry.
                ClientCard attacker = IncomingAttacker();
                if (cardId == CardId.Caesar && positions.Contains(CardPosition.FaceUpAttack)
                    && attacker.HasType(CardType.Normal) && attacker.Attack == BasePower(cardId)
                    && !ActiveEnemyBackrow()
                    && !Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack > attacker.Attack
                        || c.HasType(CardType.Effect) && !c.IsDisabled()))
                    return CardPosition.FaceUpAttack;
                return CardPosition.FaceUpDefence;
            }
            return base.OnSelectPosition(cardId, positions);
        }

        private bool SnowEffect()
        {
            int types = Bot.Hand.Where(c => c.HasAttribute(CardAttribute.Fire | CardAttribute.Dark | CardAttribute.Earth))
                .Select(c => c.Attribute).Distinct().Count();
            if (types == 0 || !SnowEnabled(Card)) return false;

            // Both the summon and wipe need positive damage. Two reveals still
            // protect a threatened fighter even when the damage becomes zero.
            ChainInfo incoming = Duel.CurrentChainInfo.LastOrDefault();
            bool protect = types >= 2 && Respond() && incoming != null && !DamageReflected()
                && incoming.IsActivateCode(CardId.Raigeki, _CardId.DarkHole, _CardId.TorrentialTribute, CardId.Exciton)
                && Bot.GetFaceupMonsters().Any(c => (Fighters.Contains(c.Id) || c.Id == CardId.Rocks)
                    && DefaultOnBecomeTarget(c));
            bool finish = Enemy.LifePoints <= (types == 3 ? 1800 : types == 2 ? 1000 : 400);
            bool wipe = types == 3 && (Enemy.GetMonsterCount() >= 2
                || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2400) && !Field(CardId.Sue)
                || Enemy.GetMonsterCount() > 0 && (Duel.Player == 0 || Enemy.BattlingMonster != null));
            bool useDamage = CanInflictEffectDamage() && (finish || wipe
                || Respond() && types >= 2 && DefaultOnBecomeTarget() || types < 3 && SnowBlock());
            if (!protect && !useDamage) return false;
            snowReveals.Clear();
            revealingSnow = true;
            return true;
        }

        private bool SummonRocks()
        {
            if (Field(CardId.Rocks) || !EnemyBoard()) return false;
            var fighters = Bot.GetFaceupMonsters().Where(c => Fighters.Contains(c.CurrentCode)).ToList();
            var pairs = Util.GetXyzMaterials(fighters, 4, 2);
            var pair = pairs.Where(m => m.Any(c => c.HasAttribute(CardAttribute.Earth)))
                .OrderByDescending(m => m.Contains(borrowed)).ThenBy(m => m.Sum(c => c.Attack)).FirstOrDefault();
            if (pair != null)
            {
                AI.SelectMaterials(pair);
                return true;
            }
            if (Duel.Phase != DuelPhase.Main2 || pairs.Count > 0) return false;
            var earth = fighters.Where(c => c.HasAttribute(CardAttribute.Earth))
                .OrderByDescending(c => c == borrowed).ThenBy(c => c.Attack).FirstOrDefault();
            // The one-card procedure is offered only after a VS battle. Rock
            // alone supplies DARK and would trade recovery for a stat change.
            if (earth == null || earth.Id == CardId.Caesar && earth != borrowed) return false;
            AI.SelectMaterials(earth);
            return true;
        }

        private bool RocksEffect()
        {
            if (!Ready() || !EnemyBoard() || !Offset(1)) return false;
            detachingRocks = true;
            return true;
        }

        private bool PanteraBattleProtection()
        {
            if (Card.Location != CardLocation.MonsterZone || !Offset(1) || !Ready()
                || Bot.BattlingMonster != Card || !Bot.MonsterZone.Contains(Card)) return false;
            ClientCard opponent = Enemy.BattlingMonster;
            if (opponent == null || !Enemy.MonsterZone.Contains(opponent) || !opponent.IsFaceup()) return false;
            if (Bot.UnderAttack && (opponent.IsAttack() || opponent.IsMonsterAttackWhileInDefPos()))
            {
                int power = opponent.GetAttackPower();
                return Card.IsDefense() ? power > Card.Defense : power > 0 && power >= Card.Attack;
            }
            return Enemy.UnderAttack && Card.IsAttack() && opponent.IsAttack()
                && opponent.Attack > 0 && opponent.Attack >= Card.Attack;
        }

        private bool PanteraEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand) return Planned(true);
            if (Offset(2) && Card.Sequence >= 0 && Card.Sequence < 5)
                return Enemy.SpellZone[4 - Card.Sequence] != null && Bot.SpellZone[Card.Sequence] == null;
            // The EARTH reveal only protects from battle destruction.
            return Offset(1) && Hand(CardId.Jiao) && Duel.Player == 0 && !usedJiao && !MaxxActive
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Jiao) && Bot.MonsterZone.Take(5).Any(c => c == null);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            // Leave a clear column for Sue's subsequent FIRE + DARK recruit.
            // A lone available zone still belongs to the ordinary placement path.
            if (player == 0 && location == CardLocation.MonsterZone && cardId == CardId.Sue
                && Duel.Player == 1 && !usedRecruit && !usedRazen && !Field(CardId.Razen)
                && Bot.HasInDeck(CardId.Razen) && !DefaultCheckWhetherCardIdIsNegated(CardId.Razen)
                && RevealCount(CardAttribute.Fire) > 0 && RevealCount(CardAttribute.Dark) > 0)
            {
                var open = Enumerable.Range(0, 5).Where(i => Bot.MonsterZone[i] == null
                    && (available & 1 << i) != 0).ToList();
                if (open.Any(i => RazenColumn(i) >= 0))
                    foreach (int i in open)
                        if (RazenColumn(i) < 0) return 1 << i;
            }
            if (player == 0 && location == CardLocation.MonsterZone
                && (cardId == CardId.Razen || cardId == CardId.Pantera))
            {
                bool monster = cardId == CardId.Razen;
                int best = 0, priority = -1;
                for (int i = 0; i < 5; i++)
                {
                    if ((available & 1 << i) == 0 || !monster && Bot.SpellZone[i] != null) continue;
                    ClientCard spell = Enemy.SpellZone[4 - i];
                    int score = monster ? RazenColumn(i) : spell == null ? -1 : spell.IsFaceup() ? 1 : 0;
                    if (score <= priority) continue;
                    priority = score;
                    best = 1 << i;
                }
                if (best != 0) return best;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (!excitonResolved && defenders.Count == 0)
            {
                ClientCard finisher = attackers.FirstOrDefault(c => c.GetAttackPower() >= Enemy.LifePoints);
                if (finisher != null) return AI.Attack(finisher, null);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            if (attacker == null) return null;
            if (excitonResolved) return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
            foreach (var target in legalTargets.Where(c => c.Controller == 1 && c.IsFaceup() && c.IsAttack())
                .OrderBy(c => c.GetDefensePower()))
            {
                attacker.RealPower = attacker.GetAttackPower();
                target.RealPower = GetBattleTargetPower(target);
                if (OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= Enemy.LifePoints
                    && attacker.Attack - target.Attack >= Enemy.LifePoints)
                    return new List<ClientCard> { target };
            }
            return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Continue)
                && !Duel.IsCurrentSolvingChainNegated())
            {
                ClientCard target = link.Targets.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Grave);
                bool recoverColor = target != null && (Hand(CardId.Sue) || Field(CardId.Sue)) && !usedRecruit
                    && (target.HasAttribute(CardAttribute.Dark) && RevealCount(CardAttribute.Dark) == 0
                        && RevealCount(CardAttribute.Fire) > 0
                        || target.HasAttribute(CardAttribute.Fire) && RevealCount(CardAttribute.Fire) == 0
                        && RevealCount(CardAttribute.Dark) > 0);
                bool add = !NeedsBlocker(0) && (recoverColor || RecoverForSnow() && MissingReveal(target)
                    || Bot.MonsterZone.Take(5).All(c => c != null) || MaxxActive
                    || Duel.Player == 0 && Bot.GetMonsterCount() == 0 && !normalSpent && target != null
                        && target.Level <= 4 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2));
                int index = options.IndexOf(add ? 1190 : 1152);
                if (index >= 0) return index;
            }
            return base.OnSelectOption(options);
        }

        private bool revealingSnow;

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.RemoveXyz && detachingRocks && Duel.SolvingChainIndex == 0 && !AI.HaveSelectedCards())
            {
                detachingRocks = false;
                var detach = Prefer(cards, min, max, CardId.Mad, CardId.Razen, CardId.Pantera, CardId.Sue, CardId.Caesar);
                if (detach != null) return detach;
            }
            if (hint == HintMsg.Confirm && !AI.HaveSelectedCards())
            {
                if (revealingSnow && Duel.SolvingChainIndex == 0)
                {
                    var reveal = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand
                        && c.HasAttribute(CardAttribute.Fire | CardAttribute.Dark | CardAttribute.Earth)
                        && !snowReveals.Contains(c.Attribute)).GroupBy(c => c.Attribute)
                        .Select(g => g.First()).Take(Math.Min(max, 3 - snowReveals.Count)).ToList();
                    if (reveal.Count >= min && (reveal.Count > 0 || cancelable))
                    {
                        foreach (var card in reveal) snowReveals.Add(card.Attribute);
                        if (snowReveals.Count >= 3 || reveal.Count == 0) revealingSnow = false;
                        return reveal;
                    }
                }
                if (revealStake && expected != null && expected.Reveal != 0 && Duel.CurrentChain.Count == 0)
                {
                    revealStake = false;
                    var pick = Prefer(cards, min, max, expected.Reveal);
                    if (pick != null) return pick;
                    expected = null;
                }
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool ClearLastBlocker()
        {
            // Spend Rock only when a protected attacker can finish the duel
            // after clearing a lone, visible Normal Monster.
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (Duel.Player != 0 || !LiveBattle() || excitonResolved || ActiveEnemyBackrow()
                || link == null || link.ActivatePlayer != 0 || !link.IsActivateCode(CardId.Snow)
                || Duel.IsCurrentSolvingChainNegated() || snowReveals.Count != 3
                || !Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Normal))) return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Caesar, CardId.Borger) && c.IsAttack()
                && !c.Attacked && (c.Attack >= Enemy.LifePoints || c.Id == CardId.Borger
                    && BurnThenAttack(Enemy.LifePoints, c.Attack) && !usedBorgerReveal
                    && !DefaultCheckWhetherCardIsNegated(c) && CanInflictEffectDamage()
                    && RevealCount(CardAttribute.Fire) > 0 && RevealCount(CardAttribute.Earth) > 0));
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Snow, 1)) return true;
            if (desc == Util.GetStringId(CardId.Snow, 2))
                return Enemy.GetMonsterCount() > 0 && (Enemy.GetMonsterCount() > 1 || !Field(CardId.Rock)
                    || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000) || Enemy.BattlingMonster != null
                    || ClearLastBlocker());
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Stake && expected != null && expected.Offer.Id == source
                && (hint == HintMsg.Confirm || hint == HintMsg.SpSummon))
            {
                int id = hint == HintMsg.Confirm ? expected.Reveal : expected.Target;
                var pick = Prefer(cards, min, max, id);
                if (pick != null) return pick;
                expected = null;
            }
            if (source == CardId.Stake && hint == HintMsg.Confirm)
                return Prefer(cards, min, max, _CardId.AshBlossom, CardId.Crow, CardId.Jiao, CardId.Borger,
                    CardId.Mad, CardId.Razen, CardId.MaxxC, CardId.Caesar, CardId.Pantera, CardId.Sue);
            if (Duel.Player == 1 && hint == HintMsg.AddToHand && Bot.HasInSpellZone(CardId.Snow)
                && (source == CardId.Jiao || source == CardId.Razen))
            {
                // In the Draw Phase Maxx "C" can be the only EARTH and may
                // already be leaving as a cost. Rebuild the three-attribute hand.
                bool dark = RevealCount(CardAttribute.Dark) > 0;
                bool earth = Bot.Hand.Any(c => c.HasAttribute(CardAttribute.Earth) && c.Id != CardId.MaxxC);
                if (dark && !earth)
                    return Prefer(cards, min, max, Field(CardId.Sue) ? CardId.Caesar : CardId.Sue,
                        CardId.Caesar, CardId.Pantera, CardId.Borger);
                if (!dark) return Prefer(cards, min, max, CardId.Borger, CardId.Mad, CardId.Sue);
                if (RevealCount(CardAttribute.Fire) == 0)
                    return Prefer(cards, min, max, CardId.Razen, CardId.Jiao, CardId.Caesar);
            }
            if (source == CardId.Razen && hint == HintMsg.AddToHand)
            {
                if (MaxxActive && Duel.Player == 0 && !LiveBattle())
                    return Prefer(cards, min, max, Hand(CardId.Sue) || Hand(CardId.Jiao)
                        ? CardId.Borger : CardId.Sue, CardId.Borger, CardId.Mad);
                int fires = RevealCount(CardAttribute.Fire);
                // Rock returns Razen for FIRE. Search the other missing attribute
                // without having to summon the card that supplies it.
                if (fires == 0 && CanPrepareSnow() && !Field(CardId.Rock) && Bot.HasInExtra(CardId.Rock)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                    && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Razen
                        && Util.GetBotAvailZonesFromExtraDeck(c, CardType.Link) != 0))
                {
                    int partner = SnowPartner(RevealCount(CardAttribute.Dark) > 0, RevealCount(CardAttribute.Earth) > 0,
                        Bot.Graveyard.Select(c => c.Id));
                    if (partner != 0)
                    {
                        var pick = Prefer(cards, min, max, partner);
                        if (pick != null) return pick;
                    }
                }
                if (fires == 0 && RevealCount(CardAttribute.Dark) == 0 && (Field(CardId.Start) && !usedStart
                    || Bot.HasInHandOrInSpellZone(CardId.Stake) && !usedStake && !usedMad && Bot.HasInDeck(CardId.Mad)))
                    return Prefer(cards, min, max, CardId.Borger, CardId.Sue, CardId.Mad);
                if (Field(CardId.Start) && Field(CardId.Rock) && !Hand(CardId.Borger))
                    return Prefer(cards, min, max, CardId.Borger, CardId.Jiao, CardId.Caesar);
                bool twoFires = fires > 0 && !Field(CardId.Jiao) && (!Hand(CardId.Jiao)
                    || fires == 1 && Bot.HasInDeck(CardId.Jiao));
                return Prefer(cards, min, max, twoFires ? CardId.Jiao : !Hand(CardId.Sue) && !Field(CardId.Sue) ? CardId.Sue : CardId.Borger,
                    CardId.Mad, CardId.Caesar, CardId.Pantera);
            }
            if (source == CardId.Jiao && hint == HintMsg.AddToHand && !Bot.HasInHandOrInSpellZone(CardId.Start)
                && !Bot.HasInDeck(CardId.Start) && !Bot.HasInHandOrInSpellZone(CardId.Snow))
                return Prefer(cards, min, max, CardId.Snow, CardId.Sue, CardId.Borger);
            if (source == CardId.Jiao && hint == HintMsg.AddToHand && Field(CardId.Borger) && !Field(CardId.Sue) && !Hand(CardId.Sue))
                return Prefer(cards, min, max, CardId.Sue, CardId.Caesar, CardId.Mad);
            // Stake also reaches the GY when Ash stops it. If Razen used the
            // normal summon to recover, Jiaolong must search Start directly.
            if (source == CardId.Jiao && hint == HintMsg.AddToHand && Grave(CardId.Stake)
                && Duel.Player == 0 && !normalSpent && !usedMad && !DefaultCheckWhetherCardIdIsNegated(CardId.Mad)
                && !Bot.HasInHandOrInSpellZone(CardId.Start) && !Hand(CardId.Mad) && !Field(CardId.Mad))
                return Prefer(cards, min, max, CardId.Mad, CardId.Start);
            if ((source == CardId.Mad || source == CardId.Jiao) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, !Field(CardId.Start) && !Hand(CardId.Start) ? CardId.Start
                    : source != CardId.Mad ? CardId.Borger : Bot.HasInHandOrInSpellZone(CardId.Snow) ? CardId.Continue : CardId.Snow,
                    CardId.Sue, CardId.Caesar, CardId.Snow, CardId.Continue);
            if (source == CardId.Start)
            {
                if (hint == HintMsg.Set) return Prefer(cards, min, max, CardId.Snow);
                if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Jiao, CardId.Razen, CardId.Mad, CardId.Sue);
                if (hint == HintMsg.AddToHand)
                {
                    if (Field(CardId.Mad) && Field(CardId.Jiao) && !Hand(CardId.Borger))
                        return Prefer(cards, min, max, CardId.Borger, CardId.Sue, CardId.Caesar);
                    if (!usedRazen && !Field(CardId.Razen) && !Hand(CardId.Razen)
                        && (Field(CardId.Mad) && RevealCount(CardAttribute.Fire) == 0
                            || !normalSpent && (Field(CardId.Sue) || Field(CardId.Pantera))))
                        return Prefer(cards, min, max, CardId.Razen, CardId.Sue, CardId.Jiao);
                    return Prefer(cards, min, max, !Hand(CardId.Sue) && !Field(CardId.Sue) ? CardId.Sue : CardId.Caesar, CardId.Borger, CardId.Razen, CardId.Jiao);
                }
            }
            if (source == CardId.Sue && hint == HintMsg.SpSummon && Duel.Player == 1
                && !usedRazen && !Field(CardId.Razen) && !DefaultCheckWhetherCardIdIsNegated(CardId.Razen)
                && RevealCount(CardAttribute.Fire) > 0 && RevealCount(CardAttribute.Dark) > 0
                && Enumerable.Range(0, 5).Any(i => Bot.MonsterZone[i] == null && RazenColumn(i) >= 0))
                return Prefer(cards, min, max, CardId.Razen, CardId.Mad, CardId.Borger);
            if (source == CardId.Sue && hint == HintMsg.SpSummon && !usedMad && !Field(CardId.Mad)
                && (usedRazen || !normalSpent && Hand(CardId.Razen)))
                return Prefer(cards, min, max, CardId.Mad, CardId.Razen, CardId.Borger);
            if (source == CardId.Sue && hint == HintMsg.SpSummon && Field(CardId.Rock) && Field(CardId.Mad) && Field(CardId.Start))
                return Prefer(cards, min, max, CardId.Borger, CardId.Razen, CardId.Caesar);
            if (source == CardId.Stake && hint == HintMsg.SpSummon)
            {
                // In the absence of a retained plan, an EARTH-only reveal
                // still makes Sue recoverable through Rock. Preserve Pantera
                // for hands that can already put another fighter into play.
                if (Bot.GetMonsterCount() == 0 && !Bot.Hand.Any(c => Fighters.Contains(c.Id))
                    && !usedRock && Bot.HasInExtra(CardId.Rock)
                    && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone))
                {
                    var sue = Prefer(cards, min, max, CardId.Sue);
                    if (sue != null) return sue;
                }
                return Prefer(cards, min, max, CardId.Razen, CardId.Mad, CardId.Pantera, CardId.Sue);
            }
            if (source == CardId.Snow && hint == HintMsg.SpSummon && Duel.Player == 0 && LiveBattle()
                && usedRazen && snowReveals.Count == 3 && RevealCount(CardAttribute.Fire) > 0
                && RevealCount(CardAttribute.Earth) > 0
                && RevealCount(CardAttribute.Dark) > 0 && CanInflictEffectDamage())
            {
                // The first 400 has landed. After the other 600 and 800,
                // use Caesar for a finishing attack or keep FIRE and EARTH
                // for Borger's burn instead of summoning a spent Razen.
                int remaining = Enemy.LifePoints - 1400;
                bool burn = !usedBorgerReveal && !DefaultCheckWhetherCardIdIsNegated(CardId.Borger)
                    && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                    && !Bot.HasInSpellZone(_CardId.SkillDrain, true, true)
                    && (remaining <= 1500 || !ActiveEnemyBackrow() && BurnThenAttack(remaining, BasePower(CardId.Borger))
                        || RevealCount(CardAttribute.Dark) == 1 || !DefaultCheckWhetherBotCanDraw());
                bool preferBurn = burn && (remaining <= 1500 || remaining > 3000);
                var attacker = Prefer(cards, min, max, preferBurn ? CardId.Borger : CardId.Caesar,
                    preferBurn ? CardId.Caesar : CardId.Borger);
                if (attacker != null) return attacker;
            }
            if (hint == HintMsg.SpSummon && (source == CardId.Sue || source == CardId.Rock || source == CardId.Snow))
                return Prefer(cards, min, max, !Field(CardId.Mad) && !Field(CardId.Start) && source == CardId.Sue ? CardId.Mad : CardId.Razen,
                    CardId.Mad, CardId.Sue, CardId.Caesar, CardId.Borger, CardId.Jiao);
            if (source == CardId.Rock && hint == HintMsg.AddToHand)
            {
                int reveal = RockRevealForSnow();
                if (reveal != 0 && cards.Any(c => c.Id == reveal)) return Prefer(cards, min, max, reveal);
                if (FuwalosActive && Grave(CardId.Sue)) return Prefer(cards, min, max, CardId.Sue);
            }
            if (source == CardId.Rock || source == CardId.Continue || ((source == CardId.Caesar || source == CardId.Borger) && hint == HintMsg.ReturnToHand))
                return Prefer(cards, min, max, CardId.Razen, CardId.Mad, CardId.Pantera, CardId.Sue, CardId.Jiao, CardId.Borger, CardId.Caesar);
            if (source == CardId.Jiao && hint == HintMsg.PosChange
                || source == CardId.Mad && (hint == HintMsg.Faceup || hint == HintMsg.ReturnToHand))
            {
                // Both choose on resolution. A stronger monster may already have attacked.
                ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                ClientCard attacker = IncomingAttacker();
                if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(source)
                    && link.ActivateLocation == CardLocation.MonsterZone && !Duel.IsCurrentSolvingChainNegated()
                    && min <= 1 && max >= 1 && attacker != null && cards.Contains(attacker))
                    return new List<ClientCard> { attacker };
                return Threat(cards, min, max);
            }
            if ((source == CardId.Caesar && hint == HintMsg.Destroy) || (source == CardId.Sue && hint == HintMsg.Control)
                || (source == CardId.Rocks && hint == HintMsg.Destroy))
                return Threat(cards, min, max);
            return null;
        }
    }
}
