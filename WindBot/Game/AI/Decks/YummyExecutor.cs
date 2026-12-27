using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Yummy", "AI_Yummy")]
    public class YummyExecutor : RouteExecutor
    {
        private const int Cupsy = 31425736, Cooky = 68810435, Lollipo = 4215180, Marshmao = 10966439;
        private const int CupsyWay = 31603289, CookyWay = 67098897, LollipoWay = 93192592;
        private const int Snatchy = 30581601, Mignon = 66975205, Acroquey = 93360904;
        private const int Surprise = 29369059, Assist = 86762958, OneForOne = 2295440;
        private const int Engage = 63166095, Drones = 52340444, Token = 52340445, Kagari = 63288573;
        private const int Marcher = 81846453, Sorrowcat = 46057733, Gravity = 23656668, Herald = 79606837;
        private const int Elf = 27381364, Masquerena = 65741786, LittleKnight = 29301450;
        private const int Fuwalos = 42141493, Nibiru = 27204311;
        private static readonly int[] Starters = { Cupsy, Cooky, Lollipo, Marshmao };
        private static readonly int[] Ways = { CupsyWay, LollipoWay, CookyWay };

        // Uses, including negated uses, are different from successful resolutions.
        // Never assume a search, placement or revival succeeded.
        private readonly HashSet<int> _usedTriggers = new HashSet<int>();
        private bool _surpriseRevived, _surpriseBounced, _surpriseReturned;
        private int _surpriseOption;
        private ClientCard _noDirectAttack;

        public YummyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Fuwalos, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, Nibiru, () => Ready() && Duel.Player == 1
                && Enemy.GetFaceupMonsters().Count >= Bot.GetFaceupMonsters().Count + 2 && !Field(Herald));
            AddExecutor(ExecutorType.Activate, Herald, () => Card.Location == CardLocation.MonsterZone
                && Respond() && !DefaultCheckWhetherCardIdIsNegated(Herald));
            AddExecutor(ExecutorType.Activate, LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, Cupsy, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Cooky, () => Ready() && Enemy.GetFaceupMonsters().Count > 0);
            AddExecutor(ExecutorType.Activate, Lollipo, () => Ready() && Enemy.Graveyard.Count > 0);
            AddExecutor(ExecutorType.Activate, Marshmao, () => Card.Location == CardLocation.MonsterZone && Ready()
                && (Duel.Player == 1 || Grave(Surprise) || !Hand(Surprise) || _surpriseRevived));
            AddExecutor(ExecutorType.Activate, Snatchy, SnatchyEffect);
            foreach (int way in Ways)
                AddExecutor(ExecutorType.Activate, way, WayEffect);
            AddExecutor(ExecutorType.Activate, Marcher, () => Ready() && Bot.HasInGraveyard(Ways));
            AddExecutor(ExecutorType.Activate, Elf, ElfEffect);
            AddExecutor(ExecutorType.Activate, Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, Assist, AssistEffect);
            AddExecutor(ExecutorType.Activate, Gravity, () => Ready() && Enemy.GetMonstersInExtraZone().Count > 0);
            AddExecutor(ExecutorType.GoToBattlePhase, () => Enemy.GetMonsterCount() == 0
                && Bot.GetFaceupMonsters().Where(c => c != _noDirectAttack && c.IsAttack())
                    .Sum(c => c.GetAttackPower()) >= Enemy.LifePoints);

            // The token line keeps the normal summon available if Kagari is stopped.
            AddExecutor(ExecutorType.Activate, Engage, () => !Hand(Drones) && Searchable(Drones) && Bot.HasInExtra(Kagari));
            AddExecutor(ExecutorType.SpSummon, Kagari, () => Materials(Body(Token)));
            AddExecutor(ExecutorType.Activate, Kagari, () => Ready() && Grave(Drones));
            AddExecutor(ExecutorType.Activate, Mignon, MignonEffect);
            AddExecutor(ExecutorType.Activate, Acroquey, AcroqueyEffect);
            AddExecutor(ExecutorType.Activate, Drones, UseDrones);
            AddExecutor(ExecutorType.SpSummon, CupsyWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, LollipoWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, CookyWay, MakeWay);
            AddExecutor(ExecutorType.SpSummon, Cupsy, Extend);
            AddExecutor(ExecutorType.SpSummon, Cooky, Extend);
            AddExecutor(ExecutorType.SpSummon, Lollipo, Extend);
            AddExecutor(ExecutorType.Activate, Marshmao, SummonMarshmao);

            // Cooky can make Elf before Marcher. Cupsy and Drones normally make
            // Herald first. When short a discard, link Cupsy Way away for Lollipo.
            AddExecutor(ExecutorType.SpSummon, Elf, MakeElf);
            AddExecutor(ExecutorType.SpSummon, Sorrowcat, MakeSorrowcat);
            AddExecutor(ExecutorType.SpSummon, Gravity, MakeGravity);
            AddExecutor(ExecutorType.Activate, Sorrowcat, SorrowcatEffect);
            AddExecutor(ExecutorType.SpSummon, Marcher, MakeMarcher);
            AddExecutor(ExecutorType.SpSummon, Herald, MakeHerald);
            AddExecutor(ExecutorType.Activate, Surprise, UseSurprise);
            AddExecutor(ExecutorType.SpSummon, Snatchy, MakeSnatchy);
            AddExecutor(ExecutorType.SpSummon, LittleKnight, MakeLittleKnight);
            foreach (int starter in Starters)
                AddExecutor(ExecutorType.Summon, starter, NormalStarter);
            AddExecutor(ExecutorType.Activate, OneForOne, OneForOneRecovery);
            // After the combo, each extra Beast also boosts every other Yummy.
            foreach (int starter in Starters)
            {
                if (starter == Marshmao)
                    AddExecutor(ExecutorType.Activate, Marshmao, () => Ready() && PushForBattle());
                else
                    AddExecutor(ExecutorType.SpSummon, starter, PushForBattle);
                AddExecutor(ExecutorType.Summon, starter, PushForBattle);
            }
            AddExecutor(ExecutorType.SpellSet, Surprise, () => !KeepFieldEmpty() && !Bot.HasInSpellZone(Surprise));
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
            if (link.IsActivateCode(Surprise))
            {
                _surpriseBounced |= _surpriseOption == 1;
                _surpriseRevived |= _surpriseOption == 2;
                _surpriseReturned |= _surpriseOption == 3;
            }
            if (link.IsActivateCode(Mignon) && link.ActivateDescription == Util.GetStringId(Mignon, 1))
                _usedTriggers.Add(Mignon);
            if (link.ActivateLocation != CardLocation.MonsterZone)
                return;
            if (link.IsActivateCode(Starters) || ((link.IsActivateCode(Ways) || link.IsActivateCode(Snatchy))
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
                && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Surprise))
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
            return (c.IsCode(Starters) || c.IsCode(Token)) && !c.IsTuner()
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
            return OwnMain() && Ready() && (Body(Kagari, Snatchy, Gravity) != null
                || (Bot.GetMonsterCount() == 0 && Bot.HasInExtra(Kagari)));
        }

        private bool FreshLine()
        {
            return !_usedTriggers.Contains(Snatchy) && !_usedTriggers.Contains(CupsyWay)
                && Bot.HasInExtra(Snatchy) && Bot.HasInExtra(CupsyWay) && Bot.GetCardCountInDeck(Starters) >= 2;
        }

        private bool NormalStarter()
        {
            if (!OwnMain() || Ones().Count > 0)
                return false;
            if (Body(Herald, Masquerena, Elf) != null)
                return FreshLine() && Body(Ways) == null;
            return true;
        }

        private bool OneForOneRecovery()
        {
            return OwnMain() && Ready() && !Field(Herald) && Ones().Count == 0
                && Bot.HasInDeck(Starters) && (Bot.GetMonsterCount() == 0 || Body(Snatchy, Marcher, Gravity) != null
                    || Body(Ways) != null);
        }

        private bool Extend()
        {
            if (Card.Location != CardLocation.Hand || !OwnMain() || Field(Masquerena))
                return false;
            if (Field(Herald))
            {
                // Keep the planned Marshmao revival, but let a spare hand summon
                // replace it after an interruption or a spent Surprise.
                if (Ones().Count != 0 || (!_surpriseRevived && Hand(Surprise) && Grave(Marshmao)
                    && !_usedTriggers.Contains(Marshmao)))
                    return false;
                if (Field(Elf) && Body(Ways) != null)
                    return Bot.HasInExtra(Masquerena) && Bot.HasInExtra(LittleKnight);
                return (Field(Snatchy) || (Field(CupsyWay) && Bot.HasInExtra(Snatchy)))
                    && Bot.HasInExtra(LollipoWay) && !_usedTriggers.Contains(LollipoWay);
            }
            if (Body(Snatchy, Kagari, Gravity) != null && Body(Ways) == null)
                return Ones().Count == 0;
            if (Body(Ways) == null || Field(Elf) || Field(Marcher))
                return false;
            // Keep the second slot for Marshmao, who cannot come out after Elf or Marcher.
            int count = Ones().Count;
            return count == 0 || (count == 1 && (Field(Marshmao) || !Hand(Marshmao)));
        }

        private bool PushForBattle()
        {
            return Card.Location == CardLocation.Hand && OwnMain() && Duel.Phase == DuelPhase.Main1
                && Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                && Bot.HasInSpellZone(Mignon, true, true) && Bot.GetMonstersInMainZone().Count < 5;
        }

        private bool KeepFieldEmpty()
        {
            return Hand(Fuwalos) && Bot.GetFieldCount() == 0 && !Bot.HasInHand(Starters)
                && !Bot.HasInGraveyard(Starters) && !Bot.HasInGraveyard(Ways);
        }

        private bool SummonMarshmao()
        {
            if (Card.Location != CardLocation.Hand || !OwnMain() || !Ready() || Field(Marshmao))
                return false;
            if (Bot.GetMonsterCount() == 0)
                return !Bot.HasInHand(new[] { Cupsy, Cooky, Lollipo });
            return Body(Ways) != null ? Ones().Count < 2 : Field(Snatchy) && Ones().Count == 0;
        }

        private bool MignonEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CanRecycle();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Mignon) && (Field(Snatchy) || Field(Gravity) || _usedTriggers.Contains(Snatchy)
                    || (Duel.MainPhase != null && Duel.MainPhase.CanBattlePhase
                        && (Body(Ways) != null || Body(Starters) != null)
                        && (!Bot.HasInExtra(Snatchy) || Bot.GetMonstersInExtraZone().Count > 0)));
            return Bot.HasInGraveyard(Starters) && (Body(Snatchy, Gravity, Kagari) != null);
        }

        private bool AcroqueyEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CanRecycle();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Mignon) && !Field(Acroquey) && (Field(Snatchy) || Field(Herald));
            return ActivateDescription == Util.GetStringId(Acroquey, 1) || EnemyBoard() || AI.SelectingEffectYn;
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
                return c.IsFaceup() && (c.IsCode(Starters) || c.IsCode(Ways) || c.Id == Snatchy);
            if (c.Location != CardLocation.Grave)
                return false;
            if (c.Id == Snatchy)
                return !Bot.HasInExtra(Snatchy);
            return c.IsCode(Ways) && !Bot.HasInExtra(Ways)
                && (!Field(Elf) || Bot.Graveyard.Count(g => g.IsCode(Ways)) > 2);
        }

        private bool MakeSnatchy()
        {
            if (Body(Snatchy, Gravity, Kagari, Marcher, Sorrowcat, LollipoWay) != null)
                return false;
            if (Field(CupsyWay))
            {
                if (_usedTriggers.Contains(LollipoWay) || !Bot.HasInExtra(LollipoWay))
                    return false;
                bool canRevive = !_usedTriggers.Contains(Mignon) && Bot.HasInGraveyard(Starters)
                    && (Bot.HasInSpellZone(Mignon, true, true) || Hand(Mignon)
                        || (!_usedTriggers.Contains(Snatchy) && Bot.HasInDeck(Mignon)));
                return (Ones().Count > 0 || canRevive) && Materials(Body(CupsyWay));
            }
            if (Field(CookyWay) || ((Field(Herald) || Field(Masquerena)) && !FreshLine()))
                return false;
            if (!Bot.HasInExtra(Ways) && Field(Mignon) && (_usedTriggers.Contains(Mignon)
                || !Bot.HasInGraveyard(Starters)))
                return false;
            return Materials(One(Cupsy, Cooky, Lollipo, Marshmao));
        }

        private bool MakeWay()
        {
            ClientCard link = Body(Kagari, Gravity, Snatchy);
            ClientCard partner = One(Token, Cupsy, Cooky, Lollipo, Marshmao);
            if (link == null || partner == null || _usedTriggers.Contains(Card.Id) || Field(Card.Id))
                return false;
            if (Card.Id == CupsyWay)
            {
                if (!DefaultCheckWhetherBotCanSearch() || Bot.GetCardCountInDeck(Starters) < 2)
                    return false;
            }
            else if (Card.Id == LollipoWay)
            {
                // Both materials go to the GY before the trigger checks its pair.
                int incoming = (link.Id == Snatchy ? 1 : 0) + (partner.Id == Token ? 0 : 1);
                int stored = Bot.Graveyard.Count(c => c.IsCode(Starters) || c.IsCode(Ways) || c.Id == Snatchy);
                if (incoming + stored < 2 || Bot.GetMonstersInMainZone().Count >= 5)
                    return false;
            }
            else if (!CanFlip() && (!Bot.HasInGraveyard(Starters) || (Field(Herald)
                && Field(LollipoWay) && Bot.HasInExtra(Elf))))
                return false;
            return Materials(link, partner);
        }

        private bool CanClimb()
        {
            return Body(Ways) != null && Ones().Count >= 2 && Bot.HasInExtra(Herald) && !Field(Herald);
        }

        private bool MakeSorrowcat()
        {
            // The Sorrowcat route recycles a Synchro and turns Gravity into
            // a spare Link-1. Fall back to Marcher if the EMZ is occupied.
            return CanClimb() && Field(CupsyWay) && Bot.HasInExtra(Gravity)
                && Bot.GetMonstersInExtraZone().Count == 0 && Hand(Surprise)
                && (!Bot.HasInExtra(Marcher) || (Grave(Snatchy) && !Field(Mignon)))
                && Materials(Body(CupsyWay), One(Cooky, Cupsy, Lollipo, Marshmao));
        }

        private bool MakeGravity()
        {
            ClientCard tuner = Body(Sorrowcat);
            return tuner != null && tuner.Sequence >= 5 && Bot.HasInGraveyard(Ways)
                && Ones().Count > 0 && Materials(tuner);
        }

        private bool SorrowcatEffect()
        {
            if (!Ready() || Field(Herald) || Ones().Count == 0 || !Bot.HasInExtra(Herald))
                return false;
            return Card.Location == CardLocation.Grave ? Bot.HasInGraveyard(Ways) : Duel.Player == 1;
        }

        private bool MakeMarcher()
        {
            if (!CanClimb())
                return false;
            ClientCard partner = Field(Elf) ? One(Marshmao, Cooky, Lollipo, Cupsy) : One(Cooky, Cupsy, Lollipo, Marshmao);
            return Materials(Body(LollipoWay, CupsyWay, CookyWay), partner);
        }

        private bool MakeHerald()
        {
            if (Field(Herald))
                return false;
            ClientCard tuner = Body(Marcher, Sorrowcat);
            if (tuner != null)
                return Materials(tuner, One(Marshmao, Cupsy, Lollipo, Cooky));
            List<ClientCard> ones = Ones();
            return ones.Count >= 2 && Materials(Body(Ways), ones[0], ones[1]);
        }

        private bool MakeElf()
        {
            if (Field(Elf) || Field(Marcher))
                return false;
            if (Field(CupsyWay) && !Field(Herald) && Field(Cupsy) && Field(Marshmao)
                && !Grave(Kagari) && Field(Mignon) && Bot.HasInExtra(Snatchy) && Bot.HasInExtra(LollipoWay))
                return Materials(Body(CupsyWay), Body(Marshmao));
            if (!Field(LollipoWay) || (!Field(Herald) && CanClimb()))
                return false;
            return Materials(Body(LollipoWay), One(Cupsy, Lollipo, Cooky, Marshmao));
        }

        private bool MakeMasquerena()
        {
            return Field(Elf) && Field(Herald) && !Field(Masquerena) && Bot.HasInExtra(LittleKnight)
                && !(CanFlip() && Field(Snatchy) && Bot.HasInExtra(CookyWay))
                && Materials(Body(LollipoWay, CupsyWay, CookyWay), One(Marshmao, Cupsy, Lollipo, Cooky));
        }

        private bool MakeLittleKnight()
        {
            if (!EnemyBoard() || Field(Masquerena) || Field(Herald) || Field(Elf))
                return false;
            return Materials(Body(CupsyWay, CookyWay, LollipoWay, Snatchy), One(Cupsy, Lollipo, Cooky, Marshmao));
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
                return !Field(Mignon) && (Live(Mignon) || (!Field(Acroquey) && Live(Acroquey)));
            if (ActivateDescription != Util.GetStringId(Snatchy, 1) || Bot.LifePoints <= 100 || Ones().Count == 0)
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
                    || !Bot.Graveyard.Any(c => c.IsCode(Starters) || c.IsCode(Ways) || c.Id == Snatchy))
                    return false;
                return Duel.LastChainTargets.Contains(Card) || (Duel.Player == 1
                    && (EnemyBoard() || (Grave(Cupsy) && !_usedTriggers.Contains(Cupsy))));
            }
            if (!Ready() || !SummonTrigger())
                return false;
            if (Card.Id == CupsyWay)
                return DefaultCheckWhetherBotCanSearch();
            if (Card.Id == CookyWay)
                return CanFlip();
            return Bot.GetMonstersInMainZone().Count <= 3;
        }

        private bool ElfEffect()
        {
            return Ready() && (Duel.Player == 1 || OwnMain() || (Respond() && Duel.LastChainTargets.Contains(Card)))
                && (Bot.HasInGraveyard(Ways) || (Enemy.GetMonsterCount() > 0 && Grave(Masquerena)));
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
            return Ready() && Duel.Player == 1 && RemovalWindow() && Bot.HasInExtra(LittleKnight)
                && (LastingTarget() || (Respond() && Duel.LastChainTargets.Contains(Card)))
                && Bot.GetFaceupMonsters().Any(c => c != Card && c.Id != Herald && c.HasType(CardType.Effect));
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
                return OwnMain() && !_usedTriggers.Contains(Marshmao)
                    && ((!Field(Herald) && !Grave(Marshmao) && Bot.HasInDeck(Marshmao) && Hand(Surprise) && !_surpriseRevived)
                        || (Hand(Marshmao) && !Bot.HasInHandOrInSpellZone(Surprise) && !Grave(Surprise) && Bot.HasInDeck(Surprise)));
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
                && c.Location == CardLocation.SpellZone && c.IsFaceup() && c.IsCode(Mignon, Acroquey)))
            {
                _surpriseOption = 3;
                return true;
            }
            if (RemovalWindow() && BounceAvailable() && (Duel.Player == 1 || Respond() || (OwnMain() && Field(Herald)
                && (_surpriseRevived || !Grave(Marshmao)))))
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
            if (Grave(Kagari) && Field(CupsyWay) && !_usedTriggers.Contains(Snatchy) && Live(Mignon))
                return false;
            bool recover = Grave(Marshmao) && !_usedTriggers.Contains(Marshmao)
                && (Field(Herald) || Field(Marcher) || Field(Sorrowcat));
            bool stranded = Ones().Count == 0 && Bot.HasInGraveyard(Starters)
                && (Body(Snatchy, Gravity, Marcher, Sorrowcat) != null || Body(Ways) != null || Bot.GetMonsterCount() == 0);
            if (!recover && !stranded)
                return false;
            _surpriseOption = 2;
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            int bounce = options.IndexOf(Util.GetStringId(Surprise, 1));
            int revive = options.IndexOf(Util.GetStringId(Surprise, 2));
            int field = options.IndexOf(Util.GetStringId(Surprise, 3));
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
            if (desc == Util.GetStringId(Cupsy, 2))
                return Bot.HasInHandOrInSpellZone(Surprise) && !Bot.HasInDeck(Assist);
            if (desc == Util.GetStringId(Marshmao, 2))
                return (Duel.Player == 1 && !Field(Assist) && (Bot.HasInDeck(Assist) || Bot.HasInBanished(Assist)))
                    || !Grave(Surprise);
            if (desc == Util.GetStringId(Cooky, 2) || desc == Util.GetStringId(Lollipo, 2)
                || desc == Util.GetStringId(Engage, 0) || desc == Util.GetStringId(Surprise, 4))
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
            bool needCupsy = !_usedTriggers.Contains(Cupsy) && !Hand(Cupsy) && !Hand(Surprise);
            List<int> desired = new List<int>();
            if (needCupsy)
                desired.Add(Cupsy);
            if (!Hand(Marshmao) && !Field(Marshmao))
                desired.Add(Marshmao);
            foreach (int id in new[] { Cooky, Lollipo, Cupsy, Marshmao })
                if (!Hand(id))
                    desired.Add(id);
            return Names(cards, min, max, desired.ToArray());
        }

        private int DiscardValue(ClientCard c)
        {
            if (Bot.Hand.Count(other => other.Id == c.Id) > 1)
                return 0;
            if (c.Id == Surprise)
                return 100;
            if (c.Id == Cupsy && !_usedTriggers.Contains(Cupsy))
                return 95;
            if (c.Id == Cooky || c.Id == Lollipo || c.Id == Cupsy)
                return Bot.Hand.Any(h => h != c && h.IsCode(Cupsy, Cooky, Lollipo)) ? 5 : 90;
            if (c.Id == Marshmao)
                return 80;
            if (c.IsCode(Engage, Drones, Mignon, Acroquey, Assist, Fuwalos, OneForOne))
                return 10;
            return 20;
        }

        private IList<ClientCard> RevivePair(IList<ClientCard> cards, int min, int max)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(LollipoWay) && min == 2)
            {
                // These two return negated. Revive materials, not live triggers.
                if (Grave(Kagari) && Field(Herald) && !_surpriseRevived)
                    return Names(cards, min, max, Cupsy, Snatchy, Cooky, Lollipo, Marshmao);
                return Names(cards, min, max, Cupsy, Marshmao, Cooky, Lollipo, Snatchy);
            }
            List<int> live = new List<int>();
            if (Enemy.GetFaceupMonsters().Count > 0 && !_usedTriggers.Contains(Cooky))
                live.Add(Cooky);
            if (!_usedTriggers.Contains(Marshmao) && !Field(Assist) && (Bot.HasInDeck(Assist) || Bot.HasInBanished(Assist)))
                live.Add(Marshmao);
            if (!_usedTriggers.Contains(Cupsy) && DefaultCheckWhetherBotCanSearch())
                live.Add(Cupsy);
            if (!_usedTriggers.Contains(Lollipo) && Enemy.Graveyard.Count > 0)
                live.Add(Lollipo);
            live.AddRange(new[] { Snatchy, CupsyWay, LollipoWay, CookyWay, Cupsy, Cooky, Marshmao, Lollipo });
            return Names(cards, min, max, live.ToArray());
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case Engage:
                case Kagari:
                    return Prefer(cards, min, max, Drones);
                case OneForOne:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Fuwalos, Lollipo, Marshmao, Nibiru, Cooky);
                    return Prefer(cards, min, max, Cupsy, Cooky, Marshmao, Lollipo);
                case Cupsy:
                    if (!Bot.HasInHandOrInSpellZone(Surprise))
                        return Prefer(cards, min, max, Surprise, Marshmao, Cooky, Lollipo, Mignon);
                    return Prefer(cards, min, max, Hand(Marshmao) ? Cooky : Marshmao, Lollipo, Assist, Surprise);
                case Cooky:
                case Lollipo:
                    return Threat(cards, min, max);
                case Marshmao:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Assist, Field(Mignon) ? Acroquey : Mignon, Acroquey);
                    return Prefer(cards, min, max, Surprise, Mignon, Assist, Acroquey);
                case Snatchy:
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Mignon, Acroquey);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CanFlip() ? CookyWay : CupsyWay, LollipoWay, CupsyWay, Herald);
                    if (hint == HintMsg.SynchroMaterial)
                        return Prefer(cards, min, max, Snatchy, Cooky, Lollipo, Marshmao, Cupsy);
                    break;
                case CupsyWay:
                case CookyWay:
                case LollipoWay:
                    if (hint == HintMsg.AddToHand)
                        return SearchPair(cards, min, max);
                    if (hint == HintMsg.Discard)
                    {
                        List<ClientCard> picks = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                            .Distinct().OrderBy(DiscardValue).Take(min).ToList();
                        return picks.Count == min ? picks : null;
                    }
                    if (hint == HintMsg.PosChange)
                        return Threat(cards, Math.Min(max, cards.Count(c => c.Controller == 1)), max);
                    if (hint == HintMsg.SpSummon)
                        return RevivePair(cards, min, max);
                    break;
                case Acroquey:
                case Mignon:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.ToDeck)
                    {
                        int[] restock = Body(Snatchy, Gravity, Kagari) == null && !Bot.HasInExtra(Snatchy)
                            ? new[] { Snatchy, CupsyWay, LollipoWay, CookyWay }
                            : new[] { CupsyWay, LollipoWay, CookyWay, Snatchy };
                        return Names(cards.Where(ReserveForRecycling).ToList(), min, max, restock);
                    }
                    return Prefer(cards, min, max, Cupsy, Cooky, Lollipo, Marshmao);
                case Marcher:
                case Elf:
                    return Prefer(cards, min, max, LollipoWay, CupsyWay, CookyWay, Masquerena);
                case Sorrowcat:
                    if (hint == HintMsg.ToDeck)
                        return Prefer(cards, min, max, CupsyWay, CookyWay, LollipoWay);
                    return Prefer(cards, min, max, Herald);
                case Surprise:
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 1)
                            return Prefer(cards, min, max, LollipoWay, CupsyWay, CookyWay, Cupsy, Marshmao, Cooky);
                        return Prefer(cards, min, max, Marshmao, Cupsy, Cooky, Lollipo, LollipoWay, CupsyWay);
                    }
                    if (cards.Any(c => c.Controller == 1))
                        return Threat(cards, min, max);
                    if (hint == HintMsg.ReturnToHand && min == 2)
                        return Names(cards, min, max, Cupsy, Marshmao, Cooky, Lollipo, Snatchy);
                    if (hint == HintMsg.ReturnToHand)
                        return Prefer(cards.Where(c => c.Location == CardLocation.SpellZone).ToList(), min, max, Mignon, Acroquey)
                            ?? Prefer(cards, min, max, Mignon, Acroquey);
                    if (hint == HintMsg.ToField)
                        return Prefer(cards, min, max, Duel.Player == 1 ? Acroquey : Mignon, Mignon, Acroquey);
                    break;
                case Assist:
                    if (hint == HintMsg.ToGrave)
                    {
                        if (cards.All(c => c.Location == CardLocation.Deck))
                            return Prefer(cards, min, max, Hand(Surprise) ? Marshmao : Surprise, Marshmao);
                        return Prefer(cards, min, max, Marshmao, Cooky, Lollipo, Cupsy, Acroquey, Mignon);
                    }
                    return Threat(cards.Where(c => c.IsOnField()).ToList(), min, max)
                        ?? Prefer(cards, min, max, Surprise, Cupsy, Assist, Mignon);
                case Masquerena:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, LittleKnight);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, Masquerena, Cooky, Marshmao, Cupsy, Lollipo, Snatchy, Elf);
                    break;
                case LittleKnight:
                    return Threat(cards.Where(c => c.IsOnField()).ToList(), min, max)
                        ?? Threat(cards, min, max) ?? Prefer(cards, min, max, LittleKnight, Cupsy, Marshmao);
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
                if (cardId == Elf || cardId == Kagari || cardId == Snatchy || cardId == Sorrowcat)
                    order = new[] { Zones.z5, Zones.z6, Zones.z1, Zones.z3, Zones.z4, Zones.z0, Zones.z2 };
                else if (cardId == Herald || cardId == Masquerena || (Field(Elf) && Ways.Contains(cardId)))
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
            if ((cardId == Herald || cardId == Marcher || Duel.Player == 1 || Duel.Turn == 1)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            if (Field(Mignon) && (Ways.Contains(cardId) || Starters.Contains(cardId))
                && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
