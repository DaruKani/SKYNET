using System;
using System.Collections.Generic;
using System.Linq;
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
            public const int Token = 52340445; // Sky Striker Ace Token
        }

        private static readonly int[] Starters = { CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.Marshmao };
        private static readonly int[] Ways = { CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay };

        // Uses, including negated uses, are different from successful resolutions.
        // Never assume a search, placement or revival succeeded.
        private readonly HashSet<int> _usedTriggers = new HashSet<int>();
        private bool _surpriseRevived, _surpriseBounced, _surpriseReturned;
        private int _surpriseOption;
        private ClientCard _noDirectAttack;

        public YummyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Fuwalos, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, () => Ready() && Duel.Player == 1
                && Enemy.GetFaceupMonsters().Count >= Bot.GetFaceupMonsters().Count + 2 && !Field(CardId.Herald));
            AddExecutor(ExecutorType.Activate, CardId.Herald, () => Card.Location == CardLocation.MonsterZone
                && Respond() && !DefaultCheckWhetherCardIdIsNegated(CardId.Herald));
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cupsy, () => Ready() && DefaultCheckWhetherBotCanSearch());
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
            AddExecutor(ExecutorType.GoToBattlePhase, () => Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c != _noDirectAttack && c.IsAttack())
                    .Sum(c => c.GetAttackPower()) >= Enemy.LifePoints);

            // The token line keeps the normal summon available if Kagari is stopped.
            AddExecutor(ExecutorType.Activate, CardId.Engage, () => !Hand(CardId.Drones) && Searchable(CardId.Drones) && Bot.HasInExtra(CardId.Kagari));
            AddExecutor(ExecutorType.SpSummon, CardId.Kagari, () => Materials(Body(CardId.Token)));
            AddExecutor(ExecutorType.Activate, CardId.Kagari, () => Ready() && Grave(CardId.Drones));
            AddExecutor(ExecutorType.Activate, CardId.Mignon, MignonEffect);
            AddExecutor(ExecutorType.Activate, CardId.Acroquey, AcroqueyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Drones, UseDrones);
            AddExecutor(ExecutorType.SpSummon, CardId.CupsyWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, CardId.LollipoWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, CardId.CookyWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, CardId.Cupsy, Extend);
            AddExecutor(ExecutorType.SpSummon, CardId.Cooky, Extend);
            AddExecutor(ExecutorType.SpSummon, CardId.Lollipo, Extend);
            AddExecutor(ExecutorType.Activate, CardId.Marshmao, SummonMarshmao);

            // Cooky can make Elf before Marcher. Cupsy and Drones normally make
            // Herald first. When short a discard, link Cupsy Way away for Lollipo.
            AddExecutor(ExecutorType.SpSummon, CardId.Elf, MakeElf);
            AddExecutor(ExecutorType.SpSummon, CardId.Sorrowcat, MakeSorrowcat);
            AddExecutor(ExecutorType.SpSummon, CardId.Gravity, MakeGravity);
            AddExecutor(ExecutorType.Activate, CardId.Sorrowcat, SorrowcatEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Marcher, MakeMarcher);
            AddExecutor(ExecutorType.SpSummon, CardId.Herald, MakeHerald);
            AddExecutor(ExecutorType.Activate, CardId.Surprise, UseSurprise);
            AddExecutor(ExecutorType.SpSummon, CardId.Snatchy, MakeSnatchy);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, MakeLittleKnight);
            foreach (int starter in Starters)
                AddExecutor(ExecutorType.Summon, starter, NormalStarter);
            AddExecutor(ExecutorType.Activate, CardId.OneForOne, OneForOneRecovery);
            // After the combo, each extra Beast also boosts every other Yummy.
            foreach (int starter in Starters)
            {
                if (starter == CardId.Marshmao)
                    AddExecutor(ExecutorType.Activate, CardId.Marshmao, () => Ready() && PushForBattle());
                else
                    AddExecutor(ExecutorType.SpSummon, starter, PushForBattle);
                AddExecutor(ExecutorType.Summon, starter, PushForBattle);
            }
            AddExecutor(ExecutorType.SpellSet, CardId.Surprise, () => !KeepFieldEmpty() && !Bot.HasInSpellZone(CardId.Surprise));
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
            if (link.IsActivateCode(CardId.Surprise))
            {
                _surpriseBounced |= _surpriseOption == 1;
                _surpriseRevived |= _surpriseOption == 2;
                _surpriseReturned |= _surpriseOption == 3;
            }
            if (link.IsActivateCode(CardId.Mignon) && link.ActivateDescription == Util.GetStringId(CardId.Mignon, 1))
                _usedTriggers.Add(CardId.Mignon);
            if (link.ActivateLocation != CardLocation.MonsterZone)
                return;
            if (link.IsActivateCode(Starters) || ((link.IsActivateCode(Ways) || link.IsActivateCode(CardId.Snatchy))
                && (link.ActivateDescription == Util.GetStringId(link.ActivateId, 0)
                    || (link.ActivateDescription == -1 && Duel.LastSummonedCards.Contains(link.RelatedCard)))))
                _usedTriggers.Add(link.ActivateId);
        }

        public override void OnChainEnd()
        {
            _surpriseOption = 0;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _surpriseBounced = _surpriseRevived = _surpriseReturned = false;
            _surpriseOption = 0;
            _noDirectAttack = null;
            _usedTriggers.Clear();
            base.OnNewTurn();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == _noDirectAttack && currentLocation != (int)CardLocation.MonsterZone)
                _noDirectAttack = null;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone
                && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Surprise))
                _noDirectAttack = card;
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

        private bool NormalStarter()
        {
            if (!OwnMain() || Ones().Count > 0)
                return false;
            if (Body(CardId.Herald, CardId.Masquerena, CardId.Elf) != null)
                return FreshLine() && Body(Ways) == null;
            return true;
        }

        private bool OneForOneRecovery()
        {
            return OwnMain() && Ready() && !Field(CardId.Herald) && Ones().Count == 0
                && Bot.HasInDeck(Starters) && (Bot.GetMonsterCount() == 0 || Body(CardId.Snatchy, CardId.Marcher, CardId.Gravity) != null
                    || Body(Ways) != null);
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
                // Both materials go to the GY before the trigger checks its pair.
                int incoming = (link.Id == CardId.Snatchy ? 1 : 0) + (partner.Id == CardId.Token ? 0 : 1);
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
            // The Sorrowcat route recycles a Synchro and turns Gravity into
            // a spare Link-1. Fall back to Marcher if the EMZ is occupied.
            return CanClimb() && Field(CardId.CupsyWay) && Bot.HasInExtra(CardId.Gravity)
                && Bot.GetMonstersInExtraZone().Count == 0 && Hand(CardId.Surprise)
                && (!Bot.HasInExtra(CardId.Marcher) || (Grave(CardId.Snatchy) && !Field(CardId.Mignon)))
                && Materials(Body(CardId.CupsyWay), One(CardId.Cooky, CardId.Cupsy, CardId.Lollipo, CardId.Marshmao));
        }

        private bool MakeGravity()
        {
            ClientCard tuner = Body(CardId.Sorrowcat);
            return tuner != null && tuner.Sequence >= 5 && Bot.HasInGraveyard(Ways)
                && Ones().Count > 0 && Materials(tuner);
        }

        private bool SorrowcatEffect()
        {
            if (!Ready() || Field(CardId.Herald) || Ones().Count == 0 || !Bot.HasInExtra(CardId.Herald))
                return false;
            return Card.Location == CardLocation.Grave ? Bot.HasInGraveyard(Ways) : Duel.Player == 1;
        }

        private bool MakeMarcher()
        {
            if (!CanClimb())
                return false;
            ClientCard partner = Field(CardId.Elf) ? One(CardId.Marshmao, CardId.Cooky, CardId.Lollipo, CardId.Cupsy) : One(CardId.Cooky, CardId.Cupsy, CardId.Lollipo, CardId.Marshmao);
            return Materials(Body(CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay), partner);
        }

        private bool MakeHerald()
        {
            if (Field(CardId.Herald))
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

        private bool SnatchyEffect()
        {
            if (!Ready())
                return false;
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
                return Duel.LastChainTargets.Contains(Card) || (Duel.Player == 1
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
            return Ready() && (SummonTrigger() ? EnemyBoard() || Enemy.Graveyard.Count > 0
                : Respond() && Enemy.GetFaceupMonsters().Count > 0);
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
                return Bot.HasInHandOrInSpellZone(CardId.Surprise) && !Bot.HasInDeck(CardId.Assist);
            if (desc == Util.GetStringId(CardId.Marshmao, 2))
                return (Duel.Player == 1 && !Field(CardId.Assist) && (Bot.HasInDeck(CardId.Assist) || Bot.HasInBanished(CardId.Assist)))
                    || !Grave(CardId.Surprise);
            if (desc == Util.GetStringId(CardId.Cooky, 2) || desc == Util.GetStringId(CardId.Lollipo, 2)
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

        private IList<ClientCard> SearchPair(IList<ClientCard> cards, int min, int max)
        {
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
            List<int> live = new List<int>();
            if (Enemy.GetFaceupMonsters().Count > 0 && !_usedTriggers.Contains(CardId.Cooky))
                live.Add(CardId.Cooky);
            if (!_usedTriggers.Contains(CardId.Marshmao) && !Field(CardId.Assist) && (Bot.HasInDeck(CardId.Assist) || Bot.HasInBanished(CardId.Assist)))
                live.Add(CardId.Marshmao);
            if (!_usedTriggers.Contains(CardId.Cupsy) && DefaultCheckWhetherBotCanSearch())
                live.Add(CardId.Cupsy);
            if (!_usedTriggers.Contains(CardId.Lollipo) && Enemy.Graveyard.Count > 0)
                live.Add(CardId.Lollipo);
            live.AddRange(new[] { CardId.Snatchy, CardId.CupsyWay, CardId.LollipoWay, CardId.CookyWay, CardId.Cupsy, CardId.Cooky, CardId.Marshmao, CardId.Lollipo });
            return Names(cards, min, max, live.ToArray());
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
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
                case CardId.Lollipo:
                    return Threat(cards, min, max);
                case CardId.Marshmao:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, CardId.Assist, Field(CardId.Mignon) ? CardId.Acroquey : CardId.Mignon, CardId.Acroquey);
                    return Prefer(cards, min, max, CardId.Surprise, CardId.Mignon, CardId.Assist, CardId.Acroquey);
                case CardId.Snatchy:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, CardId.Mignon, CardId.Acroquey);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CanFlip() ? CardId.CookyWay : CardId.CupsyWay, CardId.LollipoWay, CardId.CupsyWay, CardId.Herald);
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
                        return Threat(cards, min, max);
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
                        return Prefer(cards, min, max, CardId.CupsyWay, CardId.CookyWay, CardId.LollipoWay);
                    return Prefer(cards, min, max, CardId.Herald);
                case CardId.Surprise:
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 1)
                            return Prefer(cards, min, max, CardId.LollipoWay, CardId.CupsyWay, CardId.CookyWay, CardId.Cupsy, CardId.Marshmao, CardId.Cooky);
                        return Prefer(cards, min, max, CardId.Marshmao, CardId.Cupsy, CardId.Cooky, CardId.Lollipo, CardId.LollipoWay, CardId.CupsyWay);
                    }
                    if (cards.Any(c => c.Controller == 1))
                        return Threat(cards, min, max);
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
                    return Threat(cards.Where(c => c.IsOnField()).ToList(), min, max)
                        ?? Prefer(cards, min, max, CardId.Surprise, CardId.Cupsy, CardId.Assist, CardId.Mignon);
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
