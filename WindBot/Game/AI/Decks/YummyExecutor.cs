using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Yummy", "AI_Yummy")]
    public class YummyExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int Fuwalos = 42141493; // Mulcharmy Fuwalos
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int Cooky = 68810435; // Cooky☆Yummy
            public const int Marshmao = 10966439; // Marshmao☆Yummy
            public const int Lollipo = 4215180; // Lollipo☆Yummy
            public const int Cupsy = 31425736; // Cupsy☆Yummy
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Surprise = 29369059; // Yummy☆Surprise
            public const int Mignon = 66975205; // Yummyusment☆Mignon
            public const int Acroquey = 93360904; // Yummyusment★Acroquey
            public const int OneForOne = 2295440; // One for One
            public const int Drones = 52340444; // Sky Striker Mecha - Hornet Drones
            public const int Engage = 63166095; // Sky Striker Mobilize - Engage!

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Assist = 86762958; // Assist★Yummy!

            // Extra Deck
            public const int Herald = 79606837; // Herald of the Arc Light
            public const int Sorrowcat = 46057733; // Shamisen Samsara Sorrowcat
            public const int Marcher = 81846453; // Martial Metal Marcher
            public const int CookyWay = 67098897; // Cooky★Yummy Way
            public const int LollipoWay = 93192592; // Lollipo★Yummy Way
            public const int CupsyWay = 31603289; // Cupsy★Yummy Way
            public const int Gravity = 23656668; // Gravity Controller
            public const int Snatchy = 30581601; // Yummy★Snatchy
            public const int Kagari = 63288573; // Sky Striker Ace - Kagari
            public const int Elf = 27381364; // Spright Elf
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight

            // Other card references
            public const int EtudeOfTheBranded = 45675980; // Etude of the Branded
            public const int Beelze = 34408491; // Beelze of the Diabolic Dragons
            public const int Beelzeus = 8763963; // Beelzeus of the Diabolic Dragons
            public const int RedSupernovaDragon = 99585850; // Red Supernova Dragon
            public const int Phantasmal = 7894706; // The Chaotic Phantasmal Sacred Beasts
            public const int FossilDyna = 42009836; // Fossil Dyna Pachycephalo
            public const int Kristya = 59509952; // Archlord Kristya
            public const int VanityFiend = 47084486; // Vanity's Fiend
            public const int Necrovalley = 47355498; // Necrovalley
            public const int Merrli = 74078255; // Tearlaments Merrli
            public const int Havnis = 37961969; // Tearlaments Havnis
            public const int Scheiren = 572850; // Tearlaments Scheiren
            public const int Aluber = 62962630; // Aluber the Jester of Despia
            public const int SpringansKitt = 45484331; // Springans Kitt
            public const int Token = 52340445; // Sky Striker Ace Token
        }

        private static readonly int[] Starters = { CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao };
        private static readonly int[] Ways = { CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay };
        private static readonly int[] SorrowcatTargets =
        {
            CardId.Herald, CardId.CupsyWay, CardId.CookyWay, CardId.LollipoWay, CardId.Marcher
        };

        // Uses, including negated uses, are different from successful resolutions.
        // Never assume a search, placement or revival succeeded.
        private readonly HashSet<int> _returnedWays = new HashSet<int>();
        private readonly HashSet<int> _enemyReturnedWays = new HashSet<int>();
        private readonly HashSet<int> _usedTriggers = new HashSet<int>();
        private bool _surpriseRevived, _surpriseBounced, _surpriseReturned;
        private bool _mignonRecycleUsed, _enemyMignonRevivalUsed;
        private int _surpriseOption;
        private ClientCard _noDirectAttack, _battleCooky;
        private ClientCard _cookyDefender;
        private int _cookyDefense;
        private bool _setByCooky;

        public YummyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += error =>
                {
                    _lifetime.Cancel();
                    _battleCooky = null;
                    Retire(false);
                };
            // Cover the pending starter before the generic disables consider
            // unrelated monsters. Keep Impermanence for Snatchy when possible.
            int disable = Executors.IndexOf(Executors.First(e => e.CardId == CardId.InfiniteImpermanence));
            int veiler = Executors.IndexOf(Executors.First(e => e.CardId == CardId.EffectVeiler));
            Executors[disable] = new CardExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence,
                () => !EnemyWayCanEscape() && DefaultInfiniteImpermanence());
            Executors[veiler] = new CardExecutor(ExecutorType.Activate, CardId.EffectVeiler,
                () => !EnemyWayCanEscape() && DefaultEffectVeiler());
            Executors.Insert(disable, new CardExecutor(ExecutorType.Activate, CardId.EffectVeiler, CoverStarterBeforeCalled));
            Executors.Insert(disable + 1, new CardExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, CoverStarterBeforeCalled));
            int ash = Executors.IndexOf(Executors.First(e => e.CardId == CardId.AshBlossomJoyousSpring));
            Executors.Insert(ash, new CardExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DisableBrandedSearch));
            Executors.Insert(ash + 1, new CardExecutor(ExecutorType.Activate, CardId.EffectVeiler, DisableBrandedSearch));
            int called = Executors.IndexOf(Executors.First(e => e.CardId == CardId.CalledByTheGrave));
            Executors[called] = new CardExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, CalledByTheGrave);
            Executors.Insert(called + 1, new CardExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, StopTearlamentsFusion));
            AddExecutor(ExecutorType.Activate, CardId.Fuwalos, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, ClearSummonThreat);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, () => Ready() && Duel.Player == 1
                && Enemy.GetFaceupMonsters().Count >= Bot.GetFaceupMonsters().Count + 2 && !Field(CardId.Herald)
                && !PendingFieldNegation());
            AddExecutor(ExecutorType.Activate, CardId.Surprise, ReviveBeforeTyphoon);
            AddExecutor(ExecutorType.Activate, CardId.Herald, () => Card.Location == CardLocation.MonsterZone
                && Respond() && !DefaultCheckWhetherCardIdIsNegated(CardId.Herald));
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cupsy, CupsyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cooky, () => Ready() && Enemy.GetFaceupMonsters().Count > 0);
            AddExecutor(ExecutorType.Activate, CardId.Lollipo, () => Ready() && Enemy.Graveyard.Count > 0);
            AddExecutor(ExecutorType.Activate, CardId.Marshmao, () => Card.Location == CardLocation.MonsterZone && Ready()
                && (Duel.Player == 1 || Grave(CardId.Surprise) || !Hand(CardId.Surprise) || _surpriseRevived));
            AddExecutor(ExecutorType.Activate, CardId.Snatchy, SnatchyEffect);
            foreach (int way in Ways)
                AddExecutor(ExecutorType.Activate, way, WayEffect);
            AddExecutor(ExecutorType.Activate, CardId.Marcher, () => Ready() && Bot.HasInGraveyard(Ways));
            AddExecutor(ExecutorType.Activate, CardId.Elf, ElfEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Assist, AssistEffect);
            AddExecutor(ExecutorType.Activate, CardId.Gravity, () => Ready() && Enemy.GetMonstersInExtraZone().Count > 0);
            AddExecutor(ExecutorType.GoToBattlePhase, () => !_directLocked && Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c != _noDirectAttack && c.IsAttack())
                    .Sum(c => c.GetAttackPower()) >= Enemy.LifePoints);
            AddExecutor(ExecutorType.GoToBattlePhase, () => Duel.Phase == DuelPhase.Main1 && KeepSnatchyAfterFour());
            AddExecutor(ExecutorType.GoToBattlePhase, () => OwnMain() && Duel.Phase == DuelPhase.Main1
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.Id == CardId.LittleKnight)
                && CookyBattlePair(Bot.GetFaceupMonsters()));
            AddExecutor(ExecutorType.GoToEndPhase, () => Duel.Phase == DuelPhase.Main2 && KeepSnatchyAfterFour());

            AddExecutor(ExecutorType.Activate, PlanOffer);
            AddExecutor(ExecutorType.SpSummon, PlanOffer);
            AddExecutor(ExecutorType.Summon, PlanOffer);

            // The token line keeps the normal summon available if Kagari is stopped.
            AddLine(ExecutorType.Activate, CardId.Engage, () => !Hand(CardId.Drones) && Searchable(CardId.Drones) && Bot.HasInExtra(CardId.Kagari));
            AddLine(ExecutorType.SpSummon, CardId.Kagari, () => !_usedTriggers.Contains(CardId.Kagari) && Materials(Body(CardId.Token)));
            AddLine(ExecutorType.Activate, CardId.Kagari, () => Ready() && Grave(CardId.Drones));
            AddLine(ExecutorType.Activate, CardId.Mignon, MignonEffect);
            AddLine(ExecutorType.Activate, CardId.Acroquey, AcroqueyEffect);
            AddLine(ExecutorType.Activate, CardId.Drones, UseDrones);
            AddLine(ExecutorType.SpSummon, CardId.CupsyWay, MakeWay);
            AddLine(ExecutorType.SpSummon, CardId.LollipoWay, MakeWay);
            AddLine(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddLine(ExecutorType.SpSummon, CardId.CookyWay, MakeWay);
            AddLine(ExecutorType.SpSummon, CardId.Cupsy, Extend);
            AddLine(ExecutorType.SpSummon, CardId.Cooky, Extend);
            AddLine(ExecutorType.SpSummon, CardId.Lollipo, Extend);
            AddLine(ExecutorType.Activate, CardId.Marshmao, SummonMarshmao);

            // Cooky can make Elf before Marcher. Cupsy and Drones normally make
            // Herald first. When short a discard, link Cupsy Way away for Lollipo.
            AddLine(ExecutorType.SpSummon, CardId.Elf, MakeElf);
            AddLine(ExecutorType.SpSummon, CardId.Sorrowcat, MakeSorrowcat);
            AddLine(ExecutorType.SpSummon, CardId.Gravity, MakeGravity);
            AddLine(ExecutorType.Activate, CardId.Sorrowcat, SorrowcatEffect);
            AddLine(ExecutorType.SpSummon, CardId.Marcher, MakeMarcher);
            AddLine(ExecutorType.SpSummon, CardId.Herald, MakeHerald);
            AddLine(ExecutorType.Activate, CardId.Surprise, UseSurprise);
            AddLine(ExecutorType.SpSummon, CardId.Snatchy, MakeSnatchy);
            AddLine(ExecutorType.SpSummon, CardId.LittleKnight, MakeLittleKnight);
            foreach (int starter in Starters)
                AddLine(ExecutorType.Summon, starter, NormalStarter);
            AddLine(ExecutorType.Activate, CardId.OneForOne, OneForOneRecovery);
            // After the combo, each extra Beast also boosts every other Yummy.
            foreach (int starter in Starters)
            {
                if (starter == CardId.Marshmao)
                    AddLine(ExecutorType.Activate, CardId.Marshmao, () => Ready() && PushForBattle());
                else
                    AddLine(ExecutorType.SpSummon, starter, PushForBattle);
                AddLine(ExecutorType.Summon, starter, PushForBattle);
            }
            AddExecutor(ExecutorType.SpellSet, CardId.Surprise, () => !KeepFieldEmpty() && !Bot.HasInSpellZone(CardId.Surprise));
            AddExecutor(ExecutorType.Repos, CardId.Nibiru, NibiruCanAttack);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, () => !KeepFieldEmpty() && DefaultSpellSet()
                && (Card.IsTrap() || Card.Id == _CardId.CalledByTheGrave || DefaultSpellMustSetFirst()));
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return;
            bool negated = Duel.IsCurrentSolvingChainNegated();
            if (negated)
                Retire(true);
            if (negated && link.IsActivateCode(CardId.CookyWay))
                _cookyDefender = null;
            if (link.IsActivateCode(CardId.LittleKnight) && link.ActivateDescription == Util.GetStringId(CardId.LittleKnight, 0) && !negated)
                _directLocked = true;
            if (link.IsActivateCode(CardId.Masquerena) && !negated && Duel.Player == 1)
                _linkAfterResolution = true;
            if (link.IsActivateCode(CardId.Marshmao) && link.ActivateLocation == CardLocation.Hand)
                _handSpecials.Add(CardId.Marshmao);
            if (link.IsActivateCode(CardId.Sorrowcat) && link.ActivateLocation == CardLocation.Grave)
                _catReturned = true;
            if (link.IsActivateCode(CardId.Marcher) || link.IsActivateCode(CardId.Acroquey)
                && link.ActivateDescription == Util.GetStringId(CardId.Acroquey, 0))
                _usedTriggers.Add(link.ActivateId);
            if (link.IsActivateCode(CardId.Elf))
                _elfUsed = true;
            if (link.IsActivateCode(CardId.Surprise))
            {
                _surpriseBounced |= _surpriseOption == 1;
                _surpriseRevived |= _surpriseOption == 2;
                _surpriseReturned |= _surpriseOption == 3;
            }
            if (link.IsActivateCode(CardId.Mignon) && link.ActivateDescription == Util.GetStringId(CardId.Mignon, 1))
                _usedTriggers.Add(CardId.Mignon);
            if (link.IsActivateCode(CardId.Mignon) && link.ActivateDescription == Util.GetStringId(CardId.Mignon, 2))
                _mignonRecycleUsed = true;
            // A Way returns to the Extra Deck as its cost. Its two limits
            // are independent, and a negated activation still consumes a use.
            if (link.IsActivateCode(Ways) && link.ActivateDescription == Util.GetStringId(link.ActivateId, 1))
                _returnedWays.Add(link.ActivateId);
            if (link.ActivateLocation != CardLocation.MonsterZone)
                return;
            if (link.IsActivateCode(Starters) || ((link.IsActivateCode(Ways) || link.IsActivateCode(CardId.Snatchy))
                && (link.ActivateDescription == Util.GetStringId(link.ActivateId, 0)
                    || (link.ActivateDescription == -1 && Duel.LastSummonedCards.Contains(link.RelatedCard)))))
                _usedTriggers.Add(link.ActivateId);
        }

        public override void OnChainEnd()
        {
            // The return was paid even if its activation was negated.
            foreach (ChainInfo link in Duel.CurrentChainInfo.Where(EnemyWayReturn))
                _enemyReturnedWays.Add(link.ActivateId);
            _enemyMignonRevivalUsed |= EnemyMignonRevivalInChain();
            _surpriseOption = 0;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            Retire(false);
            _linkAfterResolution = _directLocked = _normalSpent = _catReturned = _elfUsed = false;
            _summonCount = 0;
            _handSpecials.Clear();
            _surpriseBounced = _surpriseRevived = _surpriseReturned = false;
            _mignonRecycleUsed = _enemyMignonRevivalUsed = false;
            _surpriseOption = 0;
            _noDirectAttack = _battleCooky = _cookyDefender = null;
            _usedTriggers.Clear();
            _returnedWays.Clear();
            _enemyReturnedWays.Clear();
            base.OnNewTurn();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == _cookyDefender)
                _cookyDefender = null;
            if (card == _battleCooky && (currentControler != 0 || previousLocation != currentLocation
                || currentLocation != (int)CardLocation.MonsterZone))
                _battleCooky = null;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone && previousLocation != currentLocation)
            {
                _summonCount++;
                if (card != null && card.Id == CardId.Cooky && previousControler == 0)
                {
                    // A Spell can revive Cooky from the same graveyard as a Way,
                    // but only the Synchro effect grants the destruction choice.
                    bool fromHand = previousLocation == (int)CardLocation.Hand
                        && Duel.SolvingChainIndex == 0 && Duel.CurrentChain.Count == 0;
                    bool fromSpell = link != null && link.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated()
                        && link.IsActivateCode(CardId.Mignon, CardId.Surprise, CardId.OneForOne);
                    if (fromHand || fromSpell)
                        _battleCooky = card;
                }
            }
            if (card == _noDirectAttack && currentLocation != (int)CardLocation.MonsterZone)
                _noDirectAttack = null;
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone
                && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Surprise))
                _noDirectAttack = card;
        }

        private bool PendingFieldNegation()
        {
            // Nibiru would tribute the target before our disable resolves,
            // leaving an earlier effect such as Cupsy's search free to resolve.
            var links = Duel.CurrentChainInfo;
            if (links.Count < 2 || Duel.SolvingChainIndex != 0 || Duel.LastChainPlayer != 0)
                return false;
            ChainInfo disable = links[links.Count - 1];
            if (disable.ActivatePlayer != 0 || !disable.IsActivateCode(CardId.EffectVeiler, CardId.InfiniteImpermanence)
                || Duel.NegatedChainIndexList.Contains(links.Count) || DefaultCheckWhetherCardIsNegated(disable.RelatedCard)
                || (disable.IsActivateCode(CardId.InfiniteImpermanence) && DefaultCheckWhetherSpellActivateWillBeNegated(disable.RelatedCard)))
                return false;
            for (int i = links.Count - 2; i >= 0; --i)
            {
                ChainInfo effect = links[i];
                ClientCard target = effect.RelatedCard;
                if (effect.ActivatePlayer == 1 && effect.ActivateLocation == CardLocation.MonsterZone
                    && !Duel.NegatedChainIndexList.Contains(i + 1) && target != null && disable.Targets.Contains(target)
                    && target.Controller == 1 && target.Location == CardLocation.MonsterZone && target.IsFaceup()
                    && target.IsMonster() && Enemy.MonsterZone.Contains(target) && !DefaultCheckWhetherCardIsNegated(target))
                    return true;
            }
            return false;
        }

        private bool EnemyWayReturn(ChainInfo link)
        {
            return link.ActivatePlayer == 1 && link.IsActivateCode(Ways) && link.ActivateLocation == CardLocation.MonsterZone
                && link.ActivateDescription == Util.GetStringId(link.ActivateId, 1);
        }

        private bool EnemyWayCanEscape()
        {
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (!Respond() || link == null || link.ActivatePlayer != 1
                || !link.IsActivateCode(Ways) || link.ActivateLocation != CardLocation.MonsterZone
                || link.ActivateDescription != Util.GetStringId(link.ActivateId, 0) || _enemyReturnedWays.Contains(link.ActivateId)
                || Duel.CurrentChainInfo.Any(c => c.ActivateId == link.ActivateId && EnemyWayReturn(c)))
                return false;
            ClientCard way = link.RelatedCard;
            if (way == null || !way.IsFaceup() || !Enemy.MonsterZone.Contains(way) || DefaultGetDisableMonsterTarget() != way)
                return false;
            // The return cost frees its own Main Monster Zone. One revivable
            // Yummy is enough, even if Necrovalley stops the later revival.
            return Enemy.GetMonstersInMainZone().Count(c => c != way) < 5
                && !SpecialSummonsBlocked() && !Bot.GetFaceupMonsters().Any(BlocksSpecialSummons)
                && Enemy.Graveyard.Any(c => c.Controller == 1 && c.Location == CardLocation.Grave
                    && YummyMonster(c.Id) && c.IsCanRevive());
        }

        private bool CupsySearch(ChainInfo link)
        {
            return link.IsActivateCode(CardId.Cupsy) && link.ActivateDescription == Util.GetStringId(CardId.Cupsy, 1);
        }

        private bool SnatchyPlacement(ChainInfo link)
        {
            return link.IsActivateCode(CardId.Snatchy) && link.ActivateDescription == Util.GetStringId(CardId.Snatchy, 0);
        }

        private bool CalledByTheGrave()
        {
            // Herald can banish a discarded Ash. Check the name and the ID
            // the inherited selector will request before it queues a target.
            var links = Duel.CurrentChainInfo;
            ChainInfo link = links.LastOrDefault();
            if (!Respond() || link == null || link.ActivatePlayer != 1
                || !Enemy.Graveyard.Any(c => c.Controller == 1 && c.Location == CardLocation.Grave && c.IsMonster()
                    && c.OriginalCodeRule == link.ActivateOriginalCodeRule && c.IsCode(link.ActivateId)))
                return false;
            if (!link.IsActivateCode(CardId.Herald))
                return DefaultCalledByTheGrave();

            // Herald tributes itself as cost. Banish it before its negate
            // resolves on the starter immediately below it in the chain.
            if (links.Count < 2 || link.ActivateLocation != CardLocation.MonsterZone
                || link.ActivateDescription != Util.GetStringId(CardId.Herald, 0)
                || !UniqueFaceupSpell() || !Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Herald) || Enemy.HasInSpellZone(CardId.Necrovalley, true, true))
                return false;
            ChainInfo starter = links[links.Count - 2];
            if (starter.ActivatePlayer != 0 || starter.ActivateLocation != CardLocation.MonsterZone
                || (!CupsySearch(starter) && !SnatchyPlacement(starter))
                || starter.RelatedCard == null || !Bot.MonsterZone.Contains(starter.RelatedCard)
                || DefaultCheckWhetherCardIsNegated(starter.RelatedCard))
                return false;
            AI.SelectCard(CardId.Herald);
            return true;
        }

        private bool StopTearlamentsFusion()
        {
            return Respond() && Ready() && UniqueFaceupSpell() && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Duel.Fields.Any(f => f.HasInSpellZone(CardId.Necrovalley, true, true)
                    || f.HasInSpellZone(_CardId.ImperialIronWall, true, true))
                && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.CalledByTheGrave))
                && PendingTearlamentsFusions().Any();
        }

        private IEnumerable<ClientCard> PendingTearlamentsFusions()
        {
            // Each Fusion needs its own handler in the GY. A later trigger
            // can cover it in the chain, so check in resolution order.
            var links = Duel.CurrentChainInfo;
            for (int i = links.Count - 1; i >= 0; --i)
            {
                ChainInfo link = links[i];
                if (link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.Grave
                    || !link.IsActivateCode(CardId.Merrli, CardId.Havnis, CardId.Scheiren)
                    || link.ActivateDescription != Util.GetStringId(link.ActivateId, 1)
                    || Duel.NegatedChainIndexList.Contains(i + 1))
                    continue;
                ClientCard source = link.RelatedCard;
                if (source != null && source.Controller == 1 && source.Location == CardLocation.Grave
                    && source.IsCode(link.ActivateId) && source.IsMonster() && Enemy.Graveyard.Contains(source)
                    && !DefaultCheckWhetherCardIsNegated(source) && !source.IsShouldNotBeTarget()
                    && !source.IsShouldNotBeSpellTrapTarget())
                    yield return source;
            }
        }

        private bool DisableBrandedSearch()
        {
            // Both cards can stop the search. Only Ash can then answer Branded Fusion.
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (!Respond() || !Ready() || link == null || link.ActivatePlayer != 1
                || link.ActivateLocation != CardLocation.MonsterZone || Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count)
                || !(link.IsActivateCode(CardId.Aluber) && link.ActivateDescription == Util.GetStringId(CardId.Aluber, 0)
                    || link.IsActivateCode(CardId.SpringansKitt) && link.ActivateDescription == 0))
                return false;
            if (Card.IsCode(CardId.InfiniteImpermanence)
                && (DefaultTrapWillBeNegated() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)))
                return false;
            return SelectDisableTarget(link.RelatedCard);
        }

        private bool CoverStarterBeforeCalled()
        {
            var links = Duel.CurrentChainInfo;
            if (links.Count < 3 || Duel.SolvingChainIndex != 0 || !Respond() || !Ready())
                return false;
            ChainInfo called = links[links.Count - 1];
            ChainInfo answer = links[links.Count - 2];
            ChainInfo starter = links[links.Count - 3];
            if (called.ActivatePlayer != 1 || !called.IsActivateCode(CardId.CalledByTheGrave)
                || answer.ActivatePlayer != 0 || starter.ActivatePlayer != 1
                || starter.ActivateLocation != CardLocation.MonsterZone)
                return false;
            ClientCard target = starter.RelatedCard;
            bool cupsy = CupsySearch(starter);
            if (answer.IsActivateCode(CardId.EffectVeiler))
            {
                // A second Veiler resolves before Called negates the name.
                // Snatchy with a partner can Synchro away the target first.
                bool snatchy = SnatchyPlacement(starter) && Enemy.GetMonsterCount() == 1;
                if (Card.Id != CardId.EffectVeiler || Card.Location != CardLocation.Hand || Card == answer.RelatedCard
                    || !answer.Targets.Contains(target) || (!cupsy && !snatchy)
                    || (cupsy && Enemy.LifePoints > 100 && Enemy.HasInMonstersZone(CardId.Snatchy, notDisabled: true, faceUp: true)))
                    return false;
            }
            else if (!cupsy || !answer.IsActivateCode(CardId.AshBlossomJoyousSpring))
                return false;
            // Called by negates the original name even if it targets another copy.
            if (!called.Targets.Any(t => t.Controller == 0 && t.Location == CardLocation.Grave
                && t.OriginalCodeRule == answer.ActivateOriginalCodeRule && Bot.Graveyard.Contains(t)))
                return false;
            return SelectDisableTarget(target);
        }

        private bool SelectDisableTarget(ClientCard target)
        {
            if (target == null || target.Controller != 1 || target.Location != CardLocation.MonsterZone
                || !target.IsFaceup() || !Enemy.MonsterZone.Contains(target) || DefaultCheckWhetherCardIsNegated(target)
                || target.IsShouldNotBeTarget() || (Card.Id == CardId.EffectVeiler
                    ? target.IsShouldNotBeMonsterTarget() : target.IsShouldNotBeSpellTrapTarget()))
                return false;
            AI.SelectCard(target);
            return true;
        }

        // Imperm loses its from-hand window as soon as the first starter is placed.
        // After the continuous locks, draw out Herald's tribute before Cupsy.
        // The ordinary reactive handler still owns chains and set copies.
        private bool BlocksStarter(ClientCard c)
        {
            return c.Controller == 1 && c.Location == CardLocation.MonsterZone && c.IsFaceup() && !DefaultCheckWhetherCardIsNegated(c)
                && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget()
                && c.IsCode(CardId.Phantasmal, CardId.Kristya, CardId.FossilDyna, CardId.VanityFiend,
                    _CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh, CardId.Herald);
        }

        private bool SpareMignonForSnatchy()
        {
            // Leaving Herald up restricts send-to-GY hand costs until Snatchy.
            // A spare Mignon can replace a negated Field Spell activation,
            // but both copies share the once-per-turn revival.
            return Enemy.GetHandCount() > 0 && !Hand(CardId.CalledByTheGrave)
                && Bot.Hand.Count(c => c.Id == CardId.Mignon) >= 2 && !_usedTriggers.Contains(CardId.Mignon)
                && Duel.MainPhase.ActivableCards.Any(c => c.Id == CardId.Mignon && c.Location == CardLocation.Hand)
                && Duel.MainPhase.SummonableCards.Any(c => c.Id == CardId.Cupsy)
                && Bot.HasInExtra(CardId.Snatchy) && Enemy.GetMonstersExtraZoneCount() < 2
                && !SpecialSummonsBlocked() && !BanishMaterials() && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true);
        }

        private bool ClearSummonThreat()
        {
            return IsIdleOffer() && Card.Location == CardLocation.Hand && Bot.GetFieldCount() == 0 && Ready()
                && (Bot.HasInHand(Starters) || Bot.HasInHand(new[] { CardId.OneForOne, CardId.Drones, CardId.Engage }))
                && Enemy.GetFaceupMonsters().Any(c => BlocksStarter(c) && (c.Id != CardId.Herald || !SpareMignonForSnatchy()));
        }

        // The planner owns idle offers. Trigger chains and opponent-turn prompts keep their
        // live handlers. Only the first transition is committed. A fresh idle packet always
        // starts from the actual board, even when the previous forecast was accurate.
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly HashSet<int> _handSpecials = new HashSet<int>();
        private MainPhase _packet;
        private Decision _decision;
        private Position _expected;
        private Play _pending;
        private bool _normalSpent, _directLocked, _catReturned, _elfUsed;
        private int _summonCount, _searchCount, _divergences, _alternatives, _depth;

        // Only the adapter keeps references to offered cards. The search uses copies of
        // card properties, and a zone index for each specific material, including doubles.
        private sealed class Offer
        {
            public ClientCard Card;
            public int Id, Controller;
            public ExecutorType Kind;
            public int Description;
            public CardLocation From;
        }

        private sealed class Play
        {
            public readonly ExecutorType Kind;
            public readonly int Id;
            public readonly CardLocation From;
            public readonly int[] Materials;
            public int Target, Second, Cost, Option;
            public Play(ExecutorType kind, int id, CardLocation from, params int[] materials)
            {
                Kind = kind;
                Id = id;
                From = from;
                Materials = materials;
            }
        }

        private sealed class Decision
        {
            public Play First;
            public Position After;
            public Offer Match;
            public int Score, Alternatives, Depth;
        }

        private struct Unit
        {
            public int Id, Name, Zone, Level, Link, Attack, Arrows, AppliedBoost;
            public bool Beast, Tuner, Effect, Negated, FaceUp, CanAttack, Direct;
            public bool One { get { return FaceUp && Level == 1 && !Tuner && (Starters.Contains(Id) || Id == CardId.Token); } }
            public bool Way { get { return FaceUp && Level == 2 && Tuner && Ways.Contains(Id); } }
        }

        private sealed class Position
        {
            public List<int> Hand, Deck, Grave, Extra, Removed;
            public List<Unit> Field;
            public HashSet<int> Used, Extended;
            public HashSet<int> Suppressed;
            public Dictionary<int, Unit> Printed;
            public int Turn, EnemyCards, EnemyMonsters, EnemyLife, EnemyBeasts, EnemyArrows, BlockedExtra;
            public int FieldSpell, Summons, Draws, Risk, Breaks, FlipTargets, Life;
            public int PairDefense = -1;
            public bool Normal, Battle, DirectLocked, Search, NoSpecial, NoGrave, NoHandGrave, NoSpellGrave;
            public bool NoHandSpellGrave, MignonRecycleUsed;
            public bool Revived, Bounced, CatReturned, ElfUsed, SkillDrain, GraveLocked, CanLinkElf, HeraldCalledNextTurn;
            public bool Maxx, Fuwalos, Purulia, Nyalus, ThreateningMonster;

            public Position Copy()
            {
                Position next = (Position)MemberwiseClone();
                next.Hand = new List<int>(Hand);
                next.Deck = new List<int>(Deck);
                next.Grave = new List<int>(Grave);
                next.Extra = new List<int>(Extra);
                next.Removed = new List<int>(Removed);
                next.Field = new List<Unit>(Field);
                next.Used = new HashSet<int>(Used);
                next.Extended = new HashSet<int>(Extended);
                // Printed definitions and name negations are immutable for this search.
                return next;
            }

            public bool Has(int id)
            {
                return Field.Any(c => c.FaceUp && c.Id == id);
            }

            public bool Live(int id)
            {
                return Field.Any(c => c.FaceUp && c.Id == id && !c.Negated);
            }

            public int Room { get { return 5 - Field.Count(c => c.Zone < 5); } }
            public bool Pressure { get { return Maxx || Fuwalos || Purulia || Nyalus; } }
            public bool Mignon { get { return FieldSpell == CardId.Mignon; } }

            public bool Reconciles(Position actual)
            {
                return Turn == actual.Turn && Search == actual.Search && NoGrave == actual.NoGrave
                    && FieldSpell == actual.FieldSpell && EnemyCards == actual.EnemyCards
                    && Pressure == actual.Pressure && DirectLocked == actual.DirectLocked
                    && Hand.OrderBy(i => i).SequenceEqual(actual.Hand.OrderBy(i => i))
                    && Grave.OrderBy(i => i).SequenceEqual(actual.Grave.OrderBy(i => i))
                    && Extra.OrderBy(i => i).SequenceEqual(actual.Extra.OrderBy(i => i))
                    && Deck.OrderBy(i => i).SequenceEqual(actual.Deck.OrderBy(i => i))
                    && Field.Count == actual.Field.Count && Field.All(c => actual.Field.Any(a =>
                        a.Zone == c.Zone && a.Id == c.Id && a.Name == c.Name && a.Level == c.Level
                        && a.Tuner == c.Tuner && a.Beast == c.Beast && a.Negated == c.Negated));
            }
        }

        private static readonly int[] MainNames =
        {
            CardId.Nibiru, CardId.Fuwalos, CardId.AshBlossomJoyousSpring, CardId.MaxxC,
            CardId.Cooky, CardId.Marshmao, CardId.Lollipo, CardId.Cupsy, CardId.EffectVeiler,
            CardId.CalledByTheGrave, CardId.Surprise, CardId.Mignon, CardId.Acroquey,
            CardId.OneForOne, CardId.Drones, CardId.Engage, CardId.InfiniteImpermanence, CardId.Assist
        };
        private static readonly int[] ExtraNames =
        {
            CardId.Herald, CardId.Sorrowcat, CardId.Marcher, CardId.CookyWay, CardId.LollipoWay,
            CardId.CupsyWay, CardId.Gravity, CardId.Snatchy, CardId.Kagari, CardId.Elf, CardId.Masquerena,
            CardId.LittleKnight
        };

        // Etude redirects our Link and Synchro materials only while a
        // Bystial is face-up. Discards and sent spells use their own checks.
        private bool BanishMaterials()
        {
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone))
                return true;
            return Enemy.HasInSpellZone(CardId.EtudeOfTheBranded, true, true)
                && Enemy.GetFaceupMonsters().Any(c => c.HasSetcode(0x188))
                && !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private static bool BlocksSpecialSummons(ClientCard c)
        {
            return !c.IsDisabled() && c.IsCode(CardId.FossilDyna, CardId.Kristya, CardId.VanityFiend);
        }

        private bool SpecialSummonsBlocked()
        {
            return Enemy.GetFaceupMonsters().Any(BlocksSpecialSummons);
        }

        // Card data validates the active list, never the order of hidden deck slots. An
        // unfamiliar engine or missing script identity leaves the reactive policy available.
        private Position Observe()
        {
            if (!Bot.DeckTrackingActive || Bot.Hand.Count > 60 || Bot.ExtraDeck.Count > 15
                || Bot.Hand.Any(c => c == null || !MainNames.Contains(c.Id))
                || Bot.ExtraDeck.Any(c => c == null || !ExtraNames.Contains(c.Id)))
                return null;
            var definitions = new Dictionary<int, Unit>();
            var suppressed = new HashSet<int>();
            var deck = new List<int>();
            foreach (int id in MainNames.Concat(ExtraNames).Concat(new[] { CardId.Token }))
            {
                var data = YGOSharp.OCGWrapper.NamedCard.Get(id);
                if (data == null)
                    return null;
                if (MainNames.Contains(id))
                {
                    int n = Bot.GetCardCountInDeck(id);
                    if (n > 3 || n < 0)
                        return null;
                    deck.AddRange(Enumerable.Repeat(id, n));
                }
                if (DefaultCheckWhetherCardIdIsNegated(id))
                    suppressed.Add(id);
                bool link = data.HasType(CardType.Link);
                definitions[id] = new Unit
                {
                    Id = id, Name = id, FaceUp = true, Level = link ? 0 : data.Level,
                    Link = link ? data.Level : 0, Attack = data.Attack, Tuner = data.HasType(CardType.Tuner),
                    Beast = data.Race == (int)CardRace.Beast && data.Attribute == (int)CardAttribute.Light,
                    Effect = data.HasType(CardType.Effect), Direct = true
                };
            }
            if ((Bot.Deck.Count > 0 && deck.Count != Bot.Deck.Count) || !Ways.All(id => definitions[id].Way)
                || definitions[CardId.Snatchy].Link != 1 || Starters.Any(id => !definitions[id].One || !definitions[id].Beast))
                return null;
            var state = new Position
            {
                Printed = definitions, Suppressed = suppressed, Deck = deck,
                Hand = Bot.Hand.Select(c => c.Id).ToList(), Extra = Bot.ExtraDeck.Select(c => c.Id).ToList(),
                Grave = Bot.Graveyard.Select(c => c.Id).ToList(),
                Removed = Bot.Banished.Where(c => c.IsFaceup()).Select(c => c.Id).ToList(),
                Field = new List<Unit>(), Used = new HashSet<int>(_usedTriggers), Extended = new HashSet<int>(_handSpecials),
                Turn = Duel.Turn, Life = Bot.LifePoints, EnemyLife = Enemy.LifePoints,
                EnemyCards = Enemy.GetFieldCount(), EnemyMonsters = Enemy.GetMonsterCount(),
                EnemyBeasts = Enemy.GetFaceupMonsters().Count(c => c.HasRace(CardRace.Beast) && c.HasAttribute(CardAttribute.Light)),
                ThreateningMonster = Enemy.GetFaceupMonsters().Any(c => c.GetAttackPower() >= 2500
                    || (!c.IsDisabled() && (c.IsMonsterDangerous() || c.IsFloodgate() || c.IsMonsterInvincible()))),
                FlipTargets = Enemy.GetFaceupMonsters().Count(c => !c.HasType(CardType.Link | CardType.Token)
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()),
                EnemyArrows = Enemy.GetFaceupMonsters().Aggregate(0, (mask, c) => mask | (c.GetLinkedZones() >> 16)),
                BlockedExtra = (Enemy.MonsterZone[5] != null ? 64 : 0) | (Enemy.MonsterZone[6] != null ? 32 : 0),
                FieldSpell = Bot.HasInSpellZone(CardId.Mignon, true, true) ? CardId.Mignon
                    : Bot.HasInSpellZone(CardId.Acroquey, true, true) ? CardId.Acroquey : 0,
                Normal = !_normalSpent, Summons = _summonCount, Revived = _surpriseRevived, Bounced = _surpriseBounced,
                CatReturned = _catReturned, ElfUsed = _elfUsed, DirectLocked = _directLocked,
                Search = DefaultCheckWhetherBotCanSearch(), Battle = Duel.MainPhase.CanBattlePhase,
                NoGrave = BanishMaterials(),
                NoSpellGrave = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.SpellZone),
                NoHandGrave = DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand),
                NoHandSpellGrave = DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand),
                MignonRecycleUsed = _mignonRecycleUsed,
                GraveLocked = Enemy.HasInSpellZone(CardId.Necrovalley, true, true),
                SkillDrain = Enemy.HasInSpellZone(_CardId.SkillDrain, true, true),
                HeraldCalledNextTurn = HeraldSuppressedNextTurn(),
                NoSpecial = SpecialSummonsBlocked(),
                Maxx = enemyResolvedEffectIdList.Contains(CardId.MaxxC),
                Fuwalos = enemyResolvedEffectIdList.Contains(CardId.Fuwalos),
                Purulia = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia),
                Nyalus = enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus),
                CanLinkElf = Duel.MainPhase.SpecialSummonableCards.Any(c => c.Id == CardId.Elf)
            };
            if (state.Battle && !state.Pressure && state.Grave.Contains(CardId.Herald)
                && state.EnemyMonsters == 2 && state.FlipTargets == 2)
            {
                var defenders = Enemy.GetFaceupMonsters();
                if (defenders.All(c => c.Data != null && !c.IsMonsterInvincible() && !c.IsMonsterDangerous()))
                    state.PairDefense = defenders.Max(c => c.Defense);
            }
            for (int zone = 0; zone < Bot.MonsterZone.Length; zone++)
            {
                ClientCard card = Bot.MonsterZone[zone];
                if (card == null)
                    continue;
                state.Field.Add(new Unit
                {
                    Id = card.Id, Name = card.CurrentCode, Zone = zone, FaceUp = card.IsFaceup(),
                    Tuner = card.IsTuner(), Effect = card.HasType(CardType.Effect), Link = card.LinkCount,
                    Level = card.Type == 0 && card.Data != null ? card.Data.Level : card.Level,
                    Beast = card.HasRace(CardRace.Beast) && card.HasAttribute(CardAttribute.Light),
                    Negated = DefaultCheckWhetherCardIsNegated(card), Arrows = card.GetLinkedZones(),
                    Attack = card.GetAttackPower(), CanAttack = card.IsAttack(), Direct = card != _noDirectAttack,
                    AppliedBoost = state.Mignon && YummyMonster(card.Id)
                        ? 500 * (state.EnemyBeasts + Bot.GetFaceupMonsters().Count(c => c.HasRace(CardRace.Beast)
                            && c.HasAttribute(CardAttribute.Light))) : 0
                });
            }
            return state;
        }

        private static bool YummyMonster(int id)
        {
            return Starters.Contains(id) || Ways.Contains(id) || id == CardId.Snatchy;
        }

        private static Play SummonExtra(int id, params Unit[] materials)
        {
            return new Play(ExecutorType.SpSummon, id, CardLocation.Extra, materials.Select(c => c.Zone).ToArray());
        }

        private static Play Activate(int id, int target = 0)
        {
            return new Play(ExecutorType.Activate, id, CardLocation.Hand) { Target = target };
        }

        private static int Available(IEnumerable<int> cards, params int[] order)
        {
            return order.FirstOrDefault(cards.Contains);
        }

        // Generate profitable lines, not every legally interchangeable ordering. A live
        // offer is still required for the first action. Later actions are hypotheses.
        private static IEnumerable<Play> Lines(Position s)
        {
            var ones = s.Field.Where(c => c.One).ToList();
            var ways = s.Field.Where(c => c.Way).ToList();
            var links = s.Field.Where(c => c.FaceUp && c.Link == 1).ToList();
            bool herald = s.Has(CardId.Herald);
            bool elf = s.Has(CardId.Elf);
            bool ip = s.Has(CardId.Masquerena);
            bool fresh = !s.Used.Contains(CardId.CupsyWay) && s.Search && s.Deck.Count(Starters.Contains) >= 2;
            bool canClimb = !herald && s.Extra.Contains(CardId.Herald) && ways.Count > 0 && ones.Count >= 2;
            bool revive = !s.Revived && s.Hand.Contains(CardId.Surprise) && !s.GraveLocked && s.Room > 0;
            bool recover = revive && s.Grave.Contains(CardId.Marshmao) && !s.Used.Contains(CardId.Marshmao);
            bool damage = s.Battle && s.Mignon && s.Room > 0;
            bool lollipo = !s.Used.Contains(CardId.LollipoWay) && s.Extra.Contains(CardId.LollipoWay);
            Unit token = ones.FirstOrDefault(c => c.Id == CardId.Token);
            if (!s.NoSpecial && s.Room == 5 && s.Extra.Contains(CardId.Kagari) && s.Search
                && !s.Hand.Contains(CardId.Drones) && s.Hand.Contains(CardId.Engage) && s.Deck.Contains(CardId.Drones))
                yield return Activate(CardId.Engage, CardId.Drones);
            if (!s.NoSpecial && s.Room == 5 && s.Hand.Contains(CardId.Drones)
                && (links.Count > 0 || s.Extra.Contains(CardId.Kagari)))
                yield return Activate(CardId.Drones);
            if (!s.NoSpecial && token.Id != 0 && !s.Used.Contains(CardId.Kagari) && s.Extra.Contains(CardId.Kagari))
                yield return SummonExtra(CardId.Kagari, token);

            if (!s.NoSpecial && s.Mignon && links.Count != 0 && s.Room > 0 && !s.GraveLocked
                && !s.Used.Contains(CardId.Mignon))
            {
                int target = Available(s.Grave, Starters);
                if (target != 0)
                    yield return new Play(ExecutorType.Activate, CardId.Mignon, CardLocation.SpellZone) { Target = target };
            }
            // Sorrowcat returns a different Synchro before reviving itself.
            // A spent Herald can therefore be the target and the next summon.
            bool heraldAvailable = s.Extra.Contains(CardId.Herald);
            bool canReturnCat = !s.CatReturned && !s.GraveLocked && !s.Suppressed.Contains(CardId.Sorrowcat);
            int recycle = canReturnCat && (heraldAvailable || s.Grave.Contains(CardId.Herald))
                ? Available(s.Grave, SorrowcatTargets) : 0;
            bool catClimb = s.Has(CardId.Gravity) && !herald && ones.Count > 0
                && ((s.Has(CardId.Sorrowcat) && heraldAvailable) || (s.Grave.Contains(CardId.Sorrowcat) && recycle != 0));
            if (!s.NoSpecial && !catClimb && links.Count > 0 && ones.Count > 0)
            {
                Unit link = links.OrderBy(c => Rank(c.Id, new[] { CardId.Kagari, CardId.Gravity, CardId.Snatchy })).First();
                Unit one = token.Id != 0 ? token : ones.OrderBy(c => Rank(c.Id, Starters)).First();
                if (fresh && !s.Has(CardId.CupsyWay) && s.Extra.Contains(CardId.CupsyWay))
                    yield return SummonExtra(CardId.CupsyWay, link, one);
                int stored = s.Grave.Count(YummyMonster) + (s.NoGrave ? 0
                    : (YummyMonster(link.Id) ? 1 : 0) + (YummyMonster(one.Id) ? 1 : 0));
                if (lollipo && !s.Has(CardId.LollipoWay) && stored >= 2 && !s.GraveLocked && s.Room >= 2)
                    yield return SummonExtra(CardId.LollipoWay, link, one);
                if (!s.Used.Contains(CardId.CookyWay) && s.Extra.Contains(CardId.CookyWay)
                    && (s.FlipTargets > 0 || (!herald && !fresh && !lollipo && stored >= 2)))
                    yield return SummonExtra(CardId.CookyWay, link, one);
            }

            if (!s.NoSpecial && s.Room > 0 && !ip)
            {
                foreach (int id in Starters)
                {
                    if (!s.Hand.Contains(id) || s.Extended.Contains(id))
                        continue;
                    if (id == CardId.Marshmao)
                    {
                        if (s.Field.All(c => c.FaceUp && c.Beast) && !s.Has(id)
                            && (s.Field.Count == 0 || (ways.Count > 0 && ones.Count < 2)
                                || (links.Count > 0 && ones.Count == 0) || damage))
                            yield return Activate(id);
                        continue;
                    }
                    if (ways.Count == 0 && links.Count == 0)
                        continue;
                    if (herald)
                    {
                        bool rescue = id == CardId.Cupsy && !s.NoGrave && !s.Pressure && !s.GraveLocked && !elf
                            && s.CanLinkElf && !s.Suppressed.Contains(CardId.Elf)
                            && ways.Any(c => c.Id == CardId.LollipoWay && c.Negated);
                        if (!recover && ones.Count == 0 && (rescue || (elf && ways.Count != 0 && s.Extra.Contains(CardId.Masquerena))
                            || (lollipo && (links.Count > 0 || (s.Has(CardId.CupsyWay) && s.Extra.Contains(CardId.Snatchy)))) || damage))
                            yield return new Play(ExecutorType.SpSummon, id, CardLocation.Hand);
                    }
                    else if (damage || (ones.Count == 0 && links.Count != 0)
                        || (!elf && !s.Has(CardId.Marcher) && ways.Count != 0 && (ones.Count == 0
                            || (ones.Count == 1 && (s.Has(CardId.Marshmao) || !s.Hand.Contains(CardId.Marshmao))))))
                        yield return new Play(ExecutorType.SpSummon, id, CardLocation.Hand);
                }
            }

            if (!s.NoSpecial && ways.Count > 0 && ones.Count > 0)
            {
                Unit way = ways.OrderBy(c => c.Id == CardId.LollipoWay ? 0 : 1).First();
                Unit partner = ones.OrderBy(c => Rank(c.Id, elf
                    ? new[] { CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Cupsy }
                    : new[] { CardId.Cooky, CardId.Cupsy, CardId.Lollipo, CardId.Marshmao })).First();
                // A changed level or Tuner flag excludes a Beast from the Synchro
                // line. Elf can still use that Beast alongside a Level 2 Way.
                Unit mao = s.Field.FirstOrDefault(c => c.FaceUp && c.Id == CardId.Marshmao);
                bool keepCupsy = !herald && way.Id == CardId.CupsyWay && ones.Any(c => c.Id == CardId.Cupsy)
                    && !s.Grave.Contains(CardId.Kagari) && s.Mignon && s.Extra.Contains(CardId.Snatchy) && lollipo;
                bool elfFirst = keepCupsy && ones.Any(c => c.Id == CardId.Marshmao);
                bool changedMao = keepCupsy && mao.Id != 0 && !mao.One && s.CanLinkElf;
                if (!elf && !s.Has(CardId.Marcher) && s.Extra.Contains(CardId.Elf)
                    && (elfFirst || changedMao || (way.Id == CardId.LollipoWay && !canClimb)))
                {
                    Unit spare = elfFirst || changedMao ? mao
                        : ones.OrderBy(c => Rank(c.Id, Starters)).First();
                    yield return SummonExtra(CardId.Elf, way, spare);
                }
                if (!ip && s.Extra.Contains(CardId.Masquerena) && s.Extra.Contains(CardId.LittleKnight)
                    && ((elf && herald) || (!s.Search && links.Count > 0 && way.Id == CardId.LollipoWay))
                    && !(s.FlipTargets > 0 && links.Count > 0 && s.Extra.Contains(CardId.CookyWay)))
                    yield return SummonExtra(CardId.Masquerena, way, ones.OrderBy(c => c.Id == CardId.Marshmao ? 0 : 1).First());
                // Only Sorrowcat can recover Herald from the GY. Save the
                // second Level 1 to Synchro with Sorrowcat after Gravity.
                Unit catWay = ways.FirstOrDefault(c => c.Zone >= 5 && c.Id == CardId.CupsyWay);
                if (catWay.Id == 0)
                    catWay = way;
                bool cat = catWay.Id == CardId.CupsyWay && !herald && ones.Count >= 2 && canReturnCat && !s.NoGrave
                    && s.Extra.Contains(CardId.Gravity) && s.Extra.Contains(CardId.Sorrowcat)
                    && s.BlockedExtra != 96 && s.Field.All(c => c.Zone < 5 || c.Zone == catWay.Zone)
                    && (heraldAvailable ? s.Hand.Contains(CardId.Surprise)
                        && (!s.Extra.Contains(CardId.Marcher) || RecycleWay(s)) : recycle == CardId.Herald);
                if (cat)
                    yield return SummonExtra(CardId.Sorrowcat, catWay, partner);
                if (canClimb)
                {
                    // Without another revival, linking first keeps Cupsy available for
                    // Lollipo Way. Marcher first would spend it to return a disabled Way.
                    bool reserveCupsy = elfFirst && !cat && !revive && s.CanLinkElf && !s.GraveLocked
                        && !s.NoGrave && !s.Pressure && !s.Suppressed.Contains(CardId.Elf);
                    if (s.Extra.Contains(CardId.Marcher) && !reserveCupsy)
                        yield return SummonExtra(CardId.Marcher, way, partner);
                    if (!s.HeraldCalledNextTurn)
                        yield return SummonExtra(CardId.Herald, way, ones[0], ones[1]);
                }
            }

            Unit tuner = s.Field.FirstOrDefault(c => c.FaceUp && c.Tuner && c.Level == 3
                && (c.Id == CardId.Marcher || c.Id == CardId.Sorrowcat));
            if (!s.NoSpecial && !herald && ones.Count > 0)
            {
                if (tuner.Id == CardId.Sorrowcat && tuner.Zone >= 5 && s.Extra.Contains(CardId.Gravity)
                    && !s.NoGrave && recycle != 0)
                    yield return SummonExtra(CardId.Gravity, tuner);
                if (tuner.Id != 0 && heraldAvailable && !s.HeraldCalledNextTurn)
                    yield return SummonExtra(CardId.Herald, tuner, ones.OrderBy(c => c.Id == CardId.Marshmao ? 0 : 1).First());
                if (s.Grave.Contains(CardId.Sorrowcat) && recycle != 0 && s.Room > 0)
                    yield return new Play(ExecutorType.Activate, CardId.Sorrowcat, CardLocation.Grave)
                        { Target = recycle };
            }

            bool freeExtension = ways.Count > 0 && s.Hand.Any(i => Starters.Contains(i)
                && !s.Extended.Contains(i) && (i != CardId.Marshmao || s.Field.All(c => c.FaceUp && c.Beast)));
            bool drollBoard = !s.Search && (ip || (links.Count > 0 && s.Has(CardId.LollipoWay)));
            if (!s.NoSpecial && !catClimb && !drollBoard && (!freeExtension || recover) && revive && s.Grave.Any(Starters.Contains)
                && !(s.Grave.Contains(CardId.Kagari) && s.Has(CardId.CupsyWay) && !s.Used.Contains(CardId.Snatchy))
                && ((recover && (herald || tuner.Id != 0)) || (ones.Count == 0 && !ip
                    && (links.Count > 0 || ways.Count > 0 || tuner.Id != 0 || s.Field.Count == 0))))
                yield return new Play(ExecutorType.Activate, CardId.Surprise, CardLocation.Hand)
                    { Target = Available(s.Grave, CardId.Marshmao, CardId.Cupsy, CardId.Cooky, CardId.Lollipo), Option = 2 };

            if (!s.NoSpecial && links.Count == 0 && tuner.Id == 0 && !ip && s.Extra.Contains(CardId.Snatchy))
            {
                Unit cup = ways.FirstOrDefault(c => c.Id == CardId.CupsyWay && c.Beast);
                bool mignon = s.Mignon || s.Hand.Contains(CardId.Mignon)
                    || (!s.Used.Contains(CardId.Snatchy) && s.Deck.Contains(CardId.Mignon));
                if (!canClimb && cup.Id != 0 && lollipo && (ones.Count > 0 || (!s.Used.Contains(CardId.Mignon)
                    && mignon && !s.GraveLocked && s.Grave.Any(Starters.Contains))))
                    yield return SummonExtra(CardId.Snatchy, cup);
                if (ways.Count == 0 && (!herald || fresh) && ones.Any(c => c.Beast) && (fresh || lollipo || s.FlipTargets > 0))
                    yield return SummonExtra(CardId.Snatchy, ones.Where(c => c.Beast).OrderBy(c => Rank(c.Id, Starters)).First());
            }
            if (!s.NoSpecial && !ip && !herald && !elf && s.EnemyCards > 0 && s.Extra.Contains(CardId.LittleKnight))
            {
                Unit body = s.Field.FirstOrDefault(c => c.FaceUp && c.Effect && (c.Way || c.Id == CardId.Snatchy));
                if (body.Id != 0 && ones.Any(c => c.Effect))
                    yield return SummonExtra(CardId.LittleKnight, body, ones.First(c => c.Effect));
            }
            // After Kagari is bounced, the DARK Warrior Token can still pair
            // with Snatchy, but only a LIGHT Beast can make that Link.
            bool strandedToken = token.Id != 0 && s.Field.Count == 1 && s.Used.Contains(CardId.Kagari)
                && !s.NoSpecial && s.Extra.Contains(CardId.Snatchy)
                && (s.BlockedExtra != 96 || (s.EnemyArrows & Zones.MainMonsterZones & ~(1 << token.Zone)) != 0);
            if (s.Normal && s.Room > 0 && (damage || strandedToken
                || (ones.Count == 0 && (!(herald || elf || ip) || (fresh && ways.Count == 0)))))
            {
                foreach (int id in Starters)
                    if (s.Hand.Contains(id))
                        yield return new Play(ExecutorType.Summon, id, CardLocation.Hand);
            }
            if (!s.NoSpecial && !s.NoHandGrave && !herald && s.Room > 0 && s.Hand.Contains(CardId.OneForOne)
                && (ones.Count == 0 || strandedToken) && s.Deck.Any(Starters.Contains))
            {
                int cost = Available(s.Hand, CardId.Fuwalos, CardId.Lollipo, CardId.Marshmao, CardId.Nibiru,
                    CardId.Cooky, CardId.EffectVeiler, CardId.AshBlossomJoyousSpring, CardId.MaxxC);
                if (cost != 0)
                    yield return new Play(ExecutorType.Activate, CardId.OneForOne, CardLocation.Hand)
                        { Cost = cost, Target = Available(s.Deck, Starters) };
            }
        }

        // When Herald strands a send-to-grave hand trap and there is no other
        // engine card, put Cupsy Way back and retain Marcher for the next turn.
        private static bool RecycleWay(Position s)
        {
            return s.Grave.Contains(CardId.Snatchy) && !s.Grave.Contains(CardId.Kagari)
                && (!s.Mignon || (!s.Hand.Any(Starters.Contains) && !s.Hand.Contains(CardId.CalledByTheGrave)
                    && s.Hand.Any(id => id == CardId.MaxxC || id == CardId.EffectVeiler) && s.EnemyCards == 0));
        }

        private static void Send(Position s, int id, bool banish)
        {
            if (id != CardId.Token)
                (banish ? s.Removed : s.Grave).Add(id);
        }

        private static bool Place(Position s, int id, CardLocation from, bool disabled = false, bool direct = true)
        {
            Unit card = s.Printed[id];
            bool extra = from == CardLocation.Extra;
            bool link = extra && card.Link != 0;
            int arrows = s.Field.Aggregate(s.EnemyArrows, (mask, c) => mask | c.Arrows);
            bool emz = extra && !s.Field.Any(c => c.Zone >= 5) && s.BlockedExtra != 96;
            int zone = -1;
            if (emz && (link || id == CardId.Sorrowcat))
                zone = (s.BlockedExtra & 32) == 0 ? 5 : 6;
            else
            {
                bool shield = id == CardId.Herald || id == CardId.Masquerena || (s.Has(CardId.Elf) && Ways.Contains(id));
                foreach (int candidate in shield ? new[] { 2, 0, 4, 1, 3 } : new[] { 1, 3, 4, 0, 2 })
                {
                    if ((!link || (arrows & (1 << candidate)) != 0) && !s.Field.Any(c => c.Zone == candidate))
                    {
                        zone = candidate;
                        break;
                    }
                }
            }
            if (zone < 0)
                return false;
            card.Zone = zone;
            card.Negated = disabled || s.Suppressed.Contains(id) || s.SkillDrain;
            card.Direct = direct;
            card.CanAttack = card.Link > 0 || (s.Battle && id != CardId.Herald && id != CardId.Marcher && id != CardId.Token);
            if (zone >= 5)
            {
                if (id == CardId.Elf || id == CardId.Masquerena)
                    card.Arrows = zone == 5 ? 5 : 20;
                if (id == CardId.Snatchy)
                    card.Arrows = zone == 5 ? 2 : 8;
            }
            s.Field.Add(card);
            s.Summons++;
            if (s.Summons == 5 && !s.Live(CardId.Herald))
                s.Risk += s.Hand.Contains(CardId.Surprise) && !s.Revived ? 4 : 12;
            if (from != 0)
            {
                if (s.Maxx)
                    s.Draws++;
                if ((s.Fuwalos && (extra || from == CardLocation.Deck)) || (s.Nyalus && from == CardLocation.Grave))
                    s.Draws++;
            }
            if (s.Purulia && (from == 0 || from == CardLocation.Hand))
                s.Draws++;
            return true;
        }

        private static int DiscardPrice(Position s, int id)
        {
            if (s.Hand.Count(i => i == id) > 1)
                return 0;
            if (id == CardId.Surprise || (id == CardId.Cupsy && !s.Used.Contains(id)))
                return 100;
            if (id == CardId.Marshmao)
                return 80;
            if (id == CardId.EffectVeiler)
                return 14;
            if (id == CardId.MaxxC)
                return 17;
            if (Starters.Contains(id))
                return s.Hand.Any(h => h != id && h != CardId.Marshmao && Starters.Contains(h)) ? 5 : 90;
            // A spare Mignon can restock both spent Snatchys once the last
            // copy leaves the Extra Deck. Its revival has a separate limit.
            if (id == CardId.Mignon && s.Mignon && !s.MignonRecycleUsed && !s.GraveLocked
                && !s.NoHandSpellGrave && !s.Suppressed.Contains(id) && s.Grave.Count(i => i == CardId.Snatchy) >= 2)
                return 9;
            if (id == CardId.Engage || id == CardId.Drones || id == CardId.Mignon || id == CardId.Acroquey
                || id == CardId.Assist || id == CardId.Fuwalos || id == CardId.OneForOne)
                return 10;
            return 20;
        }

        private static bool AddSearchPair(Position s, Play action)
        {
            var order = new List<int>();
            if (!s.Used.Contains(CardId.Cupsy) && !s.Hand.Contains(CardId.Cupsy) && !s.Hand.Contains(CardId.Surprise))
                order.Add(CardId.Cupsy);
            if (!s.Hand.Contains(CardId.Marshmao) && !s.Has(CardId.Marshmao))
                order.Add(CardId.Marshmao);
            order.AddRange(new[] { CardId.Cooky, CardId.Lollipo, CardId.Cupsy, CardId.Marshmao }.Where(i => !s.Hand.Contains(i)));
            var first = s.Deck.Where(Starters.Contains).OrderBy(id => order.Contains(id) ? order.IndexOf(id) : order.Count).ToList();
            var pair = first.Distinct().Concat(first.Skip(1)).Take(2).ToList();
            if (pair.Count != 2)
                return false;
            action.Target = pair[0];
            action.Second = pair[1];
            foreach (int id in pair)
            {
                s.Deck.Remove(id);
                s.Hand.Add(id);
            }
            bool preserve = s.Turn == 1 && s.Hand.Contains(CardId.Surprise) && s.Hand.Contains(CardId.Marshmao)
                && s.Hand.Contains(CardId.Cooky) && s.Grave.Contains(CardId.Cupsy) && !s.NoHandGrave && !s.Revived
                && !s.Used.Contains(CardId.LollipoWay) && !s.Used.Contains(CardId.Marshmao)
                && new[] { CardId.Snatchy, CardId.LollipoWay, CardId.Marcher, CardId.Herald, CardId.Elf }.All(s.Extra.Contains)
                && s.Hand.Distinct().Count() == s.Hand.Count && s.Hand.All(id => id == CardId.Cooky || id == CardId.Surprise
                    || id == CardId.Marshmao || id == CardId.AshBlossomJoyousSpring || id == CardId.InfiniteImpermanence
                    || id == CardId.Nibiru || id == CardId.CalledByTheGrave);
            action.Cost = preserve ? CardId.Marshmao : s.Hand.OrderBy(id => DiscardPrice(s, id)).First();
            s.Hand.Remove(action.Cost);
            Send(s, action.Cost, action.Cost == CardId.Mignon ? s.NoHandSpellGrave
                : s.NoHandGrave || (s.Live(CardId.Herald) && s.Printed[action.Cost].Effect));
            return true;
        }

        // Include only deterministic, optional triggers that we intend to take. Unknown
        // draws never supply a named cost or material. Reconciliation catches negations.
        private static bool Trigger(Position s, Play action, int id)
        {
            if (!s.Live(id) || s.Used.Contains(id))
                return true;
            if (id == CardId.Cupsy && s.Search)
            {
                int target = s.Hand.Contains(CardId.Surprise)
                    ? Available(s.Deck, s.Hand.Contains(CardId.Marshmao) ? CardId.Cooky : CardId.Marshmao,
                        CardId.Lollipo, CardId.Assist, CardId.Surprise)
                    : Available(s.Deck, CardId.Surprise, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Mignon);
                if (target != 0 && s.Deck.Remove(target))
                {
                    s.Used.Add(id);
                    s.Hand.Add(target);
                }
            }
            if (id == CardId.Marshmao && !s.GraveLocked && s.Grave.Remove(CardId.Surprise))
            {
                s.Used.Add(id);
                s.Hand.Add(CardId.Surprise);
            }
            if (id == CardId.Kagari && !s.GraveLocked && s.Grave.Remove(CardId.Drones))
                s.Hand.Add(CardId.Drones);
            if (id == CardId.Snatchy && !s.Mignon)
            {
                int field = Available(s.Deck.Concat(s.Hand), CardId.Mignon, CardId.Acroquey);
                if (field != 0 && field != s.FieldSpell)
                {
                    if (!s.Deck.Remove(field))
                        s.Hand.Remove(field);
                    if (s.FieldSpell != 0)
                        s.Grave.Add(s.FieldSpell);
                    s.FieldSpell = field;
                    s.Used.Add(id);
                }
            }
            if (action.From != CardLocation.Extra)
                return true;
            if (id == CardId.CupsyWay && s.Search)
            {
                if (!AddSearchPair(s, action))
                    return false;
                s.Used.Add(id);
            }
            if (id == CardId.LollipoWay && !s.GraveLocked)
            {
                bool striker = s.Grave.Contains(CardId.Kagari) && s.Has(CardId.Herald) && !s.Revived;
                int[] order = striker
                    ? new[] { CardId.Cupsy, CardId.Snatchy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao }
                    : new[] { CardId.Cupsy, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Snatchy };
                var names = s.Grave.Where(YummyMonster).OrderBy(i => Rank(i, order)).ToList();
                var pair = names.Distinct().Concat(names.Skip(1)).Take(2).ToList();
                if (pair.Count != 2 || s.Room < 2)
                    return false;
                action.Target = pair[0];
                action.Second = pair[1];
                int before = s.Draws;
                foreach (int target in pair)
                {
                    s.Grave.Remove(target);
                    if (!Place(s, target, CardLocation.Grave, true))
                        return false;
                }
                // Both summons belong to one event for Maxx "C" and Nyalus.
                s.Draws = before + (s.Draws - before) / 2;
                s.Used.Add(id);
            }
            if (id == CardId.Marcher && !s.GraveLocked && s.Room > 0)
            {
                int target = Available(s.Grave, CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay);
                if (target != 0 && s.Grave.Remove(target))
                {
                    action.Target = target;
                    s.Used.Add(id);
                    return Place(s, target, CardLocation.Grave, true);
                }
            }
            if (id == CardId.Elf && !s.ElfUsed && !s.GraveLocked && s.Room > 0)
            {
                int target = Available(s.Grave, CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay);
                if (target != 0 && s.Grave.Remove(target))
                {
                    s.ElfUsed = true;
                    if (!Place(s, target, CardLocation.Grave))
                        return false;
                }
            }
            if (id == CardId.CookyWay && s.FlipTargets > 0)
            {
                s.Breaks += Math.Min(2, s.FlipTargets);
                s.FlipTargets = Math.Max(0, s.FlipTargets - 2);
                s.Used.Add(id);
            }
            if (id == CardId.LittleKnight && s.EnemyCards > 0)
            {
                s.Breaks++;
                s.EnemyCards--;
                s.DirectLocked = true;
            }
            if (Ways.Contains(id) && s.FieldSpell == CardId.Acroquey && s.EnemyCards > 0 && s.Used.Add(CardId.Acroquey))
            {
                s.Breaks++;
                s.EnemyCards--;
            }
            return true;
        }

        private static Position Apply(Position before, Play play)
        {
            Position s = before.Copy();
            int id = play.Id;
            if (play.From == CardLocation.Extra)
            {
                if (!s.Extra.Remove(id))
                    return null;
                foreach (int zone in play.Materials)
                {
                    int index = s.Field.FindIndex(c => c.Zone == zone);
                    if (index < 0)
                        return null;
                    Unit material = s.Field[index];
                    s.Field.RemoveAt(index);
                    Send(s, material.Id, s.NoGrave || (material.Id == CardId.Sorrowcat && s.CatReturned));
                }
                if (!Place(s, id, CardLocation.Extra) || !Trigger(s, play, id))
                    return null;
                return s;
            }
            if (play.From == CardLocation.Hand && !s.Hand.Remove(id))
                return null;
            if (Starters.Contains(id))
            {
                bool normal = play.Kind == ExecutorType.Summon;
                if (normal)
                    s.Normal = false;
                else
                    s.Extended.Add(id);
                if (!Place(s, id, normal ? 0 : CardLocation.Hand) || !Trigger(s, play, id))
                    return null;
            }
            else if (id == CardId.Mignon)
            {
                s.Used.Add(id);
                if (!s.Grave.Remove(play.Target) || !Place(s, play.Target, CardLocation.Grave) || !Trigger(s, play, play.Target))
                    return null;
            }
            else if (id == CardId.Sorrowcat)
            {
                if (!s.Grave.Remove(play.Target) || !s.Grave.Remove(id) || !Place(s, id, CardLocation.Grave))
                    return null;
                s.Extra.Add(play.Target);
                s.CatReturned = true;
            }
            else
            {
                if (id == CardId.Engage)
                {
                    if (!s.Deck.Remove(play.Target))
                        return null;
                    s.Hand.Add(play.Target);
                }
                if (id == CardId.Drones && !Place(s, CardId.Token, CardLocation.SpellZone))
                    return null;
                if (id == CardId.Surprise)
                {
                    if (!s.Grave.Remove(play.Target) || !Place(s, play.Target, CardLocation.Grave, false, false))
                        return null;
                    s.Revived = true;
                }
                if (id == CardId.OneForOne)
                {
                    if (!s.Hand.Remove(play.Cost) || !s.Deck.Remove(play.Target) || !Place(s, play.Target, CardLocation.Deck))
                        return null;
                    s.Grave.Add(play.Cost);
                }
                Send(s, id, s.NoSpellGrave);
                if ((id == CardId.OneForOne || id == CardId.Surprise) && !Trigger(s, play, play.Target))
                    return null;
            }
            return s;
        }

        private static int Evaluate(Position s)
        {
            bool herald = s.Live(CardId.Herald);
            bool spare = s.Hand.Any(Starters.Contains);
            int score = s.Breaks * 75 - s.Risk - s.Draws * 74 + (s.Normal && spare ? 18 : 0);
            score += s.Field.Count * 9 + (s.Mignon ? 14 : 0);
            score += s.Hand.Count(i => i == CardId.Nibiru || i == CardId.AshBlossomJoyousSpring
                || i == CardId.InfiniteImpermanence || i == CardId.CalledByTheGrave) * 13;
            score += spare ? 6 : 0;
            if (s.Hand.Contains(CardId.Surprise))
                score += !s.Revived && s.Grave.Any(YummyMonster) ? 26 : 13;
            if (herald)
                score += 156;
            if (s.Live(CardId.Elf))
                score += 56 + (herald ? 36 : 0) + (s.Grave.Any(Ways.Contains) ? 20 : 0);
            if (s.Live(CardId.Masquerena) && s.Extra.Contains(CardId.LittleKnight))
                score += s.Field.Any(c => c.Effect && c.Id != CardId.Masquerena && c.Id != CardId.Herald) ? 89 : 12;
            if (s.Live(CardId.LittleKnight))
                score += 52;
            if (s.Field.Any(c => c.Way && !c.Negated))
                score += s.Grave.Any(YummyMonster) && !s.GraveLocked ? 48 : 16;
            if (s.Live(CardId.Snatchy) && s.Field.Any(c => c.One) && s.Life > 100 && s.Extra.Any(Ways.Contains))
                score += s.Pressure ? 95 : 28;
            // After Cooky Way flips both monsters, clearing them in either order
            // beats recycling Herald at the cost of the second attack. Surprise
            // only prevents direct attacks, and face-down Beasts lose Mignon's boost.
            if (s.PairDefense >= 0 && s.FlipTargets == 0)
            {
                int boost = s.Mignon ? 500 * s.Field.Count(c => c.Beast && c.FaceUp) : 0;
                if (s.Field.Count(c => c.FaceUp && c.CanAttack
                    && c.Attack + (YummyMonster(c.Id) ? boost - c.AppliedBoost : 0) > s.PairDefense) >= 2)
                    score += 220;
            }
            if (s.Battle && !s.DirectLocked && s.EnemyMonsters == 0)
            {
                int boost = s.Mignon ? 500 * (s.EnemyBeasts + s.Field.Count(c => c.Beast && c.FaceUp)) : 0;
                int damage = s.Field.Where(c => c.CanAttack && c.Direct && c.FaceUp).Sum(c => c.Attack
                    + (YummyMonster(c.Id) ? boost - c.AppliedBoost : 0));
                score += damage >= s.EnemyLife ? 2000 : damage / 100;
            }
            return score;
        }

        // Tie-break comparable end boards by what remains if the first response fails.
        private static int Resilience(Position s, Play play)
        {
            if (play.Id == CardId.Drones || play.Id == CardId.Engage)
                return s.Normal && s.Hand.Any(Starters.Contains) ? 85 : 15;
            // The fifth summon opens the Nibiru window. Cupsy's search can still
            // resolve after a tribute and leave Surprise plus the normal summon.
            if (s.Has(CardId.CupsyWay) && s.Summons >= 4 && s.Search && !s.Used.Contains(CardId.Cupsy)
                && s.Hand.Contains(CardId.Cupsy) && !s.Extended.Contains(CardId.Cupsy)
                && !s.Suppressed.Contains(CardId.Cupsy) && !s.Hand.Contains(CardId.Surprise) && s.Deck.Contains(CardId.Surprise))
            {
                if (play.Id == CardId.Cupsy && play.Kind == ExecutorType.SpSummon)
                    return 54;
                if (play.Id == CardId.Marshmao)
                    return -24;
            }
            // A live Cupsy can secure Surprise before any special summon. A negated
            // search still leaves Marshmao in hand for the next legal window.
            if (s.Field.Count == 0 && s.Search && !s.Pressure && !s.Suppressed.Contains(CardId.Cupsy)
                && s.Deck.Contains(CardId.Surprise) && !s.Hand.Contains(CardId.Surprise) && s.Normal)
            {
                if (play.Id == CardId.Cupsy && play.Kind == ExecutorType.Summon)
                    return 55;
                if (play.Id == CardId.Marshmao && s.Hand.Contains(CardId.Cupsy))
                    return -45;
            }
            if (play.Id == CardId.Masquerena && !s.Search)
                return 45;
            // Reviving Marshmao recovers the just-spent spell. Keep Mignon free
            // for Cupsy, and a second Beast for the battle push after a thin start.
            if (play.Id == CardId.Surprise && play.Target == CardId.Marshmao && s.Battle && !s.Pressure
                && s.Mignon && !s.Used.Contains(CardId.Mignon) && s.Grave.Contains(CardId.Cupsy)
                && s.Has(CardId.CupsyWay) && !s.Used.Contains(CardId.Marshmao) && !s.Suppressed.Contains(CardId.Marshmao)
                && !s.SkillDrain && !s.NoSpellGrave && s.Room >= 2 && !s.Hand.Any(Starters.Contains))
                return 50;
            if (play.Id == CardId.Mignon)
                return 32;
            if (play.Id == CardId.Sorrowcat || play.Id == CardId.Gravity)
                return 94;
            if (play.Id == CardId.Elf && s.Has(CardId.CupsyWay) && !RecycleWay(s))
                return 80;
            if (play.Id == CardId.CupsyWay)
            {
                // A lone modest obstacle can usually be beaten in battle. Searching
                // two names while we can still extend is worth more than flipping it.
                bool rebuild = s.Battle && s.EnemyMonsters == 1 && !s.ThreateningMonster && !s.Pressure
                    && !s.SkillDrain && !s.Suppressed.Contains(CardId.CupsyWay) && s.Room >= 1
                    && s.Hand.Count(Starters.Contains) <= 1;
                return rebuild ? 97 : 40;
            }
            if (play.Id == CardId.Marcher)
                return 25;
            if (play.Id == CardId.Herald && s.Has(CardId.Sorrowcat) && s.Has(CardId.Gravity))
                return 48;
            if (play.Id == CardId.OneForOne)
                return -12;
            if (play.Id == CardId.Cupsy && !s.Used.Contains(CardId.Cupsy) && s.Search)
                return 10;
            return 0;
        }

        private sealed class Branch
        {
            public Position Board, FirstResult;
            public Play First;
            public int Value, Safety;
        }

        // One clock includes waiting for a slot, reading the client, matching and all
        // search depths. We retain at most 48 candidate positions and six frontier
        // positions, with no parent lists or persistent transposition cache.
        private Decision Plan(MainPhase packet)
        {
            const int limitMs = 110, maxNodes = 320, maxDepth = 14, width = 6, maxCandidates = 48;
            var watch = Stopwatch.StartNew();
            // The previous packet cannot own any more prompts, even if
            // this search fails to acquire a slot or observe a new board.
            Position prior = _expected;
            _expected = null;
            _pending = null;
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
            {
                budget.CancelAfter(limitMs);
                bool entered = false;
                try
                {
                    entered = SearchSlots.Wait(Math.Max(0, limitMs - (int)watch.ElapsedMilliseconds), budget.Token);
                    if (!entered || budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                        return null;
                    Position root = Observe();
                    if (root == null || budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                        return null;
                    if (prior != null && !prior.Reconciles(root))
                        _divergences++;
                    _searchCount++;
                    var offers = ReadOffers(packet);
                    var best = new Decision { Score = Evaluate(root) };
                    var frontier = new List<Branch> { new Branch { Board = root } };
                    int nodes = 0;
                    for (int d = 0; d < maxDepth && frontier.Count > 0 && nodes < maxNodes; d++)
                    {
                        var next = new List<Branch>();
                        foreach (Branch branch in frontier)
                        {
                            foreach (Play play in Lines(branch.Board))
                            {
                                if (budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs)
                                    return null;
                                if (d == 0 && !offers.Any(o => Matches(play, o)))
                                    continue;
                                if (nodes++ >= maxNodes || next.Count >= maxCandidates)
                                    break;
                                Position after = Apply(branch.Board, play);
                                if (after == null)
                                    continue;
                                if (d == 0)
                                    best.Alternatives++;
                                var candidate = new Branch
                                {
                                    Board = after, First = branch.First ?? play, FirstResult = branch.FirstResult ?? after,
                                    Safety = d == 0 ? Resilience(root, play) : branch.Safety
                                };
                                candidate.Value = Evaluate(after) + candidate.Safety;
                                next.Add(candidate);
                                bool stop = root.Pressure || (root.Live(CardId.Herald) && root.Live(CardId.Elf))
                                    || (root.Battle && !root.DirectLocked && root.EnemyMonsters == 0);
                                if ((best.First == null && !stop) || candidate.Value > best.Score)
                                {
                                    best.Score = candidate.Value;
                                    best.First = candidate.First;
                                    best.After = candidate.FirstResult;
                                    best.Depth = d + 1;
                                }
                            }
                            if (nodes >= maxNodes || next.Count >= maxCandidates)
                                break;
                        }
                        frontier = next.OrderByDescending(n => n.Value).Take(width).ToList();
                    }
                    if (best.First != null)
                        best.Match = offers.FirstOrDefault(o => Matches(best.First, o));
                    _alternatives = best.Alternatives;
                    _depth = best.Depth;
                    return budget.IsCancellationRequested || watch.ElapsedMilliseconds >= limitMs ? null : best;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered)
                        SearchSlots.Release();
                }
            }
        }

        private List<Offer> ReadOffers(MainPhase main)
        {
            var offers = new List<Offer>();
            foreach (ClientCard c in main.SummonableCards)
                offers.Add(new Offer { Card = c, Id = c.Id, Controller = c.Controller, From = c.Location, Kind = ExecutorType.Summon, Description = -1 });
            foreach (ClientCard c in main.SpecialSummonableCards)
                offers.Add(new Offer { Card = c, Id = c.Id, Controller = c.Controller, From = c.Location, Kind = ExecutorType.SpSummon, Description = -1 });
            for (int i = 0; i < main.ActivableCards.Count && i < main.ActivableDescs.Count; ++i)
            {
                ClientCard c = main.ActivableCards[i];
                if (!DefaultCheckWhetherCardIsNegated(c))
                    offers.Add(new Offer { Card = c, Id = c.Id, Controller = c.Controller, From = c.Location, Kind = ExecutorType.Activate, Description = main.ActivableDescs[i] });
            }
            return offers;
        }

        private static bool Matches(Play play, Offer offer)
        {
            if (play.Kind != offer.Kind || play.Id != offer.Id || play.From != offer.From || offer.Controller != 0)
                return false;
            if (play.Kind != ExecutorType.Activate)
                return true;
            if (play.Id == CardId.Mignon || play.Id == CardId.Sorrowcat)
                return offer.Description == play.Id * 16 + 1;
            return offer.Description == play.Id * 16 || (offer.Description == 0
                && (play.Id == CardId.Drones || play.Id == CardId.Engage || play.Id == CardId.OneForOne));
        }

        private bool IsIdleOffer()
        {
            MainPhase main = Duel.MainPhase;
            if (!OwnMain() || main == null || AI.SelectingEffectYn || CurrentTiming != -1 || Duel.SolvingChainIndex != 0)
                return false;
            if (Type == ExecutorType.SpSummon)
                return main.SpecialSummonableCards.Contains(Card);
            if (Type == ExecutorType.Summon)
                return main.SummonableCards.Contains(Card);
            return Type == ExecutorType.Activate && main.ActivableCards.Contains(Card);
        }

        private bool PlanOffer()
        {
            if (!IsIdleOffer() || _lifetime.IsCancellationRequested)
                return false;
            if (_packet != Duel.MainPhase)
            {
                _packet = Duel.MainPhase;
                _decision = Plan(_packet);
            }
            Decision decision = _decision;
            if (decision == null || decision.Match == null || _lifetime.IsCancellationRequested)
                return false;
            Offer match = decision.Match;
            Play action = decision.First;
            if (match.Kind != Type || match.Card != Card || Card.Location != match.From || match.Description != ActivateDescription)
                return false;
            if (action.Materials.Length > 0)
            {
                ClientCard[] materials = action.Materials.Select(zone => Bot.MonsterZone[zone]).ToArray();
                if (materials.Any(c => c == null || !c.IsFaceup() || c.Controller != 0) || !Materials(materials))
                    return false;
            }
            if (action.Id == CardId.Surprise)
                _surpriseOption = action.Option;
            _expected = decision.After;
            _pending = action;
            _packet = null;
            _decision = null;
            return true;
        }

        private void AddLine(ExecutorType kind, int id, Func<bool> tactical)
        {
            AddExecutor(kind, id, () =>
            {
                Decision decision = _decision;
                if (decision != null && _packet == Duel.MainPhase && decision.First == null
                    && decision.Alternatives > 0 && IsIdleOffer())
                    return false;
                return tactical();
            });
        }

        private void Retire(bool interrupted)
        {
            _packet = null;
            _decision = null;
            if (interrupted && _expected != null)
                _divergences++;
            _expected = null;
            _pending = null;
        }

        // I:P chooses the Link monster during resolution, but the subsequent Link
        // material prompts arrive after ChainEnd. Keep this one intent across that gap.
        private bool _linkAfterResolution;

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            if (_linkAfterResolution && Duel.Player == 1 && Duel.CurrentChain.Count == 0)
            {
                var picks = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsFaceup())
                    .Distinct().OrderBy(c => c.Id == CardId.Masquerena ? 0 : c.Id == CardId.Herald ? 9
                        : c.IsDisabled() ? 1 : c.Id == CardId.Elf ? 3 : c.IsCode(Ways) ? 5 : 2)
                    .Take(Math.Max(min, 1)).ToList();
                if (picks.Count >= min && picks.Count > 0 && picks.Count <= max)
                    return picks;
            }
            return base.OnSelectLinkMaterial(cards, min, max);
        }

        public override void OnSummoning()
        {
            if (Duel.LastSummonPlayer == 0)
            {
                _normalSpent = true;
                ClientCard summoned = Duel.SummoningCards.LastOrDefault();
                if (summoned != null && summoned.Controller == 0 && summoned.Id == CardId.Cooky
                    && summoned.Location == CardLocation.MonsterZone)
                    _battleCooky = summoned;
            }
            base.OnSummoning();
        }

        public override void OnSpSummoning()
        {
            _linkAfterResolution = false;
            if (Duel.LastSummonPlayer == 0 && _pending != null && _pending.From == CardLocation.Hand
                && _pending.Kind == ExecutorType.SpSummon && Duel.SummoningCards.Any(c => c != null && c.Id == _pending.Id))
                _handSpecials.Add(_pending.Id);
            base.OnSpSummoning();
        }

        public override void OnSpSummoned()
        {
            // The once-per-turn summon is spent even if the recovery effect fails.
            if (Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 && c.Id == CardId.Kagari))
                _usedTriggers.Add(CardId.Kagari);
            base.OnSpSummoned();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            if (player == 1)
                Retire(true);
            // Read DEF only while the lone monster is public. Keep this line
            // to ordinary Normal Monsters and searchers with no battle effect.
            if (player == 0 && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1
                && card != null && card.Id == CardId.CookyWay && Enemy.GetMonsterCount() == 1)
            {
                _setByCooky = false;
                _cookyDefender = Enemy.GetFaceupMonsters().FirstOrDefault(c => c.Data != null
                    && (c.IsCode(CardId.Aluber, CardId.SpringansKitt) || c.Data.HasType(CardType.Normal))
                    && !c.IsMonsterDangerous() && !c.IsMonsterInvincible());
                if (_cookyDefender != null)
                    _cookyDefense = Math.Max(_cookyDefender.Defense, _cookyDefender.Data.Defense);
            }
            _linkAfterResolution = false;
            base.OnChaining(player, card);
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == null || card != _cookyDefender)
                return;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            _setByCooky = (previousPosition & (int)CardPosition.FaceUp) != 0
                && currentPosition == (int)CardPosition.FaceDownDefence && link != null && link.ActivatePlayer == 0
                && link.IsActivateCode(CardId.CookyWay) && link.ActivateLocation == CardLocation.MonsterZone
                && link.ActivateDescription == Util.GetStringId(CardId.CookyWay, 0)
                && !Duel.IsCurrentSolvingChainNegated() && link.Targets.Contains(card);
            if (!_setByCooky)
                _cookyDefender = null;
        }

        public override void OnNewPhase()
        {
            Retire(false);
            _battleCooky = null;
            _linkAfterResolution = false;
            base.OnNewPhase();
        }

        private bool KeepSnatchyAfterFour()
        {
            // With no backup and Herald suppressed, take the boosted attacks
            // before a fifth summon would open Nibiru. Keep the quick Synchro
            // for the opponent's turn if the same board survives battle.
            if (!OwnMain() || _summonCount != 4 || _directLocked || !HeraldSuppressedNextTurn()
                || Enemy.GetMonsterCount() != 0 || Enemy.GetHandCount() == 0 || Bot.GetHandCount() != 0
                || Bot.GetSpellCountWithoutField() != 0 || !Bot.HasInSpellZone(CardId.Mignon, true, true)
                || Bot.GetMonsterCount() != 3 || Bot.LifePoints <= 100 || !Bot.HasInExtra(CardId.CookyWay)
                || GetCalledbytheGraveIdCount(CardId.CookyWay) > 1 || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true))
                return false;
            var attackers = Bot.GetFaceupMonsters();
            return attackers.Count == 3 && attackers.All(c => c.IsAttack() && c != _noDirectAttack)
                && attackers.Any(c => c.Id == CardId.Snatchy && !DefaultCheckWhetherCardIsNegated(c))
                && attackers.Count(c => c.IsCode(Starters) && IsOne(c)) == 2
                && attackers.Sum(c => c.GetAttackPower()) * 2 >= Enemy.LifePoints;
        }

        private bool NibiruCanAttack()
        {
            // In defense Nibiru shows only 600 to the usual comparison.
            // A larger defender need not prevent attacking a weaker attacker.
            return OwnMain() && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                && Card.IsFaceup() && Card.IsDefense() && Card.Attack > Card.Defense
                && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.GetAttackPower() < Card.Attack
                    && !c.IsMonsterInvincible() && !c.IsMonsterDangerous());
        }

        private bool CookyBattlePair(IList<ClientCard> attackers)
        {
            return _setByCooky && _cookyDefender != null && Enemy.GetFieldCount() == 1
                && Enemy.MonsterZone.Contains(_cookyDefender) && _cookyDefender.IsFacedown()
                && !_directLocked && Bot.HasInSpellZone(CardId.Mignon, true, true) && Bot.GetMonsterCount() == 2
                && attackers.Count == 2 && attackers.Any(c => c.Id == CardId.CookyWay)
                && attackers.Any(c => c.IsCode(Starters) && IsOne(c))
                && attackers.All(c => c.IsAttack() && !c.Attacked && c != _noDirectAttack && c.GetAttackPower() > _cookyDefense);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // Clear the known defender with the weaker attacker before S:P
            // consumes both monsters and prevents the remaining direct attack.
            if (defenders.Count == 1 && defenders[0] == _cookyDefender && CookyBattlePair(attackers))
                return AI.Attack(attackers.OrderBy(c => c.GetAttackPower()).First(), _cookyDefender);
            if (defenders.Count == 0)
            {
                ClientCard finisher = attackers.Where(c => !_directLocked && c != _noDirectAttack)
                    .OrderByDescending(c => c.GetAttackPower()).FirstOrDefault();
                if (finisher != null && (finisher.GetAttackPower() >= Enemy.LifePoints || attackers.Contains(_noDirectAttack)))
                    return AI.Attack(finisher, null);
                if (finisher == null && Duel.BattlePhase.CanMainPhaseTwo)
                    return AI.ToMainPhase2();
            }
            return base.OnBattle(attackers, defenders);
        }

        public override bool OnSelectBattleReplay()
        {
            if (Enemy.GetMonsterCount() == 0 && (_directLocked || Bot.BattlingMonster == _noDirectAttack))
                return false;
            return base.OnSelectBattleReplay();
        }

        public override bool OnSelectBattleDirectAttack(ClientCard attacker, bool preselectedAnswer)
        {
            return !_directLocked && attacker != _noDirectAttack && base.OnSelectBattleDirectAttack(attacker, preselectedAnswer);
        }

        private IList<ClientCard> PlannedPicks(int source, IList<ClientCard> cards, int min, int max, int hint)
        {
            Play play = _pending;
            ChainInfo link = RouteLink();
            if (play == null || play.Id != source || link == null || min <= 0 || max < min)
                return null;
            bool pair = (source == CardId.CupsyWay && hint == HintMsg.AddToHand)
                || (source == CardId.LollipoWay && hint == HintMsg.SpSummon);
            bool discard = (source == CardId.CupsyWay && hint == HintMsg.Discard)
                || (source == CardId.OneForOne && hint == HintMsg.ToGrave);
            bool single = (source == CardId.Mignon || source == CardId.Surprise || source == CardId.OneForOne
                || source == CardId.Marcher) && hint == HintMsg.SpSummon;
            if (!(pair || discard || single) || (pair && (min != 2 || link.ActivateDescription != source * 16))
                || (Ways.Contains(source) && Duel.GetCurrentSolvingChainInfo() == null))
                return null;
            int[] targets = pair ? new[] { play.Target, play.Second } : new[] { discard ? play.Cost : play.Target };
            if (targets.Length < min || targets.Length > max)
                return null;
            var picks = new List<ClientCard>();
            foreach (int id in targets)
            {
                CardLocation zone = discard ? CardLocation.Hand : source == CardId.OneForOne || source == CardId.CupsyWay
                    ? CardLocation.Deck : CardLocation.Grave;
                ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == zone && c.Id == id && !picks.Contains(c));
                if (pick == null)
                    return null;
                picks.Add(pick);
            }
            return picks;
        }

        // Re-evaluate the next step from current monsters and actual offers.
        // A Link-1 substitutes for a Level 1 Tuner only for the three Ways.
        private bool OwnMain()
        {
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.CurrentChain.Count == 0;
        }

        private ClientCard Body(params int[] order)
        {
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            return order.Select(id => monsters.FirstOrDefault(c => c.Id == id)).FirstOrDefault(c => c != null);
        }

        private static bool IsOne(ClientCard c)
        {
            return (c.IsCode(Starters) || c.IsCode(CardId.Token)) && !c.IsTuner()
                && (c.Level == 1 || (c.Type == 0 && c.Data != null && c.Data.Level == 1));
        }

        private List<ClientCard> Ones()
        {
            return Bot.GetFaceupMonsters().Where(IsOne).ToList();
        }

        private ClientCard One(params int[] order)
        {
            return Ones().OrderBy(c => Rank(c.Id, order)).FirstOrDefault();
        }

        private static int Rank(int id, int[] order)
        {
            int rank = Array.IndexOf(order, id);
            return rank < 0 ? order.Length : rank;
        }

        private bool Materials(params ClientCard[] cards)
        {
            if (cards.Any(c => c == null) || cards.Distinct().Count() != cards.Length)
                return false;
            AI.SelectMaterials(cards);
            return true;
        }

        private bool UseDrones()
        {
            return OwnMain() && Ready() && (Body(CardId.Kagari, CardId.Snatchy, CardId.Gravity) != null
                || (Bot.GetMonsterCount() == 0 && Bot.HasInExtra(CardId.Kagari)));
        }

        private bool FreshLine()
        {
            return !_usedTriggers.Contains(CardId.Snatchy) && !_usedTriggers.Contains(CardId.CupsyWay)
                && Bot.HasInExtra(CardId.Snatchy) && Bot.HasInExtra(CardId.CupsyWay) && Bot.GetCardCountInDeck(Starters) >= 2;
        }

        private bool StrandedToken()
        {
            return _usedTriggers.Contains(CardId.Kagari) && Bot.GetMonsterCount() == 1
                && Ones().Any(c => c.Id == CardId.Token) && Bot.HasInExtra(CardId.Snatchy)
                && !SpecialSummonsBlocked() && Util.GetBotAvailZonesFromExtraDeck(CardType.Link) != 0;
        }

        private bool NormalStarter()
        {
            if (!OwnMain() || (Ones().Count > 0 && !StrandedToken()))
                return false;
            if (Body(CardId.Herald, CardId.Masquerena, CardId.Elf) != null)
                return FreshLine() && Body(Ways) == null;
            return true;
        }

        private bool OneForOneRecovery()
        {
            return OwnMain() && Ready() && !Field(CardId.Herald) && Bot.HasInDeck(Starters)
                && (StrandedToken() || (Ones().Count == 0 && (Bot.GetMonsterCount() == 0
                    || Body(CardId.Snatchy, CardId.Marcher, CardId.Gravity) != null || Body(Ways) != null)));
        }

        private bool Extend()
        {
            if (Card.Location != CardLocation.Hand || !OwnMain() || Field(CardId.Masquerena))
                return false;
            if (Field(CardId.Herald))
            {
                // Keep the planned Marshmao revival, but let a spare hand summon
                // replace it after an interruption or a spent Surprise.
                if (Ones().Count != 0 || (!_surpriseRevived && Hand(CardId.Surprise) && Grave(CardId.Marshmao)
                    && !_usedTriggers.Contains(CardId.Marshmao)))
                    return false;
                // Marcher returns Way negated. A spare Cupsy can replace Herald
                // as Elf material and let Elf revive Way with its response live.
                ClientCard way = Body(CardId.LollipoWay);
                if (Card.Id == CardId.Cupsy && way != null && way.IsDisabled()
                    && Body(CardId.Elf, CardId.Marcher) == null && Duel.MainPhase != null
                    && Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.Elf))
                    && !DefaultCheckWhetherCardIdIsNegated(CardId.Elf)
                    && !DefaultCheckWhetherBotWillBeBanished(way)
                    && !enemyResolvedEffectIdList.Any(id => id == CardId.MaxxC || id == CardId.Fuwalos
                        || id == _CardId.MulcharmyPurulia || id == _CardId.MulcharmyNyalus))
                    return true;
                if (Field(CardId.Elf) && Body(Ways) != null)
                    return Bot.HasInExtra(CardId.Masquerena) && Bot.HasInExtra(CardId.LittleKnight);
                return (Field(CardId.Snatchy) || (Field(CardId.CupsyWay) && Bot.HasInExtra(CardId.Snatchy)))
                    && Bot.HasInExtra(CardId.LollipoWay) && !_usedTriggers.Contains(CardId.LollipoWay);
            }
            if (Body(CardId.Snatchy, CardId.Kagari, CardId.Gravity) != null && Body(Ways) == null)
                return Ones().Count == 0;
            if (Body(Ways) == null || Field(CardId.Elf) || Field(CardId.Marcher))
                return false;
            // Keep the second slot for Marshmao, who cannot come out after Elf or Marcher.
            int count = Ones().Count;
            return count == 0 || (count == 1 && (Field(CardId.Marshmao) || !Hand(CardId.Marshmao)));
        }

        private bool PushForBattle()
        {
            return Card.Location == CardLocation.Hand && OwnMain() && Duel.Phase == DuelPhase.Main1
                && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                && Bot.HasInSpellZone(CardId.Mignon, true, true) && Bot.GetMonstersInMainZone().Count < 5;
        }

        private bool KeepFieldEmpty()
        {
            return Hand(CardId.Fuwalos) && Bot.GetFieldCount() == 0 && !Bot.HasInHand(Starters)
                && !Bot.HasInGraveyard(Starters) && !Bot.HasInGraveyard(Ways);
        }

        private bool SummonMarshmao()
        {
            if (Card.Location != CardLocation.Hand || !OwnMain() || !Ready() || Field(CardId.Marshmao))
                return false;
            if (Bot.GetMonsterCount() == 0)
                return !Bot.HasInHand(new[] { CardId.Cupsy, CardId.Cooky, CardId.Lollipo });
            return Body(Ways) != null ? Ones().Count < 2 : Field(CardId.Snatchy) && Ones().Count == 0;
        }

        private bool MignonEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CanRecycle();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Mignon) && (Field(CardId.Snatchy) || Field(CardId.Gravity) || _usedTriggers.Contains(CardId.Snatchy)
                    || (Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                        && (Body(Ways) != null || Body(Starters) != null)
                        && (!Bot.HasInExtra(CardId.Snatchy) || Bot.GetMonstersInExtraZone().Count > 0)));
            return Bot.HasInGraveyard(Starters) && (Body(CardId.Snatchy, CardId.Gravity, CardId.Kagari) != null);
        }

        private bool AcroqueyEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CanRecycle();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Mignon) && !Field(CardId.Acroquey) && (Field(CardId.Snatchy) || Field(CardId.Herald));
            return ActivateDescription == Util.GetStringId(CardId.Acroquey, 1) || EnemyBoard() || AI.SelectingEffectYn;
        }

        private bool CanRecycle()
        {
            // Preserve the live Elf and Surprise targets while restocking
            // exhausted Extra Deck lines.
            return Bot.Banished.Concat(Bot.Graveyard).Count(ReserveForRecycling) >= 2;
        }

        private bool ReserveForRecycling(ClientCard c)
        {
            if (c.Location == CardLocation.Removed)
                return c.IsFaceup() && (c.IsCode(Starters) || c.IsCode(Ways) || c.Id == CardId.Snatchy);
            if (c.Location != CardLocation.Grave)
                return false;
            if (c.Id == CardId.Snatchy)
                return !Bot.HasInExtra(CardId.Snatchy);
            return c.IsCode(Ways) && !Bot.HasInExtra(Ways)
                && (!Field(CardId.Elf) || Bot.Graveyard.Count(g => g.IsCode(Ways)) > 2);
        }

        private bool MakeSnatchy()
        {
            if (Body(CardId.Snatchy, CardId.Gravity, CardId.Kagari, CardId.Marcher, CardId.Sorrowcat, CardId.LollipoWay) != null)
                return false;
            if (Field(CardId.CupsyWay))
            {
                if (_usedTriggers.Contains(CardId.LollipoWay) || !Bot.HasInExtra(CardId.LollipoWay))
                    return false;
                bool canRevive = !_usedTriggers.Contains(CardId.Mignon) && Bot.HasInGraveyard(Starters)
                    && (Bot.HasInSpellZone(CardId.Mignon, true, true) || Hand(CardId.Mignon)
                        || (!_usedTriggers.Contains(CardId.Snatchy) && Bot.HasInDeck(CardId.Mignon)));
                return (Ones().Count > 0 || canRevive) && Materials(Body(CardId.CupsyWay));
            }
            if (Field(CardId.CookyWay) || ((Field(CardId.Herald) || Field(CardId.Masquerena)) && !FreshLine()))
                return false;
            if (!Bot.HasInExtra(Ways) && Field(CardId.Mignon) && (_usedTriggers.Contains(CardId.Mignon)
                || !Bot.HasInGraveyard(Starters)))
                return false;
            return Materials(One(CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao));
        }

        private bool MakeWay()
        {
            ClientCard link = Body(CardId.Kagari, CardId.Gravity, CardId.Snatchy);
            ClientCard partner = One(CardId.Token, CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao);
            if (link == null || partner == null || _usedTriggers.Contains(Card.Id) || Field(Card.Id))
                return false;
            if (Card.Id == CardId.CupsyWay)
            {
                if (!DefaultCheckWhetherBotCanSearch() || Bot.GetCardCountInDeck(Starters) < 2)
                    return false;
            }
            else if (Card.Id == CardId.LollipoWay)
            {
                // Count incoming materials only when they will reach the GY.
                int incoming = BanishMaterials() ? 0
                    : (link.Id == CardId.Snatchy ? 1 : 0) + (partner.Id == CardId.Token ? 0 : 1);
                int stored = Bot.Graveyard.Count(c => c.IsCode(Starters) || c.IsCode(Ways) || c.Id == CardId.Snatchy);
                if (incoming + stored < 2 || Bot.GetMonstersInMainZone().Count >= 5)
                    return false;
            }
            else if (!CanFlip() && (!Bot.HasInGraveyard(Starters) || (Field(CardId.Herald)
                && Field(CardId.LollipoWay) && Bot.HasInExtra(CardId.Elf))))
                return false;
            return Materials(link, partner);
        }

        private bool CanClimb()
        {
            return Body(Ways) != null && Ones().Count >= 2 && Bot.HasInExtra(CardId.Herald) && !Field(CardId.Herald);
        }

        private bool MakeSorrowcat()
        {
            // Cupsy Way frees its own Extra Monster Zone as material. An
            // unrelated occupant would leave Sorrowcat unable to make Gravity.
            List<ClientCard> extra = Bot.GetMonstersInExtraZone();
            ClientCard way = extra.FirstOrDefault(c => c.IsFaceup() && c.Id == CardId.CupsyWay) ?? Body(CardId.CupsyWay);
            if (way == null || !way.IsTuner() || (way.Type == 0 && way.Data != null ? way.Data.Level : way.Level) != 2
                || Ones().Count < 2 || !Bot.HasInExtra(CardId.Gravity) || BanishMaterials() || !SorrowcatRevivalOpen()
                || extra.Any(c => c != way) || Enemy.GetMonstersExtraZoneCount() == 2)
                return false;
            bool climb = Bot.HasInExtra(CardId.Herald)
                ? Hand(CardId.Surprise) && (!Bot.HasInExtra(CardId.Marcher) || (Grave(CardId.Snatchy) && !Field(CardId.Mignon)))
                : Grave(CardId.Herald);
            return climb && Materials(way, One(CardId.Cooky, CardId.Cupsy, CardId.Lollipo, CardId.Marshmao));
        }

        private bool MakeGravity()
        {
            ClientCard tuner = Body(CardId.Sorrowcat);
            return tuner != null && tuner.Sequence >= 5 && !BanishMaterials() && CanReturnSorrowcat()
                && Ones().Count > 0 && Materials(tuner);
        }

        private bool SorrowcatRevivalOpen()
        {
            return !_catReturned && !Field(CardId.Herald) && !DefaultCheckWhetherCardIdIsNegated(CardId.Sorrowcat)
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true) && !SpecialSummonsBlocked();
        }

        private bool CanReturnSorrowcat()
        {
            return SorrowcatRevivalOpen()
                && (Grave(CardId.Herald) || (Bot.HasInExtra(CardId.Herald) && Bot.HasInGraveyard(SorrowcatTargets)));
        }

        private bool SorrowcatEffect()
        {
            if (!Ready() || Field(CardId.Herald) || Ones().Count == 0)
                return false;
            if (Card.Location == CardLocation.Grave)
                return (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.Sorrowcat, 1))
                    && CanReturnSorrowcat();
            return Card.Location == CardLocation.MonsterZone && Duel.Player == 1 && Bot.HasInExtra(CardId.Herald)
                && (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.Sorrowcat, 0));
        }

        private bool MakeMarcher()
        {
            if (!CanClimb())
                return false;
            ClientCard partner = Field(CardId.Elf) ? One(CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Cupsy) : One(CardId.Cooky, CardId.Cupsy, CardId.Lollipo, CardId.Marshmao);
            return Materials(Body(CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay), partner);
        }

        private bool HeraldSuppressedNextTurn()
        {
            // A remaining count of one expires this End Phase. Marcher can
            // still revive a Way for a Link Summon while Herald is negated.
            return GetCalledbytheGraveIdCount(CardId.Herald) > 1;
        }

        private bool MakeHerald()
        {
            if (Field(CardId.Herald) || HeraldSuppressedNextTurn())
                return false;
            ClientCard tuner = Body(CardId.Marcher, CardId.Sorrowcat);
            if (tuner != null)
                return Materials(tuner, One(CardId.Marshmao, CardId.Cupsy, CardId.Lollipo, CardId.Cooky));
            List<ClientCard> ones = Ones();
            return ones.Count >= 2 && Materials(Body(Ways), ones[0], ones[1]);
        }

        private bool MakeElf()
        {
            if (Field(CardId.Elf) || Field(CardId.Marcher))
                return false;
            if (Field(CardId.CupsyWay) && !Field(CardId.Herald) && Field(CardId.Cupsy) && Field(CardId.Marshmao)
                && !Grave(CardId.Kagari) && Field(CardId.Mignon) && Bot.HasInExtra(CardId.Snatchy) && Bot.HasInExtra(CardId.LollipoWay))
                return Materials(Body(CardId.CupsyWay), Body(CardId.Marshmao));
            if (!Field(CardId.LollipoWay) || (!Field(CardId.Herald) && CanClimb()))
                return false;
            return Materials(Body(CardId.LollipoWay), One(CardId.Cupsy, CardId.Lollipo, CardId.Cooky, CardId.Marshmao));
        }

        private bool MakeMasquerena()
        {
            return Field(CardId.Elf) && Field(CardId.Herald) && !Field(CardId.Masquerena) && Bot.HasInExtra(CardId.LittleKnight)
                && !(CanFlip() && Field(CardId.Snatchy) && Bot.HasInExtra(CardId.CookyWay))
                && Materials(Body(CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay), One(CardId.Marshmao, CardId.Cupsy, CardId.Lollipo, CardId.Cooky));
        }

        private bool MakeLittleKnight()
        {
            if (!EnemyBoard() || Field(CardId.Masquerena) || Field(CardId.Herald) || Field(CardId.Elf))
                return false;
            return Materials(Body(CardId.CupsyWay, CardId.CookyWay, CardId.LollipoWay, CardId.Snatchy), One(CardId.Cupsy, CardId.Lollipo, CardId.Cooky, CardId.Marshmao));
        }

        private bool SummonTrigger()
        {
            return ActivateDescription == Util.GetStringId(Card.Id, 0)
                || (ActivateDescription == -1 && (AI.SelectingEffectYn || Duel.LastSummonedCards.Contains(Card)));
        }

        private bool CupsyEffect()
        {
            if (!Ready() || Card.Location != CardLocation.MonsterZone
                || (ActivateDescription != -1 && ActivateDescription != Util.GetStringId(CardId.Cupsy, 1)))
                return false;
            // Under a search lock, Lua only offers this trigger after a Synchro
            // effect summoned Cupsy. It draws directly if no search is legal.
            return DefaultCheckWhetherBotCanSearch() || (Card.IsSpecialSummoned && DefaultCheckWhetherBotCanDraw());
        }

        private bool SnatchyEffect()
        {
            if (!Ready())
                return false;
            if (SummonTrigger() && Duel.Player == 1 && Field(CardId.Mignon) && Live(CardId.Acroquey) && EnemyBoard())
                return true;
            if (SummonTrigger())
                return !Field(CardId.Mignon) && (Live(CardId.Mignon) || (!Field(CardId.Acroquey) && Live(CardId.Acroquey)));
            if (ActivateDescription != Util.GetStringId(CardId.Snatchy, 1) || Bot.LifePoints <= 100 || Ones().Count == 0)
                return false;
            return RemovalWindow() && ((Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone))
                || (Duel.Player == 1 && (CanFlip() || (Respond() && Body(Ways) == null))));
        }

        private bool CanFlip()
        {
            return Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link | CardType.Token)
                && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        private bool WayEffect()
        {
            if (ActivateDescription == Util.GetStringId(Card.Id, 1))
            {
                // Returning to the Extra Deck is a cost. Escape an Imperm or
                // Veiler on the search by leaving the field before it resolves.
                if (!Respond() || DefaultCheckWhetherCardIdIsNegated(Card.Id)
                    || !Bot.Graveyard.Any(c => c.IsCode(Starters) || c.IsCode(Ways) || c.Id == CardId.Snatchy))
                    return false;
                bool ashOnSearch = Card.Id == CardId.CupsyWay && Duel.CurrentChainInfo.Count >= 2
                    && Duel.CurrentChainInfo.Last().IsActivateCode(CardId.AshBlossomJoyousSpring)
                    && Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.RelatedCard == Card
                        && c.ActivateDescription == Util.GetStringId(CardId.CupsyWay, 0))
                    && Grave(CardId.Snatchy) && Bot.HasInGraveyard(Starters);
                return ashOnSearch || Duel.LastChainTargets.Contains(Card) || (Duel.Player == 1
                    && (EnemyBoard() || (Grave(CardId.Cupsy) && !_usedTriggers.Contains(CardId.Cupsy))));
            }
            if (!Ready() || !SummonTrigger())
                return false;
            if (Card.Id == CardId.CupsyWay)
                return DefaultCheckWhetherBotCanSearch();
            if (Card.Id == CardId.CookyWay)
                return CanFlip();
            return Bot.GetMonstersInMainZone().Count <= 3;
        }

        private bool ElfEffect()
        {
            return Ready() && (Duel.Player == 1 || OwnMain() || (Respond() && Duel.LastChainTargets.Contains(Card)))
                && (Bot.HasInGraveyard(Ways) || (Enemy.GetMonsterCount() > 0 && Grave(CardId.Masquerena)));
        }

        // Wait for our own chain to resolve before spending another removal
        // on the same board or consuming a pending effect's materials.
        private bool RemovalWindow()
        {
            return Duel.CurrentChain.Count == 0 || Respond();
        }

        private bool LastingTarget()
        {
            return Enemy.GetMonsterCount() > 0 || Enemy.SpellZone.Any(c => c != null
                && (c.IsFacedown() || c.HasType(CardType.Field | CardType.Continuous | CardType.Equip)));
        }

        private bool MasquerenaEffect()
        {
            return Ready() && Duel.Player == 1 && RemovalWindow() && Bot.HasInExtra(CardId.LittleKnight)
                && (LastingTarget() || (Respond() && Duel.LastChainTargets.Contains(Card)))
                && Bot.GetFaceupMonsters().Any(c => c != Card && c.Id != CardId.Herald && c.HasType(CardType.Effect));
        }

        private bool LittleKnightEffect()
        {
            if (SummonTrigger() && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c.IsAttack() && c != _noDirectAttack).Sum(c => c.GetAttackPower()) >= Enemy.LifePoints)
                return false;
            return Ready() && (SummonTrigger() ? EnemyBoard() || Enemy.Graveyard.Count > 0
                : Respond() && Enemy.GetFaceupMonsters().Count > 0);
        }

        private bool EnemyMignonRevivalInChain()
        {
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Mignon)
                && link.ActivateLocation == CardLocation.SpellZone && link.ActivateDescription == Util.GetStringId(CardId.Mignon, 1));
        }

        private static bool ElfRevival(ClientCard c, bool opponentHasMonster)
        {
            if (!opponentHasMonster && c.HasType(CardType.Link | CardType.Xyz))
                return false;
            if (c.Type == 0 && c.Data != null)
                return c.Data.Level == 2;
            if (c.HasType(CardType.Link))
                return c.LinkCount == 2;
            return c.HasType(CardType.Xyz) ? c.Rank == 2 : c.Level == 2;
        }

        private ClientCard AssistAgainstMignon(IList<ClientCard> cards, ClientCard elf)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivateLocation != CardLocation.SpellZone
                || link.ActivateDescription != Util.GetStringId(CardId.Assist, 1) || Duel.Player != 1
                || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                || _enemyMignonRevivalUsed || EnemyMignonRevivalInChain()
                || !Enemy.HasInSpellZone(CardId.Mignon, true, true) || DefaultCheckWhetherCardIdIsNegated(CardId.Mignon)
                || Enemy.GetMonstersInMainZone().Count >= 5 || SpecialSummonsBlocked() || Bot.GetFaceupMonsters().Any(BlocksSpecialSummons)
                || Duel.Fields.Any(f => f.HasInSpellZone(CardId.Necrovalley, true, true)))
                return null;
            var grave = Enemy.Graveyard.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave
                && c.IsMonster() && c.IsCanRevive()).ToList();
            if (!grave.Any(c => c.IsCode(Starters) && IsOne(c)))
                return null;
            bool extended = Bot.GetMonsterCount() > 0;
            if (!DefaultCheckWhetherCardIsNegated(elf) && grave.Any(c => ElfRevival(c, extended)))
                return null;
            // Mignon needs a Link-1 at activation. Assist chooses at resolution
            // without targeting, even when Elf points to that Link-1.
            var links = Enemy.GetFaceupMonsters().Where(c => c.HasType(CardType.Link) && c.LinkCount == 1).ToList();
            return links.Count == 1 && cards.Contains(links[0]) ? links[0] : null;
        }

        private bool AssistEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return OwnMain() && !_usedTriggers.Contains(CardId.Marshmao)
                    && ((!Field(CardId.Herald) && !Grave(CardId.Marshmao) && Bot.HasInDeck(CardId.Marshmao) && Hand(CardId.Surprise) && !_surpriseRevived)
                        || (Hand(CardId.Marshmao) && !Bot.HasInHandOrInSpellZone(CardId.Surprise) && !Grave(CardId.Surprise) && Bot.HasInDeck(CardId.Surprise)));
            if (Card.IsFacedown() || Duel.Phase == DuelPhase.Standby)
                return true;
            return RemovalWindow() && LastingTarget() && (Respond() || Enemy.GetMonsterCount() > 0 || Duel.Player == 0);
        }

        private bool BounceAvailable()
        {
            return !_surpriseBounced && Enemy.GetFieldCount() >= 2 && Bot.GetFaceupMonsters().Count(c =>
                c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.Beast)) >= 2;
        }

        private bool ReviveBeforeTyphoon()
        {
            // Chain the targeted Quick-Play Spell while it can still revive
            // a Yummy. Herald can then answer the opponent's next activation.
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (Duel.Player != 1 || !Respond() || Duel.SolvingChainIndex != 0 || link == null
                || link.ActivatePlayer != 1 || !link.IsActivateCode(_CardId.MysticalSpaceTyphoon)
                || link.ActivateLocation != CardLocation.SpellZone || link.ActivateDescription != 0
                || Duel.NegatedChainIndexList.Contains(Duel.CurrentChainInfo.Count)
                || DefaultCheckWhetherCardIsNegated(link.RelatedCard) || !link.Targets.Contains(Card)
                || Card.Controller != 0 || Card.Location != CardLocation.SpellZone || !Card.IsFacedown()
                || !Bot.SpellZone.Contains(Card) || ActivateDescription != Util.GetStringId(CardId.Surprise, 0)
                || !Ready() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || !Bot.HasInMonstersZone(CardId.Herald, notDisabled: true, faceUp: true)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Herald)
                || _surpriseRevived || _surpriseOption != 0
                || Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Surprise))
                || Bot.GetMonstersInMainZone().Count >= 5 || SpecialSummonsBlocked()
                || Bot.GetFaceupMonsters().Any(BlocksSpecialSummons))
                return false;
            if (!Bot.HasInHand(Starters) && (Duel.Fields.Any(f => f.HasInSpellZone(CardId.Necrovalley, true, true))
                || !Bot.Graveyard.Any(c => c.Controller == 0 && c.Location == CardLocation.Grave
                    && YummyMonster(c.Id) && c.IsCanRevive())))
                return false;
            _surpriseOption = 2;
            return true;
        }

        private bool UseSurprise()
        {
            if (!Ready() || _surpriseOption != 0)
                return false;
            if (!_surpriseReturned && Respond() && Duel.LastChainTargets.Any(c => c.Controller == 0
                && c.Location == CardLocation.SpellZone && c.IsFaceup() && c.IsCode(CardId.Mignon, CardId.Acroquey)))
            {
                _surpriseOption = 3;
                return true;
            }
            if (RemovalWindow() && BounceAvailable() && (Duel.Player == 1 || Respond() || (OwnMain() && Field(CardId.Herald)
                && (_surpriseRevived || !Grave(CardId.Marshmao)))))
            {
                _surpriseOption = 1;
                return true;
            }
            if (_surpriseRevived || Bot.GetMonstersInMainZone().Count >= 5)
                return false;
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.Main1 && Duel.CurrentChain.Count == 0
                && Body(Ways) == null && !Field(CardId.Elf) && Bot.HasInGraveyard(Ways) && Bot.HasInGraveyard(Starters))
            {
                _surpriseOption = 2;
                return true;
            }
            if (Respond() && Duel.LastChainTargets.Contains(Card) && (Bot.HasInGraveyard(Ways)
                || Bot.HasInGraveyard(Starters) || Bot.HasInHand(Starters)))
            {
                _surpriseOption = 2;
                return true;
            }
            // A fast-effect window after Snatchy or Cupsy Way precedes the
            // idle offer for Mignon and hand summons. Let them act first.
            if (!OwnMain() || CurrentTiming != -1)
                return false;
            // After a locked search, I:P and a Link partner already threaten
            // removal. Save the revival for the opposing turn.
            if (!DefaultCheckWhetherBotCanSearch() && Field(CardId.Masquerena) && !EnemyBoard()
                && Body(CardId.Snatchy, CardId.Elf) != null)
                return false;
            // Keep the Striker line's last free body for I:P. Its first
            // Snatchy can still recover Cupsy via Mignon after making Herald.
            if (Grave(CardId.Kagari) && Field(CardId.CupsyWay) && !_usedTriggers.Contains(CardId.Snatchy) && Live(CardId.Mignon))
                return false;
            bool recover = Grave(CardId.Marshmao) && !_usedTriggers.Contains(CardId.Marshmao)
                && (Field(CardId.Herald) || Field(CardId.Marcher) || Field(CardId.Sorrowcat));
            bool stranded = Ones().Count == 0 && Bot.HasInGraveyard(Starters)
                && (Body(CardId.Snatchy, CardId.Gravity, CardId.Marcher, CardId.Sorrowcat) != null || Body(Ways) != null || Bot.GetMonsterCount() == 0);
            if (!recover && !stranded)
                return false;
            _surpriseOption = 2;
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            int bounce = options.IndexOf(Util.GetStringId(CardId.Surprise, 1));
            int revive = options.IndexOf(Util.GetStringId(CardId.Surprise, 2));
            int field = options.IndexOf(Util.GetStringId(CardId.Surprise, 3));
            if (field >= 0 && _surpriseOption == 3)
                return field;
            if (bounce >= 0 && (_surpriseOption == 1 || (_surpriseOption == 0 && BounceAvailable())))
            {
                _surpriseOption = 1;
                return bounce;
            }
            if (revive >= 0)
            {
                _surpriseOption = 2;
                return revive;
            }
            if (bounce >= 0)
            {
                _surpriseOption = 1;
                return bounce;
            }
            if (field >= 0)
            {
                _surpriseOption = 3;
                return field;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Cupsy, 2))
            {
                // A higher chain link can remove the last non-Tuner or flip target
                // between Cupsy's revival and its choice to draw instead of search.
                return (CookyFollowUp() && Grave(CardId.Cooky) && CanFlip() && Ones().Count > 0
                    && Bot.HasInMonstersZone(CardId.Snatchy, notDisabled: true, faceUp: true))
                    || (Bot.HasInHandOrInSpellZone(CardId.Surprise) && !Bot.HasInDeck(CardId.Assist));
            }
            if (desc == Util.GetStringId(CardId.Marshmao, 2))
                return (Duel.Player == 1 && !Field(CardId.Assist) && (Bot.HasInDeck(CardId.Assist) || Bot.HasInBanished(CardId.Assist)))
                    || !Grave(CardId.Surprise);
            if (desc == Util.GetStringId(CardId.Cooky, 2))
            {
                // This question itself confirms destruction is available.
                // Recheck the live target instead of relying on the earlier offer.
                ChainInfo cooky = Duel.GetCurrentSolvingChainInfo();
                return cooky == null || !cooky.IsActivateCode(CardId.Cooky)
                    || !cooky.Targets.Any(ProtectedFromCookyDestruction);
            }
            if (desc == Util.GetStringId(CardId.Lollipo, 2)
                || desc == Util.GetStringId(CardId.Engage, 0) || desc == Util.GetStringId(CardId.Surprise, 4))
                return true;
            return base.OnSelectYesNo(desc);
        }

        // Two copies of the same name satisfy Cupsy Way, but only one can
        // extend. Take distinct names first and allow duplicates as a fallback.
        private static IList<ClientCard> Names(IList<ClientCard> cards, int min, int max, params int[] order)
        {
            List<ClientCard> own = cards.Where(c => c.Controller == 0).Distinct()
                .OrderBy(c => Rank(c.Id, order)).ToList();
            int amount = Math.Min(own.Count, max);
            if (amount < min || amount < 1)
                return null;
            return own.GroupBy(c => c.Id).Select(g => g.First()).Concat(own).Distinct().Take(amount).ToList();
        }

        private bool CookyFollowUp()
        {
            // Snatchy can only Synchro during a Main Phase or the opponent's
            // Battle Phase. Don't reserve Cooky for a line that has expired.
            if (Duel.Player != 1 || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2
                && Duel.Phase != DuelPhase.BattleStart && Duel.Phase != DuelPhase.BattleStep && Duel.Phase != DuelPhase.Battle))
                return false;
            return Bot.LifePoints > 100 && Bot.HasInExtra(CardId.CookyWay) && !SpecialSummonsBlocked()
                && !_usedTriggers.Contains(CardId.Cooky) && !_usedTriggers.Contains(CardId.CookyWay)
                && !_returnedWays.Contains(CardId.CookyWay)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Snatchy)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Cupsy)
                && DefaultCheckWhetherBotCanSearch() && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.CookyWay)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Cooky)
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true);
        }

        // After the short Snatchy opening, Cupsy Way can supply both
        // revivals on the opponent's turn. The discard is part of resolution.
        private int WayDiscard()
        {
            if (!CookyFollowUp() || !Field(CardId.CupsyWay) || !Grave(CardId.Snatchy)
                || _returnedWays.Contains(CardId.CupsyWay) || _usedTriggers.Contains(CardId.Cupsy)
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand))
                return 0;
            if (!Grave(CardId.Cupsy))
                return CardId.Cupsy;
            return Grave(CardId.Cooky) ? 0 : CardId.Cooky;
        }

        private IList<ClientCard> SearchPair(IList<ClientCard> cards, int min, int max)
        {
            int discard = WayDiscard();
            if (discard != 0 && !Hand(discard))
                return Names(cards, min, max, discard, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Cupsy);
            bool needCupsy = !_usedTriggers.Contains(CardId.Cupsy) && !Hand(CardId.Cupsy) && !Hand(CardId.Surprise);
            List<int> desired = new List<int>();
            if (needCupsy)
                desired.Add(CardId.Cupsy);
            if (!Hand(CardId.Marshmao) && !Field(CardId.Marshmao))
                desired.Add(CardId.Marshmao);
            foreach (int id in new[] { CardId.Cooky, CardId.Lollipo, CardId.Cupsy, CardId.Marshmao })
                if (!Hand(id))
                    desired.Add(id);
            return Names(cards, min, max, desired.ToArray());
        }

        private bool CanSaveInteraction(IList<ClientCard> offered)
        {
            // With no spare discard, let Lollipo Way bring Marshmao back.
            // Keep the longer I:P line when we can spare a duplicate or Veiler.
            return Duel.Turn == 1 && Duel.Player == 0 && Field(CardId.CupsyWay)
                && Hand(CardId.Surprise) && Hand(CardId.Cooky) && Grave(CardId.Cupsy)
                && !_surpriseRevived && !_usedTriggers.Contains(CardId.LollipoWay)
                && !_usedTriggers.Contains(CardId.Marshmao) && Bot.HasInExtra(CardId.Snatchy)
                && Bot.HasInExtra(CardId.LollipoWay) && Bot.HasInExtra(CardId.Marcher)
                && Bot.HasInExtra(CardId.Herald) && Bot.HasInExtra(CardId.Elf)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)
                && offered.Any(c => c.IsCode(CardId.Marshmao))
                && offered.All(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && c.IsCode(CardId.Marshmao, CardId.Cooky, CardId.Surprise, CardId.AshBlossomJoyousSpring,
                        CardId.InfiniteImpermanence, CardId.Nibiru, CardId.CalledByTheGrave))
                && offered.Select(c => c.Id).Distinct().Count() == offered.Count;
        }

        private int DiscardValue(ClientCard c)
        {
            if (Bot.Hand.Count(other => other.Id == c.Id) > 1)
                return 0;
            if (c.Id == CardId.Surprise)
                return 100;
            if (c.Id == CardId.Cupsy && !_usedTriggers.Contains(CardId.Cupsy))
                return 95;
            if (c.Id == CardId.Cooky || c.Id == CardId.Lollipo || c.Id == CardId.Cupsy)
                return Bot.Hand.Any(h => h != c && h.IsCode(CardId.Cupsy, CardId.Cooky, CardId.Lollipo)) ? 5 : 90;
            if (c.Id == CardId.Marshmao)
                return 80;
            if (c.Id == CardId.Mignon && Bot.HasInSpellZone(CardId.Mignon, true, true) && !_mignonRecycleUsed
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true) && !DefaultCheckWhetherCardIdIsNegated(c.Id)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand)
                && Bot.Graveyard.Count(g => g.Id == CardId.Snatchy) >= 2)
                return 9;
            if (c.IsCode(CardId.Engage, CardId.Drones, CardId.Mignon, CardId.Acroquey, CardId.Assist, CardId.Fuwalos, CardId.OneForOne))
                return 10;
            return 20;
        }

        private IList<ClientCard> RevivePair(IList<ClientCard> cards, int min, int max)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.LollipoWay) && min == 2)
            {
                // These two return negated. Revive materials, not live triggers.
                if (Grave(CardId.Kagari) && Field(CardId.Herald) && !_surpriseRevived)
                    return Names(cards, min, max, CardId.Cupsy, CardId.Snatchy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao);
                return Names(cards, min, max, CardId.Cupsy, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Snatchy);
            }
            if (link != null && link.IsActivateCode(CardId.CupsyWay) && Duel.Player == 0 && cards.Any(c => c.Id == CardId.Snatchy))
                return Names(cards, min, max, CardId.Snatchy, CardId.Cooky, CardId.Cupsy, CardId.Marshmao, CardId.Lollipo);
            // The first return supplies Cupsy's draw and Snatchy's quick
            // Synchro. Cooky stays in the grave for Cooky Way's return.
            if (link != null && link.IsActivateCode(CardId.CupsyWay) && max >= 2 && CookyFollowUp() && CanFlip()
                && Grave(CardId.Cooky) && !_usedTriggers.Contains(CardId.Cupsy)
                && cards.Any(c => c.Controller == 0 && c.Id == CardId.Cupsy)
                && cards.Any(c => c.Controller == 0 && c.Id == CardId.Snatchy))
                return Names(cards, min, max, CardId.Cupsy, CardId.Snatchy);
            List<int> live = new List<int>();
            if (Enemy.GetFaceupMonsters().Count > 0 && !_usedTriggers.Contains(CardId.Cooky))
                live.Add(CardId.Cooky);
            if (!_usedTriggers.Contains(CardId.Marshmao) && !Field(CardId.Assist) && (Bot.HasInDeck(CardId.Assist) || Bot.HasInBanished(CardId.Assist)))
                live.Add(CardId.Marshmao);
            // A Way's return gives Cupsy a draw even under a search-only lock.
            if (!_usedTriggers.Contains(CardId.Cupsy) && !DefaultCheckWhetherCardIdIsNegated(CardId.Cupsy)
                && DefaultCheckWhetherBotCanDraw() && Bot.HasInDeck(MainNames))
                live.Add(CardId.Cupsy);
            if (!_usedTriggers.Contains(CardId.Lollipo) && Enemy.Graveyard.Count > 0)
                live.Add(CardId.Lollipo);
            live.AddRange(new[] { CardId.Snatchy, CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay, CardId.Cupsy, CardId.Cooky, CardId.Marshmao, CardId.Lollipo });
            return Names(cards, min, max, live.ToArray());
        }

        private static bool ProtectedFromCookyDestruction(ClientCard target)
        {
            return target.Controller == 1 && target.Location == CardLocation.MonsterZone
                && target.IsFaceup() && !target.IsDisabled()
                && target.IsCode(CardId.Beelze, CardId.Beelzeus, CardId.RedSupernovaDragon);
        }

        private ClientCard CookyTarget(IList<ClientCard> cards)
        {
            var offered = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()).ToList();
            bool ordinary = _battleCooky != null && RouteLink()?.RelatedCard == _battleCooky;
            if (ordinary && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1
                && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase)
            {
                // Lowering a defender's ATK does not lower its DEF. Convert
                // a tie or a small deficit into a winning attack this turn.
                int power = Bot.GetFaceupMonsters().Where(c => c.IsAttack()
                    || (c.Id == CardId.Nibiru && Duel.MainPhase.ReposableCards.Contains(c)))
                    .Select(c => c.GetAttackPower()).DefaultIfEmpty().Max();
                var beatable = offered.Where(c => power > 0 && c.IsAttack() && !c.IsMonsterInvincible()
                    && !c.IsMonsterDangerous() && c.Attack >= power && c.Attack - 1000 < power)
                    .OrderByDescending(c => c.Attack).FirstOrDefault();
                if (beatable != null)
                    return beatable;
            }
            // Phantasmal's remaining protection count is unknown. Prefer a
            // vulnerable offer, without disqualifying the only legal target.
            return offered.OrderBy(c => !ordinary && (ProtectedFromCookyDestruction(c)
                    || (!c.IsDisabled() && c.Id == CardId.Phantasmal)))
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            var planned = PlannedPicks(source, cards, min, max, hint);
            if (planned != null)
                return planned;
            switch (source)
            {
                case CardId.CalledByTheGrave:
                    if (hint == HintMsg.Remove && min == 1 && max == 1)
                    {
                        ClientCard target = PendingTearlamentsFusions().FirstOrDefault(cards.Contains);
                        if (target != null)
                            return new[] { target };
                    }
                    break;
                case CardId.InfiniteImpermanence:
                    if (hint == HintMsg.Disable && min == 1 && max == 1 && cards.Any(BlocksStarter))
                        return cards.Where(BlocksStarter)
                            .OrderBy(c => c.Id == CardId.Herald ? 3
                                : c.IsCode(_CardId.ThunderDragonColossus, _CardId.ThunderKingRaiOh) ? 2
                                : c.Id == CardId.Phantasmal ? 1 : 0).Take(1).ToList();
                    break;
                case CardId.Engage:
                case CardId.Kagari:
                    return Prefer(cards, min, max, CardId.Drones);
                case CardId.OneForOne:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, CardId.Fuwalos, CardId.Lollipo, CardId.Marshmao, CardId.Nibiru, CardId.Cooky);
                    return Prefer(cards, min, max, CardId.Cupsy, CardId.Cooky, CardId.Marshmao, CardId.Lollipo);
                case CardId.Cupsy:
                    if (!Bot.HasInHandOrInSpellZone(CardId.Surprise))
                        return Prefer(cards, min, max, CardId.Surprise, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Mignon);
                    return Prefer(cards, min, max, Hand(CardId.Marshmao) ? CardId.Cooky : CardId.Marshmao, CardId.Lollipo, CardId.Assist, CardId.Surprise);
                case CardId.Cooky:
                    if (hint == HintMsg.Target && min == 1 && max == 1)
                    {
                        ClientCard target = CookyTarget(cards);
                        if (target != null)
                            return new[] { target };
                    }
                    return Threat(cards, min, max);
                case CardId.Lollipo:
                    return Threat(cards, min, max);
                case CardId.Marshmao:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, CardId.Assist, Field(CardId.Mignon) ? CardId.Acroquey : CardId.Mignon, CardId.Acroquey);
                    return Prefer(cards, min, max, CardId.Surprise, CardId.Mignon, CardId.Assist, CardId.Acroquey);
                case CardId.Snatchy:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Duel.Player == 1 && EnemyBoard() ? CardId.Acroquey : CardId.Mignon,
                            CardId.Mignon, CardId.Acroquey);
                    if (hint == HintMsg.SpSummon)
                    {
                        int preferred = CanFlip() ? CardId.CookyWay : CardId.CupsyWay;
                        // If both effects were spent, another copy only offers a body.
                        // Take a fresh pair from the GY when the board already permits it.
                        if (_usedTriggers.Contains(preferred) && _returnedWays.Contains(preferred)
                            && !_usedTriggers.Contains(CardId.LollipoWay) && !DefaultCheckWhetherCardIdIsNegated(CardId.LollipoWay)
                            && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true)
                            && Bot.GetMonstersInMainZone().Count <= 3 && Bot.Graveyard.Count(c => YummyMonster(c.Id)) >= 2
                            && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Extra && c.Id == CardId.LollipoWay))
                            preferred = CardId.LollipoWay;
                        return Prefer(cards, min, max, preferred, CardId.LollipoWay, CardId.CupsyWay, CardId.Herald);
                    }
                    if (hint == HintMsg.SynchroMaterial)
                        return Prefer(cards, min, max, CardId.Snatchy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao, CardId.Cupsy);
                    break;
                case CardId.CupsyWay:
                case CardId.CookyWay:
                case CardId.LollipoWay:
                    if (hint == HintMsg.AddToHand)
                        return SearchPair(cards, min, max);
                    if (hint == HintMsg.Discard)
                    {
                        int discard = source == CardId.CupsyWay && min == 1 ? WayDiscard() : 0;
                        if (discard != 0 && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Hand && c.Id == discard))
                            return Prefer(cards, min, max, discard);
                        if (source == CardId.CupsyWay && min == 1 && CanSaveInteraction(cards))
                            return Prefer(cards, min, max, CardId.Marshmao);
                        List<ClientCard> picks = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                            .Distinct().OrderBy(DiscardValue).Take(min).ToList();
                        return picks.Count == min ? picks : null;
                    }
                    if (hint == HintMsg.PosChange)
                        return Threat(cards, Math.Min(max, cards.Count(c => c.Controller == 1)), max);
                    if (hint == HintMsg.SpSummon)
                        return RevivePair(cards, min, max);
                    break;
                case CardId.Acroquey:
                case CardId.Mignon:
                    if (hint == HintMsg.Destroy)
                    {
                        if (source == CardId.Acroquey)
                        {
                            var flips = Duel.CurrentChainInfo.Where(c => c.ActivatePlayer == 0
                                && c.IsActivateCode(CardId.CookyWay)).SelectMany(c => c.Targets).ToList();
                            if (flips.Count > 0)
                                return Threat(cards.Where(c => !flips.Contains(c)).ToList(), min, max)
                                    ?? Threat(cards, min, max);
                        }
                        return Threat(cards, min, max);
                    }
                    if (hint == HintMsg.ToDeck)
                    {
                        int[] restock = Body(CardId.Snatchy, CardId.Gravity, CardId.Kagari) == null && !Bot.HasInExtra(CardId.Snatchy)
                            ? new[] { CardId.Snatchy, CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay }
                            : new[] { CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay, CardId.Snatchy };
                        return Names(cards.Where(ReserveForRecycling).ToList(), min, max, restock);
                    }
                    return Prefer(cards, min, max, CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao);
                case CardId.Marcher:
                case CardId.Elf:
                    return Prefer(cards, min, max, CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay, CardId.Masquerena);
                case CardId.Sorrowcat:
                    if (hint == HintMsg.ToDeck)
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, SorrowcatTargets);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Herald);
                    break;
                case CardId.Surprise:
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 1)
                            return Prefer(cards, min, max, CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay, CardId.Cupsy, CardId.Marshmao, CardId.Cooky);
                        return Prefer(cards, min, max, CardId.Marshmao, CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.LollipoWay, CardId.CupsyWay);
                    }
                    if (cards.Any(c => c.Controller == 1))
                    {
                        // After Cooky Way, leave harmless 0/0 bodies for
                        // battle. A set defender needs no inferred identity.
                        if (Duel.Player == 0 && hint == HintMsg.ReturnToHand && min == 2 && max == 2
                            && _usedTriggers.Contains(CardId.CookyWay))
                        {
                            var picks = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone)
                                .Distinct().OrderByDescending(c => c.IsFacedown() ? 1
                                    : c.Attack > 0 || c.Defense > 0 || c.IsFloodgate() ? 2 : 0)
                                .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).Take(2).ToList();
                            if (picks.Count == 2)
                                return picks;
                        }
                        return Threat(cards, min, max);
                    }
                    if (hint == HintMsg.ReturnToHand && min == 2)
                        return Names(cards, min, max, CardId.Cupsy, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Snatchy);
                    if (hint == HintMsg.ReturnToHand)
                        return Prefer(cards.Where(c => c.Location == CardLocation.SpellZone).ToList(), min, max, CardId.Mignon, CardId.Acroquey)
                            ?? Prefer(cards, min, max, CardId.Mignon, CardId.Acroquey);
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Duel.Player == 1 ? CardId.Acroquey : CardId.Mignon, CardId.Mignon, CardId.Acroquey);
                    break;
                case CardId.Assist:
                    if (hint == HintMsg.ToGrave)
                    {
                        if (cards.All(c => c.Location == CardLocation.Deck))
                            return Prefer(cards, min, max, Hand(CardId.Surprise) ? CardId.Marshmao : CardId.Surprise, CardId.Marshmao);
                        return Prefer(cards, min, max, CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Cupsy, CardId.Acroquey, CardId.Mignon);
                    }
                    var threat = Threat(cards.Where(c => c.IsOnField()).ToList(), min, max);
                    if (hint == HintMsg.ReturnToHand && min == 1 && max == 1 && threat != null && threat[0].IsCode(CardId.Elf))
                    {
                        ClientCard linkOne = AssistAgainstMignon(cards, threat[0]);
                        if (linkOne != null)
                            return new[] { linkOne };
                    }
                    return threat ?? Prefer(cards, min, max, CardId.Surprise, CardId.Cupsy, CardId.Assist, CardId.Mignon);
                case CardId.Masquerena:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.LittleKnight);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, CardId.Masquerena, CardId.Cooky, CardId.Marshmao, CardId.Cupsy, CardId.Lollipo, CardId.Snatchy, CardId.Elf);
                    break;
                case CardId.LittleKnight:
                    return Threat(cards.Where(c => c.IsOnField()).ToList(), min, max)
                        ?? Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight, CardId.Cupsy, CardId.Marshmao);
            }
            return null;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                // Elf points from zone 5 to 0/2 or from zone 6 to 2/4. Keep
                // the middle free for Herald and the other arrow for I:P.
                int[] order;
                if (cardId == CardId.Elf || cardId == CardId.Kagari || cardId == CardId.Snatchy || cardId == CardId.Sorrowcat)
                    order = new[] { Zones.z5, Zones.z6, Zones.z1, Zones.z3, Zones.z4, Zones.z0, Zones.z2 };
                else if (cardId == CardId.Herald || cardId == CardId.Masquerena || (Field(CardId.Elf) && Ways.Contains(cardId)))
                    order = new[] { Zones.z2, Zones.z0, Zones.z4 };
                else
                    order = new[] { Zones.z1, Zones.z3, Zones.z4, Zones.z0, Zones.z2 };
                int zone = order.FirstOrDefault(z => (z & available) != 0);
                if (zone != 0)
                    return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Herald || cardId == CardId.Marcher || Duel.Player == 1 || Duel.Turn == 1)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            if (Field(CardId.Mignon) && (Ways.Contains(cardId) || Starters.Contains(cardId))
                && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
