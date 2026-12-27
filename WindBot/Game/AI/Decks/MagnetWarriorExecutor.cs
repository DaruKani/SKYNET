using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("MagnetWarrior", "AI_MagnetWarrior")]
    public class MagnetWarriorExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Linear = 44839512; // Conduction Warrior Linear Magnum Plus Minus
            public const int Beta = 79418928; // Beta The Electromagnet Warrior
            public const int SigmaMinus = 87814728; // Magnet Warrior Sigma Minus
            public const int SigmaPlus = 51826619; // Magnet Warrior Sigma Plus
            public const int Epsilon = 52566270; // Epsilon The Magnet Warrior
            public const int Omega = 86289475; // Magnet Warrior Omega Plus
            public const int Tellusion = 24431911; // Tellusion the Magna Warrior
            public const int Block = 94689206; // Block Dragon
            public const int Researcher = 85914562; // Adamancipator Researcher
            public const int Cartorhyn = 94076521; // Cartorhyn the Hidden Gem of the Seafront
            public const int MaxxC = 23434538; // Maxx "C"
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Bonding = 65514302; // Magnet Bonding
            public const int Induction = 54734082; // Magnet Induction
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Raigeki = 12580477; // Raigeki
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int DragonsMind = 85442146; // Dragon's Mind
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Plasma = 47247792; // Conduction Warrior Plasma Magnum
            public const int Flux = 21861412; // Flux Ochsenfeld
            public const int Granite = 32530043; // Gallant Granite
            public const int Reprodocus = 34989413; // Reprodocus
            public const int Curious = 98095162; // Curious, the Lightsworn Dominion
            public const int Sheep = 50277355; // Cross-Sheep
            public const int Dogurad = 42021064; // Dogurad, the Stonetrooper
            public const int Beast = 33198837; // Naturia Beast
            public const int Baronne = 84815190; // Baronne de Fleur
        }

        private bool _linearAttempted;
        private int _bondingSearchTarget;
        private bool _bondingFusionUsed;
        private bool _plasmaFirst;
        private int _linearCost;

        public MagnetWarriorExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Beast, () => Ready() && Respond() && Bot.Deck.Count > 2);
            AddExecutor(ExecutorType.Activate, CardId.DragonsMind, DragonsMindEffect);
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, CardId.Tellusion, TellusionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dogurad, DoguradEffect);
            AddExecutor(ExecutorType.Activate, CardId.Flux, FluxEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sheep, Ready);

            // Choose Block as CL1 when both triggers are offered, then mill with Curious.
            AddExecutor(ExecutorType.Activate, CardId.Block, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Curious, () => Ready() && (Card.Location != CardLocation.MonsterZone || Bot.Deck.Count > 5));
            AddExecutor(ExecutorType.Activate, CardId.SigmaPlus, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, CardId.Epsilon, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Beta, () => Effect(1) ? Duel.Player == 1 : CanSearch());

            AddExecutor(ExecutorType.SpSummon, CardId.Linear, SummonLinear);
            AddExecutor(ExecutorType.Activate, CardId.Bonding, () => CanBond() && BondingSearch() != 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Granite, () => !Field(CardId.Granite) && DefaultCheckWhetherBotCanSearch()
                && Pair(4, CardId.Epsilon, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega));
            AddExecutor(ExecutorType.Activate, CardId.Granite, () => Effect(0) && CanSearch());
            AddExecutor(ExecutorType.SpSummon, CardId.Reprodocus, () => DefaultCheckWhetherBotCanSearch()
                && Hand(CardId.Block) && (Grave(CardId.Omega) || Hand(CardId.Omega))
                && Bot.HasInExtra(CardId.Curious) && UseMaterials(CardId.Linear, CardId.Granite));
            AddExecutor(ExecutorType.Activate, CardId.Omega, OmegaEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Block, () => Field(CardId.Reprodocus) && Field(CardId.Omega) && SummonBlock());
            AddExecutor(ExecutorType.Activate, CardId.Reprodocus, ChangeBlockType);
            AddExecutor(ExecutorType.SpSummon, CardId.Curious, () => DefaultCheckWhetherBotCanSearch()
                && UseMaterials(CardId.Reprodocus, CardId.Block, CardId.Omega));

            AddExecutor(ExecutorType.Summon, CardId.Beta, () => !Field(CardId.Beta));
            AddExecutor(ExecutorType.Activate, CardId.SigmaMinus, SigmaMinusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Plasma, () => Ready() && (Effect(1) ? Bot.HasInDeck(CardId.Tellusion) : CanSearch()));
            AddExecutor(ExecutorType.SpSummon, CardId.Sheep, SummonSheep);
            AddExecutor(ExecutorType.Activate, CardId.Researcher, () => Ready() && Card.Location == CardLocation.Hand);
            AddExecutor(ExecutorType.SpSummon, CardId.Beast, () => !Field(CardId.Beast) && Field(CardId.Beta) && Field(CardId.Researcher)
                && Synchro(5, CardId.Researcher, CardId.Beta));
            AddExecutor(ExecutorType.Activate, CardId.Bonding, () => CanBond() && CanFuseFlux());
            AddExecutor(ExecutorType.SpSummon, CardId.Dogurad, SummonDogurad);
            AddExecutor(ExecutorType.SpSummon, CardId.Block, SummonBlock);
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Field(CardId.Researcher) && Field(CardId.Block)
                && Synchro(10, CardId.Researcher, CardId.Block));
            AddExecutor(ExecutorType.SpSummon, CardId.Tellusion, SummonTellusion);

            // Missing search or interrupted link. Re-evaluate the remaining bodies.
            AddExecutor(ExecutorType.Activate, CardId.Induction, () => Ready() && Bot.GetMonstersInMainZone().Count < 4);
            AddExecutor(ExecutorType.Activate, CardId.Researcher, () => Ready() && Card.Location == CardLocation.MonsterZone
                && Bot.GetMonstersInMainZone().Count < 5);
            AddExecutor(ExecutorType.Activate, CardId.Cartorhyn, () => Ready() && (Card.Location == CardLocation.Grave
                || Hand(CardId.Beta) || Hand(CardId.Epsilon) || (Hand(CardId.SigmaMinus) && !Grave(CardId.Tellusion))));
            AddExecutor(ExecutorType.Summon, CardId.Epsilon);
            AddExecutor(ExecutorType.Summon, CardId.SigmaMinus, () => !Grave(CardId.Tellusion) || Hand(CardId.Induction));
            AddExecutor(ExecutorType.Summon, CardId.Omega);
            AddExecutor(ExecutorType.Summon, CardId.SigmaPlus);
            AddExecutor(ExecutorType.Summon, CardId.Researcher, () => !Field(CardId.Researcher));
            AddExecutor(ExecutorType.Activate, CardId.Linear, () => Ready() && (Card.Location == CardLocation.Grave || !Util.IsTurn1OrMain2()));
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _linearAttempted = _bondingFusionUsed = _plasmaFirst = false;
            _bondingSearchTarget = 0;
            _linearCost = 0;
        }

        public override void OnSpSummoning()
        {
            _linearCost = 0;
            base.OnSpSummoning();
        }

        public override void OnNewPhase()
        {
            _linearCost = 0;
            base.OnNewPhase();
        }

        private bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool Effect(int offset)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, offset);
        }

        private bool OnSummon()
        {
            return Effect(0) || (ActivateDescription <= 0 && Duel.LastSummonedCards.Contains(Card));
        }

        // The small route model only looks one action ahead. The actual field decides
        // which branch survives a negate, a removed monster or a failed search.
        private int BondingSearch()
        {
            if (_bondingSearchTarget != 0 || !DefaultCheckWhetherBotCanSearch())
                return 0;
            if (!_linearAttempted && !Hand(CardId.Linear) && Bot.HasInDeck(CardId.Linear) && Live(CardId.SigmaPlus) && Live(CardId.Epsilon))
                return CardId.Linear;
            if (!Field(CardId.Plasma) && !Field(CardId.Sheep) && !Grave(CardId.Plasma) && !Hand(CardId.SigmaMinus) && Field(CardId.Beta)
                && Bot.HasInDeck(CardId.SigmaMinus))
                return CardId.SigmaMinus;
            if (!Hand(CardId.Linear) && !Hand(CardId.Beta) && !Field(CardId.Beta) && !Field(CardId.Plasma) && !Field(CardId.Sheep)
                && !Field(CardId.Reprodocus) && !Field(CardId.Curious) && !Field(CardId.Linear) && Bot.HasInDeck(CardId.Beta))
                return CardId.Beta;
            return 0;
        }

        private bool CanBond()
        {
            return Ready() && (Duel.Player == 0 && Duel.CurrentChain.Count == 0
                || Duel.Player == 1 && Respond() && Duel.ChainTargetOnly.Contains(Card));
        }

        private bool CanFuseFlux()
        {
            // Wait for Cross-Sheep to be pointing at the future Fusion.
            return !_bondingFusionUsed && !Field(CardId.Flux) && Bot.HasInExtra(CardId.Flux)
                && Bot.HasInGraveyardOrInBanished(CardId.Linear)
                && (Grave(CardId.Beta) || Bot.HasInGraveyardOrInBanished(CardId.Epsilon))
                && (Field(CardId.Sheep) || (!Field(CardId.Curious) && !Field(CardId.Reprodocus) && !Hand(CardId.Beta)));
        }

        private bool SummonLinear()
        {
            if (_linearAttempted || !Live(CardId.SigmaPlus) || !Live(CardId.Epsilon))
                return false;
            _linearAttempted = true;
            _plasmaFirst = Field(CardId.Plasma);
            _linearCost = CardId.Epsilon;
            return true;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Linear uses SelectSubGroup for two non-chain picks. Save copies in
            // hand for follow-up whenever the same name is offered from the deck.
            if (_linearCost != 0 && Duel.CurrentChain.Count == 0 && hint == HintMsg.ToGrave && min == 1 && max == 1)
            {
                ClientCard pick = cards.Where(c => c.Controller == 0 && c.Id == _linearCost)
                    .OrderByDescending(c => c.Location == CardLocation.Deck).FirstOrDefault();
                _linearCost = _linearCost == CardId.Epsilon ? CardId.SigmaPlus : 0;
                if (pick != null)
                    return new[] { pick };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool UseMaterials(params int[] names)
        {
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            List<ClientCard> selected = new List<ClientCard>();
            foreach (int name in names)
            {
                ClientCard card = monsters.FirstOrDefault(c => c.Id == name && !selected.Contains(c));
                if (card == null)
                    return false;
                selected.Add(card);
            }
            AI.SelectMaterials(selected);
            return true;
        }

        private bool OmegaEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Respond() && Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link) && !c.HasType(CardType.Token));
            return Hand(CardId.Block) && !Field(CardId.Omega) && (Field(CardId.Reprodocus)
                || (!Field(CardId.Linear) && !Hand(CardId.Beta) && !Field(CardId.Beta) && !Field(CardId.Plasma)));
        }

        private bool ChangeBlockType()
        {
            if (!Ready() || !Effect(0) || !Field(CardId.Omega)
                || !Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Block && ((1 << c.Sequence) & Card.GetLinkedZones()) != 0))
                return false;
            AI.SelectRace(CardRace.CreatorGod);
            return true;
        }

        private bool SummonBlock()
        {
            if (Field(CardId.Block) || (Field(CardId.Curious) && (Field(CardId.Plasma) || Hand(CardId.Beta)))
                || (Field(CardId.Sheep) && !Field(CardId.Beast) && Hand(CardId.Researcher))
                || (Field(CardId.Dogurad) && !Field(CardId.Researcher) && !Field(CardId.Tellusion)))
                return false;
            List<ClientCard> fuel = Bot.Graveyard.Where(c => c != Card && c.IsMonster()
                && (c.HasAttribute(CardAttribute.Earth) || (c.Attribute == 0 && c.Data?.Attribute == (int)CardAttribute.Earth)))
                .ToList();
            // Reserve Tellusion itself as well as both Sigmas. A second Block
            // summon after Dogurad must not banish the only copy in the grave.
            if (!Field(CardId.Tellusion))
            {
                foreach (int id in new[] { CardId.SigmaPlus, CardId.SigmaMinus, CardId.Tellusion })
                    fuel.Remove(fuel.FirstOrDefault(c => c.CurrentCode == id));
            }
            // Replace one lost graveyard material with a spent starter or spare
            // Rock from hand only when it completes the Curious setup.
            if (fuel.Count == 2 && Field(CardId.Reprodocus) && Field(CardId.Omega))
            {
                ClientCard spare = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Linear, CardId.Epsilon, CardId.Omega, CardId.Tellusion));
                if (spare != null)
                    fuel.Add(spare);
            }
            if (fuel.Count < 3)
                return false;
            AI.SelectMaterials(fuel.OrderByDescending(c => c.IsCode(CardId.Linear, CardId.Granite, CardId.Epsilon, CardId.Reprodocus, CardId.Plasma, CardId.Sheep))
                .ThenBy(c => c.IsCode(CardId.Researcher, CardId.Tellusion, CardId.Block)).Take(3).ToList(), HintMsg.Remove);
            return true;
        }

        private bool SigmaMinusEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(CardId.Plasma) && Bot.HasInExtra(CardId.Plasma) && (Field(CardId.Beta)
                    || Bot.Hand.Any(c => c != Card && c.IsCode(CardId.SigmaPlus, CardId.Epsilon, CardId.Omega, CardId.Tellusion, CardId.SigmaMinus)));
            if (Effect(2) || Duel.Phase == DuelPhase.BattleStep)
                return Duel.Player == 1;
            return !Grave(CardId.Tellusion) && Bot.HasInDeck(CardId.Tellusion);
        }

        private bool SummonSheep()
        {
            if (!Field(CardId.Curious) || !Field(CardId.Plasma))
                return false;
            if (_plasmaFirst)
                return UseMaterials(CardId.Curious, CardId.SigmaMinus) || UseMaterials(CardId.Curious, CardId.Epsilon)
                    || (Hand(CardId.Researcher) && UseMaterials(CardId.Curious, CardId.Beta));
            return Field(CardId.Beast) && Bot.HasInHandOrInSpellZone(CardId.Bonding) && UseMaterials(CardId.Curious, CardId.Plasma);
        }

        private bool SummonDogurad()
        {
            if (Field(CardId.Dogurad) || !Field(CardId.Sheep))
                return false;
            if (Field(CardId.Flux))
                return UseMaterials(CardId.Sheep, CardId.Plasma);
            return UseMaterials(CardId.Sheep, CardId.Block);
        }

        private bool SummonTellusion()
        {
            if (Field(CardId.Tellusion))
                return false;
            List<ClientCard> sigmas = Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetFaceupMonsters())
                .Where(c => c.CurrentCode == CardId.SigmaPlus || c.CurrentCode == CardId.SigmaMinus)
                .GroupBy(c => c.CurrentCode).Select(group => group.First()).ToList();
            if (sigmas.Count != 2)
                return false;
            AI.SelectMaterials(sigmas, HintMsg.Remove);
            return true;
        }

        private bool DragonsMindEffect()
        {
            if (Card.Location != CardLocation.Grave)
                return Respond() && Ready();
            return Duel.Player == 0 && Bot.LifePoints > 2500 && Duel.CurrentChain.Count == 0
                && !Bot.HasInSpellZone(CardId.DragonsMind) && (Field(CardId.Tellusion)
                    || (Field(CardId.Block) && !Field(CardId.Reprodocus) && !Field(CardId.Researcher) && !Field(CardId.Sheep)));
        }

        private bool BaronneEffect()
        {
            return Ready() && ((Effect(0) && EnemyBoard()) || (Effect(1) && Respond()));
        }

        private bool TellusionEffect()
        {
            if (Effect(2))
                return Respond() && Duel.ChainTargetOnly.Contains(Card);
            return Ready() && Respond() && Enemy.GetMonsterCount() > 0;
        }

        private bool DoguradEffect()
        {
            return Ready() && (OnSummon() || (Effect(1) && Duel.LastChainPlayer != 0
                && Enemy.GetFaceupMonsters().Any(c => c.Attack > 0 && c.Attack <= Card.Attack)));
        }

        private bool FluxEffect()
        {
            if (!Ready())
                return false;
            if (OnSummon())
                return true;
            return Effect(1) && Duel.LastChainPlayer != 0 && EnemyBoard()
                && (Respond() || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000 || c.IsExtraCard()));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone)
                return base.OnSelectPlace(cardId, player, location, available);
            if (cardId == CardId.Reprodocus || cardId == CardId.Curious || cardId == CardId.Sheep || cardId == CardId.Dogurad)
                return available & Zones.ExtraMonsterZones;
            ClientCard arrow = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Reprodocus, CardId.Sheep));
            if (arrow != null)
            {
                int linked = arrow.GetLinkedZones() & Zones.MainMonsterZones;
                if (arrow.Id == CardId.Reprodocus)
                    return available & (cardId == CardId.Block ? linked : Zones.MainMonsterZones & ~linked);
                if (cardId == CardId.Researcher || cardId == CardId.Flux)
                    return available & linked;
            }
            // Keep the centre column for Plasma or its replacement Flux. Put
            // Beast under the other Cross-Sheep arrow for the Synchro ATK buff.
            if (cardId == CardId.Beast && Field(CardId.Curious))
                return available & (Bot.MonsterZone[5]?.Id == CardId.Curious ? Zones.z0 : Zones.z4);
            if (cardId == CardId.Plasma)
                return available & Zones.z2;
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.SigmaPlus) && options.Contains(1152))
                return options.IndexOf(1152);
            if (link != null && link.IsActivateCode(CardId.Bonding))
            {
                int search = options.IndexOf(Util.GetStringId(CardId.Bonding, 1));
                int fusion = options.IndexOf(Util.GetStringId(CardId.Bonding, 3));
                if (search >= 0 && (BondingSearch() != 0 || fusion < 0))
                {
                    _bondingSearchTarget = BondingSearch();
                    if (_bondingSearchTarget == 0)
                        _bondingSearchTarget = CardId.Linear;
                    return search;
                }
                if (fusion >= 0)
                {
                    _bondingFusionUsed = true;
                    return fusion;
                }
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Tellusion)
                && desc == Util.GetStringId(CardId.Tellusion, 3))
                return Bot.GetMonstersInMainZone().Count < 5;
            return base.OnSelectYesNo(desc);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Block)
                && hint == HintMsg.AddToHand && exactEqual && sum == 8 && mandatoryCards.Count == 0)
            {
                // Linear needs two Betas, one for each normal summon. With Plasma
                // already established, fetch a Level 4 for Cross-Sheep instead.
                int[] linear = { CardId.Beta, CardId.Beta, CardId.Researcher };
                int[] beta = { CardId.SigmaMinus, CardId.Researcher, CardId.Cartorhyn };
                foreach (int[] package in new[] { Field(CardId.Plasma) ? beta : linear,
                    new[] { CardId.SigmaMinus, CardId.Researcher, CardId.Researcher }, Field(CardId.Plasma) ? linear : beta,
                    new[] { CardId.SigmaMinus, CardId.Epsilon } })
                {
                    if (package.Length < min || package.Length > max)
                        continue;
                    List<ClientCard> selected = new List<ClientCard>();
                    foreach (int id in package)
                    {
                        ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck
                            && c.Id == id && !selected.Contains(c));
                        if (pick != null)
                            selected.Add(pick);
                    }
                    if (selected.Count == package.Length && selected.Sum(c => c.OpParam1) == sum)
                        return selected;
                }
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case CardId.SigmaPlus:
                    return Prefer(cards, min, max, CardId.Epsilon, CardId.Beta, CardId.SigmaMinus, CardId.Omega);
                case CardId.Epsilon:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.SigmaPlus) ? CardId.Omega : CardId.SigmaPlus, CardId.Omega, CardId.SigmaMinus);
                    return Prefer(cards, min, max, CardId.SigmaPlus, CardId.Beta, CardId.SigmaMinus, CardId.Omega);
                case CardId.Granite:
                    if (hint == HintMsg.AddToHand)
                    {
                        int target = !Hand(CardId.Block) ? CardId.Block : !Grave(CardId.Omega) && !Hand(CardId.Omega) ? CardId.Omega : CardId.Beta;
                        return Prefer(cards, min, max, target, CardId.Beta, CardId.Researcher, CardId.SigmaMinus, CardId.Block);
                    }
                    return Prefer(cards, min, max, _plasmaFirst ? CardId.Epsilon : CardId.SigmaPlus);
                case CardId.Omega:
                    return hint == HintMsg.Destroy ? Prefer(cards, min, max, CardId.Block, CardId.SigmaPlus, CardId.Tellusion) : Threat(cards, min, max);
                case CardId.Curious:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, CardId.DragonsMind, CardId.Tellusion, CardId.SigmaPlus);
                    return Prefer(cards, min, max, CardId.Bonding, CardId.Linear, CardId.Beta, CardId.Researcher);
                case CardId.Beta:
                    return hint == HintMsg.AddToHand ? Prefer(cards, min, max, CardId.SigmaMinus, CardId.Epsilon, CardId.Omega)
                        : Prefer(cards, min, max, CardId.Epsilon, CardId.Omega, CardId.SigmaMinus);
                case CardId.SigmaMinus:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Plasma, CardId.Flux);
                    if (hint == HintMsg.FusionMaterial)
                    {
                        ClientCard beta = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.Id == CardId.Beta);
                        if (min == 1 && max >= 1 && beta != null)
                            return new[] { beta };
                        return Prefer(cards, min, max, CardId.Beta, CardId.SigmaPlus, CardId.Tellusion, CardId.Epsilon, CardId.Omega, CardId.SigmaMinus);
                    }
                    return Prefer(cards, min, max, CardId.Tellusion);
                case CardId.Plasma:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.Bonding, CardId.Induction);
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, CardId.Tellusion);
                    return Prefer(cards, min, max, _plasmaFirst ? CardId.SigmaMinus : CardId.Beta, CardId.Beta, CardId.SigmaMinus, CardId.Epsilon);
                case CardId.Bonding:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _bondingSearchTarget, CardId.Linear, CardId.SigmaMinus, CardId.Beta, CardId.Epsilon, CardId.Tellusion);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Flux, CardId.Plasma);
                    if (hint == HintMsg.FusionMaterial)
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave || c.Location == CardLocation.Removed).ToList(),
                            min, max, CardId.Linear, CardId.Beta, CardId.Epsilon, CardId.Granite, CardId.Omega);
                    break;
                case CardId.Induction:
                    if (Field(CardId.Linear) && Bot.GetFaceupMonsters().Count(c => c.Level == 4) == 1)
                        return Prefer(cards, min, max, CardId.Epsilon, CardId.SigmaPlus, CardId.SigmaMinus, CardId.Omega);
                    return Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                case CardId.Researcher:
                    return Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.SigmaMinus, CardId.Omega);
                case CardId.Sheep:
                    return Prefer(cards, min, max, Field(CardId.Researcher) ? CardId.Beta : CardId.Researcher, CardId.Beta, CardId.Epsilon);
                case CardId.Flux:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Plasma, CardId.Researcher, CardId.Beta, CardId.Epsilon, CardId.Linear);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Beta, CardId.Epsilon, CardId.Linear, CardId.SigmaMinus, CardId.Flux);
                case CardId.Dogurad:
                    if (hint == HintMsg.Target)
                        return Prefer(cards, min, max, CardId.Block, CardId.Tellusion, CardId.Plasma, CardId.Granite);
                    return Threat(cards, min, max);
                case CardId.Tellusion:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.SigmaPlus, CardId.SigmaMinus);
                    return Threat(cards, min, max);
                case CardId.Baronne:
                    return Threat(cards, min, max);
                case CardId.Linear:
                    if (min == 1 && max >= 1)
                        return cards.OrderByDescending(c => c.Attack).Take(1).ToList();
                    break;
            }
            return null;
        }
    }
}
