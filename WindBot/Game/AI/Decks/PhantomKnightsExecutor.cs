using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The opening determines Cherubini's cost and which pair makes Scythe.
    // Re-evaluate the next transition from live material and chain observations.
    [Deck("PhantomKnights", "AI_PhantomKnights")]
    public class PhantomKnightsExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Eldam = 54143349; // Radiant Typhoon Eldam
            public const int Swen = 80538047; // Radiant Typhoon Swen
            public const int Decayed = 46072770; // The Phantom Knights of Decayed Cloak
            public const int Soleret = 83566725; // The Phantom Knights of Doomed Soleret
            public const int Scales = 25538345; // The Phantom Knights of Torn Scales
            public const int Boots = 36426778; // The Phantom Knights of Silent Boots
            public const int Ancient = 90432163; // The Phantom Knights of Ancient Cloak
            public const int Greaves = 88544390; // The Phantom Knights of Stained Greaves
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Reinforcement = 32807846; // Reinforcement of the Army
            public const int Foolish = 81439173; // Foolish Burial
            public const int RankUp = 62104532; // The Phantom Knights' Rank-Up-Magic Requiem
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Typhoon = 5318639; // Mystical Space Typhoon
            public const int Raigeki = 12580477; // Raigeki
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int Fog = 25542642; // Phantom Knights' Fog Blade
            public const int Veil = 85257384; // The Phantom Knights of Umbrage Veil
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Cherubini = 58699500; // Cherubini, Ebon Angel of the Burning Abyss
            public const int Bardiche = 26692769; // The Phantom Knights of Rusty Bardiche
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight
            public const int Scythe = 78449284; // The Phantom Knights of Malevolent Scythe
            public const int Shaman = 16237004; // Shamanite Shamanknight
            public const int BreakSword = 62709239; // The Phantom Knights of Break Sword
            public const int Rebellion = 16195942; // Dark Rebellion Xyz Dragon
            public const int Requiem = 1621413; // Dark Requiem Xyz Dragon
            public const int FourDragons = 90091224; // Dark Rebellion Xyz Dragon, Four Heavenly Dragons (Overframe 90091225)
            public const int Karmael = 77675029; // Exosister Karmael
            public const int Ophion = 91279700; // Evilswarm Ophion
        }

        private static readonly int[] Knights = { CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Boots, CardId.Ancient, CardId.Greaves };
        private static readonly int[] Revival = { CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Ancient, CardId.Greaves, CardId.Boots };
        private static readonly int[] SpentBodies = { CardId.Shaman, CardId.BreakSword, CardId.Scythe, CardId.Greaves, CardId.Soleret, CardId.Boots, CardId.Ancient, CardId.Decayed, CardId.Scales };
        private readonly HashSet<int> _graveUses = new HashSet<int>();
        private bool _veilActivated;
        private bool _scalesDiscard;
        private bool _cherubiniUsed;
        private bool _scytheUsed;
        private bool _madeRequiem;
        private bool _fourSelectedOwn;
        private ClientCard _rankAsLevel;
        private int _summon;

        public PhantomKnightsExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Requiem, RequiemEffect);
            AddExecutor(ExecutorType.Activate, CardId.Karmael, () => Ready() && Respond() && !Effect(0));
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.FourDragons, FourDragonsEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bardiche, BardicheEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Typhoon, DefaultMysticalSpaceTyphoon);
            AddExecutor(ExecutorType.Activate, CardId.Typhoon, ClearForEldam);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, ClearForEldam);
            AddExecutor(ExecutorType.Activate, CardId.Eldam, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Swen, () => Ready() && Searchable(CardId.Typhoon));

            AddExecutor(ExecutorType.Activate, CardId.Cherubini, CherubiniCost);
            AddExecutor(ExecutorType.Activate, CardId.Scythe, ScytheEffect);
            AddExecutor(ExecutorType.Activate, CardId.Shaman, ShamanEffect);
            AddExecutor(ExecutorType.Activate, CardId.Boots, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Scales, ScalesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ancient, () => InGrave() && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Decayed, CloakEffect);
            AddExecutor(ExecutorType.Activate, CardId.Greaves, GreavesEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fog, FogEffect);
            AddExecutor(ExecutorType.Activate, CardId.Veil, VeilEffect);
            AddExecutor(ExecutorType.Activate, CardId.Soleret, SoleretEffect);
            AddExecutor(ExecutorType.Activate, CardId.RankUp, RankUpEffect);
            AddExecutor(ExecutorType.Activate, CardId.BreakSword, BreakSwordEffect);

            AddExecutor(ExecutorType.SpSummon, CardId.Soleret, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.SpSummon, CardId.Eldam, () => Bot.GetMonsterCount() == 0 && (Live(CardId.Swen) || Hand(CardId.Decayed)));
            AddExecutor(ExecutorType.SpSummon, CardId.Swen, () => Field(CardId.Eldam) || (!_cherubiniUsed && !Hand(CardId.Boots) && Bodies(3).Count == 1));
            AddExecutor(ExecutorType.SpSummon, CardId.Boots, () => !Complete() && Bodies(3).Count == 1);
            AddExecutor(ExecutorType.SpellSet, CardId.Veil, () => NeedVeil() && !Bot.HasInSpellZone(CardId.Veil));
            foreach (int id in new[] { CardId.Rebellion, CardId.Cherubini, CardId.Scythe, CardId.Bardiche, CardId.Shaman, CardId.Masquerena, CardId.BreakSword, CardId.FourDragons })
                AddExecutor(ExecutorType.SpSummon, id, NextSummon);

            AddExecutor(ExecutorType.Activate, CardId.Reinforcement, ReinforcementEffect);
            AddExecutor(ExecutorType.Summon, CardId.Decayed, NormalSummon);
            AddExecutor(ExecutorType.Summon, CardId.Scales, () => Bot.Hand.Count > 1 && NormalSummon());
            AddExecutor(ExecutorType.Activate, CardId.Foolish, () => Ready() && !Complete() && Bodies(3).Count < 2
                && (DefaultCheckWhetherBotCanSearch() || Grave(CardId.Boots) || Grave(CardId.Ancient)));
            AddExecutor(ExecutorType.Activate, CardId.Decayed, () => Card.Location == CardLocation.Hand && Ready() && NormalSummon());
            foreach (int id in new[] { CardId.Soleret, CardId.Ancient, CardId.Greaves, CardId.Boots })
                AddExecutor(ExecutorType.Summon, id, NormalSummon);
            AddExecutor(ExecutorType.Summon, CardId.Scales, () => Bot.Hand.Count == 1 && NormalSummon());
            AddExecutor(ExecutorType.Summon, CardId.Eldam, () => NormalSummon() && Hand(CardId.Swen) && Searchable(CardId.Typhoon));
            AddExecutor(ExecutorType.Summon, CardId.Swen, () => NormalSummon() && Hand(CardId.Eldam) && Searchable(CardId.Typhoon));
            AddExecutor(ExecutorType.Activate, CardId.Ancient, () => !InGrave() && Ready() && Field(CardId.Requiem) && Duel.Turn > 1);
            AddExecutor(ExecutorType.Activate, CardId.Rebellion, () => Ready() && !HasRankUp() && !Field(CardId.Scythe));
            FinishRoutes();
        }

        // An activation can spend an effect without adding a card to our board.
        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.Grave)
                _graveUses.Add(card.Id);
            if (card.IsCode(CardId.Veil) && card.Location == CardLocation.SpellZone)
                _veilActivated = true;
            if (card.IsCode(CardId.Scales) && card.Location == CardLocation.MonsterZone)
                _scalesDiscard = true;
            if (card.IsCode(CardId.Cherubini))
                _cherubiniUsed = true;
            if (card.IsCode(CardId.Scythe) && card.Location == CardLocation.MonsterZone)
                _scytheUsed = true;
            if (card.IsCode(CardId.FourDragons))
                _fourSelectedOwn = false;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Decayed)
                && link.ActivateLocation == CardLocation.Grave && !Duel.IsCurrentSolvingChainNegated())
                _rankAsLevel = link.Targets.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup()
                    && c.Location == CardLocation.MonsterZone && c.HasType(CardType.Xyz));
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card != null && card.IsCode(CardId.Requiem) && currentControler == 0
                && currentLocation == (int)CardLocation.MonsterZone && previousLocation == (int)CardLocation.Extra)
                _madeRequiem = true;
            if (card == _rankAsLevel && (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone))
                _rankAsLevel = null;
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card == _rankAsLevel && card != null && card.IsFacedown())
                _rankAsLevel = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _graveUses.Clear();
            _veilActivated = _scalesDiscard = _cherubiniUsed = _scytheUsed = _fourSelectedOwn = _madeRequiem = false;
            _rankAsLevel = null;
            _summon = 0;
        }

        public override void OnSpSummoning()
        {
            base.OnSpSummoning();
            _summon = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _fourSelectedOwn = false;
            _summon = 0;
        }

        private bool Effect(int offset) { return ActivateDescription == Util.GetStringId(Card.Id, offset); }
        private bool InGrave() { return Card.Location == CardLocation.Grave; }
        private bool HasRankUp() { return Hand(CardId.RankUp) || Bot.HasInSpellZone(CardId.RankUp); }
        private bool OwnMain() { return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2); }
        private bool Complete() { return Field(CardId.Requiem) && (_madeRequiem || Duel.Turn == 1); }

        private bool NeedVeil()
        {
            return !_veilActivated && !Complete() && Bodies(3).Count == 1
                && !(Field(CardId.Cherubini) && Field(CardId.Shaman));
        }

        private bool TyphoonOpening() { return _cherubiniUsed && Grave(CardId.Eldam) && Grave(CardId.Swen); }

        private List<ClientCard> Bodies(int level)
        {
            return Bot.GetFaceupMonsters().Where(c => c.Level == level && !c.HasType(CardType.Xyz | CardType.Link | CardType.Token)
                && c.HasAttribute(CardAttribute.Dark)).ToList();
        }

        private bool TornBranch()
        {
            return _veilActivated && !_graveUses.Contains(CardId.Fog) && Field(CardId.Decayed) && Field(CardId.Soleret) && Field(CardId.Scythe);
        }

        private bool NeedFogInGrave()
        {
            return OwnMain() && Field(CardId.Shaman) && !Field(CardId.Scythe) && !Field(CardId.Requiem)
                && !_graveUses.Contains(CardId.Fog) && !Grave(CardId.Fog) && Bot.HasInSpellZone(CardId.Fog) && Grave(CardId.Scales);
        }

        private bool CanRecycleSword()
        {
            ClientCard sword = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.BreakSword));
            return sword != null && sword.OverlayCount > 0
                && Bot.Graveyard.Count(c => c.IsCode(Knights)) + sword.Overlays.Count(id => Knights.Contains(id)) >= 2;
        }

        // Fixed one-step material model. A failed or interrupted offer leaves no plan behind.
        private IList<ClientCard> PlanMaterials(int id)
        {
            List<ClientCard> threes = Bodies(3);
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            switch (id)
            {
                case CardId.Cherubini:
                    if (_cherubiniUsed || Field(CardId.Cherubini) || Field(CardId.Scythe) || Field(CardId.Bardiche) || Field(CardId.Requiem))
                        return null;
                    // Under Droll, Boots and Ancient cannot start the graveyard loop.
                    // Go directly to Scythe for a deck summon and Soleret's set instead.
                    if (threes.Count >= 2 && Bot.HasInExtra(CardId.Scythe) && !DefaultCheckWhetherBotCanSearch())
                        return null;
                    return Prefer(monsters.Where(c => c.Level == 3).ToList(), 2, 2, CardId.Eldam, CardId.Swen, CardId.Boots, CardId.Soleret, CardId.Veil, CardId.Scales, CardId.Decayed, CardId.Ancient);
                case CardId.Scythe:
                    if (_scytheUsed || Field(CardId.Scythe) || Field(CardId.Shaman) || Field(CardId.Requiem))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Boots, CardId.Scales, CardId.Decayed, CardId.Veil, CardId.Soleret);
                case CardId.Bardiche:
                    if (Field(CardId.Bardiche))
                        return null;
                    if (!Field(CardId.Cherubini))
                    {
                        if (Field(CardId.Scythe) && !DefaultCheckWhetherBotCanSearch() && !HasRankUp())
                            return Prefer(monsters.Where(c => c.IsCode(CardId.Scythe) || threes.Contains(c)).ToList(),
                                3, 3, CardId.Scythe, CardId.Veil, CardId.Soleret);
                        return null;
                    }
                    // Keep Scythe for its Rank-Up search except when Soleret already set the spell.
                    if (Field(CardId.Shaman))
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Shaman);
                    if (TornBranch() && HasRankUp())
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Scythe);
                    // If Scythe was negated before it could recruit, keep the Fog Blade set.
                    if (Field(CardId.Scythe) && !Field(CardId.Rebellion) && !Field(CardId.Requiem) && threes.Count == 0
                        && (_scytheUsed || !Bot.HasInMonstersZone(CardId.Scythe, notDisabled: true, faceUp: true)))
                        return Prefer(monsters, 2, 2, CardId.Cherubini, CardId.Scythe);
                    if (threes.Count == 1 && !Field(CardId.Scythe) && !Field(CardId.Requiem) && !Hand(CardId.Decayed))
                        return new[] { monsters.First(c => c.IsCode(CardId.Cherubini)), threes[0] };
                    return null;
                case CardId.Shaman:
                    if (Field(CardId.Shaman) || Field(CardId.Requiem) || (!Bot.HasInBanished(CardId.Fog) && !(Field(CardId.Bardiche) && Bot.HasInSpellZone(CardId.Fog))))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Soleret, CardId.Veil, CardId.Scales, CardId.Decayed);
                case CardId.Rebellion:
                    if (Field(CardId.Requiem) || !(Field(CardId.Scythe) || HasRankUp() || Duel.Turn > 1))
                        return null;
                    return Prefer(Bodies(4), 2, 2, CardId.Ancient, CardId.Greaves, CardId.Scales, CardId.Soleret, CardId.Decayed);
                case CardId.BreakSword:
                    if (Field(CardId.BreakSword) || (!EnemyBoard() && !Field(CardId.Bardiche)))
                        return null;
                    if (_rankAsLevel != null && _rankAsLevel.Rank == 3 && monsters.Contains(_rankAsLevel)
                        && threes.Count > 0 && Field(CardId.Requiem))
                        return new[] { _rankAsLevel, threes.OrderBy(c => c.Id != CardId.Soleret).First() };
                    if (Field(CardId.Scythe) && !Field(CardId.Requiem))
                        return null;
                    return Prefer(threes, 2, 2, CardId.Soleret, CardId.Decayed, CardId.Boots, CardId.Ancient);
                case CardId.Masquerena:
                    if (!Field(CardId.Requiem) || !Field(CardId.Shaman) || threes.Count == 0 || Field(CardId.Masquerena))
                        return null;
                    return new[] { monsters.First(c => c.IsCode(CardId.Shaman)), threes.OrderBy(c => c.Id != CardId.Greaves).First() };
                case CardId.FourDragons:
                    if (Field(CardId.FourDragons) || (Complete() && (Duel.Turn == 1 || !EnemyBoard())))
                        return null;
                    return Prefer(Bodies(4), 2, 2, CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient);
                default:
                    return null;
            }
        }

        private bool NextSummon()
        {
            IList<ClientCard> materials = PlanMaterials(Card.Id);
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            _summon = Card.Id;
            return true;
        }

        private bool NormalSummon()
        {
            return !Complete() && Bodies(3).Count < 2 && !Field(CardId.Rebellion);
        }

        private bool ClearForEldam()
        {
            return Ready() && OwnMain() && (Hand(CardId.Eldam) || (Field(CardId.Eldam) && Hand(CardId.Swen)))
                && !Grave(CardId.Typhoon) && Enemy.GetSpellCount() > 0;
        }

        private bool ReinforcementEffect()
        {
            if (!Ready() || !DefaultCheckWhetherBotCanSearch() || Complete() || Bodies(3).Count >= 2)
                return false;
            return Bodies(3).Count == 0 ? !Hand(CardId.Decayed) && !Hand(CardId.Soleret) : !Hand(CardId.Boots) && !Field(CardId.Boots);
        }

        private bool CherubiniCost()
        {
            // The mill is a cost even through Veiler. Decline the separate destruction substitution.
            return ActivateDescription != 96 && !_cherubiniUsed && Bot.HasInDeck(Knights);
        }

        private bool ScytheEffect()
        {
            if (!Ready())
                return false;
            if (InGrave() || Effect(2))
                return true;
            if (Effect(1) || Field(CardId.Rebellion))
                return DefaultCheckWhetherBotCanSearch() && !HasRankUp();
            return Card.OverlayCount > 0;
        }

        private bool ScalesEffect()
        {
            if (!Ready() || Complete())
                return false;
            if (InGrave())
                return !Field(CardId.Shaman) || Field(CardId.Bardiche);
            return Bot.Hand.Count > 0 && !_scalesDiscard;
        }

        private bool CloakEffect()
        {
            if (!Ready() || Card.Location == CardLocation.Hand)
                return false;
            if (!InGrave())
                return DefaultCheckWhetherBotCanSearch();
            return Field(CardId.Scythe) && (Field(CardId.Requiem) || (Field(CardId.Bardiche) && Grave(CardId.Scales)
                && !_graveUses.Contains(CardId.Scales) && Bodies(3).Count == 1));
        }

        private bool GreavesEffect()
        {
            if (!Ready() || Complete())
                return false;
            if (InGrave())
                return Hand(CardId.Soleret) || (Field(CardId.Scythe) && !Field(CardId.Shaman) && Bodies(3).Count == 1);
            return Field(CardId.Shaman) || (Bodies(3).Count == 1 && !Field(CardId.Scythe) && !Hand(CardId.Boots)
                && !Field(CardId.Soleret) && !Field(CardId.Decayed) && !Field(CardId.Scales));
        }

        private bool SoleretEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
                return true;
            if ((Field(CardId.Cherubini) && Field(CardId.Shaman) && Bot.HasInExtra(CardId.Bardiche))
                || (!Field(CardId.Bardiche) && !Field(CardId.Scythe) && !Field(CardId.Shaman))
                || (Field(CardId.Bardiche) && !Field(CardId.Shaman) && Field(CardId.Decayed) && Field(CardId.Soleret) && Bot.HasInSpellZone(CardId.Fog)))
                return false;
            int count = Bodies(3).Count;
            return !Field(CardId.Requiem) && !Field(CardId.Rebellion)
                && (count >= 2 || (count == 1 && Bodies(4).Count == 1));
        }

        private bool ShamanEffect()
        {
            if (!Ready())
                return false;
            if (Effect(0) || (Card.OverlayCount < 3 && Bot.HasInBanished(CardId.Fog)))
                return true;
            if (Card.OverlayCount < 3)
                return false;
            AI.SelectNumber(3);
            return true;
        }

        private bool BardicheEffect()
        {
            if (!Ready())
                return false;
            if (!OwnMain() || Effect(0) || AI.SelectingEffectYn || CurrentTiming != -1)
                return EnemyBoard() || NeedFogInGrave() || (OwnMain() && CanRecycleSword());
            return Bot.GetSpellCountWithoutField() < 5;
        }

        private bool RankUpEffect()
        {
            return Ready() && !Field(CardId.Requiem) && Bot.HasInExtra(CardId.Requiem)
                && (Field(CardId.Rebellion) || Grave(CardId.Rebellion) || Bot.HasInBanished(CardId.Rebellion));
        }

        private bool BreakSwordEffect()
        {
            if (InGrave() || Effect(1))
                return Ready();
            return Ready() && EnemyBoard() && (CanRecycleSword() || Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2000));
        }

        private bool RequiemEffect()
        {
            if (!Ready() || !Card.Overlays.Contains(CardId.Rebellion))
                return false;
            if (Respond())
                return !Effect(0) && Duel.GetCurrentChainCard().IsMonster();
            return OwnMain() && Duel.Turn > 1 && !Effect(1) && Card.OverlayCount > 1
                && Enemy.GetFaceupMonsters().Any(c => c.Attack >= 1500);
        }

        private bool FogEffect()
        {
            if (!Ready())
                return false;
            if (!InGrave())
            {
                ClientCard opponent = Respond() ? Duel.GetCurrentChainCard() : Enemy.BattlingMonster;
                return opponent != null && opponent.Controller == 1 && opponent.Location == CardLocation.MonsterZone
                    && opponent.IsFaceup() && opponent.HasType(CardType.Effect) && !opponent.IsDisabled();
            }
            if (Duel.LastChainPlayer == 0)
                return false;
            if (Duel.Player == 1)
                return EnemyBoard() && ((Field(CardId.Bardiche) && (Grave(CardId.BreakSword) || Grave(CardId.Scythe))) || Grave(CardId.Bardiche));
            if (!OwnMain() || Field(CardId.Requiem) || Duel.CurrentChain.Count != 0)
                return false;
            if (Field(CardId.Shaman))
                return Field(CardId.Bardiche) && !Field(CardId.Scythe) && Grave(CardId.Scales);
            if (Field(CardId.Scales) && Bodies(3).Count == 1)
                return Field(CardId.Scythe) ? Grave(CardId.Soleret) : Field(CardId.Cherubini) && _scalesDiscard && Grave(CardId.Decayed);
            return !Field(CardId.Cherubini) && Bodies(3).Count <= 1 && Bot.Graveyard.Any(c => c.IsCode(Knights));
        }

        private bool VeilEffect()
        {
            if (!Ready() || Duel.LastChainPlayer == 0)
                return false;
            if (!InGrave())
                return (OwnMain() && NeedVeil()) || (Duel.Player == 1 && Enemy.BattlingMonster != null);
            return Duel.Player == 1 && EnemyBoard() && Bodies(4).Count >= 2 && Bot.HasInExtra(CardId.FourDragons);
        }

        private bool FourDragonsEffect()
        {
            if (!Ready())
                return false;
            if (Respond() && !Effect(0))
                return Bot.HasInExtra(CardId.Karmael) || Bot.HasInExtra(CardId.Ophion);
            return EnemyBoard() && (Bot.HasInSpellZone(CardId.Fog) || Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies)));
        }

        private bool MasquerenaEffect()
        {
            return Ready() && Duel.Player == 1 && EnemyBoard() && Bot.HasInExtra(CardId.LittleKnight)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(SpentBodies) && c.HasType(CardType.Effect));
        }

        private bool LittleKnightEffect()
        {
            if (!Ready())
                return false;
            if (Effect(1) || Respond())
                return Enemy.GetFaceupMonsters().Count > 0;
            return EnemyBoard() || Enemy.Graveyard.Count > 0;
        }

        private int[] StarterTargets()
        {
            if (Bodies(3).Count > 0 && !Hand(CardId.Boots) && !Field(CardId.Boots))
                return new[] { CardId.Boots, CardId.Decayed, CardId.Greaves };
            if (Field(CardId.Cherubini) || Hand(CardId.Soleret))
                return new[] { CardId.Decayed, CardId.Scales, CardId.Boots };
            return new[] { CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Boots };
        }

        private int[] CherubiniTargets()
        {
            if (Grave(CardId.Scales))
                return new[] { CardId.Greaves, CardId.Ancient, CardId.Boots };
            if (Grave(CardId.Boots))
                return new[] { CardId.Scales, CardId.Ancient, CardId.Greaves };
            return new[] { CardId.Ancient, CardId.Boots, CardId.Scales };
        }

        private int[] ScytheTargets()
        {
            if (TyphoonOpening())
                return new[] { CardId.Scales, CardId.Soleret, CardId.Decayed };
            if (!_veilActivated)
                return new[] { CardId.Soleret, CardId.Decayed, CardId.Scales };
            if (Grave(CardId.Soleret))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Soleret };
            return new[] { CardId.Decayed, CardId.Soleret, CardId.Scales };
        }

        private int[] BardicheTargets()
        {
            if (TyphoonOpening())
                return new[] { CardId.Greaves, CardId.Scales, CardId.Decayed };
            if (!Field(CardId.Scythe))
                return new[] { CardId.Soleret, CardId.Scales, CardId.Boots };
            if (Grave(CardId.Scales) && !_graveUses.Contains(CardId.Scales) && Grave(CardId.Decayed))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Boots };
            return new[] { CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Boots };
        }

        private int[] FogTargets()
        {
            if (Duel.Player == 1)
                return Field(CardId.Bardiche) ? new[] { CardId.BreakSword, CardId.Scythe, CardId.Bardiche } : new[] { CardId.Bardiche, CardId.Scythe, CardId.BreakSword };
            if (Field(CardId.Shaman))
                return new[] { CardId.Scales, CardId.Decayed, CardId.Soleret };
            return Field(CardId.Scythe) ? new[] { CardId.Soleret, CardId.Decayed, CardId.Scales } : new[] { CardId.Decayed, CardId.Scales, CardId.Soleret };
        }

        private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int min, int max)
        {
            if (min > 1 || max < 1)
                return null;
            ClientCard choice = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(CardId.Fog))
                .ThenByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                .ThenByDescending(c => c.IsCode(CardId.Ancient, CardId.Greaves))
                .ThenBy(c => c.IsCode(CardId.Boots, CardId.Veil, CardId.Decayed, CardId.RankUp))
                .FirstOrDefault();
            return choice == null ? null : new[] { choice };
        }

        private IList<ClientCard> SelectFogTarget(IList<ClientCard> cards, int min, int max)
        {
            // The latest link is Fog itself. The monster we answered can have moved by now.
            ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
            ClientCard target = previous != null && previous.ActivatePlayer == 1 ? previous.RelatedCard : Enemy.BattlingMonster;
            if (target != null && target.Controller == 1 && cards.Contains(target) && min <= 1 && max >= 1)
                return new[] { target };
            return Threat(cards, min, max);
        }

        private IList<ClientCard> SelectFourTargets(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // aux.SelectSameCount offers both fields repeatedly. Stop after the first balanced exchange.
            if (min == 0 && cancelable)
                return new List<ClientCard>();
            if (!_fourSelectedOwn)
            {
                IList<ClientCard> cost = Prefer(cards, min, max, CardId.Fog, CardId.Shaman, CardId.BreakSword, CardId.Greaves, CardId.Soleret, CardId.Boots,
                    CardId.Ancient, CardId.Decayed, CardId.Scales, CardId.Scythe, CardId.FourDragons);
                if (cost != null)
                {
                    _fourSelectedOwn = true;
                    return cost;
                }
            }
            return Threat(cards, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (zone == CardLocation.Overlay)
            {
                if (source == CardId.Scythe)
                    return Prefer(cards, min, max, CardId.Boots, CardId.Decayed, CardId.Scales, CardId.Soleret, CardId.Veil);
                if (source == CardId.Requiem && min <= 1)
                    return cards.OrderBy(c => c.CurrentCode == CardId.Rebellion).ThenByDescending(c => c.IsCode(CardId.Veil)).Take(1).ToList();
                return null;
            }

            switch (source)
            {
                case CardId.Typhoon:
                    return Threat(cards, min, max);
                case CardId.Eldam:
                    return Hand(CardId.Swen) ? Prefer(cards, min, max, CardId.Typhoon, CardId.Swen) : Prefer(cards, min, max, CardId.Swen, CardId.Typhoon);
                case CardId.Swen:
                    return Prefer(cards, min, max, CardId.Typhoon);
                case CardId.Reinforcement:
                    return Prefer(cards, min, max, StarterTargets());
                case CardId.Foolish:
                    if (Grave(CardId.Boots) || Grave(CardId.Ancient))
                        return Prefer(cards, min, max, CardId.Scales, CardId.Greaves);
                    return Prefer(cards, min, max, CardId.Ancient, CardId.Boots, CardId.Scales);
                case CardId.Cherubini:
                    if (zone == CardLocation.Deck)
                        return Prefer(cards, min, max, CherubiniTargets());
                    if (hint == HintMsg.Faceup)
                        return Prefer(cards, min, max, CardId.Cherubini);
                    break;
                case CardId.Decayed:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, CardId.Scythe, CardId.Shaman);
                    if (zone == CardLocation.Hand)
                        return Prefer(cards, min, max, CardId.Boots, CardId.Soleret, CardId.Ancient, CardId.Veil, CardId.Greaves);
                    if (Field(CardId.Scythe) && Grave(CardId.Greaves))
                        return Prefer(cards, min, max, CardId.Soleret, CardId.Boots, CardId.Greaves);
                    if (Hand(CardId.Boots))
                        return Prefer(cards, min, max, CardId.Greaves, CardId.Soleret, CardId.Scales);
                    return Prefer(cards, min, max, CardId.Boots, CardId.Greaves, CardId.Scales);
                case CardId.Soleret:
                    if (zone == CardLocation.Deck)
                        return _veilActivated || Hand(CardId.Veil) || Bot.HasInSpellZone(CardId.Veil)
                            ? Prefer(cards, min, max, CardId.RankUp, CardId.Veil) : Prefer(cards, min, max, CardId.Veil, CardId.RankUp);
                    if (hint == HintMsg.Target)
                    {
                        // Raising Scythe's Rank instead of a second Level 3 strands Dark Rebellion.
                        IList<ClientCard> levels = cards.Where(c => c.Level == 3 && !c.HasType(CardType.Xyz)).ToList();
                        int count = Math.Min(2 - Bodies(4).Count, Math.Min(max, levels.Count));
                        if (count >= min && count > 0)
                            return Prefer(levels, count, max, CardId.Ancient, CardId.Greaves, CardId.Scales, CardId.Decayed, CardId.Soleret, CardId.Boots, CardId.Veil);
                    }
                    break;
                case CardId.Scales:
                    if (zone == CardLocation.Hand)
                        return SelectDiscard(cards, min, max);
                    if (zone == CardLocation.Deck && TyphoonOpening())
                        return Prefer(cards, min, max, CardId.Soleret, CardId.Decayed, CardId.Ancient);
                    if (zone == CardLocation.Deck)
                        return _graveUses.Contains(CardId.Ancient) || Grave(CardId.Ancient)
                            ? Prefer(cards, min, max, CardId.Decayed, CardId.Soleret, CardId.Fog)
                            : Prefer(cards, min, max, CardId.Ancient, CardId.Decayed, CardId.Boots);
                    break;
                case CardId.Ancient:
                    if (zone == CardLocation.MonsterZone)
                        return Prefer(cards, min, max, CardId.Requiem, CardId.Rebellion, CardId.Bardiche);
                    if (Field(CardId.Cherubini) && Field(CardId.Scales))
                        return Prefer(cards, min, max, CardId.Greaves, CardId.Decayed, CardId.Soleret);
                    return Prefer(cards, min, max, StarterTargets());
                case CardId.Boots:
                    if (_scalesDiscard && !_veilActivated && !Hand(CardId.Veil))
                        return Prefer(cards, min, max, CardId.Veil, CardId.Fog, CardId.RankUp);
                    return Prefer(cards, min, max, CardId.Fog, CardId.RankUp, CardId.Veil);
                case CardId.Greaves:
                    return Prefer(cards, min, max, CardId.Soleret, CardId.Decayed, CardId.Scales, CardId.Ancient, CardId.Boots);
                case CardId.Fog:
                    if (zone == CardLocation.Grave)
                        return Prefer(cards, min, max, FogTargets());
                    if (hint == HintMsg.Faceup)
                        return SelectFogTarget(cards, min, max);
                    break;
                case CardId.Veil:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.FourDragons, CardId.Rebellion);
                    if (hint == HintMsg.PosChange)
                        return Threat(cards, min, max);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Revival);
                    break;
                case CardId.Scythe:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.RankUp, CardId.Decayed, CardId.Soleret, CardId.Scales, CardId.Boots);
                    return Prefer(cards, min, max, ScytheTargets());
                case CardId.Shaman:
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Fog, CardId.Veil, _CardId.InfiniteImpermanence);
                    return Prefer(cards, min, max, CardId.Ancient, CardId.Boots, CardId.Scales, CardId.Decayed, CardId.Greaves);
                case CardId.Bardiche:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, BardicheTargets());
                    if (hint == HintMsg.Set)
                        return Prefer(cards, min, max, CardId.Fog, CardId.Veil, CardId.RankUp);
                    if (hint == HintMsg.Destroy)
                    {
                        if (NeedFogInGrave())
                            return Prefer(cards, min, max, CardId.Fog) ?? Threat(cards, min, max);
                        if (OwnMain() && CanRecycleSword())
                            return Prefer(cards, min, max, CardId.BreakSword) ?? Threat(cards, min, max);
                        return Threat(cards, min, max);
                    }
                    break;
                case CardId.RankUp:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.Requiem, CardId.FourDragons, CardId.Rebellion);
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Rebellion, CardId.FourDragons, CardId.Scythe);
                    if (!Field(CardId.Rebellion))
                        return Prefer(cards, min, max, CardId.Rebellion);
                    return Field(CardId.Shaman) ? Prefer(cards, min, max, CardId.Greaves, CardId.Soleret, CardId.Decayed)
                        : Prefer(cards, min, max, CardId.Soleret, CardId.Greaves, CardId.Decayed, CardId.Boots);
                case CardId.Rebellion:
                case CardId.Requiem:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Shaman, CardId.BreakSword, CardId.Scythe, CardId.Rebellion);
                    if (hint == HintMsg.Faceup)
                        return Threat(cards, min, max);
                    break;
                case CardId.BreakSword:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Revival);
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.BreakSword, CardId.Fog);
                    break;
                case CardId.FourDragons:
                    if (hint == HintMsg.Destroy)
                        return SelectFourTargets(cards, min, max, cancelable);
                    if (zone == CardLocation.Extra)
                    {
                        // Ophion has a passive lock. Karmael needs a card in our GY.
                        ChainInfo previous = Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1).LastOrDefault();
                        bool highLevel = previous != null && previous.ActivatePlayer == 1 && previous.ActivateLevel >= 5
                            && previous.HasLocation(CardLocation.Hand | CardLocation.Grave);
                        return highLevel || Bot.Graveyard.Count == 0 ? Prefer(cards, min, max, CardId.Ophion, CardId.Karmael)
                            : Prefer(cards, min, max, CardId.Karmael, CardId.Ophion);
                    }
                    break;
                case CardId.Masquerena:
                    if (zone == CardLocation.Extra)
                        return Prefer(cards, min, max, CardId.LittleKnight);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, SpentBodies);
                    break;
                case CardId.LittleKnight:
                    if (hint == HintMsg.Remove)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight, CardId.Shaman, CardId.BreakSword, CardId.Scythe);
                    break;
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Greaves, 2))
                return Bodies(4).Count == 1 && !Grave(CardId.Soleret);
            if (desc == Util.GetStringId(CardId.Veil, 2))
                return Duel.Player == 1;
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone)
                return base.OnSelectPlace(cardId, player, location, available);
            // Some cores send only a material hint for the non-chain placement.
            int summon = _summon != 0 ? _summon : cardId;
            if ((summon == CardId.Cherubini || summon == CardId.Bardiche) && (available & Zones.ExtraMonsterZones) != 0)
                return available & Zones.ExtraMonsterZones;
            ClientCard rusty = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Bardiche));
            if (rusty == null)
                return base.OnSelectPlace(cardId, player, location, available);
            int arrows = rusty.GetLinkedZones() & Zones.MainMonsterZones;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            bool revive = Duel.Player == 1 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Fog, CardId.Requiem, CardId.Veil);
            bool useArrows = revive || summon == CardId.BreakSword || summon == CardId.Shaman || summon == CardId.FourDragons || summon == CardId.Masquerena;
            int preferred = available & Zones.MainMonsterZones & (useArrows ? arrows : ~arrows);
            return preferred != 0 ? preferred : available;
        }
    }
}
