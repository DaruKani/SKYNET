using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("MagnetWarrior", "AI_MagnetWarrior")]
    public class MagnetWarriorExecutor : RouteExecutor
    {
        private const int Linear = 44839512;
        private const int Beta = 79418928;
        private const int SigmaPlus = 51826619;
        private const int SigmaMinus = 87814728;
        private const int Omega = 86289475;
        private const int Epsilon = 52566270;
        private const int Tellusion = 24431911;
        private const int Researcher = 85914562;
        private const int Cartorhyn = 94076521;
        private const int Block = 94689206;
        private const int Bonding = 65514302;
        private const int Induction = 54734082;
        private const int DragonsMind = 85442146;
        private const int Plasma = 47247792;
        private const int Flux = 21861412;
        private const int Granite = 32530043;
        private const int Reprodocus = 34989413;
        private const int Curious = 98095162;
        private const int Sheep = 50277355;
        private const int Dogurad = 42021064;
        private const int Beast = 33198837;
        private const int Baronne = 84815190;

        private bool _linearAttempted;
        private int _bondingSearchTarget;
        private bool _bondingFusionUsed;
        private bool _plasmaFirst;
        private int _linearCost;

        public MagnetWarriorExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Beast, () => Ready() && Respond() && Bot.Deck.Count > 2);
            AddExecutor(ExecutorType.Activate, DragonsMind, DragonsMindEffect);
            AddExecutor(ExecutorType.Activate, Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, Tellusion, TellusionEffect);
            AddExecutor(ExecutorType.Activate, Dogurad, DoguradEffect);
            AddExecutor(ExecutorType.Activate, Flux, FluxEffect);
            AddExecutor(ExecutorType.Activate, Sheep, Ready);

            // Choose Block as CL1 when both triggers are offered, then mill with Curious.
            AddExecutor(ExecutorType.Activate, Block, CanSearch);
            AddExecutor(ExecutorType.Activate, Curious, () => Ready() && (Card.Location != CardLocation.MonsterZone || Bot.Deck.Count > 5));
            AddExecutor(ExecutorType.Activate, SigmaPlus, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, Epsilon, Ready);
            AddExecutor(ExecutorType.Activate, Beta, () => Effect(1) ? Duel.Player == 1 : CanSearch());

            AddExecutor(ExecutorType.SpSummon, Linear, SummonLinear);
            AddExecutor(ExecutorType.Activate, Bonding, () => CanBond() && BondingSearch() != 0);
            AddExecutor(ExecutorType.SpSummon, Granite, () => !Field(Granite) && DefaultCheckWhetherBotCanSearch()
                && Pair(4, Epsilon, SigmaPlus, SigmaMinus, Omega));
            AddExecutor(ExecutorType.Activate, Granite, () => Effect(0) && CanSearch());
            AddExecutor(ExecutorType.SpSummon, Reprodocus, () => DefaultCheckWhetherBotCanSearch()
                && Hand(Block) && (Grave(Omega) || Hand(Omega))
                && Bot.HasInExtra(Curious) && UseMaterials(Linear, Granite));
            AddExecutor(ExecutorType.Activate, Omega, OmegaEffect);
            AddExecutor(ExecutorType.SpSummon, Block, () => Field(Reprodocus) && Field(Omega) && SummonBlock());
            AddExecutor(ExecutorType.Activate, Reprodocus, ChangeBlockType);
            AddExecutor(ExecutorType.SpSummon, Curious, () => DefaultCheckWhetherBotCanSearch()
                && UseMaterials(Reprodocus, Block, Omega));

            AddExecutor(ExecutorType.Summon, Beta, () => !Field(Beta));
            AddExecutor(ExecutorType.Activate, SigmaMinus, SigmaMinusEffect);
            AddExecutor(ExecutorType.Activate, Plasma, () => Ready() && (Effect(1) ? Bot.HasInDeck(Tellusion) : CanSearch()));
            AddExecutor(ExecutorType.SpSummon, Sheep, SummonSheep);
            AddExecutor(ExecutorType.Activate, Researcher, () => Ready() && Card.Location == CardLocation.Hand);
            AddExecutor(ExecutorType.SpSummon, Beast, () => !Field(Beast) && Field(Beta) && Field(Researcher)
                && Synchro(5, Researcher, Beta));
            AddExecutor(ExecutorType.Activate, Bonding, () => CanBond() && CanFuseFlux());
            AddExecutor(ExecutorType.SpSummon, Dogurad, SummonDogurad);
            AddExecutor(ExecutorType.SpSummon, Block, SummonBlock);
            AddExecutor(ExecutorType.SpSummon, Baronne, () => Field(Researcher) && Field(Block)
                && Synchro(10, Researcher, Block));
            AddExecutor(ExecutorType.SpSummon, Tellusion, SummonTellusion);

            // Missing search or interrupted link. Re-evaluate the remaining bodies.
            AddExecutor(ExecutorType.Activate, Induction, () => Ready() && Bot.GetMonstersInMainZone().Count < 4);
            AddExecutor(ExecutorType.Activate, Researcher, () => Ready() && Card.Location == CardLocation.MonsterZone
                && Bot.GetMonstersInMainZone().Count < 5);
            AddExecutor(ExecutorType.Activate, Cartorhyn, () => Ready() && (Card.Location == CardLocation.Grave
                || Hand(Beta) || Hand(Epsilon) || (Hand(SigmaMinus) && !Grave(Tellusion))));
            AddExecutor(ExecutorType.Summon, Epsilon);
            AddExecutor(ExecutorType.Summon, SigmaMinus, () => !Grave(Tellusion) || Hand(Induction));
            AddExecutor(ExecutorType.Summon, Omega);
            AddExecutor(ExecutorType.Summon, SigmaPlus);
            AddExecutor(ExecutorType.Summon, Researcher, () => !Field(Researcher));
            AddExecutor(ExecutorType.Activate, Linear, () => Ready() && (Card.Location == CardLocation.Grave || !Util.IsTurn1OrMain2()));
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
            if (!_linearAttempted && !Hand(Linear) && Bot.HasInDeck(Linear) && Live(SigmaPlus) && Live(Epsilon))
                return Linear;
            if (!Field(Plasma) && !Field(Sheep) && !Grave(Plasma) && !Hand(SigmaMinus) && Field(Beta)
                && Bot.HasInDeck(SigmaMinus))
                return SigmaMinus;
            if (!Hand(Linear) && !Hand(Beta) && !Field(Beta) && !Field(Plasma) && !Field(Sheep)
                && !Field(Reprodocus) && !Field(Curious) && !Field(Linear) && Bot.HasInDeck(Beta))
                return Beta;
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
            return !_bondingFusionUsed && !Field(Flux) && Bot.HasInExtra(Flux)
                && Bot.HasInGraveyardOrInBanished(Linear)
                && (Grave(Beta) || Bot.HasInGraveyardOrInBanished(Epsilon))
                && (Field(Sheep) || (!Field(Curious) && !Field(Reprodocus) && !Hand(Beta)));
        }

        private bool SummonLinear()
        {
            if (_linearAttempted || !Live(SigmaPlus) || !Live(Epsilon))
                return false;
            _linearAttempted = true;
            _plasmaFirst = Field(Plasma);
            _linearCost = Epsilon;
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
                _linearCost = _linearCost == Epsilon ? SigmaPlus : 0;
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
            return Hand(Block) && !Field(Omega) && (Field(Reprodocus)
                || (!Field(Linear) && !Hand(Beta) && !Field(Beta) && !Field(Plasma)));
        }

        private bool ChangeBlockType()
        {
            if (!Ready() || !Effect(0) || !Field(Omega)
                || !Bot.GetFaceupMonsters().Any(c => c.Id == Block && ((1 << c.Sequence) & Card.GetLinkedZones()) != 0))
                return false;
            AI.SelectRace(CardRace.CreatorGod);
            return true;
        }

        private bool SummonBlock()
        {
            if (Field(Block) || (Field(Curious) && (Field(Plasma) || Hand(Beta)))
                || (Field(Sheep) && !Field(Beast) && Hand(Researcher))
                || (Field(Dogurad) && !Field(Researcher) && !Field(Tellusion)))
                return false;
            List<ClientCard> fuel = Bot.Graveyard.Where(c => c != Card && c.IsMonster()
                && (c.HasAttribute(CardAttribute.Earth) || (c.Attribute == 0 && c.Data?.Attribute == (int)CardAttribute.Earth)))
                .ToList();
            // Reserve Tellusion itself as well as both Sigmas. A second Block
            // summon after Dogurad must not banish the only copy in the grave.
            if (!Field(Tellusion))
            {
                foreach (int id in new[] { SigmaPlus, SigmaMinus, Tellusion })
                    fuel.Remove(fuel.FirstOrDefault(c => c.CurrentCode == id));
            }
            // Replace one lost graveyard material with a spent starter or spare
            // Rock from hand only when it completes the Curious setup.
            if (fuel.Count == 2 && Field(Reprodocus) && Field(Omega))
            {
                ClientCard spare = Bot.Hand.FirstOrDefault(c => c.IsCode(Linear, Epsilon, Omega, Tellusion));
                if (spare != null)
                    fuel.Add(spare);
            }
            if (fuel.Count < 3)
                return false;
            AI.SelectMaterials(fuel.OrderByDescending(c => c.IsCode(Linear, Granite, Epsilon, Reprodocus, Plasma, Sheep))
                .ThenBy(c => c.IsCode(Researcher, Tellusion, Block)).Take(3).ToList(), HintMsg.Remove);
            return true;
        }

        private bool SigmaMinusEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(Plasma) && Bot.HasInExtra(Plasma) && (Field(Beta)
                    || Bot.Hand.Any(c => c != Card && c.IsCode(SigmaPlus, Epsilon, Omega, Tellusion, SigmaMinus)));
            if (Effect(2) || Duel.Phase == DuelPhase.BattleStep)
                return Duel.Player == 1;
            return !Grave(Tellusion) && Bot.HasInDeck(Tellusion);
        }

        private bool SummonSheep()
        {
            if (!Field(Curious) || !Field(Plasma))
                return false;
            if (_plasmaFirst)
                return UseMaterials(Curious, SigmaMinus) || UseMaterials(Curious, Epsilon)
                    || (Hand(Researcher) && UseMaterials(Curious, Beta));
            return Field(Beast) && Bot.HasInHandOrInSpellZone(Bonding) && UseMaterials(Curious, Plasma);
        }

        private bool SummonDogurad()
        {
            if (Field(Dogurad) || !Field(Sheep))
                return false;
            if (Field(Flux))
                return UseMaterials(Sheep, Plasma);
            return UseMaterials(Sheep, Block);
        }

        private bool SummonTellusion()
        {
            if (Field(Tellusion))
                return false;
            List<ClientCard> sigmas = Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetFaceupMonsters())
                .Where(c => c.CurrentCode == SigmaPlus || c.CurrentCode == SigmaMinus)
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
                && !Bot.HasInSpellZone(DragonsMind) && (Field(Tellusion)
                    || (Field(Block) && !Field(Reprodocus) && !Field(Researcher) && !Field(Sheep)));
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
            if (cardId == Reprodocus || cardId == Curious || cardId == Sheep || cardId == Dogurad)
                return available & Zones.ExtraMonsterZones;
            ClientCard arrow = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Reprodocus, Sheep));
            if (arrow != null)
            {
                int linked = arrow.GetLinkedZones() & Zones.MainMonsterZones;
                if (arrow.Id == Reprodocus)
                    return available & (cardId == Block ? linked : Zones.MainMonsterZones & ~linked);
                if (cardId == Researcher || cardId == Flux)
                    return available & linked;
            }
            // Keep the centre column for Plasma or its replacement Flux. Put
            // Beast under the other Cross-Sheep arrow for the Synchro ATK buff.
            if (cardId == Beast && Field(Curious))
                return available & (Bot.MonsterZone[5]?.Id == Curious ? Zones.z0 : Zones.z4);
            if (cardId == Plasma)
                return available & Zones.z2;
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(SigmaPlus) && options.Contains(1152))
                return options.IndexOf(1152);
            if (link != null && link.IsActivateCode(Bonding))
            {
                int search = options.IndexOf(Util.GetStringId(Bonding, 1));
                int fusion = options.IndexOf(Util.GetStringId(Bonding, 3));
                if (search >= 0 && (BondingSearch() != 0 || fusion < 0))
                {
                    _bondingSearchTarget = BondingSearch();
                    if (_bondingSearchTarget == 0)
                        _bondingSearchTarget = Linear;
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
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Tellusion)
                && desc == Util.GetStringId(Tellusion, 3))
                return Bot.GetMonstersInMainZone().Count < 5;
            return base.OnSelectYesNo(desc);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Block)
                && hint == HintMsg.AddToHand && exactEqual && sum == 8 && mandatoryCards.Count == 0)
            {
                // Linear needs two Betas, one for each normal summon. With Plasma
                // already established, fetch a Level 4 for Cross-Sheep instead.
                int[] linear = { Beta, Beta, Researcher };
                int[] beta = { SigmaMinus, Researcher, Cartorhyn };
                foreach (int[] package in new[] { Field(Plasma) ? beta : linear,
                    new[] { SigmaMinus, Researcher, Researcher }, Field(Plasma) ? linear : beta,
                    new[] { SigmaMinus, Epsilon } })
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
                case SigmaPlus:
                    return Prefer(cards, min, max, Epsilon, Beta, SigmaMinus, Omega);
                case Epsilon:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(SigmaPlus) ? Omega : SigmaPlus, Omega, SigmaMinus);
                    return Prefer(cards, min, max, SigmaPlus, Beta, SigmaMinus, Omega);
                case Granite:
                    if (hint == HintMsg.AddToHand)
                    {
                        int target = !Hand(Block) ? Block : !Grave(Omega) && !Hand(Omega) ? Omega : Beta;
                        return Prefer(cards, min, max, target, Beta, Researcher, SigmaMinus, Block);
                    }
                    return Prefer(cards, min, max, _plasmaFirst ? Epsilon : SigmaPlus);
                case Omega:
                    return hint == HintMsg.Destroy ? Prefer(cards, min, max, Block, SigmaPlus, Tellusion) : Threat(cards, min, max);
                case Curious:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, DragonsMind, Tellusion, SigmaPlus);
                    return Prefer(cards, min, max, Bonding, Linear, Beta, Researcher);
                case Beta:
                    return hint == HintMsg.AddToHand ? Prefer(cards, min, max, SigmaMinus, Epsilon, Omega)
                        : Prefer(cards, min, max, Epsilon, Omega, SigmaMinus);
                case SigmaMinus:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Plasma, Flux);
                    if (hint == HintMsg.FusionMaterial)
                    {
                        ClientCard beta = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.Id == Beta);
                        if (min == 1 && max >= 1 && beta != null)
                            return new[] { beta };
                        return Prefer(cards, min, max, Beta, SigmaPlus, Tellusion, Epsilon, Omega, SigmaMinus);
                    }
                    return Prefer(cards, min, max, Tellusion);
                case Plasma:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, Bonding, Induction);
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Tellusion);
                    return Prefer(cards, min, max, _plasmaFirst ? SigmaMinus : Beta, Beta, SigmaMinus, Epsilon);
                case Bonding:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _bondingSearchTarget, Linear, SigmaMinus, Beta, Epsilon, Tellusion);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Flux, Plasma);
                    if (hint == HintMsg.FusionMaterial)
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave || c.Location == CardLocation.Removed).ToList(),
                            min, max, Linear, Beta, Epsilon, Granite, Omega);
                    break;
                case Induction:
                    if (Field(Linear) && Bot.GetFaceupMonsters().Count(c => c.Level == 4) == 1)
                        return Prefer(cards, min, max, Epsilon, SigmaPlus, SigmaMinus, Omega);
                    return Prefer(cards, min, max, Beta, Epsilon, SigmaMinus, Omega);
                case Researcher:
                    return Prefer(cards, min, max, Beta, Epsilon, SigmaMinus, Omega);
                case Sheep:
                    return Prefer(cards, min, max, Field(Researcher) ? Beta : Researcher, Beta, Epsilon);
                case Flux:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Plasma, Researcher, Beta, Epsilon, Linear);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Beta, Epsilon, Linear, SigmaMinus, Flux);
                case Dogurad:
                    if (hint == HintMsg.Target)
                        return Prefer(cards, min, max, Block, Tellusion, Plasma, Granite);
                    return Threat(cards, min, max);
                case Tellusion:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, SigmaPlus, SigmaMinus);
                    return Threat(cards, min, max);
                case Baronne:
                    return Threat(cards, min, max);
                case Linear:
                    if (min == 1 && max >= 1)
                        return cards.OrderByDescending(c => c.Attack).Take(1).ToList();
                    break;
            }
            return null;
        }
    }
}
