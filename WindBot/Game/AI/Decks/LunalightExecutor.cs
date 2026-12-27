using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.LunalightExecutor.CardId;

namespace WindBot.Game.AI.Decks
{
    [Deck("Lunalight", "AI_Lunalight")]
    public class LunalightExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int GoldLeo = 8379983; // Lunalight Gold Leo
            public const int Chick = 35618217; // Lunalight Kaleido Chick
            public const int Sheep = 11317977; // Lunalight Black Sheep
            public const int Hound = 35763582; // Lunalight Silver Hound
            public const int Marten = 50546208; // Lunalight Yellow Marten
            public const int Tiger = 83190280; // Lunalight Tiger
            public const int Wolf = 47705572; // Lunalight Wolf
            public const int Bird = 14152693; // Lunalight Emerald Bird
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Masquerade = 2344618; // Lunalight Masquerade
            public const int Burial = 81439173; // Foolish Burial
            public const int Tenki = 57103969; // Fire Formation - Tenki
            public const int Poly = 24094653; // Polymerization
            public const int Perfume = 48444114; // Luna Light Perfume
            public const int Fusion = 87931906; // Lunalight Fusion
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Liger = 54701958; // Lunalight Liger Dancer
            public const int Dancer = 81196066; // Lunalight Perfume Dancer
            public const int LeoDancer = 24550676; // Lunalight Leo Dancer
            public const int Sabre = 88753594; // Lunalight Sabre Dancer
            public const int Cat = 51777272; // Lunalight Cat Dancer
            public const int Panther = 97165977; // Lunalight Panther Dancer
            public const int Granite = 32530043; // Gallant Granite
        }

        // Re-evaluate the short route on each offer. Keep only facts the field does
        // not show, including Chick's extra fusion name (it does not change CurrentCode).
        private readonly Dictionary<ClientCard, int> _fusionNames = new Dictionary<ClientCard, int>();
        private int _sentName;
        private bool _usedHound;
        private ClientCard _summonedLeo;
        private bool _usedMasquerade;
        private bool _usedRecovery;
        private bool _graveMaterial;
        private bool _madeLiger;
        private int _fusionTarget;

        public LunalightExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, C.Hound, SilverHound);
            AddExecutor(ExecutorType.Activate, C.Liger, Sweep);
            AddExecutor(ExecutorType.Activate, C.Nibiru, Nibiru);
            AddExecutor(ExecutorType.Activate, C.LeoDancer, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, C.Sabre, () => Ready() && CanAttackThisTurn()
                && (Field(C.Liger) || Field(C.LeoDancer) || Field(C.Panther) || Field(C.Cat)));
            AddExecutor(ExecutorType.Activate, C.Panther, () => Ready() && CanAttackThisTurn() && MultipleAttacks());
            AddExecutor(ExecutorType.Activate, C.Cat, CatDancer);

            // Put Perfume Dancer on chain first. Masquerade recycles the first
            // Polymerization, leaving Chick's once-per-turn recovery for Liger.
            AddExecutor(ExecutorType.Activate, C.Dancer, () => (Effect(0) || OptionalTrigger(CardLocation.MonsterZone))
                && Ready() && Searchable(C.Perfume));
            AddExecutor(ExecutorType.Activate, C.Marten, () => (Effect(1) || OptionalTrigger(CardLocation.Grave))
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, C.GoldLeo, GoldLeo);
            AddExecutor(ExecutorType.Summon, C.GoldLeo, () => !Field(C.GoldLeo) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Masquerade, Masquerade);
            AddExecutor(ExecutorType.Activate, C.Burial, FoolishBurial);
            AddExecutor(ExecutorType.Activate, C.Tenki, () => Ready() && DefaultCheckWhetherBotCanSearch() && !_madeLiger);
            AddExecutor(ExecutorType.Summon, C.Chick, () => !Field(C.Chick) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Chick, KaleidoChick);
            AddExecutor(ExecutorType.Activate, C.Sheep, BlackSheep);
            AddExecutor(ExecutorType.Activate, C.Bird, EmeraldBird);
            AddExecutor(ExecutorType.Summon, C.Bird, () => Hand(C.Hound) || Hand(C.Marten) || Hand(C.Poly));

            AddExecutor(ExecutorType.Activate, C.Poly, () => Ready() && Field(C.GoldLeo) && Field(C.Chick)
                && !Field(C.Dancer) && !_madeLiger);
            AddExecutor(ExecutorType.Activate, C.Perfume, LunaLightPerfume);
            AddExecutor(ExecutorType.Activate, C.Tiger, Tiger);
            AddExecutor(ExecutorType.Activate, C.Dancer, PerfumeDancer);
            AddExecutor(ExecutorType.SpSummon, C.Granite, () => Field(C.Liger) && Field(C.Marten)
                && Field(C.Chick) && Searchable(C.Nibiru));
            AddExecutor(ExecutorType.Activate, C.Granite, () => Effect(0) && Ready() && Searchable(C.Nibiru));
            AddExecutor(ExecutorType.Activate, C.Marten, ResetTiger);
            AddExecutor(ExecutorType.SpSummon, C.Tiger, Pendulum);
            AddExecutor(ExecutorType.SpSummon, C.Wolf, Pendulum);
            AddExecutor(ExecutorType.Activate, C.Fusion, () => Ready() && ForecastFusion(C.Fusion) == C.Liger
                && ForecastFusion(C.Poly) != C.Liger);
            AddExecutor(ExecutorType.Activate, C.Poly, Fuse);
            AddExecutor(ExecutorType.Activate, C.Fusion, Fuse);
            AddExecutor(ExecutorType.Activate, C.Wolf, Wolf);
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _fusionNames.Clear();
            _summonedLeo = null;
            _usedHound = _usedMasquerade = _usedRecovery = _graveMaterial = _madeLiger = false;
            _sentName = 0;
            _fusionTarget = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _sentName = 0;
            _fusionTarget = 0;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card != null && card.IsFacedown()) _fusionNames.Remove(card);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null) return;
            if (previousLocation == (int)CardLocation.MonsterZone && currentLocation != previousLocation)
                _fusionNames.Remove(card);
            if (previousControler != 0 || currentControler != 0) return;
            // Gold Leo has two optional triggers. A later Lunalight sent to the
            // graveyard opens the recovery window, even if the search was skipped.
            if (card.IsCode(C.GoldLeo) && currentLocation == (int)CardLocation.MonsterZone
                && previousLocation != currentLocation)
                _summonedLeo = card;
            if (currentLocation == (int)CardLocation.Grave && Lunalight(card))
                _summonedLeo = null;
            if (card.IsCode(C.Liger) && previousLocation == (int)CardLocation.Extra
                && currentLocation == (int)CardLocation.MonsterZone)
                _madeLiger = true;
            ChainInfo link = RouteLink();
            if (link == null) return;

            if (link.IsActivateCode(C.Hound) && previousLocation == (int)CardLocation.Deck
                && currentLocation == (int)CardLocation.MonsterZone)
                _usedHound = true;
            if (link.IsActivateCode(C.Chick) && card.IsCode(C.LeoDancer, C.Panther, C.Cat)
                && previousLocation == (int)CardLocation.Extra && currentLocation == (int)CardLocation.Grave)
                _sentName = card.Id;
            if (link.IsActivateCode(C.Masquerade))
            {
                if (card.IsCode(C.Poly) && currentLocation == (int)CardLocation.Hand)
                    _usedRecovery = true;
                if (previousLocation == (int)CardLocation.Hand && currentLocation == (int)CardLocation.Grave)
                    _graveMaterial = true;
            }
            if (link.IsActivateCode(C.Poly, C.Fusion) && previousLocation == (int)CardLocation.Grave
                && currentLocation == (int)CardLocation.Removed)
                _graveMaterial = false;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0) return;
            if (link.IsActivateCode(C.Hound) && link.ActivateDescription == Util.GetStringId(C.Hound, 0))
                _usedHound = true;
            if (link.IsActivateCode(C.Masquerade) && link.ActivateDescription == Util.GetStringId(C.Masquerade, 0))
                _usedMasquerade = true;
            if (link.IsActivateCode(C.Masquerade) && link.ActivateDescription != Util.GetStringId(C.Masquerade, 0)
                && _usedMasquerade && Bot.HasInGraveyardOrInBanished(C.Poly))
                _usedRecovery = true;
            if (link.IsActivateCode(C.Chick) && link.ActivateLocation == CardLocation.MonsterZone && _sentName != 0
                && !Duel.IsCurrentSolvingChainNegated() && link.RelatedCard.Location == CardLocation.MonsterZone
                && link.RelatedCard.IsFaceup() && !link.RelatedCard.IsDisabled())
                _fusionNames[link.RelatedCard] = _sentName;
        }

        // Evaluate just the next Fusion. The actual list may change before
        // resolution, so the engine's offered Fusion Monsters still decide.
        private static bool Lunalight(ClientCard c)
        {
            return c.IsCode(C.GoldLeo, C.Chick, C.Marten, C.Hound, C.Bird, C.Sheep, C.Tiger, C.Wolf,
                C.Dancer, C.LeoDancer, C.Sabre, C.Cat, C.Panther, C.Liger);
        }

        private bool FusionName(ClientCard card, int name)
        {
            int copied;
            return card.CurrentCode == name || _fusionNames.TryGetValue(card, out copied) && copied == name;
        }

        private int ForecastFusion(int source)
        {
            var material = Bot.GetFaceupMonsters().Where(c => Lunalight(c) && !c.IsCode(C.Liger, C.LeoDancer, C.Sabre)).ToList();
            if (source != C.Wolf)
                material.AddRange(Bot.Hand.Where(Lunalight));
            if (source == C.Wolf || _graveMaterial)
                material.AddRange(Bot.Graveyard.Where(Lunalight));
            bool extra = source == C.Fusion && Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned
                && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
            int count = material.Count + (extra ? 1 : 0);
            if (count >= 4 && Bot.HasInExtra(C.Liger) && (material.Any(c => FusionName(c, C.LeoDancer))
                || extra && Bot.HasInExtra(C.LeoDancer))) return C.Liger;
            if (_madeLiger) return 0;
            if (count >= 3 && Bot.HasInExtra(C.LeoDancer) && (material.Any(c => FusionName(c, C.Panther))
                || extra && Bot.HasInExtra(C.Panther))) return C.LeoDancer;
            if (count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Dancer)
                && (Searchable(C.Perfume) || Hand(C.Perfume) || Field(C.Tiger) || Hand(C.Tiger)))
                return C.Dancer;
            if (count >= 2 && Bot.HasInExtra(C.Panther) && (material.Any(c => FusionName(c, C.Cat))
                || extra && Bot.HasInExtra(C.Cat))) return C.Panther;
            if (count >= 3 && Bot.HasInExtra(C.Sabre)) return C.Sabre;
            if (count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Cat)) return C.Cat;
            return count >= 2 && !Field(C.Dancer) && Bot.HasInExtra(C.Dancer) ? C.Dancer : 0;
        }

        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        // The client normalizes generic single-effect confirmations to -1.
        // Idle effects such as Perfume Dancer's bounce can also lack a description.
        private bool OptionalTrigger(CardLocation location)
        {
            return AI.SelectingEffectYn && ActivateDescription == -1 && Card.Location == location;
        }

        private bool CanAttackThisTurn()
        {
            return Duel.Turn > 1 && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1;
        }

        private bool MultipleAttacks()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < Card.Attack);
        }

        private bool CatDancer()
        {
            if (Effect(1)) return true;
            return Ready() && CanAttackThisTurn() && MultipleAttacks()
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(C.Sheep, C.GoldLeo, C.Marten, C.Bird, C.Chick));
        }

        private bool SilverHound()
        {
            if (!Ready()) return false;
            if (Effect(0) || OptionalTrigger(CardLocation.Grave) && !Respond())
                return !_usedHound && (!_madeLiger || !Field(C.Chick) && Hand(C.Poly));
            return Effect(1) && Respond();
        }

        private bool Sweep()
        {
            if (!Ready() || Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && link.IsActivateCode(C.Liger, C.Nibiru))) return false;
            // The Lua offer already requires a Special Summoned enemy. A lone
            // extender can wait until it activates, attacks or leaves Main Phase.
            var monsters = Enemy.GetFaceupMonsters();
            return Duel.Player == 0 || Respond() || Duel.Phase != DuelPhase.Main1
                || monsters.Count >= 2 || monsters.Any(c => c.Attack >= 2400);
        }

        private bool Nibiru()
        {
            return Duel.Player == 1 && Ready() && Enemy.GetFaceupMonsters().Count >= 2
                && !Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(C.Liger))
                && Bot.GetFaceupMonsters().All(c => !c.IsCode(C.LeoDancer, C.Sabre));
        }

        private bool GoldLeo()
        {
            if (!Ready()) return false;
            bool generic = OptionalTrigger(CardLocation.MonsterZone);
            if (Effect(0) || generic && Card == _summonedLeo)
            {
                _summonedLeo = null;
                return DefaultCheckWhetherBotCanSearch();
            }
            // The first two sends can offer this trigger early. Marten and
            // Hound belong in the GY. Save the recycle for Chick's paid cost.
            return (Effect(1) || generic) && Bot.Graveyard.LastOrDefault(Lunalight)?.Id == C.Sheep;
        }

        private bool Masquerade()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !_usedMasquerade && !_madeLiger && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            if (Effect(0)) return !_usedMasquerade && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            return Bot.HasInGraveyardOrInBanished(C.Poly);
        }

        private bool FoolishBurial()
        {
            if (!Ready() || _madeLiger || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                return false;
            return (!Grave(C.Marten) && Bot.HasInDeck(C.Marten) && DefaultCheckWhetherBotCanSearch())
                || (!_usedHound && Bot.HasInDeck(C.Hound))
                || (Grave(C.Chick) && !Field(C.Chick) && Bot.HasInDeck(C.Bird));
        }

        private bool KaleidoChick()
        {
            if (Card.Location == CardLocation.Grave)
                return Ready() && Grave(C.Poly) && (_usedRecovery ||
                    !Bot.HasInSpellZone(C.Masquerade, notDisabled: true, faceUp: true));
            if (Card.Location == CardLocation.Removed)
                return Ready() && Duel.Player == 0;
            // A Tiger-revived Chick is negated. Sending Leo Dancer for cost
            // still provides the named material for the second fusion.
            return Card.Location == CardLocation.MonsterZone && (NeedSheep()
                || Bot.HasInExtra(C.LeoDancer) || Bot.HasInExtra(C.Panther));
        }

        private bool NeedSheep()
        {
            return Bot.HasInMonstersZone(C.GoldLeo, notDisabled: true, faceUp: true)
                && !Field(C.Dancer) && !_madeLiger && !Grave(C.Sheep)
                && Bot.HasInDeck(C.Sheep) && !Hand(C.Sheep);
        }

        private int ChickCost()
        {
            if (NeedSheep()) return C.Sheep;
            // With search locked and no reviver, three bodies can still
            // make the double-attacking Leo Dancer by copying Panther.
            if (!_madeLiger && !Field(C.Dancer) && !Hand(C.Perfume) && !Hand(C.Tiger) && !Field(C.Tiger)
                && !Searchable(C.Perfume) && !Hand(C.Wolf) && !Field(C.Wolf) && !_graveMaterial
                && Bot.GetFaceupMonsters().Count(Lunalight) + Bot.Hand.Count(Lunalight) == 3)
                return C.Panther;
            return C.LeoDancer;
        }

        private bool BlackSheep()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            if (Card.Location != CardLocation.Hand) return false;
            if (Effect(1)) return Searchable(C.Poly) && (!Hand(C.Poly) || !Grave(C.Sheep) && !Field(C.Dancer));
            return Effect(0) && (Grave(C.Wolf) && !Field(C.Wolf) && !Hand(C.Wolf)
                || Grave(C.Tiger) && !Field(C.Tiger) && !Hand(C.Tiger)
                || Grave(C.Chick) && !Hand(C.Chick) && !Field(C.Chick) && Hand(C.Poly));
        }

        private bool EmeraldBird()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            return DefaultCheckWhetherBotCanDraw() && (Hand(C.Marten) || !_usedHound && Hand(C.Hound));
        }

        private bool LunaLightPerfume()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.Grave)
                return !Field(C.Chick) && Grave(C.Chick) || !_madeLiger && (!Field(C.Dancer) || CanAttackThisTurn());
            if (!DefaultCheckWhetherBotCanSearch() || !Bot.Hand.Any(c => DiscardCost(c) < 80))
                return false;
            return !Hand(C.Tiger) && !Field(C.Tiger) && Searchable(C.Tiger)
                || !Hand(C.Wolf) && !Field(C.Wolf) && Searchable(C.Wolf) && !_graveMaterial;
        }

        private bool Tiger()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(C.Tiger) && (Bot.Graveyard.Any(Lunalight) || Hand(C.Wolf) || Field(C.Wolf));
            if (Card.Location != CardLocation.SpellZone) return true;
            if (_madeLiger) return Field(C.Marten) && Grave(C.Chick);
            return Grave(C.Chick) || Grave(C.GoldLeo) || Grave(C.Sheep) || Grave(C.Marten);
        }

        private bool PerfumeDancer()
        {
            if (!Ready() || Effect(0) || OptionalTrigger(CardLocation.MonsterZone)) return false;
            if (Card.Location == CardLocation.Grave)
                return CanAttackThisTurn() && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.BaseDefense > 0)
                    && (!Grave(C.Hound) || Bot.Graveyard.Count(c => c.IsCode(C.Dancer, C.LeoDancer, C.Sabre, C.Panther)) > 1);
            return Bot.HasInSpellZone(C.Tiger, faceUp: true) && Bot.Graveyard.Any(Lunalight);
        }

        private bool ResetTiger()
        {
            if (!Effect(0) || !Ready()) return false;
            if (!Bot.HasInSpellZone(C.Tiger, faceUp: true))
                return !_usedMasquerade && !_madeLiger && Bot.HasInSpellZone(C.Masquerade, faceUp: true);
            if (_madeLiger)
                return Grave(C.Chick) && Searchable(C.Nibiru) && !Field(C.Granite);
            return !Field(C.Dancer) || Bot.GetFaceupMonsters().Count(Lunalight) < 4;
        }

        private bool Fuse()
        {
            if (!Ready()) return false;
            int target = ForecastFusion(Card.Id);
            // Do not settle for a smaller Fusion if a live Wolf can make Liger.
            return target == C.Liger || target != 0 && (!(Hand(C.Wolf) || Field(C.Wolf))
                || ForecastFusion(C.Wolf) != C.Liger);
        }

        private bool Wolf()
        {
            if (!Ready() || Card.Location == CardLocation.Hand && Field(C.Wolf)) return false;
            return ForecastFusion(C.Wolf) != 0 || Card.Location == CardLocation.Hand && Field(C.Tiger)
                && Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Bird, C.Sheep));
        }

        private bool Pendulum()
        {
            return Card.Location == CardLocation.SpellZone && Field(C.Tiger) && Field(C.Wolf)
                && !_madeLiger && Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Bird, C.Sheep));
        }

        public override IList<ClientCard> OnSelectPendulumSummon(IList<ClientCard> cards, int min, int max)
        {
            return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Bird, C.Sheep, C.Marten, C.Hound);
        }

        // Higher scores preserve the card. The cost of Perfume does not trigger
        // Hound or Marten, unlike discarding by Gold Leo or Masquerade's effect.
        private int DiscardCost(ClientCard card)
        {
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1) return 0;
            if (card.IsCode(C.Tenki, C.Burial) || card.IsCode(C.Masquerade) && Field(C.Masquerade)) return 5;
            if (card.IsCode(C.GoldLeo) && (Field(C.GoldLeo) || Grave(C.GoldLeo))) return 10;
            if (card.IsCode(C.Perfume) && Field(C.Chick)) return 15;
            if (card.IsCode(C.Wolf) && _graveMaterial) return 30;
            if (card.IsCode(C.Poly, C.Tiger) || card.IsCode(C.Chick) && !Field(C.Chick)
                || card.IsCode(C.Masquerade) && !Field(C.Masquerade)) return 100;
            if (card.IsCode(C.Wolf, C.Perfume) || card.IsCode(C.Sheep) && !Hand(C.Poly)) return 80;
            if (card.IsCode(C.Marten, C.Hound, C.Bird)) return 20;
            return 40;
        }

        private IList<ClientCard> Discard(IList<ClientCard> cards, int min, int max, bool byEffect)
        {
            var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).Distinct().ToList();
            int amount = Math.Max(1, min);
            if (amount > max || hand.Count < amount) return null;
            if (byEffect)
            {
                if (!Grave(C.Marten) && !Field(C.Marten) && hand.Any(c => c.IsCode(C.Marten)))
                    return Prefer(hand, min, max, C.Marten);
                if (!_usedHound && hand.Any(c => c.IsCode(C.Hound)))
                    return Prefer(hand, min, max, C.Hound);
            }
            return hand.OrderBy(DiscardCost).Take(amount).ToList();
        }

        private IList<ClientCard> SendFromDeck(IList<ClientCard> cards, int min, int max)
        {
            if (!Hand(C.Masquerade) && !Field(C.Masquerade) && !Grave(C.Marten) && Searchable(C.Masquerade))
                return Prefer(cards, min, max, C.Marten, C.Hound, C.Bird);
            if (!_usedHound)
                return Prefer(cards, min, max, C.Hound, C.Marten, C.Bird);
            return Grave(C.Chick) && !Field(C.Chick)
                ? Prefer(cards, min, max, C.Bird, C.Marten, C.Sheep)
                : Prefer(cards, min, max, C.Marten, C.Bird, C.Sheep);
        }

        private IList<ClientCard> LeoSearch(IList<ClientCard> cards, int min, int max)
        {
            if (!_usedHound && !Field(C.Chick) && !Hand(C.Marten) && !Grave(C.Marten))
                return Prefer(cards, min, max, C.Marten, C.Hound, C.Chick, C.Sheep);
            if (!Field(C.Chick) && !Hand(C.Chick))
                return Prefer(cards, min, max, C.Chick, C.Sheep, C.Tiger);
            if (!Grave(C.Marten) && !Hand(C.Marten))
                return Prefer(cards, min, max, C.Marten, C.Sheep, C.Tiger);
            return Prefer(cards, min, max, C.Tiger, C.Wolf, C.Sheep);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case C.GoldLeo:
                    if (hint == HintMsg.Discard) return Discard(cards, min, max, true);
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, C.Sheep, C.Chick, C.Tiger);
                    if (hint == HintMsg.AddToHand) return LeoSearch(cards, min, max);
                    break;
                case C.Tenki:
                    if (!Field(C.GoldLeo) && !Hand(C.GoldLeo))
                        return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Sheep);
                    if (!Field(C.Chick) && !Hand(C.Chick))
                        return Prefer(cards, min, max, C.Chick, C.Sheep, C.Tiger);
                    return Prefer(cards, min, max, !Hand(C.Tiger) ? C.Tiger : C.Sheep, C.Marten, C.Bird);
                case C.Marten:
                    if (hint == HintMsg.ReturnToHand) return Prefer(cards, min, max, C.Tiger, C.Masquerade);
                    return !Field(C.Masquerade) && !Hand(C.Masquerade)
                        ? Prefer(cards, min, max, C.Masquerade, C.Fusion)
                        : Prefer(cards, min, max, C.Fusion, C.Masquerade);
                case C.Masquerade:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Poly);
                    if (hint == HintMsg.Discard) return Discard(cards, min, max, true);
                    if (hint == HintMsg.ToGrave) return SendFromDeck(cards, min, max);
                    break;
                case C.Burial:
                    return SendFromDeck(cards, min, max);
                case C.Hound:
                    if (hint == HintMsg.Remove) return Prefer(cards, min, max, C.Cat, C.Panther, C.Sabre, C.Dancer, C.LeoDancer);
                    if (Field(C.GoldLeo)) return Prefer(cards, min, max, C.Chick, C.Bird, C.Sheep);
                    return Prefer(cards, min, max, C.GoldLeo, C.Chick, C.Bird);
                case C.Chick:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Poly);
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, ChickCost(), C.LeoDancer, C.Panther, C.Marten);
                    break;
                case C.Sheep:
                    if (cards.Any(c => c.Location == CardLocation.Deck)) return Prefer(cards, min, max, C.Poly);
                    if (RouteLink().ActivateDescription == Util.GetStringId(C.Sheep, 0))
                        return Prefer(cards, min, max, C.Wolf, C.Tiger, C.Chick, C.GoldLeo);
                    return Prefer(cards, min, max, C.Wolf, C.Tiger, C.GoldLeo, C.Bird, C.Chick);
                case C.Bird:
                    if (hint == HintMsg.ToGrave) return Discard(cards, min, max, true);
                    return Prefer(cards, min, max, C.Chick, C.Sheep, C.GoldLeo, C.Marten);
                case C.Dancer:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, C.Perfume);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, C.Chick, C.GoldLeo, C.Bird, C.Sheep);
                    return Prefer(cards, min, max, C.Tiger);
                case C.Perfume:
                    if (cards.All(c => c.Location == CardLocation.Hand)) return Discard(cards, min, max, false);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(C.Tiger) && !Field(C.Tiger) ? C.Tiger : C.Wolf, C.Wolf, C.Sheep);
                    return Prefer(cards, min, max, C.Chick, C.GoldLeo, C.Sheep, C.Bird);
                case C.Tiger:
                    if (Field(C.Chick)) return Prefer(cards, min, max, C.Sheep, C.GoldLeo, C.Bird, C.Marten);
                    return Prefer(cards, min, max, C.Chick, C.Sheep, C.GoldLeo, C.Bird);
                case C.Granite:
                    return Prefer(cards, min, max, C.Chick, C.Nibiru, C.Marten);
                case C.Poly:
                case C.Fusion:
                case C.Wolf:
                    if (hint == HintMsg.FusionMaterial) return SelectMaterials(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                    {
                        bool opening = source == C.Poly && !_madeLiger && Field(C.Chick) && Field(C.GoldLeo)
                            && Field(C.Masquerade) && !Field(C.Dancer) && Searchable(C.Perfume);
                        var selected = Prefer(cards, min, max, opening ? C.Dancer : C.Liger, C.Liger,
                            ForecastFusion(source), C.LeoDancer, C.Dancer, C.Sabre, C.Panther, C.Cat);
                        if (selected != null) _fusionTarget = selected[0].Id;
                        return selected;
                    }
                    break;
                case C.Liger:
                    return Prefer(cards, min, max, C.Sabre, C.Panther, C.Cat, C.Dancer, C.LeoDancer, C.Liger);
                case C.Sabre:
                    return Prefer(cards, min, max, C.Liger, C.LeoDancer, C.Panther, C.Cat, C.Sabre, C.Dancer);
                case C.Cat:
                    return Prefer(cards, min, max, C.Sheep, C.GoldLeo, C.Marten, C.Bird, C.Chick);
            }
            return null;
        }

        private IList<ClientCard> SelectMaterials(IList<ClientCard> cards, int min, int max)
        {
            // Fusion procedures can ask one card at a time. Never spend the
            // graveyard allowance on the first Liger when the four bodies live.
            int amount = Math.Max(1, min);
            if (amount > max) return null;
            var ordered = cards.Where(c => c.Controller == 0).Distinct().OrderBy(MaterialCost).ToList();
            int name = _fusionTarget == C.Liger ? C.LeoDancer
                : _fusionTarget == C.LeoDancer ? C.Panther : _fusionTarget == C.Panther ? C.Cat : 0;
            if (name != 0 && amount > 1)
            {
                var required = ordered.FirstOrDefault(c => FusionName(c, name));
                if (required != null)
                {
                    ordered.Remove(required);
                    ordered.Insert(0, required);
                }
            }
            ordered = ordered.Take(amount).ToList();
            return ordered.Count == amount ? ordered : null;
        }

        private int MaterialCost(ClientCard c)
        {
            if (c.Location == CardLocation.MonsterZone)
            {
                if (c.IsCode(C.Liger, C.Sabre, C.LeoDancer)) return 200;
                if (c.IsCode(C.Chick)) return 0;
                if (c.IsCode(C.GoldLeo)) return 1;
                if (c.IsCode(C.Sheep)) return 2;
                if (c.IsCode(C.Dancer)) return 3;
                return 4;
            }
            if (c.Location == CardLocation.Extra && (c.IsCode(C.LeoDancer) && _fusionTarget == C.Liger
                || c.IsCode(C.Panther) && _fusionTarget == C.LeoDancer || c.IsCode(C.Cat) && _fusionTarget == C.Panther))
                return 5;
            if (c.Location == CardLocation.Deck && c.IsCode(C.Hound) && !_usedHound) return 6;
            if (c.Location == CardLocation.Hand && !c.IsCode(C.Tiger, C.Wolf))
            {
                if (c.IsCode(C.Hound) && !_usedHound || c.IsCode(C.Marten) && !Grave(C.Marten)) return 7;
                if (c.IsCode(C.GoldLeo) && Field(C.Liger)) return 50;
                return 8;
            }
            if (c.Location == CardLocation.Grave)
            {
                if (c.IsCode(C.LeoDancer) && _fusionTarget == C.Liger) return 10;
                if (c.IsCode(C.Chick)) return 11;
                if (c.IsCode(C.Hound)) return 100;
                if (c.IsCode(C.Dancer)) return 60;
                return 12;
            }
            return 70;
        }

        public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
        {
            // Granite is the only Xyz in this list. Its detach sends Chick
            // back to the graveyard for the second Polymerization.
            return Duel.CurrentChain.Count == 0 ? Prefer(cards, min, max, C.Marten, C.Chick) : null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(C.Masquerade) && desc == Util.GetStringId(C.Masquerade, 2))
                    return Bot.Hand.Any(c => DiscardCost(c) < 80);
                if (link.IsActivateCode(C.Dancer) && desc == Util.GetStringId(C.Dancer, 3))
                    return Bot.Hand.Any(c => c.IsCode(C.Chick, C.GoldLeo, C.Sheep, C.Bird));
                if (link.IsActivateCode(C.Tenki) && desc == Util.GetStringId(C.Tenki, 0))
                    return DefaultCheckWhetherBotCanSearch();
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    safe &= ~(1 << column);
                int mask = safe & (cardId == C.Tiger || cardId == C.Wolf
                    ? Zones.z0 | Zones.z4 : Zones.z1 | Zones.z2 | Zones.z3);
                if (mask != 0) return mask;
                if (safe != 0) return safe;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == C.Nibiru + 1 || cardId == C.Chick || cardId == C.GoldLeo || cardId == C.Sheep)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
