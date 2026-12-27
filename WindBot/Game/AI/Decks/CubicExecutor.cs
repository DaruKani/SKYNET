using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Cubic", "AI_Cubic")]
    public class CubicExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Duza = 20137754; // Duza the Meteor Cubic Vessel
            public const int Pritima = 65506471; // Pritima the Infinity Cubic Vessel
            public const int Vijam = 15610297; // Vijam the Cubic Seed
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgreSnowRabbit = 59438930; // Ghost Ogre & Snow Rabbit
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos
            public const int DrollLockBird = 94145021; // Droll & Lock Bird

            // Spell Cards
            public const int Dimension = 31878592; // Cubic Dimension
            public const int Terraforming = 73628505; // Terraforming
            public const int Bodhi = 68272637; // Cubic Bodhi
            public const int Goods = 35726888; // Foolish Burial Goods
            public const int Karma = 9659580; // Cubic Karma
            public const int Dharma = 1218214; // Cubic Dharma
            public const int SuperPoly = 48130397; // Super Polymerization (Overframe 48130398)

            // Trap Cards
            public const int Unification = 34325937; // Unification of the Cubic Lords
            public const int Causality = 38606913; // Cubic Causality
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Alditia = 92990170; // Alditia Hell Blaze the Burning Cubic Lord
            public const int Infinity = 5383983; // Divine Anima Infinity the Omnific Cubic Supreme Lord
            public const int Vagrada = 28395288; // Abyss Vagrada the Abyssal Cubic Lord
            public const int Mudragon = 54757758; // Mudragon of the Swamp
            public const int Garura = 11765832; // Garura, Wings of Resonant Life
            public const int Wingman = 13243124; // Favorite HERO Flame Wingman (Overframe 13243125)
            public const int Exciton = 46772449; // Evilswarm Exciton Knight
            public const int Typhon = 93039339; // Super Starslayer TY-PHON - Sky Crisis
            public const int Zeus = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int LittleKnight = 29301450; // S:P Little Knight
        }

        private readonly HashSet<ClientCard> _counterTargets = new HashSet<ClientCard>();
        private bool _alditiaUsed;
        private bool _vagradaUsed;
        private bool _pritimaSearched;
        private bool _dimensionUsed;
        private int _polyFusion;
        private List<ClientCard> _polyMaterials;

        public CubicExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.GhostOgreSnowRabbit, DefaultGhostOgreAndSnowRabbit);
            AddExecutor(ExecutorType.Activate, CardId.MulcharmyFuwalos, () => Ready() && Duel.Player == 1 && Bot.GetFieldCount() == 0);
            AddExecutor(ExecutorType.Activate, CardId.DrollLockBird, () => Ready() && Duel.Player == 1);
            AddExecutor(ExecutorType.Activate, CardId.Infinity, UseInfinity);
            AddExecutor(ExecutorType.Activate, CardId.Causality, UseCausality);
            AddExecutor(ExecutorType.Activate, CardId.SuperPoly, UseSuperPoly);
            AddExecutor(ExecutorType.Activate, CardId.Garura, () => Ready() && Card.Location == CardLocation.Grave && Bot.Deck.Count > 1);
            AddExecutor(ExecutorType.Activate, CardId.Wingman, () => Ready() && (Effect(CardId.Wingman, 0) || FusionGoal() != 0));

            // Put Bodhi below Duza in the trigger chain so the sends resolve
            // before a Fusion. A completed boss never counts as a spare body.
            AddExecutor(ExecutorType.Activate, CardId.Bodhi, () => Ready() && Card.Location == CardLocation.SpellZone
                && (Effect(CardId.Bodhi, 2) || OptionalTrigger()) && FusionGoal() != 0);
            AddExecutor(ExecutorType.Activate, CardId.Duza, () => Ready() && ((Effect(CardId.Duza, 0) || OptionalTrigger())
                    && ShouldSendWithDuza()
                || Effect(CardId.Duza, 1) && Bot.BattlingMonster == Card));
            AddExecutor(ExecutorType.Activate, CardId.Unification, () => Ready() &&
                (Card.Location == CardLocation.Grave ? !HoldFusions() : FusionGoal() != 0));
            AddExecutor(ExecutorType.Activate, CardId.Pritima, () => Ready() && Card.Location == CardLocation.MonsterZone
                && ((Effect(CardId.Pritima, 1) || OptionalTrigger()) && DefaultCheckWhetherBotCanSearch() && Bot.Hand.Count > 0
                    || Effect(CardId.Pritima, 2) && FusionGoal() != 0));
            AddExecutor(ExecutorType.Activate, CardId.Dimension, () => Ready() && !Field(CardId.Dimension) && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Duza, () => Bot.HasInDeck(CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam));
            AddExecutor(ExecutorType.Activate, CardId.Goods, () => Ready() && Bot.HasInDeck(CardId.Karma, CardId.Unification, CardId.Dharma));
            AddExecutor(ExecutorType.Activate, CardId.Karma, () => Ready() && Card.Location == CardLocation.Grave && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Bodhi, () => Ready() && !Field(CardId.Bodhi)
                && !Effect(CardId.Bodhi, 1) && !Effect(CardId.Bodhi, 2) && !DelayBodhi());
            AddExecutor(ExecutorType.SpSummon, CardId.Alditia, ContactFusion);
            AddExecutor(ExecutorType.Activate, CardId.Alditia, () => Recycle(2));
            AddExecutor(ExecutorType.Activate, CardId.Vagrada, () => Recycle(3));
            AddExecutor(ExecutorType.Activate, CardId.Pritima, () => Ready() && Card.Location == CardLocation.Hand
                && (Bot.Hand.Count > 1 || Field(CardId.Bodhi) && Bodies().Count >= 3));
            AddExecutor(ExecutorType.Activate, CardId.Dimension, () => Ready() && Effect(CardId.Dimension, 2)
                && (Hand(CardId.Duza) || Hand(CardId.Pritima) || Hand(CardId.Vijam) && Field(CardId.Bodhi) && Bodies().Count >= 3));
            AddExecutor(ExecutorType.Activate, CardId.Dharma, () => Ready() && Card.Location == CardLocation.Grave
                && (Grave(CardId.Duza) || Grave(CardId.Vijam) || Grave(CardId.Pritima)));
            AddExecutor(ExecutorType.Activate, CardId.Vijam, () => Ready() && (Card.Location == CardLocation.SpellZone
                || Enemy.BattlingMonster != null && !Enemy.BattlingMonster.IsDisabled()));
            AddExecutor(ExecutorType.Activate, CardId.Bodhi, () => Ready() && Effect(CardId.Bodhi, 1)
                && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) && Bot.Hand.Any(c => DiscardCost(c) < 5));
            AddExecutor(ExecutorType.Activate, CardId.Karma, () => Ready() && Card.Location != CardLocation.Grave
                && (Field(CardId.Infinity) || Field(CardId.Vagrada) || Duel.Turn > 1 && Field(CardId.Duza)) && Live(CardId.Vijam));
            AddExecutor(ExecutorType.Activate, CardId.Dharma, () => Ready() && Card.Location != CardLocation.Grave
                && Bot.Hand.Any(c => c.IsCode(CardId.Karma, CardId.Unification)) && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Mudragon, ProtectCubic);
            AddExecutor(ExecutorType.SpSummon, CardId.Exciton, () => !HasBoss() && DefaultEvilswarmExcitonKnightSummon()
                && Pair(4, CardId.Duza, CardId.Pritima));
            AddExecutor(ExecutorType.Activate, CardId.Exciton, () => Ready() && !HasBoss() && DefaultEvilswarmExcitonKnightEffect());
            AddExecutor(ExecutorType.SpSummon, CardId.Zeus, () => !HasBoss() && (Field(CardId.Exciton) || Field(CardId.Typhon)));
            AddExecutor(ExecutorType.Activate, CardId.Zeus, () => Ready() && (Effect(CardId.Zeus, 2) || !HasBoss() && Enemy.GetFieldCount() > Bot.GetFieldCount()));
            AddExecutor(ExecutorType.SpSummon, CardId.Typhon, () => !HasBoss() && !Field(CardId.Bodhi)
                && Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2900) && Bot.GetMonsterCount() == 1);
            AddExecutor(ExecutorType.Activate, CardId.Typhon, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, LinkKnight);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, () => Ready() &&
                (Effect(CardId.LittleKnight, 0) ? EnemyBoard() : Respond() && Enemy.GetFaceupMonsters().Any()));
            AddExecutor(ExecutorType.Summon, CardId.Vijam, () => !Bot.GetFaceupMonsters().Any() && !Field(CardId.Dimension));
            AddExecutor(ExecutorType.SpellSet, CardId.Causality, DefaultSpellSet);
            FinishRoutes();
        }

        private bool Effect(int id, int offset)
        {
            return ActivateDescription == Util.GetStringId(id, offset);
        }

        private bool OptionalTrigger()
        {
            // Some hosts give a generic yes/no prompt for a lone trigger.
            // An unlabelled free-chain offer is not a summon trigger.
            return AI.SelectingEffectYn && ActivateDescription == -1;
        }

        private bool HasBoss()
        {
            return Field(CardId.Alditia) || Field(CardId.Vagrada) || Field(CardId.Infinity);
        }

        protected virtual bool DelayBodhi()
        {
            return false;
        }

        protected virtual bool ShouldSendWithDuza()
        {
            return Bot.HasInDeck(CardId.Karma, CardId.Dharma, CardId.Vijam, CardId.Unification);
        }

        private bool CanFinishWithDharma()
        {
            return Field(CardId.Infinity) && Grave(CardId.Dharma) && Grave(CardId.Duza) && Hand(CardId.Vijam)
                && !Hand(CardId.Duza) && !Field(CardId.Duza) && Duel.Player == 0;
        }

        protected List<ClientCard> Bodies()
        {
            return Bot.GetFaceupMonsters().Concat(Bot.Hand).Where(c => c.IsCode(CardId.Vijam, CardId.Duza, CardId.Pritima)).ToList();
        }

        private bool UseInfinity()
        {
            if (Effect(CardId.Infinity, 2) || Card.Location != CardLocation.MonsterZone)
                return Grave(CardId.Vijam);
            return Ready() && EnemyBoard() && (Duel.Player == 0 || Enemy.GetMonsterCount() != 0 || Respond());
        }

        private bool UseCausality()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.BattlingMonster != null || Field(CardId.Infinity) && EnemyBoard() && !Bot.Banished.Any();
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                && (Respond() || Duel.Player == 0 || Enemy.GetMonsterCount() >= 2 || Enemy.BattlingMonster != null);
        }

        private bool Recycle(int count)
        {
            if (!Ready() || Bot.Graveyard.Count(c => c.IsCode(CardId.Vijam, CardId.Duza, CardId.Pritima) && c.IsCanRevive()) < count)
                return false;
            if (Duel.Player == 0 && Field(CardId.Bodhi) && enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                && !EnemyBoard())
                return false;
            if (Duel.Player == 1)
                return Util.IsChainTarget(Card) || Field(CardId.Bodhi) && (Respond() || Enemy.GetMonsterCount() > 0)
                    && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.Alditia, CardId.Vagrada, CardId.Bodhi));
            if (Duel.CurrentChain.Count != 0 || !DefaultCheckWhetherBotCanSearch())
                return false;
            if (count == 3 && Field(CardId.Infinity) && Grave(CardId.Karma) && !Hand(CardId.Vijam) && Bot.HasInDeck(CardId.Vijam))
                return false;
            return count == 2 ? !Field(CardId.Infinity) || Field(CardId.Bodhi) : Field(CardId.Bodhi) || Hand(CardId.Bodhi);
        }

        // Preserve the second Alditia and loaded graveyard under a resolved
        // draw effect. Bodhi and the revival become live again on their turn.
        protected bool HoldFusions()
        {
            return Duel.Player == 0 && !EnemyBoard()
                && (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    || enemyResolvedEffectIdList.Contains(_CardId.MaxxC));
        }

        private bool ContactFusion()
        {
            var bodies = Bodies();
            var seed = bodies.FirstOrDefault(c => c.IsCode(CardId.Vijam));
            var other = bodies.Where(c => c != seed).OrderByDescending(c => c.IsCode(CardId.Duza))
                .ThenByDescending(c => c.IsCode(CardId.Vijam)).FirstOrDefault();
            if (seed == null || other == null || Field(CardId.Alditia) || CanFinishWithDharma())
                return false;
            // Do not immediately turn the revived Duza and Vijam back into
            // Alditia. Pritima or Dimension will trigger the next Bodhi Fusion.
            if (_alditiaUsed && !_vagradaUsed && !Field(CardId.Infinity) && !HoldFusions()
                && (Hand(CardId.Pritima) || Hand(CardId.Duza) && !_dimensionUsed && Field(CardId.Dimension) || Field(CardId.Vagrada)))
                return false;
            if (!_alditiaUsed && !DefaultCheckWhetherBotCanSearch() && !Grave(CardId.Vijam) && !Field(CardId.Duza))
                return false;
            AI.SelectMaterials(new List<ClientCard> { seed, other });
            return true;
        }

        // Score only immediately feasible summons. Recompute from the live hand
        // after every link, including a failed mill or the loss of a monster.
        protected virtual int FusionGoal()
        {
            if (HoldFusions() || CanFinishWithDharma())
                return 0;
            var bodies = Bodies();
            if (bodies.Count >= 3 && !Field(CardId.Infinity) && !Field(CardId.Vagrada) && !_vagradaUsed && Bot.HasInExtra(CardId.Vagrada)
                && DefaultCheckWhetherBotCanSearch())
                return CardId.Vagrada;
            if (bodies.Count >= 4 && Bot.HasInExtra(CardId.Infinity))
                return CardId.Infinity;
            if (bodies.Count >= 3 && !Field(CardId.Vagrada) && Bot.HasInExtra(CardId.Vagrada))
                return CardId.Vagrada;
            // Alditia uses its own procedure. A two-body hand cannot pay
            // for a Bodhi Fusion without sacrificing a completed boss.
            return 0;
        }

        protected virtual int[] MillOrder()
        {
            if (!_alditiaUsed && !Bodies().Any(c => c.IsCode(CardId.Vijam)))
                return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
            if (_alditiaUsed && !Field(CardId.Bodhi) && !Hand(CardId.Bodhi) && !_pritimaSearched)
                return new[] { CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam };
            if (!Grave(CardId.Unification) && (Field(CardId.Bodhi) || Hand(CardId.Bodhi)) && !Field(CardId.Infinity))
                return new[] { CardId.Unification, CardId.Karma, CardId.Dharma, CardId.Vijam };
            if (Field(CardId.Vagrada) || _vagradaUsed || Field(CardId.Infinity))
            {
                if (!Hand(CardId.Vijam) && !Grave(CardId.Karma) && DefaultCheckWhetherBotCanSearch())
                    return new[] { CardId.Karma, CardId.Dharma, CardId.Vijam, CardId.Unification };
                return new[] { CardId.Dharma, CardId.Vijam, CardId.Karma, CardId.Unification };
            }
            return new[] { CardId.Karma, CardId.Dharma, CardId.Unification, CardId.Vijam };
        }

        protected virtual int[] SearchOrder()
        {
            if (Field(CardId.Infinity) && !Hand(CardId.Vijam))
                return new[] { CardId.Vijam, CardId.Duza, CardId.Pritima };
            if (!Field(CardId.Duza) && !Hand(CardId.Duza) && !_alditiaUsed && !Field(CardId.Alditia))
                return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
            if (!_alditiaUsed && !Hand(CardId.Vijam) && !Field(CardId.Vijam))
                return new[] { CardId.Vijam, CardId.Duza, CardId.Pritima };
            if (!_pritimaSearched && !Field(CardId.Pritima) && !Hand(CardId.Pritima) && (!Field(CardId.Bodhi) || !Field(CardId.Dimension)))
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (Field(CardId.Dimension) && !_dimensionUsed && !Hand(CardId.Duza))
                return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
            return new[] { CardId.Vijam, CardId.Duza, CardId.Pritima };
        }

        protected virtual int[] RevivalOrder()
        {
            return new[] { CardId.Duza, CardId.Vijam, CardId.Pritima };
        }

        protected virtual int[] RecoverySearch(int source)
        {
            // With Bodhi already live, put a third material into the hand
            // before the revival trigger. Duza can then mill Unification.
            if (source == CardId.Alditia && HoldFusions() && Field(CardId.Bodhi))
                return new[] { CardId.Causality, CardId.Pritima, CardId.Duza, CardId.Vijam };
            if (source == CardId.Alditia && Field(CardId.Bodhi) && Bodies().Count < 3)
                return new[] { CardId.Pritima, CardId.Duza, CardId.Vijam, CardId.Causality };
            if (source == CardId.Alditia && !_pritimaSearched && !Field(CardId.Bodhi) && !Hand(CardId.Bodhi))
                return new[] { CardId.Karma, CardId.Bodhi, CardId.Dimension, CardId.Causality };
            if (source == CardId.Alditia && !Field(CardId.Bodhi) && !Hand(CardId.Bodhi))
                return new[] { CardId.Bodhi, CardId.Causality, CardId.Dimension, CardId.Karma };
            if (source == CardId.Vagrada && Bodies().Count < 4 && !Field(CardId.Infinity))
                return new[] { CardId.Vijam, CardId.Duza, CardId.Pritima, CardId.Causality };
            if (!Hand(CardId.Causality) && !Bot.HasInSpellZone(CardId.Causality))
                return new[] { CardId.Causality, CardId.Vijam, CardId.Karma, CardId.Duza };
            return new[] { CardId.Vijam, CardId.Duza, CardId.Pritima, CardId.Karma };
        }

        protected virtual int DiscardCost(ClientCard c)
        {
            if (c.IsCode(CardId.Karma, CardId.Unification, CardId.Dharma))
                return 0;
            if (c.IsCode(CardId.Bodhi, CardId.Dimension) && Field(c.Id) || Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                return 1;
            if (c.IsCode(CardId.MulcharmyFuwalos, CardId.DrollLockBird, CardId.Goods, CardId.Terraforming))
                return 2;
            if (c.IsCode(CardId.Vijam, CardId.Pritima, CardId.Duza, CardId.Dimension, CardId.Bodhi, CardId.Causality))
                return 6;
            return 3;
        }

        private IList<ClientCard> SelectSpells(IList<ClientCard> cards, int min, int max)
        {
            var names = new[] { CardId.Bodhi, CardId.Dimension, CardId.Causality, CardId.Karma, CardId.Unification, CardId.Dharma };
            var result = new List<ClientCard>();
            foreach (int id in names)
            {
                if (result.Count >= max)
                    break;
                var pick = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id));
                if (pick != null && !Hand(id) && !Bot.HasInSpellZone(id))
                    result.Add(pick);
            }
            return result.Count >= Math.Max(1, min) ? result : Prefer(cards, min, max, names);
        }

        // Recreate the pair from face-up monsters and offered targets only.
        // Never pay Super Polymerization solely for a pair of our own monsters.
        private int PairFusion(ClientCard a, ClientCard b)
        {
            if (a == b || a.Attribute == 0 || b.Attribute == 0 || a.Race == 0 || b.Race == 0)
                return 0;
            bool sameType = (a.Race & b.Race) != 0;
            bool sameAttribute = (a.Attribute & b.Attribute) != 0;
            if (sameType && sameAttribute && a.CurrentCode != b.CurrentCode)
                return CardId.Garura;
            if (!sameType && sameAttribute)
                return CardId.Mudragon;
            return sameType && !sameAttribute ? CardId.Wingman : 0;
        }

        private List<ClientCard> EnemyPair(int fusion)
        {
            var targets = Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).ToList();
            foreach (ClientCard a in targets)
            {
                var b = targets.FirstOrDefault(c => PairFusion(a, c) == fusion);
                if (b != null)
                    return new List<ClientCard> { a, b };
            }
            return null;
        }

        private bool UseSuperPoly()
        {
            if (!Ready() || !Bot.Hand.Any(c => c != Card) || Enemy.GetFaceupMonsters().Count < 2)
                return false;
            return new[] { CardId.Garura, CardId.Mudragon, CardId.Wingman }.Any(id => Bot.HasInExtra(id) && EnemyPair(id) != null);
        }

        private bool ProtectCubic()
        {
            if (!Ready() || Duel.Player != 1 || Duel.CurrentChain.Count != 0)
                return false;
            var target = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.Infinity, CardId.Alditia, CardId.Vagrada, CardId.Duza)
                && c.Attribute != Card.Attribute && c.Attribute != 0).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null)
                return false;
            AI.SelectAttribute((CardAttribute)target.Attribute);
            return true;
        }

        private bool LinkKnight()
        {
            if (HasBoss() || !EnemyBoard() || Field(CardId.Bodhi))
                return false;
            var materials = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Effect))
                .OrderByDescending(c => c.IsCode(CardId.Garura, CardId.Mudragon, CardId.Wingman, CardId.Exciton))
                .ThenBy(c => c.Attack).Take(2).ToList();
            if (materials.Count < 2 || !materials[0].IsCode(CardId.Garura, CardId.Mudragon, CardId.Wingman, CardId.Exciton)
                || !Util.CanMakeLinkRating(materials, 2))
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private IList<ClientCard> SpreadCounters(IList<ClientCard> cards, int min, int max)
        {
            var targets = cards.Where(c => c.Controller == 1 && c.IsFaceup()).Distinct()
                .OrderBy(c => _counterTargets.Contains(c) || c.IsDisabled())
                .ThenByDescending(c => Duel.CurrentChain.Contains(c)).ThenByDescending(c => c.Attack)
                .Take(Math.Max(1, min)).ToList();
            if (targets.Count < Math.Max(1, min) || targets.Count > max)
                return null;
            foreach (var target in targets)
                _counterTargets.Add(target);
            return targets;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min,
            int max, int hint, bool cancelable)
        {
            if (max < Math.Max(1, min) || cards.Count < Math.Max(1, min))
                return null;
            if ((source == CardId.SuperPoly || source == CardId.Pritima || source == CardId.Bodhi || source == CardId.Dharma)
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                && hint != HintMsg.FusionMaterial && hint != HintMsg.SpSummon)
            {
                var picks = cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(min, 1)).ToList();
                return picks.Count >= min && picks.Count <= max ? picks : null;
            }

            if (source == CardId.SuperPoly)
            {
                if (hint == HintMsg.SpSummon)
                {
                    foreach (var fusion in cards.Where(c => c.Controller == 0 && c.IsCode(CardId.Garura, CardId.Wingman, CardId.Mudragon)))
                    {
                        var pair = EnemyPair(fusion.Id);
                        if (pair == null)
                            continue;
                        _polyMaterials = pair;
                        _polyFusion = fusion.Id;
                        return min <= 1 ? new List<ClientCard> { fusion } : null;
                    }
                }
                if (hint == HintMsg.FusionMaterial && _polyFusion != 0 && _polyMaterials != null)
                {
                    var pair = _polyMaterials.Where(cards.Contains).Take(max).ToList();
                    if (pair.Count >= Math.Max(1, min))
                        return pair;
                    return Threat(cards, min, max);
                }
            }

            if (source == CardId.Bodhi || source == CardId.Pritima || source == CardId.Unification || source == CardId.Wingman)
            {
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Prefer(cards, min, max, FusionGoal(), CardId.Infinity, CardId.Vagrada, CardId.Alditia);
                if (hint == HintMsg.FusionMaterial)
                {
                    // The procedure asks for one material at a time. Save the
                    // final hand-held Vijam for Alditia after Dharma resolves.
                    var field = cards.Where(c => c.Location == CardLocation.MonsterZone).ToList();
                    return Prefer(field, min, max, CardId.Vijam, CardId.Duza, CardId.Pritima)
                        ?? Prefer(cards, min, max, CardId.Vijam, CardId.Duza, CardId.Pritima, CardId.Alditia, CardId.Vagrada, CardId.Infinity);
                }
            }

            switch (source)
            {
                case CardId.Pritima:
                    if (hint == HintMsg.AddToHand)
                        return SelectSpells(cards, min, Math.Min(2, max));
                    break;
                case CardId.Dimension:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, CardId.Duza, CardId.Pritima, CardId.Vijam)
                        : Prefer(cards, min, max, SearchOrder());
                case CardId.Karma:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, SearchOrder());
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, max)), max, CardId.Vijam);
                    return Prefer(cards, min, max, CardId.Infinity, CardId.Vagrada, CardId.Alditia, CardId.Duza, CardId.Pritima);
                case CardId.Dharma:
                    return Prefer(cards, min, max, Hand(CardId.Vijam) || !Hand(CardId.Duza) ? CardId.Duza : CardId.Vijam, CardId.Vijam, CardId.Pritima);
                case CardId.Bodhi:
                case CardId.Duza:
                case CardId.Goods:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, MillOrder());
                    if (hint == HintMsg.Counter)
                        return SpreadCounters(cards, min, max);
                    break;
                case CardId.Unification:
                    if (hint == HintMsg.SpSummon)
                    {
                        var fromDeck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                        return Prefer(fromDeck, min, max, RevivalOrder()) ?? Prefer(cards, min, max, RevivalOrder());
                    }
                    break;
                case CardId.Alditia:
                case CardId.Vagrada:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Duza, CardId.Vijam, CardId.Pritima);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, RecoverySearch(source));
                    break;
                case CardId.Infinity:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, max)), max, CardId.Vijam);
                    return Threat(cards, min, max);
                case CardId.Causality:
                    if (hint == HintMsg.Counter)
                        return SpreadCounters(cards, min, max);
                    return Prefer(cards, min, max, CardId.Infinity, CardId.Vagrada, CardId.Alditia, CardId.Duza, CardId.Pritima);
                case CardId.Wingman:
                    return Prefer(cards, min, max, CardId.Duza, CardId.Pritima, CardId.Vijam);
                case CardId.LittleKnight:
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight, CardId.Duza, CardId.Vijam);
                case CardId.Typhon:
                    if (hint == HintMsg.ReturnToHand)
                        return Threat(cards, min, max);
                    break;
                case CardId.Zeus:
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Garura, CardId.Karma, CardId.Unification);
                    break;
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Dimension, 4))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(CardId.Bodhi, 3))
                return Bot.HasInDeck(CardId.Karma, CardId.Unification, CardId.Dharma, CardId.Vijam);
            if (desc == Util.GetStringId(CardId.Karma, 0))
                return Field(CardId.Infinity) || Field(CardId.Vagrada) || Field(CardId.Duza);
            if (desc == Util.GetStringId(CardId.Wingman, 2))
                return Hand(CardId.Duza) || Hand(CardId.Pritima) || Hand(CardId.Vijam);
            return base.OnSelectYesNo(desc);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null)
            {
                _alditiaUsed |= card.IsCode(CardId.Alditia);
                _vagradaUsed |= card.IsCode(CardId.Vagrada);
                _pritimaSearched |= card.IsCode(CardId.Pritima) && card.Location == CardLocation.MonsterZone;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Dimension)
                && link.ActivateDescription == Util.GetStringId(CardId.Dimension, 2))
                _dimensionUsed = true;
            base.OnChainSolved(chainIndex);
        }

        private void ClearTargets()
        {
            _polyMaterials = null;
            _polyFusion = 0;
            _counterTargets.Clear();
        }

        public override void OnChainEnd()
        {
            ClearTargets();
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _alditiaUsed = _vagradaUsed = _pritimaSearched = _dimensionUsed = false;
            ClearTargets();
            base.OnNewTurn();
        }
    }
}
